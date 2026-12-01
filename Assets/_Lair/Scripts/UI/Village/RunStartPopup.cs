using System;
using System.Collections.Generic;
using ChvjUnityInfra;
using Lair.Data;
using Lair.Village;
using UnityEngine;

namespace Lair.UI
{
    //# Rule 03 §5 — UIArg 는 페어 UIBase 와 같은 파일.
    public class RunStartPopupArg : UIArg
    {
        public RunStartViewModel ViewModel;
        //# 런 시작 확정 — 호출부가 세션 등록·씬 이동을 한다. 반환 false 면(시작 실패) 버튼을 다시 연다.
        public Func<bool> OnStart;
        //# 선형 스테이지 → 영웅 초상(VillageController 가 HeroStageVariantConfig 에서 조회). null 이면 초상 숨김.
        public Func<int, Sprite> PortraitOf;
    }

    //# 런 시작 종족 편성 팝업 C안 (run-2b-ui-and-art §3) — 위치 태그 3개 + 영웅 패널 + 종족 카드 6장 + 설명 줄 + [런 시작].
    //# 표시·입력만 한다. 선택 규칙·위치·미리보기 상태는 RunStartViewModel (Rule 02 §6). 뒤로/Esc/바깥 = 선택을 버리고 닫기.
    public class RunStartPopup : UIBase
    {
        [SerializeField] private CHButton _dimButton;
        [SerializeField] private CHButton _closeButton;
        [SerializeField] private CHButton _startButton;
        [SerializeField] private CHText _titleText;
        [SerializeField] private CHText _counterText;      //# "선택 N / 3"
        [SerializeField] private CHText _noteText;         //# 항상 표시 안내 "상점에서 영입해 4종 이상이 되면 팀이 강해져요"
        [SerializeField] private CHText _descLineText;     //# 설명 줄 — 호버 카드 → 마지막 선택 카드 → 안내 (TMP 리치 텍스트)
        [SerializeField] private CHText _alertText;        //# 상한 초과 알림 — 빈 문자열이면 숨김
        //# 종족 카드 6장 고정 배치 — Race_Run.order 순(VM.Candidates 와 같은 순서).
        [SerializeField] private RunRaceCard[] _raceCards = new RunRaceCard[0];
        //# 전장 미리보기 둥지 마커 6곳 — 순서 = 위쪽 왼/오, 양옆 왼/오, 아래쪽 왼/오(위치는 프리팹 좌표가 정한다).
        [SerializeField] private RunNestMarker[] _nestMarkers = new RunNestMarker[0];
        //# 위치 그룹 태그 — 고른 순서 k(0~2) = 위쪽·양옆·아래쪽
        [SerializeField] private RunPositionTag[] _positionTags = new RunPositionTag[0];
        //# 첫 전투 영웅 정보 띠(§3.3)
        [SerializeField] private RunHeroPanel _heroPanel;
        //# 선택 틀·위치 태그 글자 색 — 금색 #F7C64A
        [SerializeField] private Color _selectedColor = new Color(0.969f, 0.776f, 0.290f, 1f);
        //# 몬스터 아이콘 — 인덱스 = (int)기준 몬스터 (편성 팝업과 같은 6장 재사용)
        [SerializeField] private Sprite[] _monsterIcons = new Sprite[0];

        private RunStartViewModel _vm;
        private Func<bool> _onStart;
        private bool _starting;

        public override void InitUI(UIArg arg)
        {
            RunStartPopupArg popupArg = arg as RunStartPopupArg;
            if (popupArg == null || popupArg.ViewModel == null)
                return;

            _vm = popupArg.ViewModel;
            _onStart = popupArg.OnStart;
            _starting = false;
            RunStartViewModel vm = _vm;
            vm.Changed += Refresh;
            closeDisposable.Add(() =>
            {
                vm.Changed -= Refresh;
                _vm = null;
                _onStart = null;
            });

            if (_dimButton != null)
            {
                _dimButton.OnClick(() => Close(reuse: true), closeDisposable);
            }
            if (_closeButton != null)
            {
                _closeButton.OnClick(() => Close(reuse: true), closeDisposable);
            }
            if (_startButton != null)
            {
                _startButton.OnClick(HandleStart, closeDisposable);
            }
            ConfigureRaceCards(vm.Candidates);
            for (int i = 0; i < _nestMarkers.Length; ++i)
            {
                if (_nestMarkers[i] == null)
                    continue;
                int index = i;
                _nestMarkers[i].Configure(() => _vm?.UnpickMarker(index), closeDisposable);
            }

            if (_titleText != null)
            {
                _titleText.SetText(_vm.TitleText);
            }
            if (_noteText != null)
            {
                _noteText.SetText(_vm.NoteText);
            }
            if (_heroPanel != null)
            {
                //# 영웅은 선택에 따라 바뀌지 않으므로 한 번만 채운다.
                _heroPanel.Show(_vm.BuildHero(), popupArg.PortraitOf?.Invoke(_vm.HeroStageLinear));
            }
            Refresh();
        }

        //# 카드 i = 후보 i. 후보보다 많은 카드는 숨긴다(Race_Run 이 6행 미만이면 앞에서부터 채운다, §3.7).
        private void ConfigureRaceCards(IReadOnlyList<ERace> candidates)
        {
            for (int i = 0; i < _raceCards.Length; ++i)
            {
                if (_raceCards[i] == null)
                    continue;
                bool used = i < candidates.Count;
                _raceCards[i].gameObject.SetActive(used);
                if (used == false)
                    continue;
                ERace race = candidates[i];
                _raceCards[i].Configure(
                    () => _vm?.Toggle(race),
                    hovering =>
                    {
                        if (hovering)
                        {
                            _vm?.SetHover(race);
                        }
                        else
                        {
                            _vm?.ClearHover(race);
                        }
                    },
                    closeDisposable);
            }
        }

        //# 첫 입력 즉시 비활성(연타 가드, ResultPopup.TryBeginSceneLoad 와 같은 방식) — 시작이 실패하면 호출부가 false 를 돌려줘 다시 연다.
        private void HandleStart()
        {
            if (_vm == null || _vm.CanStart == false || _starting)
                return;
            _starting = true;
            if (_startButton != null)
            {
                _startButton.Interactable = false;
            }
            Func<bool> onStart = _onStart;
            bool started = onStart != null && onStart();
            if (started == false)
            {
                _starting = false;
                Refresh();
            }
        }

        private void Refresh()
        {
            if (_vm == null)
                return;
            List<RunRaceCardData> cards = _vm.BuildRaces();
            for (int i = 0; i < _raceCards.Length && i < cards.Count; ++i)
            {
                if (_raceCards[i] != null)
                {
                    _raceCards[i].Show(cards[i], IconOf(cards[i].Monster), _selectedColor);
                }
            }
            List<RunNestMarkerData> markers = _vm.BuildNestMarkers();
            for (int i = 0; i < _nestMarkers.Length && i < markers.Count; ++i)
            {
                if (_nestMarkers[i] != null)
                {
                    _nestMarkers[i].Show(markers[i], IconOf(markers[i].Monster));
                }
            }
            List<RunPositionTagData> tags = _vm.BuildPositionTags();
            for (int i = 0; i < _positionTags.Length && i < tags.Count; ++i)
            {
                if (_positionTags[i] != null)
                {
                    _positionTags[i].Show(tags[i]);
                }
            }
            if (_counterText != null)
            {
                _counterText.SetText(_vm.CounterText);
            }
            if (_descLineText != null)
            {
                _descLineText.SetText(_vm.DescLineText);
            }
            if (_alertText != null)
            {
                bool hasAlert = string.IsNullOrEmpty(_vm.AlertText) == false;
                _alertText.gameObject.SetActive(hasAlert);
                if (hasAlert)
                {
                    _alertText.SetText(_vm.AlertText);
                }
            }
            if (_startButton != null)
            {
                _startButton.SetText(_vm.StartButtonLabel);
                _startButton.Interactable = _vm.CanStart && _starting == false;
            }
        }

        private Sprite IconOf(EMonster monster)
        {
            int index = (int)MonsterGrades.BaseOf(monster);
            return index >= 0 && index < _monsterIcons.Length ? _monsterIcons[index] : null;
        }
    }
}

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

    //# 런 시작 종족 편성 팝업 (run-start-formation-soul-slot §3) — 왼쪽 종족 카드 목록, 오른쪽 둥지 미리보기 6칸, 하단 카운터·안내·[런 시작].
    //# 표시·입력만 한다. 선택 규칙·배정은 RunStartViewModel (Rule 02 §6). 뒤로/Esc/바깥 = 선택을 버리고 닫기.
    public class RunStartPopup : UIBase
    {
        [SerializeField] private CHButton _dimButton;
        [SerializeField] private CHButton _closeButton;
        [SerializeField] private CHButton _startButton;
        [SerializeField] private CHText _titleText;
        [SerializeField] private CHText _counterText;      //# "선택 N / 3"
        [SerializeField] private CHText _guideText;        //# "선택한 종족은 둥지 2개씩에 자동 배치돼요"
        [SerializeField] private CHText _needMoreText;     //# "N종 더 골라주세요"
        [SerializeField] private RunRacePoolingScrollView _raceScrollView;
        //# 둥지 번호순(1~6)으로 배선 — 위 줄 3·2, 가운데 4·영웅·1, 아래 줄 5·6 같은 실제 배치는 프리팹 위치가 정한다.
        [SerializeField] private RunNestTile[] _nestTiles = new RunNestTile[0];
        //# 고른 순서 k(0~2) 의 줄 띠 — 위/가운데/아래 줄 뒤에 깔린다.
        [SerializeField] private RunNestBand[] _nestBands = new RunNestBand[0];
        //# 첫 전투 영웅 정보 띠(§3.6)
        [SerializeField] private RunHeroPanel _heroPanel;
        //# 고른 순서 색(1·2·3번째) — 배지·테두리·타일·띠 공통(§3.2)
        [SerializeField] private Color[] _orderColors =
        {
            new Color(0.953f, 0.753f, 0.545f, 1f),   //# #f3c08b
            new Color(0.831f, 0.698f, 0.953f, 1f),   //# #d4b2f3
            new Color(0.561f, 0.816f, 0.784f, 1f),   //# #8fd0c8
        };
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
            vm.ToastRequested += ShowCapToast;
            closeDisposable.Add(() =>
            {
                vm.Changed -= Refresh;
                vm.ToastRequested -= ShowCapToast;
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
            _raceScrollView?.Configure(IconOf, OrderColor, race => _vm?.Toggle(race));

            if (_titleText != null)
            {
                _titleText.SetText(_vm.TitleText);
            }
            if (_guideText != null)
            {
                _guideText.SetText(_vm.GuideText);
            }
            if (_startButton != null)
            {
                _startButton.SetText(_vm.StartButtonText);
            }
            if (_heroPanel != null)
            {
                //# 영웅은 선택에 따라 바뀌지 않으므로 한 번만 채운다.
                _heroPanel.Show(_vm.BuildHero(), popupArg.PortraitOf?.Invoke(_vm.HeroStageLinear));
            }
            Refresh();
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

        private void ShowCapToast(string text)
        {
            ToastView.Show(text, EToastKind.Warning);
        }

        private void Refresh()
        {
            if (_vm == null)
                return;
            _raceScrollView?.ShowCards(_vm.BuildRaces());
            for (int i = 0; i < _nestTiles.Length; ++i)
            {
                if (_nestTiles[i] == null)
                    continue;
                RunNestData nest = _vm.GetNest(i);
                _nestTiles[i].Show(nest, nest.IsEmpty ? null : IconOf(nest.Monster), OrderColor(nest.PickIndex));
            }
            List<RunNestBandData> bands = _vm.BuildBands();
            for (int i = 0; i < _nestBands.Length && i < bands.Count; ++i)
            {
                if (_nestBands[i] != null)
                {
                    _nestBands[i].Show(bands[i], OrderColor(bands[i].PickIndex));
                }
            }
            if (_counterText != null)
            {
                _counterText.SetText(_vm.CounterText);
            }
            if (_needMoreText != null)
            {
                _needMoreText.gameObject.SetActive(_vm.CanStart == false);
                _needMoreText.SetText(_vm.NeedMoreText);
            }
            if (_startButton != null)
            {
                _startButton.Interactable = _vm.CanStart && _starting == false;
            }
        }

        //# 고른 순서 색 — 범위 밖(미선택 -1 포함)이면 흰색.
        private Color OrderColor(int pickIndex)
        {
            return pickIndex >= 0 && pickIndex < _orderColors.Length ? _orderColors[pickIndex] : Color.white;
        }

        private Sprite IconOf(EMonster monster)
        {
            int index = (int)MonsterGrades.BaseOf(monster);
            return index >= 0 && index < _monsterIcons.Length ? _monsterIcons[index] : null;
        }
    }
}

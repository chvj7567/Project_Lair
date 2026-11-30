using System;
using System.Collections.Generic;
using ChvjUnityInfra;
using Lair.Data;
using Lair.RunMode;
using UnityEngine;

namespace Lair.UI
{
    //# Rule 03 §5 — UIArg 는 페어 UIBase 와 같은 파일.
    public class RunShopPopupArg : UIArg
    {
        public RunShopPopupViewModel ViewModel;
        //# 팝업이 닫힐 때 1회 — 표시기가 중복 열기 가드를 푼다.
        public Action OnClosed;
    }

    //# 런 상점 팝업 (run-roguelike-build §5, §6.6, run-2b-ui-and-art §4) — 상품 4칸(영입 먼저 + 일반, 인덱스 통일) + 유물 칸 + 팀 보너스 띠, 오른쪽 둥지 6곳, 하단 새로고침·[다음 전투].
    //# 표시·입력만 한다. 상태·규칙은 RunShopPopupViewModel (Rule 02 §6). 전투 종료 뒤 열리므로 일시정지는 쓰지 않는다.
    public class RunShopPopup : UIBase
    {
        [SerializeField] private CHText _titleText;
        [SerializeField] private CHText _coinText;
        [SerializeField] private CHText _nextOpponentText;
        [SerializeField] private GameObject _merchantBadge;      //# 상인이 온 방문에서만 표시
        [SerializeField] private CHText _merchantBadgeText;
        [SerializeField] private CHText _teamBonusText;         //# "출전 4종 · 팀 +12% (5종이면 +22%)" — TMP 리치 텍스트
        [SerializeField] private RunShopSlotView[] _slotViews = new RunShopSlotView[4];   //# 영입 칸 먼저, 일반 칸 다음(VM 칸 인덱스 순)
        [SerializeField] private RunShopSlotView _relicSlotView; //# 5번째 유물 칸 — 상인이 오지 않으면 숨김
        [SerializeField] private CHText _nestHeaderText;
        [SerializeField] private RunShopNestView[] _nestViews = new RunShopNestView[6];
        [SerializeField] private CHText _messageText;
        [SerializeField] private CHButton _refreshButton;
        [SerializeField] private CHButton _nextButton;
        //# 몬스터 아이콘 — 인덱스 = (int)기준 몬스터 (런 시작·편성 팝업과 같은 6장 재사용)
        [SerializeField] private Sprite[] _monsterIcons = new Sprite[0];

        private RunShopPopupViewModel _vm;

        //# 상점은 [다음 전투] 로만 나간다 — ESC 로 닫히면 런이 멈춘다.
        public override bool CanCloseByEsc => false;

        public override void InitUI(UIArg arg)
        {
            RunShopPopupArg popupArg = arg as RunShopPopupArg;
            if (popupArg == null || popupArg.ViewModel == null)
                return;

            _vm = popupArg.ViewModel;
            RunShopPopupViewModel vm = _vm;
            Action onClosed = popupArg.OnClosed;
            vm.Changed += Refresh;
            closeDisposable.Add(() =>
            {
                vm.Changed -= Refresh;
                _vm = null;
                onClosed?.Invoke();
            });

            for (int i = 0; i < _slotViews.Length; ++i)
            {
                if (_slotViews[i] == null)
                    continue;
                int index = i;
                _slotViews[i].Configure(() => _vm?.PressSlot(index), closeDisposable);
            }
            _relicSlotView?.Configure(() => _vm?.PressRelic(), closeDisposable);
            for (int i = 0; i < _nestViews.Length; ++i)
            {
                if (_nestViews[i] == null)
                    continue;
                int index = i;
                _nestViews[i].Configure(() => _vm?.PressNest(index), closeDisposable);
            }
            _refreshButton?.OnClick(() => _vm?.Refresh(), closeDisposable);
            _nextButton?.OnClick(HandleNextBattle, closeDisposable);

            SetText(_titleText, vm.TitleText);
            SetText(_nextOpponentText, vm.NextOpponentText);
            SetText(_nestHeaderText, vm.NestHeaderText);
            SetText(_merchantBadgeText, vm.MerchantBadgeText);
            if (_merchantBadge != null)
            {
                _merchantBadge.SetActive(vm.HasMerchantRelic);
            }
            if (_nextButton != null)
            {
                _nextButton.SetText(vm.NextBattleText);
            }
            Refresh();
        }

        //# 다음 전투 콜백은 VM 이 한 번만 부른다. 씬 재로드는 다음 프레임에 적용되므로 그 사이 팝업을 닫는다.
        private void HandleNextBattle()
        {
            if (_vm == null)
                return;
            _vm.NextBattle();
            Close(reuse: false);
        }

        private void Refresh()
        {
            if (_vm == null)
                return;
            SetText(_coinText, _vm.CoinsText);
            SetText(_teamBonusText, _vm.TeamBonusText);
            SetText(_messageText, _vm.MessageText);
            for (int i = 0; i < _slotViews.Length; ++i)
            {
                if (_slotViews[i] == null)
                    continue;
                bool used = i < _vm.SlotCount;
                _slotViews[i].gameObject.SetActive(used);
                if (used)
                {
                    RunShopSlotViewData data = _vm.Slot(i);
                    _slotViews[i].Show(data, IconOf(data.IconRace));
                }
            }
            if (_relicSlotView != null)
            {
                RunShopSlotViewData relic = _vm.RelicSlot();
                _relicSlotView.gameObject.SetActive(relic != null);
                if (relic != null)
                {
                    _relicSlotView.Show(relic, null);
                }
            }
            for (int i = 0; i < _nestViews.Length; ++i)
            {
                if (_nestViews[i] == null)
                    continue;
                bool used = i < _vm.NestCount;
                _nestViews[i].gameObject.SetActive(used);
                if (used)
                {
                    RunShopNestViewData data = _vm.Nest(i);
                    _nestViews[i].Show(data, IconOf(data.Race));
                }
            }
            if (_refreshButton != null)
            {
                _refreshButton.SetText(_vm.RefreshText);
                _refreshButton.Interactable = _vm.RefreshInteractable;
            }
            if (_nextButton != null)
            {
                _nextButton.Interactable = _vm.NextBattleInteractable;
            }
        }

        private Sprite IconOf(ERace? race)
        {
            FormationDatabase formation = FormationDatabase.Current;
            if (race.HasValue == false || formation == null)
                return null;
            IReadOnlyList<EMonster> members = formation.MonstersOf(race.Value);
            if (members.Count == 0)
                return null;
            int index = (int)MonsterGrades.BaseOf(members[0]);
            return index >= 0 && index < _monsterIcons.Length ? _monsterIcons[index] : null;
        }

        private static void SetText(CHText label, string text)
        {
            if (label != null)
            {
                label.SetText(text);
            }
        }
    }
}

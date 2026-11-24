using System.Collections.Generic;
using System.Threading.Tasks;
using ChvjUnityInfra;
using Lair.Data;
using Lair.Meta;
using Lair.Village;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Lair.UI
{
    //# Rule 03 §5 — UIArg 는 페어 UIBase 와 같은 파일.
    public class RelicPopupArg : UIArg
    {
        public MetaProfile Profile;
    }

    //# 유물 도감 팝업 (relics §7.2) — 종류·등급 필터 칩, 4열 그리드(CHPoolingScrollView 3-class), 상세 패널.
    //# 표시·입력만 한다. 필터/셀/상세 계산은 RelicViewModel (Rule 02 §6).
    public class RelicPopup : UIBase
    {
        [SerializeField] private CHButton _dimButton;
        [SerializeField] private CHButton _closeButton;
        [SerializeField] private RelicPoolingScrollView _scrollView;
        [SerializeField] private RelicDetailView _detailView;
        [SerializeField] private CHText _collectedText;     //# "수집 7 / 16"
        [SerializeField] private CHText _stackSumText;      //# "장착 2 / 4"
        [SerializeField] private GameObject _emptyRoot;     //# 필터 결과 0개 안내
        [SerializeField] private CHText _emptyText;
        //# 필터 칩 — 인덱스 0 = 전체, 1~ = enum 값 + 1. 각 그룹은 ToggleGroup 단일 선택, CHToggle 동행 (Rule 03 §3).
        [SerializeField] private Toggle[] _categoryChips = new Toggle[0];
        [SerializeField] private Toggle[] _rarityChips = new Toggle[0];
        //# 하단 장착 칸 4개(고정) + 라벨 + 조각 칩 (relic-rework §7.1).
        [SerializeField] private RelicEquipSlotView[] _equipSlots = new RelicEquipSlotView[0];
        [SerializeField] private CHText _equipLabelText;   //# "장착 k / 4"
        [SerializeField] private CHText _shardChipText;    //# "유물 조각 N"
        private const int StrCancel = 1917;   //# 취소

        private RelicViewModel _vm;
        private MetaProfile _profile;
        private readonly Dictionary<string, Sprite> _icons = new Dictionary<string, Sprite>();

        public override void InitUI(UIArg arg)
        {
            RelicPopupArg popupArg = arg as RelicPopupArg;
            MetaProfile profile = popupArg != null ? popupArg.Profile : MetaSession.GetOrLoad();
            _vm = new RelicViewModel(RelicDatabase.Current, profile, GrowthDatabase.Current, LookupText, HeroNameOf, IconOf);
            _vm.OnChanged += HandleChanged;
            _profile = profile;
            closeDisposable.Add(() =>
            {
                _profile = null;
                if (_vm != null)
                {
                    _vm.OnChanged -= HandleChanged;
                }
                _vm = null;
            });

            if (_dimButton != null)
            {
                _dimButton.OnClick(() => Close(reuse: true), closeDisposable);
            }
            if (_closeButton != null)
            {
                _closeButton.OnClick(() => Close(reuse: true), closeDisposable);
            }

            if (_detailView != null)
            {
                _detailView.OnPrimaryClick(HandlePrimaryClick);
            }
            for (int i = 0; i < _equipSlots.Length; ++i)
            {
                if (_equipSlots[i] == null)
                    continue;
                int slot = i;
                _equipSlots[i].OnTap(() => Apply(_vm?.TapSlot(slot) ?? default));
            }

            WireChips(_categoryChips, index => _vm?.SetCategoryFilter(index));
            WireChips(_rarityChips, index => _vm?.SetRarityFilter(index));
            ResetChips(_categoryChips);
            ResetChips(_rarityChips);

            if (isActiveAndEnabled)
            {
                _ = LoadIconsAndRebuild();
            }
        }

        //# 주 버튼 — 제작은 확인 팝업을 거친 뒤 Craft(), 장착/해제는 즉시. 비활성 상태는 VM 이 무동작 처리한다.
        private void HandlePrimaryClick()
        {
            _ = HandlePrimaryClickAsync();
        }

        private async Task HandlePrimaryClickAsync()
        {
            try
            {
                RelicViewModel vm = _vm;
                RelicDetailData detail = vm?.BuildDetail();
                if (detail == null)
                    return;
                if (detail.PrimaryAction != ERelicPrimaryAction.Craft)
                {
                    Apply(vm.PrimaryAction());
                    return;
                }
                await CHMUI.Instance.ShowUIAsync(EUI.ConfirmPopup, new ConfirmPopupArg
                {
                    Title = detail.ConfirmTitleText,
                    Message = detail.ConfirmBodyText,
                    ConfirmLabel = detail.PrimaryLabelText,
                    CancelLabel = LookupText(StrCancel),
                    OnConfirm = () => Apply(_vm?.Craft() ?? default),
                });
            }
            catch (System.Exception e)
            {
                Debug.LogError($"[RelicPopup] 주 버튼 처리 실패: {e}");
            }
        }

        //# 명령 결과 처리 — 변경이 있으면 저장, 토스트 문구가 있으면 표시.
        private void Apply(RelicActionResult result)
        {
            if (result.Changed)
            {
                MetaSession.Store?.Save(_profile);
            }
            if (string.IsNullOrEmpty(result.ToastText) == false)
            {
                ToastView.Show(result.ToastText, result.IsWarning ? EToastKind.Warning : EToastKind.Info);
            }
        }

        private void OnEnable()
        {
            if (_vm == null)
                return;
            _ = LoadIconsAndRebuild();
        }

        private void HandleChanged()
        {
            Rebuild();
        }

        //# 칩 입력 → VM. Toggle.onValueChanged 는 켜질 때만 전달(ToggleGroup 이 나머지를 끈다).
        private void WireChips(Toggle[] chips, System.Action<int> onSelected)
        {
            for (int i = 0; i < chips.Length; ++i)
            {
                Toggle chip = chips[i];
                if (chip == null)
                    continue;
                int index = i;
                UnityAction<bool> handler = isOn =>
                {
                    if (isOn)
                    {
                        onSelected(index);
                    }
                };
                chip.onValueChanged.AddListener(handler);
                closeDisposable.Add(() =>
                {
                    if (chip != null)
                    {
                        chip.onValueChanged.RemoveListener(handler);
                    }
                });
            }
        }

        //# 열 때마다 "전체" 칩으로 초기화 — 알림 없이 켠다.
        private static void ResetChips(Toggle[] chips)
        {
            for (int i = 0; i < chips.Length; ++i)
            {
                if (chips[i] != null)
                {
                    chips[i].SetIsOnWithoutNotify(i == RelicViewModel.FilterAll);
                }
            }
        }

        //# 아이콘 16종을 Enum 키로 로드(Rule 03 §2) 후 한 번에 그린다. 팝업이 먼저 닫혔으면 중단.
        private async Task LoadIconsAndRebuild()
        {
            RelicViewModel vm = _vm;
            if (vm == null)
                return;
            foreach (ERelic key in (ERelic[])System.Enum.GetValues(typeof(ERelic)))
            {
                string id = key.ToString();
                if (_icons.ContainsKey(id))
                    continue;
                Sprite sprite = await CHMResource.Instance.LoadAsync<Sprite>(key);
                if (this == null || _vm != vm)
                    return;
                if (sprite != null)
                {
                    _icons[id] = sprite;
                }
            }
            Rebuild();
        }

        private void Rebuild()
        {
            if (_vm == null)
                return;

            RectTransform rt = transform as RectTransform;
            if (rt != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
            }

            if (_scrollView != null)
            {
                _scrollView.SetItemList(_vm.BuildCells());
            }
            if (_collectedText != null)
            {
                _collectedText.SetText(_vm.CollectedText);
            }
            if (_stackSumText != null)
            {
                _stackSumText.SetText(_vm.EquippedLabelText);
            }
            if (_equipLabelText != null)
            {
                _equipLabelText.SetText(_vm.EquippedLabelText);
            }
            if (_shardChipText != null)
            {
                _shardChipText.SetText(_vm.ShardChipText);
            }
            List<RelicSlotData> slots = _vm.BuildSlots();
            for (int i = 0; i < _equipSlots.Length && i < slots.Count; ++i)
            {
                if (_equipSlots[i] != null)
                {
                    _equipSlots[i].Bind(slots[i]);
                }
            }
            bool empty = _vm.IsEmptyResult;
            if (_emptyRoot != null)
            {
                _emptyRoot.SetActive(empty);
            }
            if (_emptyText != null && empty)
            {
                _emptyText.SetText(_vm.NoResultText);
            }
            if (_detailView != null)
            {
                _detailView.Show(_vm.BuildDetail());
            }
        }

        private Sprite IconOf(string relicId)
        {
            return _icons.TryGetValue(relicId, out Sprite sprite) ? sprite : null;
        }

        private static string LookupText(int id)
        {
            return CHText.StringProvider != null ? CHText.StringProvider.GetString(id) : string.Empty;
        }

        //# 영웅 이름 — 챕터 영웅 직업 데이터의 nameKey, 없으면 heroId 그대로.
        private static string HeroNameOf(string heroId)
        {
            HeroArchetypeRow hero = ChapterDatabase.Current != null ? ChapterDatabase.Current.GetHero(heroId) : null;
            if (hero == null)
                return heroId;
            string name = LookupText(hero.nameKey);
            return string.IsNullOrEmpty(name) ? heroId : name;
        }
    }
}

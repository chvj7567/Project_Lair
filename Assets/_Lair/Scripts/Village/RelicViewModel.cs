using System;
using System.Collections.Generic;
using System.Text;
using Lair.Data;
using Lair.Meta;
using UnityEngine;

namespace Lair.Village
{
    //# 도감 그리드 셀 한 칸의 확정 표시값 — View(RelicCell)는 이 값을 그대로 표시만 한다 (Rule 02 §6). 미보유도 이름·효과를 숨기지 않는다(relic-rework U-2).
    public class RelicCellData
    {
        public string RelicId;
        public Sprite Icon;
        public bool IsOwned;
        public bool IsEquipped;           //# 장착 중 — 우상단 "장착" 배지
        public string NameText;
        public string CostText;           //# 미보유일 때 "조각 {비용}", 보유면 빈 문자열
        public bool CostAffordable;       //# 조각이 비용 이상 — 금색, 미만이면 회색
        public Color BorderColor;         //# 등급 색
        public bool IsSelected;
        public Action<string> OnSelect;
    }

    //# 장착 칸 한 개의 확정 표시값 (relic-rework §7.1). 빈 칸이면 RelicId = null 이고 Icon 은 비어 있다.
    public class RelicSlotData
    {
        public int Slot;
        public string RelicId;            //# 빈 칸이면 null (칸 자체가 "비어 있음"을 뜻하는 표현, 저장값 아님)
        public Sprite Icon;
        public bool IsEmpty;
        public Color RarityColor;
        public bool IsHighlighted;        //# 선택된 유물이 이 칸에 장착돼 있음
    }

    //# 상세 패널 확정 표시값 (relics §7.2, relic-rework §7.1).
    public class RelicDetailData
    {
        public string RelicId;
        public Sprite Icon;
        public bool IsOwned;
        public bool IsEquipped;
        public string EquippedText;       //# "장착" — 장착 중 표시
        public string NameText;
        public string RarityText;
        public Color RarityColor;
        public string CategoryText;
        public string EffectLabelText;    //# "현재 효과"
        public string EffectText;         //# 고정값 효과 설명 (보유 여부와 무관)
        public string DropHeroText;       //# "드랍 영웅: 기사, 궁수"
        public string ShardGainText;      //# "중복 시 조각 +{n}"
        public string CraftCostText;      //# 미보유일 때 "제작 비용 조각 {n}", 보유면 빈 문자열
        public string LockedText;         //# 미보유 안내
        public ERelicPrimaryAction PrimaryAction;
        public string PrimaryLabelText;   //# 주 버튼 문구 — None 이면 빈 문자열
        public bool PrimaryInteractable;
        public string HintText;           //# 비활성 사유 — 없으면 빈 문자열
        public string ConfirmTitleText;   //# 제작 확인 팝업 (Craft 일 때)
        public string ConfirmBodyText;
    }

    //# 도감 명령 결과 — Changed 면 호출부가 프로필 Save, ToastText 가 있으면 토스트(IsWarning = 경고 종류).
    public struct RelicActionResult
    {
        public bool Changed;
        public string ToastText;
        public bool IsWarning;
    }

    //# 유물 도감 ViewModel — 필터·셀·장착 칸·상세 텍스트 계산과 장착·해제·제작 명령. View 를 모른다(테스트 가능).
    //# 명령은 프로필을 바꾸지만 저장은 호출부가 한다(Changed 확인 후 Save). 유물 DB 가 null(로드 실패)이면 모든 목록이 비어 있다(relics §3.5-7).
    public class RelicViewModel
    {
        public const int StrTitle = 1338;
        public const int StrCollected = 1339;
        public const int StrAll = 1340;
        public const int StrDropHeroes = 1353;
        public const int StrCurrent = 1354;
        public const int StrLocked = 1357;
        public const int StrNoResult = 1359;
        public const int StrEquip = 1900;
        public const int StrUnequip = 1901;
        public const int StrCraft = 1902;
        public const int StrEquippedCount = 1903;
        public const int StrShardShort = 1904;
        public const int StrCraftConfirmBody = 1905;
        public const int StrCraftConfirmTitle = 1906;
        public const int StrCraftDone = 1907;
        public const int StrSlotsFull = 1908;
        public const int StrShardOnDuplicate = 1911;
        public const int StrCraftCost = 1912;
        public const int StrCellCost = 1915;

        //# 필터 칩 인덱스 — 0 = 전체, 1~ = 해당 enum 값 + 1.
        public const int FilterAll = 0;

        private static readonly Color CommonFallback = new Color32(0x9A, 0xA5, 0xBD, 0xFF);

        private readonly RelicDatabase _db;
        private readonly MetaProfile _profile;
        private readonly GrowthDatabase _growth;
        private readonly Func<int, string> _text;
        private readonly Func<string, string> _heroNameOf;
        private readonly Func<string, Sprite> _iconOf;

        private int _categoryFilter;
        private int _rarityFilter;
        private string _selectedId;

        public event Action OnChanged;

        public RelicViewModel(RelicDatabase db, MetaProfile profile, GrowthDatabase growth, Func<int, string> text, Func<string, string> heroNameOf, Func<string, Sprite> iconOf)
        {
            _db = db;
            _profile = profile;
            _growth = growth;
            _text = text ?? (id => string.Empty);
            _heroNameOf = heroNameOf ?? (id => id);
            _iconOf = iconOf ?? (id => null);
        }

        public int CategoryFilter => _categoryFilter;
        public int RarityFilter => _rarityFilter;
        //# 실효 선택 — 명시 선택이 현재 필터 목록 안에 있으면 그것, 아니면 목록 첫 유물(없으면 null). 목업 relics.html 과 같은 기본 선택.
        public string SelectedRelicId
        {
            get
            {
                List<RelicData> list = FilteredRelics();
                if (list.Count == 0)
                    return null;
                foreach (RelicData data in list)
                {
                    if (data.RelicId == _selectedId)
                        return _selectedId;
                }
                return list[0].RelicId;
            }
        }

        //# 필터 변경 시 선택을 해제한다 (relics §7.2).
        public void SetCategoryFilter(int index)
        {
            if (index == _categoryFilter)
                return;
            _categoryFilter = index;
            _selectedId = null;
            OnChanged?.Invoke();
        }

        public void SetRarityFilter(int index)
        {
            if (index == _rarityFilter)
                return;
            _rarityFilter = index;
            _selectedId = null;
            OnChanged?.Invoke();
        }

        public void Select(string relicId)
        {
            if (relicId == SelectedRelicId)
                return;
            _selectedId = relicId;
            OnChanged?.Invoke();
        }

        public bool IsOwned(RelicData data) => data != null && _profile != null && _profile.HasRelic(data.RelicId);

        public bool IsEquipped(RelicData data) => data != null && RelicEquipment.IsEquipped(_profile, _db, data.RelicId);

        public int TotalKinds => _db != null ? _db.Relics.Count : 0;

        public int OwnedKinds
        {
            get
            {
                int count = 0;
                if (_db == null)
                    return count;
                foreach (RelicData data in _db.Relics)
                {
                    if (IsOwned(data))
                    {
                        count++;
                    }
                }
                return count;
            }
        }

        public int EquipSlotCount => RelicEquipment.SlotCount(_db);

        public int EquippedCount => RelicEquipment.EquippedCount(_profile, _db);

        //# 유물 조각 잔액.
        public int ShardCount => _profile != null ? _profile.GetCurrency(ECurrency.RelicShard) : 0;

        //# "수집 {보유 종류} / {전체 종류}"
        public string CollectedText => string.Format(Lookup(StrCollected, "수집 {0} / {1}"), OwnedKinds, TotalKinds);

        //# "장착 {k} / {n}" — 상단 우측·하단 라벨 공용.
        public string EquippedLabelText => string.Format(Lookup(StrEquippedCount, "장착 {0} / {1}"), EquippedCount, EquipSlotCount);

        //# 조각 칩 — "유물 조각 {N}".
        public string ShardChipText => $"{GrowthText.CurrencyName(ECurrency.RelicShard, _growth, _text)} {ShardCount:N0}";

        public string NoResultText => Lookup(StrNoResult, "해당 조건의 유물이 없습니다");

        //# 필터(AND)를 통과한 유물을 JSON 순서(종류 묶음) 그대로.
        public List<RelicData> FilteredRelics()
        {
            List<RelicData> list = new List<RelicData>();
            if (_db == null)
                return list;
            foreach (RelicData data in _db.Relics)
            {
                if (_categoryFilter != FilterAll && (int)data.Category + 1 != _categoryFilter)
                    continue;
                if (_rarityFilter != FilterAll && (int)data.Rarity + 1 != _rarityFilter)
                    continue;
                list.Add(data);
            }
            return list;
        }

        public bool IsEmptyResult => FilteredRelics().Count == 0;

        public List<RelicCellData> BuildCells()
        {
            List<RelicCellData> cells = new List<RelicCellData>();
            string selected = SelectedRelicId;
            foreach (RelicData data in FilteredRelics())
            {
                bool owned = IsOwned(data);
                int cost = CraftCostOf(data);
                cells.Add(new RelicCellData
                {
                    RelicId = data.RelicId,
                    Icon = _iconOf(data.RelicId),
                    IsOwned = owned,
                    IsEquipped = IsEquipped(data),
                    NameText = Lookup(data.NameKey, data.RelicId),
                    CostText = owned ? string.Empty : string.Format(Lookup(StrCellCost, "조각 {0}"), cost),
                    CostAffordable = owned == false && cost > 0 && ShardCount >= cost,
                    BorderColor = RarityColorOf(data.Rarity),
                    IsSelected = data.RelicId == selected,
                    OnSelect = Select,
                });
            }
            return cells;
        }

        //# 장착 칸 equipSlotCount 개 — 빈 칸도 항상 포함(View 가 4칸을 고정 표시).
        public List<RelicSlotData> BuildSlots()
        {
            List<RelicSlotData> slots = new List<RelicSlotData>();
            string selected = SelectedRelicId;
            for (int slot = 0; slot < EquipSlotCount; ++slot)
            {
                string relicId = RelicEquipment.EquippedAt(_profile, _db, slot);
                RelicData data = relicId != null ? _db.Get(relicId) : null;
                slots.Add(new RelicSlotData
                {
                    Slot = slot,
                    RelicId = relicId,
                    Icon = relicId != null ? _iconOf(relicId) : null,
                    IsEmpty = relicId == null,
                    RarityColor = data != null ? RarityColorOf(data.Rarity) : CommonFallback,
                    IsHighlighted = relicId != null && relicId == selected,
                });
            }
            return slots;
        }

        //# 선택된 유물 상세 — 선택이 없거나 DB 에 없으면 null (View 가 상세 패널을 숨긴다).
        public RelicDetailData BuildDetail()
        {
            RelicData data = _db != null ? _db.Get(SelectedRelicId) : null;
            if (data == null)
                return null;

            bool owned = IsOwned(data);
            bool equipped = IsEquipped(data);
            int cost = CraftCostOf(data);
            string name = Lookup(data.NameKey, data.RelicId);
            RelicRarityRow rarityRow = _db.RarityRow(data.Rarity);
            RelicDetailData detail = new RelicDetailData
            {
                RelicId = data.RelicId,
                Icon = _iconOf(data.RelicId),
                IsOwned = owned,
                IsEquipped = equipped,
                EquippedText = equipped ? Lookup(StrEquip, "장착") : string.Empty,
                NameText = name,
                RarityText = rarityRow != null ? Lookup(rarityRow.nameKey, data.Rarity.ToString()) : data.Rarity.ToString(),
                RarityColor = RarityColorOf(data.Rarity),
                CategoryText = CategoryText(data.Category),
                EffectLabelText = Lookup(StrCurrent, "현재 효과"),
                EffectText = RelicText.Describe(data, _text),
                DropHeroText = DropHeroText(data),
                ShardGainText = string.Format(Lookup(StrShardOnDuplicate, "중복 시 조각 +{0}"), _growth != null ? _growth.ShardAmount(data.Rarity) : 0),
                CraftCostText = owned ? string.Empty : string.Format(Lookup(StrCraftCost, "제작 비용 조각 {0}"), cost),
                LockedText = owned ? string.Empty : Lookup(StrLocked, "아직 획득하지 못한 유물입니다. 조각으로 제작할 수 있습니다"),
                HintText = string.Empty,
                PrimaryLabelText = string.Empty,
                ConfirmTitleText = string.Empty,
                ConfirmBodyText = string.Empty,
            };

            detail.PrimaryAction = PrimaryActionOf(data, owned, equipped);
            switch (detail.PrimaryAction)
            {
                case ERelicPrimaryAction.Craft:
                case ERelicPrimaryAction.CraftDisabled:
                    detail.PrimaryLabelText = string.Format(Lookup(StrCraft, "제작 · 조각 {0}"), cost);
                    detail.ConfirmTitleText = Lookup(StrCraftConfirmTitle, "유물 제작");
                    detail.ConfirmBodyText = string.Format(Lookup(StrCraftConfirmBody, "{0}을(를) 제작할까요? 조각 {1}개를 사용합니다"), name, cost);
                    if (detail.PrimaryAction == ERelicPrimaryAction.CraftDisabled)
                    {
                        detail.HintText = string.Format(Lookup(StrShardShort, "조각이 부족합니다 (필요 {0} · 보유 {1})"), cost, ShardCount);
                    }
                    break;
                case ERelicPrimaryAction.Equip:
                case ERelicPrimaryAction.EquipDisabled:
                    detail.PrimaryLabelText = Lookup(StrEquip, "장착");
                    if (detail.PrimaryAction == ERelicPrimaryAction.EquipDisabled)
                    {
                        detail.HintText = Lookup(StrSlotsFull, "장착 칸이 가득 찼습니다. 바꿀 칸을 누르세요");
                    }
                    break;
                case ERelicPrimaryAction.Unequip:
                    detail.PrimaryLabelText = Lookup(StrUnequip, "장착 해제");
                    break;
            }
            detail.PrimaryInteractable = detail.PrimaryAction == ERelicPrimaryAction.Craft
                || detail.PrimaryAction == ERelicPrimaryAction.Equip
                || detail.PrimaryAction == ERelicPrimaryAction.Unequip;
            return detail;
        }

        //# 주 버튼 명령 — 선택 유물의 상태에 따라 제작(확인은 호출부가 먼저)/장착/해제. 비활성 상태면 아무 일 없다.
        public RelicActionResult PrimaryAction()
        {
            RelicData data = _db != null ? _db.Get(SelectedRelicId) : null;
            if (data == null)
                return default;
            switch (PrimaryActionOf(data, IsOwned(data), IsEquipped(data)))
            {
                case ERelicPrimaryAction.Craft:
                    return Craft();
                case ERelicPrimaryAction.Equip:
                    return Equip(data.RelicId, RelicEquipment.AutoSlot);
                case ERelicPrimaryAction.Unequip:
                    return Unequip(data.RelicId);
                default:
                    return default;
            }
        }

        //# 제작 — 확인 팝업 확인 시점에 비용·미보유를 다시 검사한다(E-6). 실패는 부족 토스트만, 성공은 선택 유지 + 제작 완료 토스트.
        public RelicActionResult Craft()
        {
            string relicId = SelectedRelicId;
            RelicData data = _db != null ? _db.Get(relicId) : null;
            if (data == null)
                return default;
            ERelicCraftResult result = RelicEquipment.Craft(_profile, _db, _growth, relicId, out bool _);
            switch (result)
            {
                case ERelicCraftResult.Ok:
                    OnChanged?.Invoke();
                    return new RelicActionResult { Changed = true, ToastText = string.Format(Lookup(StrCraftDone, "{0} 제작 완료"), Lookup(data.NameKey, data.RelicId)) };
                case ERelicCraftResult.Insufficient:
                    return new RelicActionResult { ToastText = string.Format(Lookup(StrShardShort, "조각이 부족합니다 (필요 {0} · 보유 {1})"), CraftCostOf(data), ShardCount), IsWarning = true };
                default:
                    return default;
            }
        }

        //# 장착 칸 탭 (relic-rework §2.2 상태표) — 선택 유물이 보유·미장착이면 그 칸에 장착(찬 칸이면 교체), 그 외엔 칸의 유물을 선택.
        public RelicActionResult TapSlot(int slot)
        {
            string tapped = RelicEquipment.EquippedAt(_profile, _db, slot);
            RelicData selected = _db != null ? _db.Get(SelectedRelicId) : null;
            if (selected != null && IsOwned(selected) && IsEquipped(selected) == false)
                return Equip(selected.RelicId, slot);
            if (tapped != null)
            {
                SelectIgnoringFilter(tapped);
            }
            return default;
        }

        private RelicActionResult Equip(string relicId, int slot)
        {
            if (RelicEquipment.Equip(_profile, _db, relicId, slot) != ERelicEquipResult.Ok)
                return default;
            OnChanged?.Invoke();
            return new RelicActionResult { Changed = true };
        }

        private RelicActionResult Unequip(string relicId)
        {
            if (RelicEquipment.Unequip(_profile, _db, relicId) == false)
                return default;
            OnChanged?.Invoke();
            return new RelicActionResult { Changed = true };
        }

        //# 필터에 가려진 유물을 칸에서 선택하면 필터를 "전체"로 되돌려 선택이 보이게 한다.
        private void SelectIgnoringFilter(string relicId)
        {
            bool visible = FilteredRelics().Exists(data => data.RelicId == relicId);
            if (visible == false)
            {
                _categoryFilter = FilterAll;
                _rarityFilter = FilterAll;
            }
            _selectedId = relicId;
            OnChanged?.Invoke();
        }

        private ERelicPrimaryAction PrimaryActionOf(RelicData data, bool owned, bool equipped)
        {
            if (owned == false)
                return RelicEquipment.CheckCraft(_profile, _db, _growth, data.RelicId) == ERelicCraftResult.Ok
                    ? ERelicPrimaryAction.Craft : ERelicPrimaryAction.CraftDisabled;
            if (equipped)
                return ERelicPrimaryAction.Unequip;
            return RelicEquipment.HasEmptySlot(_profile, _db) ? ERelicPrimaryAction.Equip : ERelicPrimaryAction.EquipDisabled;
        }

        private int CraftCostOf(RelicData data) => _growth != null ? _growth.CraftCost(data.Rarity) : 0;

        //# "드랍 영웅: 기사, 궁수" — 이 유물을 드랍하는 영웅들을 챕터 순서로.
        private string DropHeroText(RelicData data)
        {
            StringBuilder names = new StringBuilder();
            ChapterDatabase chapters = ChapterDatabase.Current;
            IReadOnlyList<ChapterRow> order = chapters != null ? chapters.Chapters : null;
            if (order == null)
                return string.Empty;
            foreach (ChapterRow chapter in order)
            {
                foreach (Relic_DropRow drop in _db.DropsOf(chapter.heroId))
                {
                    if (drop.relicId != data.RelicId)
                        continue;
                    if (names.Length > 0)
                    {
                        names.Append(", ");
                    }
                    names.Append(_heroNameOf(chapter.heroId));
                    break;
                }
            }
            return string.Format(Lookup(StrDropHeroes, "드랍 영웅: {0}"), names);
        }

        //# 종류 라벨 — 필터 칩과 같은 문구 id(능력치 1341 / 전투 효과 1342 / 편의 1343).
        public string CategoryText(ERelicCategory category)
        {
            switch (category)
            {
                case ERelicCategory.Stat:
                    return Lookup(1341, "능력치");
                case ERelicCategory.Combat:
                    return Lookup(1342, "전투 효과");
                default:
                    return Lookup(1343, "편의");
            }
        }

        public Color RarityColorOf(ERelicRarity rarity)
        {
            RelicRarityRow row = _db != null ? _db.RarityRow(rarity) : null;
            if (row != null && ColorUtility.TryParseHtmlString(row.colorHex, out Color color))
                return color;
            return CommonFallback;
        }

        private string Lookup(int id, string fallback)
        {
            string text = _text(id);
            return string.IsNullOrEmpty(text) ? fallback : text;
        }
    }
}

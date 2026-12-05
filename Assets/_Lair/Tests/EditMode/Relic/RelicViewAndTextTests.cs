using System;
using System.Collections.Generic;
using Lair.Data;
using Lair.Meta;
using Lair.UI;
using Lair.Village;
using NUnit.Framework;
using UnityEngine;

namespace Lair.Tests.EditMode
{
    //# 유물 도감 ViewModel (relics §7.2, relic-rework §2.2·§7.1) — 필터 AND · 기본 선택 · 셀 · 장착 칸 · 상세 · 주 버튼 상태표 · 명령. View 없이 POCO 로 검증한다 (Rule 02 §6).
    public class RelicViewModelTests : RelicStaticStateTestBase
    {
        private RelicDatabase _db;
        private GrowthDatabase _growth;

        [SetUp]
        public void 유물_DB를_만들고_챕터_DB를_올린다()
        {
            _db = Db();
            _growth = GrowthTestKit.Shipped();
            ChapterDatabase.Current = WorldMapTestSupport.FullDb();
        }

        private RelicViewModel Vm(MetaProfile profile, Func<string, string> heroName = null)
        {
            return new RelicViewModel(_db, profile, _growth, WorldMapTestSupport.Text, heroName, null);
        }

        private static List<string> Ids(List<RelicData> list)
        {
            List<string> ids = new List<string>();
            foreach (RelicData data in list)
            {
                ids.Add(data.RelicId);
            }
            return ids;
        }

        private static MetaProfile WithShards(MetaProfile profile, int shards)
        {
            profile.AddCurrency(ECurrency.RelicShard, shards);
            return profile;
        }

        //# --- 필터 / 선택 ---

        [Test]
        public void 필터_없음은_16종_전부이고_JSON_순서다()
        {
            RelicViewModel vm = Vm(new MetaProfile());

            List<RelicData> all = vm.FilteredRelics();

            Assert.AreEqual(16, all.Count);
            Assert.AreEqual("HeartOfStone", all[0].RelicId);
            Assert.AreEqual("SpawnPrelude", all[15].RelicId);
        }

        [Test]
        public void 종류_필터는_능력치_6_전투효과_5_편의_5를_거른다()
        {
            RelicViewModel vm = Vm(new MetaProfile());

            vm.SetCategoryFilter(1);
            Assert.AreEqual(6, vm.FilteredRelics().Count);
            vm.SetCategoryFilter(2);
            Assert.AreEqual(5, vm.FilteredRelics().Count);
            vm.SetCategoryFilter(3);
            Assert.AreEqual(5, vm.FilteredRelics().Count);
            vm.SetCategoryFilter(RelicViewModel.FilterAll);
            Assert.AreEqual(16, vm.FilteredRelics().Count);
        }

        [Test]
        public void 등급_필터는_일반_8_희귀_6_전설_2를_거른다()
        {
            RelicViewModel vm = Vm(new MetaProfile());

            vm.SetRarityFilter(1);
            Assert.AreEqual(8, vm.FilteredRelics().Count);
            vm.SetRarityFilter(2);
            Assert.AreEqual(6, vm.FilteredRelics().Count);
            vm.SetRarityFilter(3);
            Assert.AreEqual(2, vm.FilteredRelics().Count);
        }

        [Test]
        public void 종류와_등급_필터는_AND_교집합이다()
        {
            RelicViewModel vm = Vm(new MetaProfile());

            vm.SetCategoryFilter(1);
            vm.SetRarityFilter(2);
            CollectionAssert.AreEqual(new[] { "BrokenHourglass", "BreedingCharm" }, Ids(vm.FilteredRelics()));

            vm.SetCategoryFilter(2);
            vm.SetRarityFilter(3);
            CollectionAssert.AreEqual(new[] { "WrathSpirit" }, Ids(vm.FilteredRelics()));

            vm.SetCategoryFilter(3);
            vm.SetRarityFilter(1);
            CollectionAssert.AreEqual(new[] { "SoulPurse", "LordsTome", "ConsolationFeather" }, Ids(vm.FilteredRelics()));
        }

        [Test]
        public void 교집합이_비면_빈_결과_상태이고_선택_셀_상세가_모두_비어_있다()
        {
            RelicViewModel vm = Vm(new MetaProfile());

            vm.SetCategoryFilter(3);
            vm.SetRarityFilter(3);

            Assert.IsTrue(vm.IsEmptyResult);
            Assert.IsNull(vm.SelectedRelicId);
            Assert.IsNull(vm.BuildDetail());
            Assert.AreEqual(0, vm.BuildCells().Count);
            Assert.AreEqual("해당 조건의 유물이 없습니다", vm.NoResultText);
        }

        [Test]
        public void 선택이_없으면_필터_결과의_첫_유물이_기본_선택이다()
        {
            RelicViewModel vm = Vm(new MetaProfile());
            Assert.AreEqual("HeartOfStone", vm.SelectedRelicId);

            vm.SetCategoryFilter(2);

            Assert.AreEqual("EmberBrand", vm.SelectedRelicId);
        }

        [Test]
        public void 명시_선택은_현재_필터_안에서만_유효하다()
        {
            RelicViewModel vm = Vm(new MetaProfile());

            vm.Select("RustyBlade");
            Assert.AreEqual("RustyBlade", vm.SelectedRelicId);
            vm.Select("NoSuchRelic");

            Assert.AreEqual("HeartOfStone", vm.SelectedRelicId, "목록에 없는 선택은 기본 선택으로 폴백");
        }

        [Test]
        public void 필터를_바꾸면_명시_선택이_해제된다()
        {
            RelicViewModel vm = Vm(new MetaProfile());
            vm.Select("RustyBlade");

            vm.SetCategoryFilter(1);
            vm.SetCategoryFilter(RelicViewModel.FilterAll);

            Assert.AreEqual("HeartOfStone", vm.SelectedRelicId, "예전 선택(RustyBlade)이 되살아나면 안 된다");
        }

        [Test]
        public void 등급_필터_변경도_선택을_해제한다()
        {
            RelicViewModel vm = Vm(new MetaProfile());
            vm.Select("RustyBlade");

            vm.SetRarityFilter(1);
            vm.SetRarityFilter(RelicViewModel.FilterAll);

            Assert.AreEqual("HeartOfStone", vm.SelectedRelicId);
        }

        [Test]
        public void OnChanged는_필터와_선택이_실제로_바뀔_때만_발행된다()
        {
            RelicViewModel vm = Vm(new MetaProfile());
            int changed = 0;
            vm.OnChanged += () => changed++;

            vm.SetCategoryFilter(0);
            vm.SetRarityFilter(0);
            vm.Select("HeartOfStone");
            Assert.AreEqual(0, changed, "같은 값은 통지 없음 (기본 선택과 같은 Select 포함)");

            vm.Select("RustyBlade");
            vm.SetCategoryFilter(1);
            vm.SetRarityFilter(1);

            Assert.AreEqual(3, changed);
        }

        //# --- 셀 ---

        [Test]
        public void 미보유_셀은_실제_이름_제작_비용_등급_색_테두리다()
        {
            RelicViewModel vm = Vm(new MetaProfile());

            RelicCellData cell = vm.BuildCells()[1];

            Assert.AreEqual("RustyBlade", cell.RelicId);
            Assert.IsFalse(cell.IsOwned);
            Assert.IsFalse(cell.IsEquipped);
            Assert.AreEqual("녹슨 칼날", cell.NameText, "U-2: 미보유도 이름 공개");
            Assert.AreEqual("조각 10", cell.CostText);
            Assert.IsFalse(cell.CostAffordable);
            AssertColor(0x9A, 0xA5, 0xBD, cell.BorderColor);
        }

        [Test]
        public void 조각이_비용_이상이면_셀_비용이_금색_표시_대상이다()
        {
            RelicViewModel vm = Vm(WithShards(new MetaProfile(), 10));

            List<RelicCellData> cells = vm.BuildCells();

            Assert.IsTrue(cells[0].CostAffordable, "일반 10");
            Assert.IsFalse(cells[3].CostAffordable, "희귀 BrokenHourglass 18");
            Assert.AreEqual("조각 18", cells[3].CostText);
            Assert.AreEqual("조각 32", cells[5].CostText);
        }

        [Test]
        public void 보유_셀은_비용_표기가_없고_장착_중이면_IsEquipped다()
        {
            MetaProfile p = ProfileWith("HeartOfStone", "BrokenHourglass", "KingsCrownShard");
            p.SetEquippedRelic(0, "BrokenHourglass");
            RelicViewModel vm = Vm(p);

            List<RelicCellData> cells = vm.BuildCells();

            Assert.AreEqual("단단한 심장석", cells[0].NameText);
            Assert.IsTrue(cells[0].IsOwned);
            Assert.IsFalse(cells[0].IsEquipped);
            Assert.AreEqual(string.Empty, cells[0].CostText);
            Assert.IsTrue(cells[3].IsEquipped);
            AssertColor(0x5A, 0xA9, 0xFF, cells[3].BorderColor, "희귀");
            AssertColor(0xB0, 0x7C, 0xFF, cells[5].BorderColor, "전설");
        }

        [Test]
        public void DB에_없는_보유_id는_셀과_집계에서_무시된다()
        {
            MetaProfile p = ProfileWith("GhostRelic");
            RelicViewModel vm = Vm(p);

            Assert.AreEqual(16, vm.BuildCells().Count);
            Assert.AreEqual(0, vm.OwnedKinds);
            Assert.IsTrue(p.HasRelic("GhostRelic"), "프로필 비수정");
        }

        [Test]
        public void 셀은_선택된_하나만_IsSelected이고_OnSelect가_선택을_바꾼다()
        {
            RelicViewModel vm = Vm(new MetaProfile());
            List<RelicCellData> cells = vm.BuildCells();

            Assert.IsTrue(cells[0].IsSelected);
            int selected = 0;
            foreach (RelicCellData cell in cells)
            {
                selected += cell.IsSelected ? 1 : 0;
            }
            Assert.AreEqual(1, selected);

            cells[2].OnSelect(cells[2].RelicId);

            Assert.AreEqual("SwiftBoots", vm.SelectedRelicId);
            Assert.IsTrue(vm.BuildCells()[2].IsSelected);
            Assert.IsFalse(vm.BuildCells()[0].IsSelected);
        }

        [Test]
        public void 필터를_통과한_셀만_만들어지고_순서가_유지된다()
        {
            RelicViewModel vm = Vm(new MetaProfile());
            vm.SetCategoryFilter(3);

            List<RelicCellData> cells = vm.BuildCells();

            Assert.AreEqual(5, cells.Count);
            Assert.AreEqual("HasteHourglass", cells[0].RelicId);
            Assert.AreEqual("SpawnPrelude", cells[4].RelicId);
        }

        //# --- 수집 / 장착 / 조각 표시 ---

        [Test]
        public void 수집_장착_조각_문구가_확정값으로_나온다()
        {
            MetaProfile p = WithShards(ProfileWith("HeartOfStone", "SoulPurse", "RustyBlade"), 7);
            p.SetEquippedRelic(0, "SoulPurse");
            RelicViewModel vm = Vm(p);

            Assert.AreEqual(3, vm.OwnedKinds);
            Assert.AreEqual(16, vm.TotalKinds);
            Assert.AreEqual("수집 3 / 16", vm.CollectedText);
            Assert.AreEqual(1, vm.EquippedCount);
            Assert.AreEqual(4, vm.EquipSlotCount);
            Assert.AreEqual("장착 1 / 4", vm.EquippedLabelText);
            Assert.AreEqual("유물 조각 7", vm.ShardChipText);
        }

        [Test]
        public void 유물_DB가_null이면_모든_목록이_비어_있다_E_1()
        {
            RelicViewModel vm = new RelicViewModel(null, new MetaProfile(), _growth, WorldMapTestSupport.Text, null, null);

            Assert.AreEqual(0, vm.FilteredRelics().Count);
            Assert.AreEqual(0, vm.BuildCells().Count);
            Assert.AreEqual(0, vm.BuildSlots().Count);
            Assert.IsNull(vm.BuildDetail());
            Assert.IsNull(vm.SelectedRelicId);
            Assert.AreEqual(0, vm.TotalKinds);
            Assert.AreEqual("수집 0 / 0", vm.CollectedText);
        }

        [Test]
        public void 프로필이_null이어도_미보유로_취급하고_예외가_없다()
        {
            RelicViewModel vm = new RelicViewModel(_db, null, _growth, WorldMapTestSupport.Text, null, null);

            Assert.DoesNotThrow(() => vm.BuildCells());
            Assert.DoesNotThrow(() => vm.BuildSlots());
            Assert.DoesNotThrow(() => vm.BuildDetail());
            Assert.AreEqual(0, vm.OwnedKinds);
        }

        //# --- 장착 칸 ---

        [Test]
        public void 장착_칸은_칸_수만큼_항상_만들어지고_빈_칸과_찬_칸을_구분한다()
        {
            MetaProfile p = ProfileWith("KingsCrownShard", "SoulPurse");
            p.SetEquippedRelic(1, "KingsCrownShard");
            RelicViewModel vm = Vm(p);
            vm.Select("KingsCrownShard");

            List<RelicSlotData> slots = vm.BuildSlots();

            Assert.AreEqual(4, slots.Count);
            Assert.IsTrue(slots[0].IsEmpty);
            Assert.IsNull(slots[0].RelicId);
            Assert.IsFalse(slots[1].IsEmpty);
            Assert.AreEqual("KingsCrownShard", slots[1].RelicId);
            Assert.IsTrue(slots[1].IsHighlighted, "선택된 유물이 장착된 칸");
            AssertColor(0xB0, 0x7C, 0xFF, slots[1].RarityColor);
            Assert.IsTrue(slots[2].IsEmpty);
        }

        //# --- 상세 / 주 버튼 상태표 (§2.2) ---

        [Test]
        public void 미보유_상세는_이름과_효과를_공개하고_제작_비용과_안내문을_보인다()
        {
            RelicViewModel vm = Vm(new MetaProfile());

            RelicDetailData detail = vm.BuildDetail();

            Assert.IsFalse(detail.IsOwned);
            Assert.AreEqual("단단한 심장석", detail.NameText);
            Assert.AreEqual("모든 몬스터의 HP +6%", detail.EffectText);
            Assert.AreEqual("제작 비용 조각 10", detail.CraftCostText);
            Assert.AreEqual("중복 시 조각 +1", detail.ShardGainText);
            Assert.AreEqual("아직 획득하지 못한 유물입니다. 조각으로 제작할 수 있습니다", detail.LockedText);
            Assert.AreEqual("일반", detail.RarityText);
            Assert.AreEqual("능력치", detail.CategoryText);
        }

        [Test]
        public void 상태표_미보유_조각_부족은_비활성_제작_버튼과_부족_문구다()
        {
            RelicViewModel vm = Vm(WithShards(new MetaProfile(), 4));

            RelicDetailData detail = vm.BuildDetail();

            Assert.AreEqual(ERelicPrimaryAction.CraftDisabled, detail.PrimaryAction);
            Assert.IsFalse(detail.PrimaryInteractable);
            Assert.AreEqual("제작 · 조각 10", detail.PrimaryLabelText);
            Assert.AreEqual("조각이 부족합니다 (필요 10 · 보유 4)", detail.HintText);
        }

        [Test]
        public void 상태표_미보유_조각_충분은_제작_버튼과_확인_문구다()
        {
            RelicViewModel vm = Vm(WithShards(new MetaProfile(), 10));

            RelicDetailData detail = vm.BuildDetail();

            Assert.AreEqual(ERelicPrimaryAction.Craft, detail.PrimaryAction);
            Assert.IsTrue(detail.PrimaryInteractable);
            Assert.AreEqual("유물 제작", detail.ConfirmTitleText);
            Assert.AreEqual("단단한 심장석을(를) 제작할까요? 조각 10개를 사용합니다", detail.ConfirmBodyText);
        }

        [Test]
        public void 상태표_보유_미장착은_빈_칸이_있으면_장착_없으면_비활성_장착이다()
        {
            MetaProfile p = ProfileWith("HeartOfStone", "SoulPurse", "LordsTome", "ConsolationFeather", "SwiftBoots");
            RelicViewModel vm = Vm(p);
            Assert.AreEqual(ERelicPrimaryAction.Equip, vm.BuildDetail().PrimaryAction);
            Assert.AreEqual("장착", vm.BuildDetail().PrimaryLabelText);

            p.SetEquippedRelic(0, "SoulPurse");
            p.SetEquippedRelic(1, "LordsTome");
            p.SetEquippedRelic(2, "ConsolationFeather");
            p.SetEquippedRelic(3, "SwiftBoots");
            RelicDetailData full = vm.BuildDetail();

            Assert.AreEqual(ERelicPrimaryAction.EquipDisabled, full.PrimaryAction);
            Assert.IsFalse(full.PrimaryInteractable);
            Assert.AreEqual("장착 칸이 가득 찼습니다. 바꿀 칸을 누르세요", full.HintText);
        }

        [Test]
        public void 상태표_보유_장착_중은_장착_해제와_장착_표시다()
        {
            MetaProfile p = ProfileWith("HeartOfStone");
            p.SetEquippedRelic(0, "HeartOfStone");
            RelicViewModel vm = Vm(p);

            RelicDetailData detail = vm.BuildDetail();

            Assert.IsTrue(detail.IsEquipped);
            Assert.AreEqual("장착", detail.EquippedText);
            Assert.AreEqual(ERelicPrimaryAction.Unequip, detail.PrimaryAction);
            Assert.AreEqual("장착 해제", detail.PrimaryLabelText);
            Assert.AreEqual(string.Empty, detail.CraftCostText);
        }

        [Test]
        public void 미보유여도_드랍_영웅_힌트는_챕터_순서로_표시된다()
        {
            RelicViewModel vm = Vm(new MetaProfile());

            vm.Select("HeartOfStone");
            Assert.AreEqual("드랍 영웅: Knight, Archer, Assassin, Berserker, Paladin, Byeolgun, Singung, Jagaek, Jangsa, Toemaseung", vm.BuildDetail().DropHeroText);
            vm.Select("KingsCrownShard");
            Assert.AreEqual("드랍 영웅: Knight, Berserker, Paladin, Byeolgun, Jangsa, Toemaseung", vm.BuildDetail().DropHeroText);
            vm.Select("WrathSpirit");
            Assert.AreEqual("드랍 영웅: Archer, Assassin, Berserker, Singung, Jagaek, Jangsa", vm.BuildDetail().DropHeroText);
            vm.Select("CursedBanner");
            Assert.AreEqual("드랍 영웅: Knight, Archer, Assassin, Berserker, Byeolgun, Singung, Jagaek, Jangsa", vm.BuildDetail().DropHeroText, "성기사·퇴마승 행 없음");
        }

        [Test]
        public void 드랍_영웅_이름은_주입된_이름_해석기를_쓴다()
        {
            RelicViewModel vm = Vm(new MetaProfile(), id => "<" + id + ">");
            vm.Select("WrathSpirit");

            Assert.AreEqual("드랍 영웅: <Archer>, <Assassin>, <Berserker>, <Singung>, <Jagaek>, <Jangsa>", vm.BuildDetail().DropHeroText);
        }

        [Test]
        public void 챕터_DB가_없으면_드랍_영웅_힌트는_빈_문자열이다()
        {
            ChapterDatabase.Current = null;
            RelicViewModel vm = Vm(new MetaProfile());

            Assert.AreEqual(string.Empty, vm.BuildDetail().DropHeroText);
        }

        [Test]
        public void 전설_유물_상세는_고정값_효과와_보라색_등급이다()
        {
            RelicViewModel vm = Vm(ProfileWith("KingsCrownShard"));
            vm.Select("KingsCrownShard");

            RelicDetailData detail = vm.BuildDetail();

            Assert.AreEqual("모든 몬스터의 HP와 공격력 +10%", detail.EffectText);
            Assert.AreEqual("전설", detail.RarityText);
            Assert.AreEqual("중복 시 조각 +8", detail.ShardGainText);
            AssertColor(0xB0, 0x7C, 0xFF, detail.RarityColor);
        }

        [Test]
        public void 종류_라벨과_등급_색_조회가_문구_id와_색상표를_따른다()
        {
            RelicViewModel vm = Vm(new MetaProfile());

            Assert.AreEqual("능력치", vm.CategoryText(ERelicCategory.Stat));
            Assert.AreEqual("전투 효과", vm.CategoryText(ERelicCategory.Combat));
            Assert.AreEqual("편의", vm.CategoryText(ERelicCategory.Convenience));
            AssertColor(0x9A, 0xA5, 0xBD, vm.RarityColorOf(ERelicRarity.Common));
            AssertColor(0x5A, 0xA9, 0xFF, vm.RarityColorOf(ERelicRarity.Rare));
        }

        [Test]
        public void 문구_조회가_비어_있으면_폴백_문구를_쓴다()
        {
            RelicViewModel vm = new RelicViewModel(_db, new MetaProfile(), _growth, id => string.Empty, null, null);

            Assert.AreEqual("수집 0 / 16", vm.CollectedText);
            Assert.AreEqual("해당 조건의 유물이 없습니다", vm.NoResultText);
            Assert.AreEqual("장착 0 / 4", vm.EquippedLabelText);
        }

        //# --- 명령: 제작 / 장착 / 해제 / 슬롯 탭 ---

        [Test]
        public void 제작은_조각을_차감하고_유물을_추가하며_빈_칸에_자동_장착하고_선택을_유지한다()
        {
            MetaProfile p = WithShards(new MetaProfile { RelicMissStreak = 3 }, 12);
            RelicViewModel vm = Vm(p);

            RelicActionResult result = vm.Craft();

            Assert.IsTrue(result.Changed);
            Assert.AreEqual("단단한 심장석 제작 완료", result.ToastText);
            Assert.IsTrue(p.HasRelic("HeartOfStone"));
            Assert.AreEqual(2, p.GetCurrency(ECurrency.RelicShard));
            Assert.AreEqual(0, p.GetEquippedSlotOf("HeartOfStone"));
            Assert.AreEqual(3, p.RelicMissStreak, "제작은 연패를 건드리지 않는다");
            Assert.AreEqual("HeartOfStone", vm.SelectedRelicId);
        }

        [Test]
        public void 제작_조각_부족과_이미_보유는_아무것도_바꾸지_않고_부족만_경고한다()
        {
            MetaProfile poor = WithShards(new MetaProfile(), 9);
            RelicActionResult shortResult = Vm(poor).Craft();
            MetaProfile owned = WithShards(ProfileWith("HeartOfStone"), 50);
            RelicActionResult ownedResult = Vm(owned).Craft();

            Assert.IsFalse(shortResult.Changed);
            Assert.IsTrue(shortResult.IsWarning);
            Assert.AreEqual("조각이 부족합니다 (필요 10 · 보유 9)", shortResult.ToastText);
            Assert.AreEqual(9, poor.GetCurrency(ECurrency.RelicShard));
            Assert.IsFalse(ownedResult.Changed);
            Assert.IsNull(ownedResult.ToastText);
            Assert.AreEqual(50, owned.GetCurrency(ECurrency.RelicShard), "보유 유물은 제작할 수 없다");
        }

        [Test]
        public void 주_버튼은_상태에_따라_장착_해제_제작을_수행한다()
        {
            MetaProfile p = WithShards(ProfileWith("HeartOfStone"), 10);
            RelicViewModel vm = Vm(p);

            RelicActionResult equip = vm.PrimaryAction();
            RelicActionResult unequip = vm.PrimaryAction();
            vm.Select("RustyBlade");
            RelicActionResult craft = vm.PrimaryAction();

            Assert.IsTrue(equip.Changed);
            Assert.IsTrue(unequip.Changed);
            Assert.AreEqual(-1, p.GetEquippedSlotOf("HeartOfStone"), "해제는 조각을 주지 않는다");
            Assert.AreEqual(10 - 10, p.GetCurrency(ECurrency.RelicShard));
            Assert.IsTrue(craft.Changed);
            Assert.IsTrue(p.HasRelic("RustyBlade"));
        }

        [Test]
        public void 슬롯_탭은_선택이_보유_미장착이면_그_칸에_장착하고_찬_칸이면_교체한다()
        {
            MetaProfile p = ProfileWith("HeartOfStone", "SoulPurse");
            p.SetEquippedRelic(2, "SoulPurse");
            RelicViewModel vm = Vm(p);

            RelicActionResult toEmpty = vm.TapSlot(0);
            vm.Select("SoulPurse");
            Assert.AreEqual("SoulPurse", vm.SelectedRelicId);
            vm.Select("HeartOfStone");
            p.ClearEquippedSlot(0);
            RelicActionResult swap = vm.TapSlot(2);

            Assert.IsTrue(toEmpty.Changed);
            Assert.IsTrue(swap.Changed);
            Assert.AreEqual("HeartOfStone", p.GetEquippedRelicAt(2));
            Assert.AreEqual(-1, p.GetEquippedSlotOf("SoulPurse"), "교체된 유물은 미장착으로 돌아간다");
        }

        [Test]
        public void 슬롯_탭은_선택이_장착_중이거나_미보유면_칸의_유물을_선택만_한다()
        {
            MetaProfile p = ProfileWith("HeartOfStone", "SoulPurse");
            p.SetEquippedRelic(0, "HeartOfStone");
            p.SetEquippedRelic(3, "SoulPurse");
            RelicViewModel vm = Vm(p);

            RelicActionResult tap = vm.TapSlot(3);

            Assert.IsFalse(tap.Changed);
            Assert.AreEqual("SoulPurse", vm.SelectedRelicId);
            RelicViewModel unowned = Vm(ProfileWith("SoulPurse"));
            unowned.TapSlot(1);
            Assert.AreEqual("HeartOfStone", unowned.SelectedRelicId, "빈 칸 탭은 아무 일 없음");
        }

        [Test]
        public void 필터에_가려진_유물을_칸에서_선택하면_필터가_전체로_돌아간다()
        {
            MetaProfile p = ProfileWith("SoulPurse");
            p.SetEquippedRelic(1, "SoulPurse");
            RelicViewModel vm = Vm(p);
            vm.SetCategoryFilter(2);
            vm.Select("EmberBrand");

            vm.TapSlot(1);

            Assert.AreEqual(RelicViewModel.FilterAll, vm.CategoryFilter);
            Assert.AreEqual("SoulPurse", vm.SelectedRelicId);
        }
    }

    //# 유물 설명문 숫자 포맷 (relics §7.2, relic-rework §7.4) — 0.05% 같은 작은 수 보존, 고정값.
    public class RelicTextTests
    {
        private RelicDatabase _db;

        [SetUp]
        public void 출하_유물_DB를_만든다()
        {
            _db = RelicTestSupport.ShippedDb();
        }

        private string Describe(string relicId)
        {
            return RelicText.Describe(_db.Get(relicId), WorldMapTestSupport.Text);
        }

        [Test]
        public void Number는_소수_셋째_자리까지_불필요한_0을_없애고_부동소수_잔여_오차를_지운다()
        {
            Assert.AreEqual("0.056", RelicText.Number(0.056f));
            Assert.AreEqual("0.02", RelicText.Number(0.02f));
            Assert.AreEqual("8.4", RelicText.Number(8.4f));
            Assert.AreEqual("52.5", RelicText.Number(52.5f));
            Assert.AreEqual("11.2", RelicText.Number(11.2f));
            Assert.AreEqual("3", RelicText.Number(3f));
            Assert.AreEqual("0.63", RelicText.Number(0.63000005f));
            Assert.AreEqual("0", RelicText.Number(0.0004f), "셋째 자리 아래는 반올림");
            Assert.AreEqual("-1.5", RelicText.Number(-1.5f));
        }

        [Test]
        public void 잿불_낙인은_0_05퍼센트로_작은_수를_보존한다()
        {
            StringAssert.Contains("0.05%", Describe("EmberBrand"));
        }

        [Test]
        public void 뇌운_조각_설명은_고정_간격과_비율_두_인자를_채운다()
        {
            Assert.AreEqual("10초마다 영웅에게 번개가 떨어져 최대 HP의 0.6%만큼 피해를 입힌다", Describe("ThunderShard"));
        }

        [Test]
        public void 퍼센트류_설명은_기획서_고정값과_같다()
        {
            StringAssert.Contains("+6%", Describe("HeartOfStone"));
            StringAssert.Contains("+5%", Describe("RustyBlade"));
            StringAssert.Contains("+5%", Describe("SwiftBoots"));
            StringAssert.Contains("-5%", Describe("BrokenHourglass"));
            StringAssert.Contains("-7%", Describe("BreedingCharm"));
            StringAssert.Contains("-8%", Describe("CursedBanner"));
            StringAssert.Contains("+10%", Describe("SoulPurse"));
            StringAssert.Contains("+10%", Describe("LordsTome"));
            StringAssert.Contains("+50%", Describe("ConsolationFeather"));
            StringAssert.Contains("+10%", Describe("KingsCrownShard"));
        }

        [Test]
        public void 음수_amount_유물은_절댓값으로_표시한다()
        {
            string text = Describe("BrokenHourglass");

            StringAssert.Contains("-5%", text);
            StringAssert.DoesNotContain("--", text);
        }

        [Test]
        public void 신규_효과_문구는_개정된_인자를_채운다()
        {
            Assert.AreEqual("전투 시작 후 15초 동안 모든 몬스터의 공격력 +15%", Describe("AmbushHorn"));
            Assert.AreEqual("영웅이 잃은 HP 10%마다 모든 몬스터의 공격력·이동속도 +4% (HP 0%에서 최대 +40%, 상시)", Describe("WrathSpirit"));
        }

        [Test]
        public void 정수형_설명은_소수점_없이_표시한다()
        {
            StringAssert.Contains("2배속", Describe("HasteHourglass"));
            StringAssert.Contains("4초 빨라진다", Describe("SpawnPrelude"));
        }

        [Test]
        public void 설명문_조립_실패는_빈_문자열_또는_원문으로_안전하게_돌아온다()
        {
            RelicData heart = _db.Get("HeartOfStone");

            Assert.AreEqual(string.Empty, RelicText.Describe(null, WorldMapTestSupport.Text));
            Assert.AreEqual(string.Empty, RelicText.Describe(heart, null));
            Assert.AreEqual(string.Empty, RelicText.Describe(heart, id => string.Empty));
            Assert.AreEqual("{0} {1}", RelicText.Describe(heart, id => "{0} {1}"), "인자 부족 → 원문");
        }

        [Test]
        public void 효과가_없는_유물_데이터는_빈_문자열이다()
        {
            RelicData empty = new RelicData { RelicId = "X", DescKey = 1376, Effects = new List<RelicEffectData>() };

            Assert.AreEqual(string.Empty, RelicText.Describe(empty, WorldMapTestSupport.Text));
        }
    }

    //# 결과창 유물 띠 확정값 (relics §7.3, relic-rework §7.2) — ResultPopup.BuildRows 의 순수 계산. 신규 획득 / 분해 / 미획득 3상태.
    public class ResultPopupRelicRowsTests : RelicStaticStateTestBase
    {
        private RelicDatabase _db;

        [SetUp]
        public void 유물_DB와_실제_문구를_올린다()
        {
            _db = Db();
            RelicDatabase.Current = _db;
            CHTextProviderOn();
        }

        private static void CHTextProviderOn()
        {
            ChvjUnityInfra.CHText.StringProvider = new DifficultyTestSupport.RealStrings();
        }

        private static ResultPopupArg Arg(BattleResult result)
        {
            return new ResultPopupArg { Result = result, HasMeta = true, SoulsGained = 120, XpGained = 40, ClearTime = 222.1f };
        }

        [Test]
        public void 신규_획득_승리는_띠_NEW_배지를_보이고_자동_장착_문구를_보인다()
        {
            ResultPopupArg arg = Arg(BattleResult.Win);
            arg.HasRelicDrop = true;
            arg.RelicId = "RustyBlade";
            arg.RelicIsNew = true;
            arg.RelicAutoEquipped = true;

            ResultRowsData rows = ResultPopup.BuildRows(arg);

            Assert.IsTrue(rows.ShowRelicBand);
            Assert.AreEqual("RustyBlade", rows.RelicId);
            Assert.AreEqual("녹슨 칼날", rows.RelicNameText);
            Assert.AreEqual("일반", rows.RelicRarityText);
            AssertColor(0x9A, 0xA5, 0xBD, rows.RelicRarityColor);
            Assert.IsFalse(rows.RelicIsLegendary);
            Assert.IsTrue(rows.ShowRelicNewBadge);
            Assert.IsFalse(rows.RelicIsShard);
            Assert.AreEqual("자동 장착됨", rows.RelicStackText);
            Assert.AreEqual(string.Empty, rows.RelicShardGainText);
            Assert.IsFalse(rows.ShowRelicMissRow);
        }

        [Test]
        public void 신규_획득인데_칸이_가득이면_도감에서_장착하라는_문구를_보인다()
        {
            ResultPopupArg arg = Arg(BattleResult.Win);
            arg.HasRelicDrop = true;
            arg.RelicId = "RustyBlade";
            arg.RelicIsNew = true;
            arg.RelicAutoEquipped = false;

            ResultRowsData rows = ResultPopup.BuildRows(arg);

            Assert.AreEqual("장착 칸이 가득 차 있어 도감에서 장착할 수 있습니다", rows.RelicStackText);
        }

        [Test]
        public void 분해_띠는_중복_유물_아이콘과_조각_증가_문구를_보이고_NEW는_없다()
        {
            ResultPopupArg arg = Arg(BattleResult.Win);
            arg.HasRelicShard = true;
            arg.RelicId = "HeartOfStone";
            arg.RelicShardAmount = 1;
            arg.RelicShardRarity = "Common";

            ResultRowsData rows = ResultPopup.BuildRows(arg);

            Assert.IsTrue(rows.ShowRelicBand);
            Assert.AreEqual("HeartOfStone", rows.RelicId, "아이콘은 중복 유물");
            Assert.AreEqual("단단한 심장석", rows.RelicNameText);
            Assert.IsTrue(rows.RelicIsShard);
            Assert.IsFalse(rows.ShowRelicNewBadge);
            Assert.AreEqual("유물 조각 +1", rows.RelicShardGainText);
            StringAssert.Contains("이미 가진 유물이라 조각으로 분해되었다", rows.RelicStackText);
            Assert.IsFalse(rows.ShowRelicMissRow);
        }

        [Test]
        public void 전설이_분해돼도_전설_글로우를_유지한다()
        {
            ResultPopupArg arg = Arg(BattleResult.Win);
            arg.HasRelicShard = true;
            arg.RelicId = "KingsCrownShard";
            arg.RelicShardAmount = 8;

            ResultRowsData rows = ResultPopup.BuildRows(arg);

            Assert.IsTrue(rows.RelicIsLegendary);
            Assert.AreEqual("유물 조각 +8", rows.RelicShardGainText);
        }

        [Test]
        public void 전설_유물은_전설_글로우_표시와_보라색_등급이다()
        {
            ResultPopupArg arg = Arg(BattleResult.Win);
            arg.HasRelicDrop = true;
            arg.RelicId = "KingsCrownShard";
            arg.RelicIsNew = true;

            ResultRowsData rows = ResultPopup.BuildRows(arg);

            Assert.IsTrue(rows.RelicIsLegendary);
            Assert.AreEqual("전설", rows.RelicRarityText);
            AssertColor(0xB0, 0x7C, 0xFF, rows.RelicRarityColor);
        }

        [Test]
        public void 희귀_유물은_희귀_문구와_파란색이다()
        {
            ResultPopupArg arg = Arg(BattleResult.Win);
            arg.HasRelicDrop = true;
            arg.RelicId = "ThunderShard";

            ResultRowsData rows = ResultPopup.BuildRows(arg);

            Assert.AreEqual("희귀", rows.RelicRarityText);
            AssertColor(0x5A, 0xA9, 0xFF, rows.RelicRarityColor);
            Assert.IsFalse(rows.RelicIsLegendary);
        }

        [Test]
        public void 승리_미획득은_띠_없이_다음_승리_확률_줄을_보인다()
        {
            ResultPopupArg arg = Arg(BattleResult.Win);
            arg.HasRelicDrop = false;
            arg.ShowNextChance = true;
            arg.NextWinChancePercent = 45;

            ResultRowsData rows = ResultPopup.BuildRows(arg);

            Assert.IsFalse(rows.ShowRelicBand);
            Assert.IsTrue(rows.ShowRelicMissRow);
            Assert.AreEqual("유물 없음 · 다음 승리 시 획득 확률 45%", rows.RelicMissText);
        }

        [Test]
        public void 승리_미획득이어도_ShowNextChance가_꺼져_있으면_줄이_없다()
        {
            ResultPopupArg arg = Arg(BattleResult.Win);
            arg.HasRelicDrop = false;
            arg.ShowNextChance = false;

            ResultRowsData rows = ResultPopup.BuildRows(arg);

            Assert.IsFalse(rows.ShowRelicBand);
            Assert.IsFalse(rows.ShowRelicMissRow);
        }

        [Test]
        public void 패배_미획득은_ShowNextChance가_켜져_있어도_줄을_숨긴다()
        {
            ResultPopupArg arg = Arg(BattleResult.Lose);
            arg.HasRelicDrop = false;
            arg.ShowNextChance = true;
            arg.NextWinChancePercent = 45;

            ResultRowsData rows = ResultPopup.BuildRows(arg);

            Assert.IsFalse(rows.ShowRelicBand);
            Assert.IsFalse(rows.ShowRelicMissRow, "패배 화면을 복잡하게 하지 않는다");
        }

        [Test]
        public void 패배에서도_획득하면_띠를_보이고_미획득_줄은_없다()
        {
            ResultPopupArg arg = Arg(BattleResult.Lose);
            arg.HasRelicDrop = true;
            arg.RelicId = "SoulPurse";
            arg.RelicIsNew = true;

            ResultRowsData rows = ResultPopup.BuildRows(arg);

            Assert.IsTrue(rows.ShowRelicBand);
            Assert.IsFalse(rows.ShowRelicMissRow);
            Assert.IsTrue(rows.ShowRelicNewBadge);
        }

        [Test]
        public void 획득했으면_ShowNextChance와_무관하게_미획득_줄이_없다()
        {
            ResultPopupArg arg = Arg(BattleResult.Win);
            arg.HasRelicDrop = true;
            arg.RelicId = "SoulPurse";
            arg.ShowNextChance = true;

            ResultRowsData rows = ResultPopup.BuildRows(arg);

            Assert.IsFalse(rows.ShowRelicMissRow);
        }

        [Test]
        public void 유물_DB가_없으면_획득해도_띠를_숨긴다_E_1()
        {
            RelicDatabase.Current = null;
            ResultPopupArg arg = Arg(BattleResult.Win);
            arg.HasRelicDrop = true;
            arg.RelicId = "RustyBlade";

            ResultRowsData rows = ResultPopup.BuildRows(arg);

            Assert.IsFalse(rows.ShowRelicBand);
        }

        [Test]
        public void 알_수_없는_유물_id는_띠를_숨긴다()
        {
            ResultPopupArg arg = Arg(BattleResult.Win);
            arg.HasRelicDrop = true;
            arg.RelicId = "GhostRelic";

            ResultRowsData rows = ResultPopup.BuildRows(arg);

            Assert.IsFalse(rows.ShowRelicBand);
        }

        [Test]
        public void 문구_공급자가_없으면_이름은_id로_문구는_기본문으로_폴백한다()
        {
            ChvjUnityInfra.CHText.StringProvider = null;
            ResultPopupArg arg = Arg(BattleResult.Win);
            arg.HasRelicDrop = true;
            arg.RelicId = "RustyBlade";
            arg.RelicIsNew = true;
            arg.RelicAutoEquipped = true;

            ResultRowsData rows = ResultPopup.BuildRows(arg);

            Assert.AreEqual("RustyBlade", rows.RelicNameText);
            Assert.AreEqual("자동 장착됨", rows.RelicStackText);
            Assert.AreEqual("Common", rows.RelicRarityText);
        }

        [Test]
        public void 유물_띠가_있어도_기존_항목_줄_확정값은_그대로다()
        {
            ResultPopupArg arg = Arg(BattleResult.Win);
            arg.HasRelicDrop = true;
            arg.RelicId = "RustyBlade";

            ResultRowsData rows = ResultPopup.BuildRows(arg);

            Assert.IsTrue(rows.ShowClearRow);
            Assert.IsNotEmpty(rows.ClearTimeText);
            Assert.IsTrue(rows.ShowSoulsRow);
            Assert.AreEqual("+120", rows.SoulsText);
            Assert.AreEqual("+40", rows.XpText);
        }

        [Test]
        public void RarityColor는_null_또는_잘못된_색상_문자열이면_회색이다()
        {
            AssertColor(0x9A, 0xA5, 0xBD, ResultPopup.RarityColor(null));
            AssertColor(0x9A, 0xA5, 0xBD, ResultPopup.RarityColor(new RelicRarityRow { colorHex = "not-a-color" }));
            AssertColor(0xB0, 0x7C, 0xFF, ResultPopup.RarityColor(new RelicRarityRow { colorHex = "#b07cff" }));
        }
    }
}

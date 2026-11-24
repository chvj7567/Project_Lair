using System;
using System.Collections.Generic;
using Lair.Data;
using Lair.Meta;
using Lair.Village;
using NUnit.Framework;

namespace Lair.Tests.EditMode
{
    //# 드랍 굴림 개편 규칙(relic-rework §2.3, §11.1 "드랍 굴림"·"자동 장착") 빈틈 — 기본 케이스는 RelicDropRollerTests.
    public class RelicDropReworkEdgeTests
    {
        private RelicDatabase _db;
        private GrowthDatabase _growth;

        [SetUp]
        public void 출하_DB를_만든다()
        {
            _db = RelicTestSupport.ShippedDb();
            _growth = GrowthTestKit.Shipped();
        }

        private MetaProfile OwnAll()
        {
            MetaProfile p = new MetaProfile();
            foreach (RelicData data in _db.Relics)
            {
                p.AddRelic(data.RelicId);
            }
            return p;
        }

        [Test]
        public void 난수_소비_순서는_보유_여부와_무관하게_등급_1_유물_1이고_같은_유물이_뽑힌다()
        {
            float[][] scripts =
            {
                new[] { 0.0f, 0.0f, 0.0f },
                new[] { 0.0f, 0.5f, 0.3f },
                new[] { 0.0f, 0.9f, 0.9f },
                new[] { 0.0f, 0.99f, 0.5f },
                new[] { 0.0f, 0.72f, 0.0f },
            };

            foreach (float[] s in scripts)
            {
                ScriptedRng freshRng = new ScriptedRng(s);
                ScriptedRng ownedRng = new ScriptedRng(s);
                MetaProfile fresh = new MetaProfile();
                MetaProfile owned = OwnAll();

                RelicDropResult a = RelicDropRoller.Roll(_db, fresh, "Knight", 1, 1, 0, true, freshRng.Next, _growth);
                RelicDropResult b = RelicDropRoller.Roll(_db, owned, "Knight", 1, 1, 0, true, ownedRng.Next, _growth);

                string label = $"rng {s[1]}/{s[2]}";
                Assert.AreEqual(ERelicDropOutcome.Acquired, a.Outcome, label);
                Assert.AreEqual(ERelicDropOutcome.Dissolved, b.Outcome, label);
                Assert.AreEqual(a.RelicId, b.RelicId, label + " 보유 여부가 추첨 결과를 바꾸지 않는다");
                Assert.AreEqual(3, freshRng.Calls, label);
                Assert.AreEqual(3, ownedRng.Calls, label);
            }
        }

        [Test]
        public void 분해는_장착과_보유_행을_바꾸지_않고_IsNew와_AutoEquipped가_false다()
        {
            MetaProfile p = OwnAll();
            p.SetEquippedRelic(0, "HeartOfStone");
            p.SetEquippedRelic(3, "WrathSpirit");
            ScriptedRng rng = new ScriptedRng(0f, 0.5f, 0.5f);

            RelicDropResult result = RelicDropRoller.Roll(_db, p, "Knight", 1, 1, 0, true, rng.Next, _growth);

            Assert.AreEqual(ERelicDropOutcome.Dissolved, result.Outcome);
            Assert.IsFalse(result.IsNew);
            Assert.IsFalse(result.AutoEquipped);
            Assert.AreEqual(16, p.Relics.Count);
            Assert.AreEqual(2, p.EquippedRelics.Count);
            Assert.AreEqual("HeartOfStone", p.GetEquippedRelicAt(0));
            Assert.AreEqual("WrathSpirit", p.GetEquippedRelicAt(3));
            Assert.IsNull(p.GetEquippedRelicAt(1), "분해가 빈 칸을 채우지 않는다");
        }

        [Test]
        public void 모든_유물_보유_상태의_반복_굴림은_분해량_합계만큼만_조각이_늘고_유물_수와_장착은_불변이다()
        {
            MetaProfile p = OwnAll();
            p.SetEquippedRelic(1, "SoulPurse");
            Random random = new System.Random(7);
            int sum = 0;

            for (int i = 0; i < 300; ++i)
            {
                RelicDropResult r = RelicDropRoller.RollGuaranteed(_db, p, "Knight", i % 3, () => (float)random.NextDouble(), _growth);

                Assert.AreEqual(ERelicDropOutcome.Dissolved, r.Outcome, "굴림 " + i);
                Assert.AreEqual(_growth.ShardAmount(_db.Get(r.RelicId).Rarity), r.ShardAmount, "굴림 " + i);
                Assert.AreEqual(_db.Get(r.RelicId).Rarity, r.ShardRarity, "굴림 " + i);
                sum += r.ShardAmount;
            }

            Assert.AreEqual(sum, p.GetCurrency(ECurrency.RelicShard));
            Assert.AreEqual(sum, p.GetCurrencyTotalEarned(ECurrency.RelicShard));
            Assert.AreEqual(16, p.Relics.Count);
            Assert.AreEqual(1, p.EquippedRelics.Count);
        }

        [Test]
        public void 데일리_확정_굴림의_신규_획득도_자동_장착하고_연패_카운터는_불변이며_난수는_2번이다()
        {
            MetaProfile p = new MetaProfile { RelicMissStreak = 3 };
            ScriptedRng rng = new ScriptedRng(0.2f, 0.4f);

            RelicDropResult result = RelicDropRoller.RollGuaranteed(_db, p, "Knight", 0, rng.Next, _growth);

            Assert.AreEqual(ERelicDropOutcome.Acquired, result.Outcome);
            Assert.IsTrue(result.AutoEquipped);
            Assert.AreEqual(result.RelicId, p.GetEquippedRelicAt(0));
            Assert.AreEqual(3, p.RelicMissStreak);
            Assert.AreEqual(2, rng.Calls);
        }

        [Test]
        public void 승리_분해와_승리_획득은_연패를_0으로_미획득은_1_늘린다()
        {
            MetaProfile ownedAll = OwnAll();
            ownedAll.RelicMissStreak = 4;
            MetaProfile fresh = new MetaProfile { RelicMissStreak = 4 };
            MetaProfile missing = OwnAll();
            missing.RelicMissStreak = 4;

            RelicDropRoller.Roll(_db, ownedAll, "Knight", 1, 1, 0, true, new ScriptedRng(0f, 0.5f, 0.5f).Next, _growth);
            RelicDropRoller.Roll(_db, fresh, "Knight", 1, 1, 0, true, new ScriptedRng(0f, 0.5f, 0.5f).Next, _growth);
            RelicDropRoller.Roll(_db, missing, "Knight", 1, 1, 0, true, new ScriptedRng(0.999f).Next, _growth);

            Assert.AreEqual(0, ownedAll.RelicMissStreak, "분해(승리)");
            Assert.AreEqual(0, fresh.RelicMissStreak, "신규 획득(승리)");
            Assert.AreEqual(5, missing.RelicMissStreak, "미획득");
        }

        [Test]
        public void 패배에서_분해돼도_연패는_0이고_조각을_받는다()
        {
            MetaProfile p = OwnAll();
            p.RelicMissStreak = 2;
            RelicDatabase db = _db;
            float lossChance = RelicDropRoller.ComputeChance(db, p, 1, 1, 0, false);

            RelicDropResult result = RelicDropRoller.Roll(db, p, "Knight", 1, 1, 0, false, new ScriptedRng(lossChance - 0.001f, 0.5f, 0.5f).Next, _growth);

            Assert.AreEqual(ERelicDropOutcome.Dissolved, result.Outcome);
            Assert.AreEqual(0, p.RelicMissStreak);
            Assert.Greater(p.GetCurrency(ECurrency.RelicShard), 0);
        }

        [Test]
        public void 연패_pity는_장착_여부와_무관하게_보유_목록으로_첫_유물_보장을_판정한다()
        {
            MetaProfile ownedNotEquipped = new MetaProfile();
            ownedNotEquipped.AddRelic("HeartOfStone");

            float chance = RelicDropRoller.ComputeChance(_db, ownedNotEquipped, 1, 1, 0, true);

            Assert.Less(chance, 1f, "미장착 보유 유물도 첫 유물 보장을 끈다");
        }
    }

    //# 유물 도감 ViewModel 주 버튼·슬롯 탭 규칙(relic-rework §2.2 상태표, §11.1 "장착 상태표") 빈틈 — 기본 케이스는 RelicViewModelTests.
    public class RelicViewModelEdgeTests : RelicStaticStateTestBase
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

        private RelicViewModel Vm(MetaProfile profile)
        {
            return new RelicViewModel(_db, profile, _growth, WorldMapTestSupport.Text, null, null);
        }

        private static void Equip(MetaProfile p, params string[] ids)
        {
            for (int i = 0; i < ids.Length; ++i)
            {
                p.SetEquippedRelic(i, ids[i]);
            }
        }

        //# --- 주 버튼 상태표 ---

        [Test]
        public void 미보유_제작은_조각이_비용_미만이면_비활성이고_정확히_같으면_활성이다()
        {
            MetaProfile poor = new MetaProfile();
            poor.AddCurrency(ECurrency.RelicShard, 9);
            MetaProfile exact = new MetaProfile();
            exact.AddCurrency(ECurrency.RelicShard, 10);

            RelicDetailData poorDetail = Vm(poor).BuildDetail();
            RelicDetailData exactDetail = Vm(exact).BuildDetail();

            Assert.AreEqual("HeartOfStone", poorDetail.RelicId);
            Assert.AreEqual(ERelicPrimaryAction.CraftDisabled, poorDetail.PrimaryAction);
            Assert.IsFalse(poorDetail.PrimaryInteractable);
            Assert.AreEqual("조각이 부족합니다 (필요 10 · 보유 9)", poorDetail.HintText);
            Assert.AreEqual(ERelicPrimaryAction.Craft, exactDetail.PrimaryAction);
            Assert.IsTrue(exactDetail.PrimaryInteractable);
            Assert.AreEqual(string.Empty, exactDetail.HintText);
            Assert.AreEqual("제작 · 조각 10", exactDetail.PrimaryLabelText);
        }

        [Test]
        public void 비활성_주_버튼을_눌러도_아무것도_바뀌지_않는다()
        {
            MetaProfile poor = new MetaProfile();
            poor.AddCurrency(ECurrency.RelicShard, 3);
            MetaProfile full = ProfileWith("HeartOfStone", "RustyBlade", "SwiftBoots", "EmberBrand", "SoulPurse");
            Equip(full, "RustyBlade", "SwiftBoots", "EmberBrand", "SoulPurse");
            RelicViewModel craftVm = Vm(poor);
            RelicViewModel equipVm = Vm(full);

            RelicActionResult craft = craftVm.PrimaryAction();
            RelicActionResult equip = equipVm.PrimaryAction();

            Assert.IsFalse(craft.Changed);
            Assert.IsNull(craft.ToastText);
            Assert.IsFalse(equip.Changed);
            Assert.AreEqual(3, poor.GetCurrency(ECurrency.RelicShard));
            Assert.AreEqual(0, poor.Relics.Count);
            Assert.AreEqual(-1, full.GetEquippedSlotOf("HeartOfStone"));
        }

        [Test]
        public void 장착_주_버튼은_가장_낮은_빈_칸에_장착한다()
        {
            MetaProfile p = ProfileWith("HeartOfStone", "RustyBlade", "SwiftBoots");
            p.SetEquippedRelic(0, "RustyBlade");
            p.SetEquippedRelic(2, "SwiftBoots");
            RelicViewModel vm = Vm(p);

            RelicActionResult result = vm.PrimaryAction();

            Assert.IsTrue(result.Changed);
            Assert.AreEqual("HeartOfStone", p.GetEquippedRelicAt(1));
            Assert.AreEqual(ERelicPrimaryAction.Unequip, vm.BuildDetail().PrimaryAction, "장착 직후 같은 선택이 해제 상태가 된다");
        }

        [Test]
        public void 해제_주_버튼은_칸을_비우고_조각_보유를_바꾸지_않는다()
        {
            MetaProfile p = ProfileWith("HeartOfStone");
            p.SetEquippedRelic(2, "HeartOfStone");
            p.AddCurrency(ECurrency.RelicShard, 4);
            RelicViewModel vm = Vm(p);

            RelicActionResult result = vm.PrimaryAction();

            Assert.IsTrue(result.Changed);
            Assert.IsNull(result.ToastText);
            Assert.IsNull(p.GetEquippedRelicAt(2));
            Assert.IsTrue(p.HasRelic("HeartOfStone"));
            Assert.AreEqual(4, p.GetCurrency(ECurrency.RelicShard));
            Assert.AreEqual(ERelicPrimaryAction.Equip, vm.BuildDetail().PrimaryAction);
        }

        [Test]
        public void 해제로_빈_칸이_생기면_가득_찼던_비활성_장착이_활성으로_바뀐다()
        {
            MetaProfile p = ProfileWith("HeartOfStone", "RustyBlade", "SwiftBoots", "EmberBrand", "SoulPurse");
            Equip(p, "RustyBlade", "SwiftBoots", "EmberBrand", "SoulPurse");
            RelicViewModel vm = Vm(p);
            Assert.AreEqual(ERelicPrimaryAction.EquipDisabled, vm.BuildDetail().PrimaryAction);

            vm.Select("EmberBrand");
            vm.PrimaryAction();
            vm.Select("HeartOfStone");

            Assert.AreEqual(ERelicPrimaryAction.Equip, vm.BuildDetail().PrimaryAction);
        }

        [Test]
        public void 제작_성공은_선택을_유지하고_장착_카운트_조각_칩_토스트가_갱신된다()
        {
            MetaProfile p = new MetaProfile();
            p.AddCurrency(ECurrency.RelicShard, 12);
            RelicViewModel vm = Vm(p);

            RelicActionResult result = vm.PrimaryAction();

            Assert.IsTrue(result.Changed);
            Assert.IsFalse(result.IsWarning);
            Assert.AreEqual("단단한 심장석 제작 완료", result.ToastText);
            Assert.AreEqual("HeartOfStone", vm.SelectedRelicId);
            Assert.AreEqual(2, vm.ShardCount);
            Assert.AreEqual("장착 1 / 4", vm.EquippedLabelText);
            Assert.AreEqual("수집 1 / 16", vm.CollectedText);
            Assert.IsTrue(vm.BuildCells()[0].IsEquipped);
            Assert.IsFalse(vm.BuildSlots()[0].IsEmpty);
            Assert.IsTrue(vm.BuildSlots()[0].IsHighlighted);
        }

        [Test]
        public void 제작_직후_칸이_가득_차_있으면_보유만_하고_장착_카운트는_그대로다()
        {
            MetaProfile p = ProfileWith("RustyBlade", "SwiftBoots", "EmberBrand", "SoulPurse");
            Equip(p, "RustyBlade", "SwiftBoots", "EmberBrand", "SoulPurse");
            p.AddCurrency(ECurrency.RelicShard, 10);
            RelicViewModel vm = Vm(p);

            RelicActionResult result = vm.Craft();

            Assert.IsTrue(result.Changed);
            Assert.IsTrue(p.HasRelic("HeartOfStone"));
            Assert.AreEqual(-1, p.GetEquippedSlotOf("HeartOfStone"));
            Assert.AreEqual("장착 4 / 4", vm.EquippedLabelText);
            Assert.AreEqual(ERelicPrimaryAction.EquipDisabled, vm.BuildDetail().PrimaryAction);
        }

        [Test]
        public void 이미_보유한_유물에_Craft를_직접_호출해도_조각이_줄지_않는다()
        {
            MetaProfile p = ProfileWith("HeartOfStone");
            p.AddCurrency(ECurrency.RelicShard, 50);

            RelicActionResult result = Vm(p).Craft();

            Assert.IsFalse(result.Changed);
            Assert.IsNull(result.ToastText);
            Assert.AreEqual(50, p.GetCurrency(ECurrency.RelicShard));
        }

        //# --- 슬롯 탭 ---

        [Test]
        public void 슬롯_탭_선택이_장착_중이고_빈_칸을_누르면_아무_일도_없고_선택도_유지된다()
        {
            MetaProfile p = ProfileWith("HeartOfStone");
            p.SetEquippedRelic(0, "HeartOfStone");
            RelicViewModel vm = Vm(p);
            int changed = 0;
            vm.OnChanged += () => changed++;

            RelicActionResult tap = vm.TapSlot(3);

            Assert.IsFalse(tap.Changed);
            Assert.AreEqual("HeartOfStone", vm.SelectedRelicId);
            Assert.AreEqual(0, p.GetEquippedSlotOf("HeartOfStone"));
            Assert.AreEqual(0, changed);
        }

        [Test]
        public void 슬롯_탭_선택_없음_같은_미보유_선택에서_빈_칸은_무동작이다()
        {
            MetaProfile p = new MetaProfile();
            RelicViewModel vm = Vm(p);
            int changed = 0;
            vm.OnChanged += () => changed++;

            RelicActionResult tap = vm.TapSlot(0);

            Assert.IsFalse(tap.Changed);
            Assert.AreEqual(0, p.EquippedRelics.Count);
            Assert.AreEqual(0, changed);
        }

        [Test]
        public void 슬롯_탭_범위_밖_칸은_장착하지_않는다()
        {
            MetaProfile p = ProfileWith("HeartOfStone");
            RelicViewModel vm = Vm(p);

            RelicActionResult high = vm.TapSlot(4);
            RelicActionResult negative = vm.TapSlot(-2);

            Assert.IsFalse(high.Changed);
            Assert.IsFalse(negative.Changed);
            Assert.AreEqual(0, p.EquippedRelics.Count);
        }

        [Test]
        public void 슬롯_탭_교체는_OnChanged를_한_번만_발행하고_슬롯_표시가_바뀐다()
        {
            MetaProfile p = ProfileWith("HeartOfStone", "RustyBlade");
            p.SetEquippedRelic(1, "RustyBlade");
            RelicViewModel vm = Vm(p);
            int changed = 0;
            vm.OnChanged += () => changed++;

            RelicActionResult swap = vm.TapSlot(1);
            List<RelicSlotData> slots = vm.BuildSlots();

            Assert.IsTrue(swap.Changed);
            Assert.AreEqual(1, changed);
            Assert.AreEqual("HeartOfStone", slots[1].RelicId);
            Assert.IsTrue(slots[1].IsHighlighted, "선택 유물이 그 칸에 장착됨");
            Assert.IsTrue(slots[0].IsEmpty);
            Assert.AreEqual(-1, p.GetEquippedSlotOf("RustyBlade"));
        }

        [Test]
        public void 슬롯_탭으로_빈_칸에_장착하면_정확히_탭한_칸에_들어간다()
        {
            MetaProfile p = ProfileWith("HeartOfStone");
            RelicViewModel vm = Vm(p);

            vm.TapSlot(2);

            Assert.AreEqual("HeartOfStone", p.GetEquippedRelicAt(2));
            Assert.IsNull(p.GetEquippedRelicAt(0), "자동 칸 규칙(최저 번호)이 아니라 탭한 칸");
        }

        //# --- 표시 ---

        [Test]
        public void 장착_칸은_DB에_없는_유물이_들어_있으면_빈_칸으로_그린다()
        {
            MetaProfile p = ProfileWith("GhostRelic");
            p.SetEquippedRelic(0, "GhostRelic");

            List<RelicSlotData> slots = Vm(p).BuildSlots();

            Assert.AreEqual(4, slots.Count);
            Assert.IsTrue(slots[0].IsEmpty);
            Assert.IsNull(slots[0].RelicId);
            Assert.AreEqual("장착 0 / 4", Vm(p).EquippedLabelText);
        }
    }
}

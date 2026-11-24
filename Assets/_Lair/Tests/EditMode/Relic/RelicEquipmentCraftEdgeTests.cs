using Lair.Data;
using Lair.Meta;
using NUnit.Framework;

namespace Lair.Tests.EditMode
{
    //# 유물 장착·해제·제작 규칙(relic-rework §2.1·§2.2, §11.1 "장착 상태표"·"제작") 엣지 — 순수 함수라 View·정적 상태 없이 검증한다.
    public class RelicEquipmentCraftEdgeTests
    {
        private RelicDatabase _db;
        private GrowthDatabase _growth;

        [SetUp]
        public void 출하_DB를_만든다()
        {
            _db = RelicTestSupport.ShippedDb();
            _growth = GrowthTestKit.Shipped();
        }

        private static MetaProfile Own(params string[] ids)
        {
            MetaProfile p = new MetaProfile();
            foreach (string id in ids)
            {
                p.AddRelic(id);
            }
            return p;
        }

        private static MetaProfile FullSlots()
        {
            MetaProfile p = Own("HeartOfStone", "RustyBlade", "SwiftBoots", "EmberBrand", "SoulPurse");
            p.SetEquippedRelic(0, "HeartOfStone");
            p.SetEquippedRelic(1, "RustyBlade");
            p.SetEquippedRelic(2, "SwiftBoots");
            p.SetEquippedRelic(3, "EmberBrand");
            return p;
        }

        //# --- 장착 ---

        [Test]
        public void 자동_장착은_가장_낮은_빈_칸을_고른다()
        {
            MetaProfile p = Own("HeartOfStone", "RustyBlade", "SwiftBoots");
            p.SetEquippedRelic(0, "HeartOfStone");
            p.SetEquippedRelic(2, "RustyBlade");

            ERelicEquipResult result = RelicEquipment.Equip(p, _db, "SwiftBoots");

            Assert.AreEqual(ERelicEquipResult.Ok, result);
            Assert.AreEqual("SwiftBoots", p.GetEquippedRelicAt(1));
        }

        [Test]
        public void 칸이_가득_차면_자동_장착은_NoEmptySlot이고_아무것도_바꾸지_않는다()
        {
            MetaProfile p = FullSlots();

            ERelicEquipResult result = RelicEquipment.Equip(p, _db, "SoulPurse");

            Assert.AreEqual(ERelicEquipResult.NoEmptySlot, result);
            Assert.AreEqual(4, p.EquippedRelics.Count);
            Assert.AreEqual(-1, p.GetEquippedSlotOf("SoulPurse"));
        }

        [Test]
        public void 칸을_지정하면_찬_칸의_유물과_교체되고_교체된_유물은_미장착이_된다()
        {
            MetaProfile p = FullSlots();

            ERelicEquipResult result = RelicEquipment.Equip(p, _db, "SoulPurse", 2);

            Assert.AreEqual(ERelicEquipResult.Ok, result);
            Assert.AreEqual("SoulPurse", p.GetEquippedRelicAt(2));
            Assert.AreEqual(-1, p.GetEquippedSlotOf("SwiftBoots"));
            Assert.IsTrue(p.HasRelic("SwiftBoots"), "해제는 보유를 지우지 않는다");
            Assert.AreEqual(4, p.EquippedRelics.Count);
        }

        [Test]
        public void 같은_유물은_두_칸에_장착할_수_없다()
        {
            MetaProfile p = FullSlots();

            ERelicEquipResult auto = RelicEquipment.Equip(p, _db, "HeartOfStone");
            ERelicEquipResult explicitSlot = RelicEquipment.Equip(p, _db, "HeartOfStone", 3);
            ERelicEquipResult sameSlot = RelicEquipment.Equip(p, _db, "HeartOfStone", 0);

            Assert.AreEqual(ERelicEquipResult.AlreadyEquipped, auto);
            Assert.AreEqual(ERelicEquipResult.AlreadyEquipped, explicitSlot);
            Assert.AreEqual(ERelicEquipResult.AlreadyEquipped, sameSlot);
            Assert.AreEqual("HeartOfStone", p.GetEquippedRelicAt(0));
            Assert.AreEqual("EmberBrand", p.GetEquippedRelicAt(3), "거부된 시도가 교체를 일으키지 않는다");
        }

        [Test]
        public void 미보유_유물은_빈_칸이_있어도_장착을_거부한다()
        {
            MetaProfile p = new MetaProfile();

            ERelicEquipResult result = RelicEquipment.Equip(p, _db, "HeartOfStone");

            Assert.AreEqual(ERelicEquipResult.NotOwned, result);
            Assert.AreEqual(0, p.EquippedRelics.Count);
        }

        [Test]
        public void 알_수_없는_id와_null_인자는_UnknownRelic이다()
        {
            MetaProfile p = Own("GhostRelic");

            Assert.AreEqual(ERelicEquipResult.UnknownRelic, RelicEquipment.Equip(p, _db, "GhostRelic"), "보유해도 DB 에 없으면 장착 불가");
            Assert.AreEqual(ERelicEquipResult.UnknownRelic, RelicEquipment.Equip(p, _db, null));
            Assert.AreEqual(ERelicEquipResult.UnknownRelic, RelicEquipment.Equip(null, _db, "HeartOfStone"));
            Assert.AreEqual(ERelicEquipResult.UnknownRelic, RelicEquipment.Equip(p, null, "HeartOfStone"));
        }

        [Test]
        public void 범위_밖_칸_지정은_InvalidSlot이다()
        {
            MetaProfile p = Own("HeartOfStone");

            Assert.AreEqual(ERelicEquipResult.InvalidSlot, RelicEquipment.Equip(p, _db, "HeartOfStone", -2));
            Assert.AreEqual(ERelicEquipResult.InvalidSlot, RelicEquipment.Equip(p, _db, "HeartOfStone", 4));
            Assert.AreEqual(0, p.EquippedRelics.Count);
        }

        [Test]
        public void 해제는_조각을_주지_않고_보유를_유지하며_장착_중이_아니면_false다()
        {
            MetaProfile p = FullSlots();
            p.AddCurrency(ECurrency.RelicShard, 5);

            bool first = RelicEquipment.Unequip(p, _db, "RustyBlade");
            bool second = RelicEquipment.Unequip(p, _db, "RustyBlade");
            bool neverEquipped = RelicEquipment.Unequip(p, _db, "SoulPurse");

            Assert.IsTrue(first);
            Assert.IsFalse(second);
            Assert.IsFalse(neverEquipped);
            Assert.IsNull(p.GetEquippedRelicAt(1));
            Assert.IsTrue(p.HasRelic("RustyBlade"));
            Assert.AreEqual(5, p.GetCurrency(ECurrency.RelicShard));
            Assert.AreEqual(5, p.GetCurrencyTotalEarned(ECurrency.RelicShard));
        }

        [Test]
        public void 해제로_빈_칸이_생기면_다음_자동_장착이_그_칸을_쓴다()
        {
            MetaProfile p = FullSlots();
            RelicEquipment.Unequip(p, _db, "SwiftBoots");

            ERelicEquipResult result = RelicEquipment.Equip(p, _db, "SoulPurse");

            Assert.AreEqual(ERelicEquipResult.Ok, result);
            Assert.AreEqual("SoulPurse", p.GetEquippedRelicAt(2));
        }

        [Test]
        public void EquippedAt은_미보유_행_DB에_없는_유물_범위_밖_칸을_무시한다()
        {
            MetaProfile p = Own("HeartOfStone", "GhostRelic");
            p.SetEquippedRelic(0, "HeartOfStone");
            p.SetEquippedRelic(1, "GhostRelic");
            p.SetEquippedRelic(2, "RustyBlade");
            p.SetEquippedRelic(7, "HeartOfStone");

            Assert.IsNull(RelicEquipment.EquippedAt(p, _db, 1), "DB 에 없는 유물");
            Assert.IsNull(RelicEquipment.EquippedAt(p, _db, 2), "보유하지 않은 유물");
            Assert.IsNull(RelicEquipment.EquippedAt(p, _db, -1));
            Assert.IsNull(RelicEquipment.EquippedAt(p, _db, 4));
            Assert.IsNull(RelicEquipment.EquippedAt(p, _db, 7), "범위 밖 칸");
            Assert.IsNull(RelicEquipment.EquippedAt(null, _db, 0));
            Assert.IsNull(RelicEquipment.EquippedAt(p, null, 0));
        }

        [Test]
        public void DB에_없는_유물이_든_칸은_빈_칸으로_센다_E_2()
        {
            MetaProfile p = Own("GhostRelic", "HeartOfStone");
            p.SetEquippedRelic(0, "GhostRelic");

            Assert.AreEqual(0, RelicEquipment.FirstEmptySlot(p, _db));
            Assert.AreEqual(0, RelicEquipment.EquippedCount(p, _db));
            Assert.IsTrue(RelicEquipment.TryAutoEquip(p, _db, "HeartOfStone"));
            Assert.AreEqual("HeartOfStone", p.GetEquippedRelicAt(0));
        }

        [Test]
        public void 범위_밖_칸의_유물은_장착으로도_집계로도_세지_않는다()
        {
            MetaProfile p = Own("HeartOfStone", "RustyBlade");
            p.SetEquippedRelic(5, "HeartOfStone");
            p.SetEquippedRelic(1, "RustyBlade");

            Assert.IsFalse(RelicEquipment.IsEquipped(p, _db, "HeartOfStone"));
            Assert.AreEqual(1, RelicEquipment.EquippedCount(p, _db));
            CollectionAssert.AreEqual(new[] { "RustyBlade" }, RelicEquipment.EquippedIds(p, _db));
            Assert.AreEqual(0, RelicEquipment.FirstEmptySlot(p, _db));
        }

        [Test]
        public void EquippedIds는_칸_번호_순이다()
        {
            MetaProfile p = Own("HeartOfStone", "RustyBlade", "SwiftBoots");
            p.SetEquippedRelic(3, "HeartOfStone");
            p.SetEquippedRelic(0, "SwiftBoots");
            p.SetEquippedRelic(1, "RustyBlade");

            CollectionAssert.AreEqual(new[] { "SwiftBoots", "RustyBlade", "HeartOfStone" }, RelicEquipment.EquippedIds(p, _db));
        }

        [Test]
        public void 칸_수는_설정을_따른다_2칸_설정이면_3번_칸은_없다()
        {
            RelicDataSet set = RelicDataSet.Shipped();
            set.Config.equipSlotCount = 2;
            RelicDatabase small = set.Build();
            MetaProfile p = Own("HeartOfStone", "RustyBlade", "SwiftBoots");

            Assert.AreEqual(2, RelicEquipment.SlotCount(small));
            Assert.AreEqual(ERelicEquipResult.Ok, RelicEquipment.Equip(p, small, "HeartOfStone"));
            Assert.AreEqual(ERelicEquipResult.Ok, RelicEquipment.Equip(p, small, "RustyBlade"));
            Assert.AreEqual(ERelicEquipResult.NoEmptySlot, RelicEquipment.Equip(p, small, "SwiftBoots"));
            Assert.AreEqual(ERelicEquipResult.InvalidSlot, RelicEquipment.Equip(p, small, "SwiftBoots", 2));
            Assert.AreEqual(0, RelicEquipment.SlotCount(null));
        }

        [Test]
        public void 장착_정리는_EquippedRelics가_null이면_빈_리스트로_만들고_칸_번호_순으로_정렬한다()
        {
            MetaProfile p = Own("HeartOfStone", "RustyBlade");
            p.EquippedRelics = null;
            MetaProfileMigration.NormalizeEquippedRelics(p);
            Assert.IsNotNull(p.EquippedRelics);
            Assert.AreEqual(0, p.EquippedRelics.Count);

            p.EquippedRelics.Add(new EquippedRelicEntry { Slot = 3, RelicId = "HeartOfStone" });
            p.EquippedRelics.Add(new EquippedRelicEntry { Slot = 1, RelicId = "RustyBlade" });
            MetaProfileMigration.NormalizeEquippedRelics(p);

            Assert.AreEqual(1, p.EquippedRelics[0].Slot);
            Assert.AreEqual(3, p.EquippedRelics[1].Slot);
        }

        //# --- 제작 ---

        [Test]
        public void 제작_비용은_등급별_10_18_32이고_부족_정확히_같음_충분을_가른다()
        {
            (string id, int cost)[] cases = { ("HeartOfStone", 10), ("BrokenHourglass", 18), ("KingsCrownShard", 32) };

            foreach ((string id, int cost) c in cases)
            {
                MetaProfile poor = new MetaProfile();
                poor.AddCurrency(ECurrency.RelicShard, c.cost - 1);
                MetaProfile exact = new MetaProfile();
                exact.AddCurrency(ECurrency.RelicShard, c.cost);
                MetaProfile rich = new MetaProfile();
                rich.AddCurrency(ECurrency.RelicShard, c.cost + 5);

                ERelicCraftResult poorResult = RelicEquipment.Craft(poor, _db, _growth, c.id, out bool poorEquip);
                ERelicCraftResult exactResult = RelicEquipment.Craft(exact, _db, _growth, c.id, out bool exactEquip);
                ERelicCraftResult richResult = RelicEquipment.Craft(rich, _db, _growth, c.id, out bool richEquip);

                Assert.AreEqual(ERelicCraftResult.Insufficient, poorResult, c.id);
                Assert.IsFalse(poorEquip, c.id);
                Assert.IsFalse(poor.HasRelic(c.id), c.id);
                Assert.AreEqual(c.cost - 1, poor.GetCurrency(ECurrency.RelicShard), c.id + " 부족 시 조각 불변");
                Assert.AreEqual(ERelicCraftResult.Ok, exactResult, c.id);
                Assert.AreEqual(0, exact.GetCurrency(ECurrency.RelicShard), c.id + " 정확히 같으면 0 으로");
                Assert.IsTrue(exactEquip, c.id);
                Assert.AreEqual(ERelicCraftResult.Ok, richResult, c.id);
                Assert.AreEqual(5, rich.GetCurrency(ECurrency.RelicShard), c.id);
                Assert.IsTrue(richEquip, c.id);
            }
        }

        [Test]
        public void 이미_보유한_유물은_조각이_충분해도_제작_거부이고_조각_장착이_불변이다()
        {
            MetaProfile p = Own("KingsCrownShard");
            p.AddCurrency(ECurrency.RelicShard, 100);

            ERelicCraftResult result = RelicEquipment.Craft(p, _db, _growth, "KingsCrownShard", out bool autoEquipped);

            Assert.AreEqual(ERelicCraftResult.AlreadyOwned, result);
            Assert.IsFalse(autoEquipped);
            Assert.AreEqual(100, p.GetCurrency(ECurrency.RelicShard));
            Assert.AreEqual(1, p.Relics.Count);
            Assert.AreEqual(0, p.EquippedRelics.Count, "보유만 하고 미장착인 유물을 제작 시도가 장착시키지 않는다");
        }

        [Test]
        public void 알_수_없는_id_null_인자_데이터_미로드는_제작이_거부된다()
        {
            MetaProfile p = new MetaProfile();
            p.AddCurrency(ECurrency.RelicShard, 100);
            GrowthDatabase noShards = GrowthTestKit.ShippedWith(null);

            Assert.AreEqual(ERelicCraftResult.UnknownRelic, RelicEquipment.Craft(p, _db, _growth, "GhostRelic", out bool _));
            Assert.AreEqual(ERelicCraftResult.UnknownRelic, RelicEquipment.Craft(p, _db, _growth, null, out bool _));
            Assert.AreEqual(ERelicCraftResult.Unavailable, RelicEquipment.Craft(p, null, _growth, "HeartOfStone", out bool _));
            Assert.AreEqual(ERelicCraftResult.Unavailable, RelicEquipment.Craft(p, _db, null, "HeartOfStone", out bool _));
            Assert.AreEqual(ERelicCraftResult.Unavailable, RelicEquipment.Craft(p, _db, noShards, "HeartOfStone", out bool _));
            Assert.AreEqual(ERelicCraftResult.Unavailable, RelicEquipment.Craft(null, _db, _growth, "HeartOfStone", out bool _));
            Assert.AreEqual(100, p.GetCurrency(ECurrency.RelicShard));
            Assert.AreEqual(0, p.Relics.Count);
        }

        [Test]
        public void 제작_후_자동_장착은_빈_칸이_있으면_최저_번호에_하고_가득이면_보유만_한다()
        {
            MetaProfile withRoom = Own("HeartOfStone");
            withRoom.SetEquippedRelic(0, "HeartOfStone");
            withRoom.AddCurrency(ECurrency.RelicShard, 10);
            MetaProfile full = FullSlots();
            full.AddCurrency(ECurrency.RelicShard, 10);

            ERelicCraftResult roomResult = RelicEquipment.Craft(withRoom, _db, _growth, "LordsTome", out bool roomEquip);
            ERelicCraftResult fullResult = RelicEquipment.Craft(full, _db, _growth, "LordsTome", out bool fullEquip);

            Assert.AreEqual(ERelicCraftResult.Ok, roomResult);
            Assert.IsTrue(roomEquip);
            Assert.AreEqual("LordsTome", withRoom.GetEquippedRelicAt(1));
            Assert.AreEqual(ERelicCraftResult.Ok, fullResult);
            Assert.IsFalse(fullEquip);
            Assert.IsTrue(full.HasRelic("LordsTome"));
            Assert.AreEqual(-1, full.GetEquippedSlotOf("LordsTome"));
            Assert.AreEqual(4, full.EquippedRelics.Count);
            Assert.AreEqual("EmberBrand", full.GetEquippedRelicAt(3), "가득 찬 칸의 유물을 밀어내지 않는다");
        }

        [Test]
        public void 제작은_연패_카운터와_누적_획득_조각을_건드리지_않는다()
        {
            MetaProfile p = new MetaProfile { RelicMissStreak = 3 };
            p.AddCurrency(ECurrency.RelicShard, 12);

            RelicEquipment.Craft(p, _db, _growth, "HeartOfStone", out bool _);

            Assert.AreEqual(3, p.RelicMissStreak);
            Assert.AreEqual(2, p.GetCurrency(ECurrency.RelicShard));
            Assert.AreEqual(12, p.GetCurrencyTotalEarned(ECurrency.RelicShard), "차감은 누적 획득을 줄이지 않는다");
        }

        [Test]
        public void CheckCraft는_부수효과가_없다()
        {
            MetaProfile p = new MetaProfile();
            p.AddCurrency(ECurrency.RelicShard, 50);

            ERelicCraftResult check = RelicEquipment.CheckCraft(p, _db, _growth, "HeartOfStone");

            Assert.AreEqual(ERelicCraftResult.Ok, check);
            Assert.AreEqual(50, p.GetCurrency(ECurrency.RelicShard));
            Assert.AreEqual(0, p.Relics.Count);
        }

        [Test]
        public void 제작_장착_해제_재장착을_거쳐도_조각이_늘어나는_경로가_없다()
        {
            MetaProfile p = new MetaProfile();
            p.AddCurrency(ECurrency.RelicShard, 40);
            int earned = p.GetCurrencyTotalEarned(ECurrency.RelicShard);

            RelicEquipment.Craft(p, _db, _growth, "KingsCrownShard", out bool _);
            int afterCraft = p.GetCurrency(ECurrency.RelicShard);
            RelicEquipment.Unequip(p, _db, "KingsCrownShard");
            RelicEquipment.Equip(p, _db, "KingsCrownShard");
            RelicEquipment.Craft(p, _db, _growth, "KingsCrownShard", out bool _);
            RelicEquipment.Unequip(p, _db, "KingsCrownShard");

            Assert.AreEqual(8, afterCraft);
            Assert.AreEqual(8, p.GetCurrency(ECurrency.RelicShard), "해제·재장착·재제작 시도 어느 것도 조각을 되돌려주지 않는다");
            Assert.AreEqual(earned, p.GetCurrencyTotalEarned(ECurrency.RelicShard));
        }

        [Test]
        public void 모든_등급에서_제작_비용이_분해량보다_커서_제작_분해_순환이_이득이_아니다()
        {
            foreach (ERelicRarity rarity in new[] { ERelicRarity.Common, ERelicRarity.Rare, ERelicRarity.Legendary })
            {
                Assert.Greater(_growth.CraftCost(rarity), _growth.ShardAmount(rarity), rarity.ToString());
            }
        }
    }
}

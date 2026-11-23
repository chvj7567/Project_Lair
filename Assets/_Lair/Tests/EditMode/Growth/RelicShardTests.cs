using Lair.Data;
using Lair.Meta;
using NUnit.Framework;

namespace Lair.Tests.EditMode
{
    //# 유물 조각(구 잔해) 자체 테스트 (정상 + 엣지) — 본격 스위트는 test-engineer (relic-rework §2.1·§2.3).
    public class RelicShardTests
    {
        private static GrowthDatabase Growth() => GrowthTestKit.Shipped();

        [Test]
        public void 보유한_전설이_뽑히면_조각_8을_주고_연패를_0으로_돌린다()
        {
            RelicDatabase db = RelicTestSupport.ShippedDb();
            MetaProfile p = new MetaProfile { RelicMissStreak = 2 };
            p.AddRelic("KingsCrownShard");
            ScriptedRng rng = new ScriptedRng(0f, 0.9999f, 0f);

            RelicDropResult result = RelicDropRoller.Roll(db, p, "Knight", 1, 1, 0, true, rng.Next, Growth());

            Assert.IsTrue(result.IsDissolved);
            Assert.AreEqual("KingsCrownShard", result.RelicId);
            Assert.AreEqual(ERelicRarity.Legendary, result.ShardRarity);
            Assert.AreEqual(8, p.GetCurrency(ECurrency.RelicShard));
            Assert.AreEqual(0, p.RelicMissStreak);
        }

        [Test]
        public void 조각_데이터가_없으면_분해해도_조각은_0이고_유물_행은_늘지_않는다()
        {
            RelicDatabase db = RelicTestSupport.ShippedDb();
            MetaProfile p = new MetaProfile();
            p.AddRelic("HeartOfStone");
            ScriptedRng rng = new ScriptedRng(0f, 0f, 0f);

            RelicDropResult result = RelicDropRoller.Roll(db, p, "Knight", 1, 1, 0, true, rng.Next);

            Assert.AreEqual(ERelicDropOutcome.Dissolved, result.Outcome);
            Assert.AreEqual(0, result.ShardAmount);
            Assert.AreEqual(0, p.GetCurrency(ECurrency.RelicShard));
            Assert.AreEqual(1, p.Relics.Count);
        }

        [Test]
        public void 제작은_조각을_차감하고_보유_유물과_조각_부족은_거부한다()
        {
            RelicDatabase db = RelicTestSupport.ShippedDb();
            GrowthDatabase growth = Growth();
            MetaProfile p = new MetaProfile();
            p.AddCurrency(ECurrency.RelicShard, 40);

            ERelicCraftResult legendary = RelicEquipment.Craft(p, db, growth, "KingsCrownShard", out bool autoEquipped);
            ERelicCraftResult again = RelicEquipment.Craft(p, db, growth, "KingsCrownShard", out bool _);
            ERelicCraftResult poor = RelicEquipment.Craft(p, db, growth, "BrokenHourglass", out bool _);

            Assert.AreEqual(ERelicCraftResult.Ok, legendary);
            Assert.IsTrue(autoEquipped);
            Assert.AreEqual(8, p.GetCurrency(ECurrency.RelicShard), "40 - 32");
            Assert.AreEqual(ERelicCraftResult.AlreadyOwned, again);
            Assert.AreEqual(ERelicCraftResult.Insufficient, poor, "희귀 18 > 8");
            Assert.AreEqual(8, p.GetCurrency(ECurrency.RelicShard));
        }
    }
}

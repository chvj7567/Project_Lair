using System.Collections.Generic;
using System.Linq;
using Lair.Data;
using Lair.RunMode;
using NUnit.Framework;

namespace Lair.Tests.EditMode
{
    //# 유물 상인 판정·유물 칸 구매 (RB17 ①~⑤·⑨ 순수 로직분). 전투 적용(⑥)은 전투 통합 범위라 제외.
    public class RunRelicMerchantTests
    {
        private const int Seeds = 10000;
        private static readonly string[] RelicIds = { "RunRelic_Ember", "RunRelic_Banner", "RunRelic_Stake", "RunRelic_Drum" };

        private static RunMerchantRoll Roll(RunDatabase db, int seed, int visit)
        {
            return RunRelicMerchant.Roll(db, RunShopKit.Funded(db, RunShopKit.Scatter(seed), 0), visit);
        }

        //# 방문 1 의 판정이 relicId 인 시드로 만든 (세션, 상점). chance 100 DB 기준.
        private static RunShop ShopWithRelic(string relicId, int coins, out RunSession session)
        {
            RunDatabase db = RunShopKit.WithChance(100);
            for (int seed = 1; seed <= 2000; ++seed)
            {
                if (Roll(db, seed, 1).RelicId != relicId)
                    continue;
                session = RunShopKit.Funded(db, RunShopKit.Scatter(seed), coins);
                return new RunShop(db, session);
            }
            throw new System.InvalidOperationException(relicId + " 를 고르는 시드를 찾지 못함");
        }

        //# ---------- 등장 확률 (RB17 ①②) ----------

        [Test]
        public void 확률_0이면_어느_방문에도_등장하지_않는다()
        {
            RunDatabase db = RunShopKit.WithChance(0);
            for (int seed = 1; seed <= 2000; ++seed)
            {
                for (int visit = 1; visit <= 3; ++visit)
                {
                    Assert.IsFalse(Roll(db, seed, visit).Appeared, "seed " + seed + " visit " + visit);
                }
            }
        }

        [Test]
        public void 확률_100이면_후보가_남은_모든_방문에_등장한다()
        {
            RunDatabase db = RunShopKit.WithChance(100);
            for (int seed = 1; seed <= 2000; ++seed)
            {
                for (int visit = 1; visit <= 3; ++visit)
                {
                    RunMerchantRoll roll = Roll(db, seed, visit);
                    Assert.IsTrue(roll.Appeared, "seed " + seed + " visit " + visit);
                    CollectionAssert.Contains(RelicIds, roll.RelicId);
                }
            }
        }

        [Test]
        public void 확률_50은_방문_1과_방문_2_모두_0_50_근처로_등장한다()
        {
            RunDatabase db = RunShopKit.WithChance(50);
            int v1 = 0;
            int v2 = 0;
            for (int seed = 1; seed <= Seeds; ++seed)
            {
                v1 += Roll(db, seed, 1).Appeared ? 1 : 0;
                v2 += Roll(db, seed, 2).Appeared ? 1 : 0;
            }

            Assert.AreEqual(0.5f, v1 / (float)Seeds, 0.02f, "방문 1");
            Assert.AreEqual(0.5f, v2 / (float)Seeds, 0.02f, "방문 2");
        }

        [Test]
        public void 방문끼리_독립이라_한_번이라도_나올_확률이_0_75다()
        {
            RunDatabase db = RunShopKit.WithChance(50);
            int bothMiss = 0;
            int atLeastOnce = 0;
            int v2WhenV1 = 0;
            int v1Count = 0;
            int v2WhenNoV1 = 0;
            int noV1Count = 0;
            for (int seed = 1; seed <= Seeds; ++seed)
            {
                bool a = Roll(db, seed, 1).Appeared;
                bool b = Roll(db, seed, 2).Appeared;
                atLeastOnce += a || b ? 1 : 0;
                bothMiss += a == false && b == false ? 1 : 0;
                if (a)
                {
                    ++v1Count;
                    v2WhenV1 += b ? 1 : 0;
                }
                else
                {
                    ++noV1Count;
                    v2WhenNoV1 += b ? 1 : 0;
                }
            }

            Assert.AreEqual(0.75f, atLeastOnce / (float)Seeds, 0.02f);
            Assert.AreEqual(0.25f, bothMiss / (float)Seeds, 0.02f, "한 번도 안 나온 런도 정상");
            float rateAfterHit = v2WhenV1 / (float)v1Count;
            float rateAfterMiss = v2WhenNoV1 / (float)noV1Count;
            Assert.LessOrEqual(System.Math.Abs(rateAfterHit - rateAfterMiss), 0.03f, "보장 장치 없음 — 앞 방문 결과가 뒤 확률에 영향 없음");
        }

        [Test]
        public void 등장한_유물은_미보유_4종_중_1_4씩_고르게_나온다()
        {
            RunDatabase db = RunShopKit.WithChance(100);
            Dictionary<string, int> count = RelicIds.ToDictionary(id => id, id => 0);
            for (int seed = 1; seed <= Seeds; ++seed)
            {
                ++count[Roll(db, seed, 1).RelicId];
            }

            foreach (string id in RelicIds)
            {
                Assert.AreEqual(0.25f, count[id] / (float)Seeds, 0.02f, id);
            }
        }

        [Test]
        public void 이미_보유한_유물은_다시_나오지_않고_전부_보유하면_등장하지_않는다()
        {
            RunDatabase db = RunShopKit.WithChance(100);
            for (int seed = 1; seed <= 1000; ++seed)
            {
                RunSession session = RunShopKit.Funded(db, seed, 0);
                session.AddRelic("RunRelic_Ember");
                session.AddRelic("RunRelic_Drum");
                RunMerchantRoll roll = RunRelicMerchant.Roll(db, session, 1);
                Assert.IsTrue(roll.Appeared);
                CollectionAssert.Contains(new[] { "RunRelic_Banner", "RunRelic_Stake" }, roll.RelicId, "seed " + seed);

                session.AddRelic("RunRelic_Banner");
                session.AddRelic("RunRelic_Stake");
                Assert.IsFalse(RunRelicMerchant.Roll(db, session, 1).Appeared, "미보유가 0개면 등장으로 치지 않음");
            }
        }

        //# ---------- 결정성 (RB17 ③) ----------

        [Test]
        public void 같은_시드와_방문이면_판정이_같고_카드_선택과_엽전에_영향받지_않는다()
        {
            RunDatabase db = RunShopKit.WithChance(50);
            for (int seed = 1; seed <= 300; ++seed)
            {
                RunSession session = RunShopKit.Funded(db, seed, 0);
                RunMerchantRoll before = RunRelicMerchant.Roll(db, session, 1);

                session.RecordPick("Boost_Hp", ERace.Nox, 4);
                session.AddCoins(500);
                session.AdvanceStage();
                session.AdvanceTier(ERace.Lemur);
                RunMerchantRoll after = RunRelicMerchant.Roll(db, session, 1);

                Assert.AreEqual(before.Appeared, after.Appeared, "seed " + seed);
                Assert.AreEqual(before.RelicId, after.RelicId, "seed " + seed);
            }
        }

        [Test]
        public void 방문마다_판정이_달라질_수_있다()
        {
            RunDatabase db = RunShopKit.WithChance(50);
            int differing = 0;
            for (int seed = 1; seed <= 200; ++seed)
            {
                if (Roll(db, seed, 1).Appeared != Roll(db, seed, 2).Appeared)
                {
                    ++differing;
                }
            }

            Assert.Greater(differing, 40, "방문 번호가 시드에 섞여 방문마다 독립 추첨");
        }

        [Test]
        public void 상점을_열면_판정을_세션에_기록하고_재진입해도_같은_결과다()
        {
            RunDatabase db = RunShopKit.WithChance(50);
            for (int seed = 1; seed <= 200; ++seed)
            {
                RunSession session = RunShopKit.Funded(db, seed, 0);
                RunShop first = new RunShop(db, session);
                RunMerchantRoll recorded = session.MerchantRollOf(1).Value;
                RunShop reentry = new RunShop(db, session);

                Assert.AreEqual(recorded.Appeared, first.MerchantRelic != null, "seed " + seed);
                Assert.AreEqual(first.MerchantRelic?.Relic.Id, reentry.MerchantRelic?.Relic.Id, "seed " + seed);
                Assert.AreEqual(recorded.RelicId, session.MerchantRollOf(1).Value.RelicId);
                Assert.AreEqual(1, session.ShopVisitCount);
            }
        }

        [Test]
        public void 이미_기록된_판정은_확률과_무관하게_우선한다()
        {
            RunDatabase always = RunShopKit.WithChance(100);
            RunSession declined = RunShopKit.Funded(always, 1, 0);
            declined.RecordMerchantRoll(1, false, null);

            Assert.IsNull(new RunShop(always, declined).MerchantRelic, "기록이 '안 옴' 이면 확률 100 이어도 재판정 없음");

            RunDatabase never = RunShopKit.WithChance(0);
            RunSession forced = RunShopKit.Funded(never, 1, 0);
            forced.RecordMerchantRoll(1, true, "RunRelic_Drum");

            Assert.AreEqual("RunRelic_Drum", new RunShop(never, forced).MerchantRelic.Relic.Id);
        }

        [Test]
        public void 기록된_유물을_이미_보유하면_유물_칸이_품절로_나온다()
        {
            RunDatabase db = RunShopKit.WithChance(0);
            RunSession session = RunShopKit.Funded(db, 1, 1000);
            session.RecordMerchantRoll(1, true, "RunRelic_Drum");
            session.AddRelic("RunRelic_Drum");

            RunShop shop = new RunShop(db, session);

            Assert.IsTrue(shop.MerchantRelic.Bought);
            Assert.IsFalse(shop.TryBuyRelic());
            Assert.AreEqual(1000, session.Coins);
        }

        //# ---------- 유물 칸 (RB17 ④⑤) ----------

        [Test]
        public void 유물_칸은_5번째_별도_칸이라_일반_4칸_규칙이_그대로다()
        {
            RunDatabase db = RunShopKit.WithChance(100);
            for (int seed = 1; seed <= 200; ++seed)
            {
                RunShop shop = new RunShop(db, RunShopKit.Funded(db, seed, 0));

                Assert.IsNotNull(shop.MerchantRelic);
                Assert.AreEqual(4, shop.Items.Count);
                Assert.AreEqual(4, RunShopKit.ItemIds(shop).Distinct().Count());
            }
        }

        [Test]
        public void 새로고침해도_유물_칸은_같은_유물이고_구매_상태도_유지된다()
        {
            RunShop shop = ShopWithRelic("RunRelic_Drum", 1000, out RunSession session);
            RunShopRelicSlot before = shop.MerchantRelic;

            Assert.IsTrue(shop.TryRefresh());
            Assert.IsTrue(shop.TryRefresh());
            Assert.AreSame(before, shop.MerchantRelic);
            Assert.AreEqual("RunRelic_Drum", shop.MerchantRelic.Relic.Id);

            Assert.IsTrue(shop.TryBuyRelic());
            Assert.IsTrue(shop.TryRefresh());
            Assert.IsTrue(shop.MerchantRelic.Bought, "산 뒤 새로고침해도 품절 유지");
            Assert.AreEqual(1, session.OwnedRelicIds.Count);
        }

        [TestCase("RunRelic_Ember", 220)]
        [TestCase("RunRelic_Banner", 220)]
        [TestCase("RunRelic_Stake", 240)]
        [TestCase("RunRelic_Drum", 110)]
        public void 유물_구매는_가격만큼_1회_차감하고_잔액_1_부족이면_거절한다(string relicId, int price)
        {
            RunShop poor = ShopWithRelic(relicId, price - 1, out RunSession poorSession);

            Assert.IsFalse(poor.TryBuyRelic());
            Assert.AreEqual(price - 1, poorSession.Coins);
            Assert.AreEqual(0, poorSession.OwnedRelicIds.Count);
            Assert.IsFalse(poor.MerchantRelic.Bought);

            RunShop rich = ShopWithRelic(relicId, price * 2, out RunSession richSession);

            Assert.IsTrue(rich.TryBuyRelic());
            Assert.IsFalse(rich.TryBuyRelic(), "연타 — 같은 유물 재구매 불가");
            Assert.AreEqual(price, richSession.Coins, "차감 1회");
            CollectionAssert.AreEqual(new[] { relicId }, richSession.OwnedRelicIds.ToArray());
            Assert.IsTrue(rich.MerchantRelic.Bought);
        }

        [Test]
        public void 방문_1_엽전_155에서는_출정_북만_살_수_있다()
        {
            foreach (string relicId in RelicIds)
            {
                RunShop shop = ShopWithRelic(relicId, 155, out RunSession session);

                bool bought = shop.TryBuyRelic();

                Assert.AreEqual(relicId == "RunRelic_Drum", bought, relicId);
                Assert.AreEqual(bought ? 45 : 155, session.Coins, relicId);
            }
        }

        [Test]
        public void 유물을_산_방문은_빈손_연속을_초기화한다()
        {
            RunDatabase db = RunShopKit.WithChance(100);
            RunSession session = RunShopKit.Funded(db, 1, 0);
            new RunShop(db, session).Close();
            Assert.AreEqual(1, session.ShopSkipStreak);

            session.AddCoins(500);
            RunShop second = new RunShop(db, session);
            Assert.IsTrue(second.TryBuyRelic());
            second.Close();

            Assert.AreEqual(0, session.ShopSkipStreak);
        }

        [Test]
        public void 산_유물은_다음_방문_판정에서_제외된다()
        {
            RunDatabase db = RunShopKit.WithChance(100);
            foreach (string relicId in RelicIds)
            {
                RunShop shop = ShopWithRelic(relicId, 1000, out RunSession session);
                shop.TryBuyRelic();
                shop.Close();

                for (int visit = 0; visit < 20; ++visit)
                {
                    RunShop next = new RunShop(db, session);
                    Assert.IsNotNull(next.MerchantRelic);
                    Assert.AreNotEqual(relicId, next.MerchantRelic.Relic.Id, "이미 산 유물은 다시 나오지 않음");
                    next.Close();
                }
            }
        }

        [Test]
        public void 유물을_사도_일반_칸_구매와_엽전이_서로_간섭하지_않는다()
        {
            RunShop shop = ShopWithRelic("RunRelic_Drum", 400, out RunSession session);
            int soulIndex = RunShopKit.IndexOf(shop, ERunShopKind.SoulShard);

            Assert.IsTrue(shop.TryBuyRelic());
            if (soulIndex >= 0)
            {
                Assert.IsTrue(shop.TryBuy(soulIndex, 0));
                Assert.AreEqual(240, session.Coins);
            }
            else
            {
                Assert.AreEqual(290, session.Coins);
            }
        }
    }
}

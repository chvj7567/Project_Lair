using System.Collections.Generic;
using System.Linq;
using Lair.Data;
using Lair.RunMode;
using NUnit.Framework;

namespace Lair.Tests.EditMode
{
    //# 런 상점 방문 — 진열·티어 구매·일반 구매·새로고침·엽전 공식·빈손 연속 (RB8·RB16 순수 로직분). 유물 상인은 RunRelicMerchantTests.
    public class RunShopTests
    {
        //# 유물 상인 확률 0 — 일반 칸 동작만 격리한다.
        private static RunDatabase Db => RunShopKit.WithChance(0);

        private static RunShopSlot SlotOf(RunShop shop, ERunShopKind kind)
        {
            int index = RunShopKit.IndexOf(shop, kind);
            Assert.GreaterOrEqual(index, 0, kind + " 칸이 진열에 없음");
            return shop.Items[index];
        }

        //# ---------- 엽전 공식·새로고침 비용 ----------

        [Test]
        public void 클리어_엽전은_90초_처치_남은_60초에_150이다()
        {
            Assert.AreEqual(150, RunShopRules.ClearReward(Db.Shop.Shop, 60f));
        }

        [Test]
        public void 클리어_엽전은_149초_처치_남은_1초에_120이다()
        {
            Assert.AreEqual(120, RunShopRules.ClearReward(Db.Shop.Shop, 1f));
        }

        [TestCase(9.99f, 120)]
        [TestCase(10f, 125)]
        [TestCase(59.9f, 145)]
        [TestCase(0f, 120)]
        [TestCase(-5f, 120)]
        [TestCase(150f, 195)]
        public void 클리어_엽전은_남은_10초마다_5씩_더하고_내림한다(float remaining, int expected)
        {
            Assert.AreEqual(expected, RunShopRules.ClearReward(Db.Shop.Shop, remaining));
        }

        [Test]
        public void 새로고침_비용은_30_50_70으로_20씩_오른다()
        {
            RunShopRow shop = Db.Shop.Shop;

            Assert.AreEqual(30, RunShopRules.RefreshCost(shop, 0));
            Assert.AreEqual(50, RunShopRules.RefreshCost(shop, 1));
            Assert.AreEqual(70, RunShopRules.RefreshCost(shop, 2));
        }

        //# ---------- 진열 ----------

        [Test]
        public void 일반_칸은_4칸이고_상품이_중복되지_않으며_TierUp은_최대_1칸이다()
        {
            for (int seed = 1; seed <= 300; ++seed)
            {
                RunShop shop = new RunShop(Db, RunShopKit.Funded(Db, seed, 0));

                Assert.AreEqual(4, shop.Items.Count, "seed " + seed);
                Assert.AreEqual(4, RunShopKit.ItemIds(shop).Distinct().Count(), "seed " + seed + " 중복 상품");
                Assert.LessOrEqual(shop.Items.Count(slot => slot.Item.Kind == ERunShopKind.TierUp), 1, "seed " + seed);
                Assert.IsNull(shop.MerchantRelic, "chance 0 이면 유물 칸 없음");
            }
        }

        [Test]
        public void 진열은_같은_시드와_방문이면_같고_시드가_다르면_달라진다()
        {
            List<string> distinct = new List<string>();
            for (int seed = 1; seed <= 60; ++seed)
            {
                RunShop a = new RunShop(Db, RunShopKit.Funded(Db, seed, 0));
                RunShop b = new RunShop(Db, RunShopKit.Funded(Db, seed, 0));

                CollectionAssert.AreEqual(RunShopKit.ItemIds(a), RunShopKit.ItemIds(b), "seed " + seed);
                for (int i = 0; i < a.Items.Count; ++i)
                {
                    Assert.AreEqual(a.Items[i].Price, b.Items[i].Price);
                    Assert.AreEqual(a.Items[i].Race, b.Items[i].Race);
                    Assert.AreEqual(a.Items[i].CardId, b.Items[i].CardId);
                }
                distinct.Add(string.Join(",", RunShopKit.ItemIds(a)));
            }
            Assert.Greater(distinct.Distinct().Count(), 5, "시드마다 진열이 달라야 함");
        }

        [Test]
        public void 단일_가격_상품은_기획서_가격으로_진열된다()
        {
            Dictionary<ERunShopKind, HashSet<int>> prices = new Dictionary<ERunShopKind, HashSet<int>>();
            for (int seed = 1; seed <= 300; ++seed)
            {
                foreach (RunShopSlot slot in new RunShop(Db, RunShopKit.Funded(Db, seed, 0)).Items)
                {
                    if (prices.ContainsKey(slot.Item.Kind) == false)
                    {
                        prices[slot.Item.Kind] = new HashSet<int>();
                    }
                    prices[slot.Item.Kind].Add(slot.Price);
                }
            }

            CollectionAssert.AreEquivalent(new[] { 220 }, prices[ERunShopKind.NestOutput]);
            CollectionAssert.AreEquivalent(new[] { 110 }, prices[ERunShopKind.NestHaste]);
            CollectionAssert.AreEquivalent(new[] { 90 }, prices[ERunShopKind.BoostCard]);
            CollectionAssert.AreEquivalent(new[] { 50 }, prices[ERunShopKind.SoulShard]);
            CollectionAssert.AreEquivalent(new[] { 40 }, prices[ERunShopKind.Reroll]);
            CollectionAssert.AreEquivalent(new[] { 150 }, prices[ERunShopKind.TierUp], "새 런은 전 몬스터 T0 이라 첫 티어 가격");
        }

        [Test]
        public void TierUp_대상은_출전_중_몬스터_셋에_거의_균등하다()
        {
            Dictionary<ERace, int> count = new Dictionary<ERace, int>();
            int total = 0;
            for (int seed = 1; seed <= 3000; ++seed)
            {
                RunShop shop = new RunShop(Db, RunShopKit.Funded(Db, RunShopKit.Scatter(seed), 0));
                int index = RunShopKit.IndexOf(shop, ERunShopKind.TierUp);
                if (index < 0)
                    continue;
                ERace race = shop.Items[index].Race.Value;
                count[race] = (count.ContainsKey(race) ? count[race] : 0) + 1;
                ++total;
            }

            CollectionAssert.AreEquivalent(RunSliceKit.Races, count.Keys.ToArray(), "출전하지 않은 몬스터는 대상이 아님");
            foreach (ERace race in RunSliceKit.Races)
            {
                Assert.AreEqual(1f / 3f, count[race] / (float)total, 0.04f, race + " 비율");
            }
        }

        [Test]
        public void 출전_몬스터가_모두_T3면_TierUp은_진열에서_빠진다()
        {
            for (int seed = 1; seed <= 300; ++seed)
            {
                RunSession session = RunShopKit.Funded(Db, seed, 0);
                foreach (ERace race in RunSliceKit.Races)
                {
                    session.AdvanceTier(race);
                    session.AdvanceTier(race);
                    session.AdvanceTier(race);
                }

                RunShop shop = new RunShop(Db, session);

                Assert.AreEqual(-1, RunShopKit.IndexOf(shop, ERunShopKind.TierUp), "seed " + seed);
                Assert.AreEqual(4, shop.Items.Count, "후보가 5종 남아 4칸은 그대로 채워짐");
            }
        }

        [Test]
        public void T3가_된_몬스터와_둥지_0곳_몬스터는_TierUp_대상이_아니다()
        {
            ERace[] nests = { ERace.Nox, ERace.Lemur, ERace.Lemur, ERace.Nox, ERace.Lemur, ERace.Nox };
            for (int seed = 1; seed <= 400; ++seed)
            {
                RunSession session = new RunSession(RunSliceKit.Races, nests, 3, 1, Db.Cards, seed);
                session.AdvanceTier(ERace.Nox);
                session.AdvanceTier(ERace.Nox);
                session.AdvanceTier(ERace.Nox);

                RunShop shop = new RunShop(Db, session);
                int index = RunShopKit.IndexOf(shop, ERunShopKind.TierUp);
                if (index < 0)
                    continue;

                Assert.AreEqual(ERace.Lemur, shop.Items[index].Race.Value, "T3 인 눅스·둥지 0곳인 헥시아는 제외 seed " + seed);
            }
        }

        [Test]
        public void TierUp_칸은_대상_몬스터의_다음_티어_가격과_강타_규칙을_싣는다()
        {
            for (int seed = 1; seed <= 300; ++seed)
            {
                RunSession session = RunShopKit.Funded(Db, seed, 0);
                session.AdvanceTier(ERace.Nox);
                session.AdvanceTier(ERace.Lemur);
                session.AdvanceTier(ERace.Lemur);
                RunShop shop = new RunShop(Db, session);
                int index = RunShopKit.IndexOf(shop, ERunShopKind.TierUp);
                if (index < 0)
                    continue;
                RunShopSlot slot = shop.Items[index];
                int[] expectedPrice = { 150, 260, 200 };
                int tierBefore = session.TierOf(slot.Race.Value);

                Assert.AreEqual(tierBefore + 1, slot.NextTier, "seed " + seed);
                Assert.AreEqual(expectedPrice[tierBefore], slot.Price, slot.Race + " T" + tierBefore + " -> T" + slot.NextTier);
                Db.Shop.TryGetStrike(slot.Race.Value, slot.NextTier, out RunStrikeRule expected);
                Assert.AreEqual(expected.Hits, slot.Strike.Hits);
                Assert.AreEqual(expected.ExtraRatio, slot.Strike.ExtraRatio, 1e-6f);
            }
        }

        [Test]
        public void 모든_둥지가_증원_한도면_NestOutput은_진열에서_빠진다()
        {
            for (int seed = 1; seed <= 200; ++seed)
            {
                RunSession session = RunShopKit.Funded(Db, seed, 0);
                for (int nest = 0; nest < 6; ++nest)
                {
                    session.AddNestOutput(nest, 1);
                }

                Assert.AreEqual(-1, RunShopKit.IndexOf(new RunShop(Db, session), ERunShopKind.NestOutput), "seed " + seed);
            }
        }

        //# ---------- 티어 구매 (RB16 ②③⑤⑥) ----------

        [Test]
        public void 티어_구매는_엽전을_150_차감하고_몬스터_티어를_1_올린다()
        {
            RunShop shop = RunShopKit.FindShopWith(Db, ERunShopKind.TierUp, null, 150, out RunSession session);
            int index = RunShopKit.IndexOf(shop, ERunShopKind.TierUp);
            ERace race = shop.Items[index].Race.Value;

            Assert.IsTrue(shop.TryBuyTier(index));

            Assert.AreEqual(0, session.Coins);
            Assert.AreEqual(1, session.TierOf(race));
            Assert.IsTrue(shop.Items[index].Bought);
            foreach (ERace other in RunSliceKit.Races.Where(r => r != race))
            {
                Assert.AreEqual(0, session.TierOf(other), "다른 몬스터는 불변");
            }
        }

        [Test]
        public void 티어_구매는_잔액_부족이면_거절되고_잔액과_티어가_그대로다()
        {
            RunShop shop = RunShopKit.FindShopWith(Db, ERunShopKind.TierUp, null, 149, out RunSession session);
            int index = RunShopKit.IndexOf(shop, ERunShopKind.TierUp);
            ERace race = shop.Items[index].Race.Value;

            Assert.IsFalse(shop.TryBuyTier(index));

            Assert.AreEqual(149, session.Coins);
            Assert.AreEqual(0, session.TierOf(race));
            Assert.IsFalse(shop.Items[index].Bought);
            Assert.AreEqual(0, session.ShopSkipStreak);
        }

        [Test]
        public void 티어_구매_연타는_엽전_차감_1회_티어_1단계만이다()
        {
            RunShop shop = RunShopKit.FindShopWith(Db, ERunShopKind.TierUp, null, 500, out RunSession session);
            int index = RunShopKit.IndexOf(shop, ERunShopKind.TierUp);
            ERace race = shop.Items[index].Race.Value;

            Assert.IsTrue(shop.TryBuyTier(index));
            Assert.IsFalse(shop.TryBuyTier(index));
            Assert.IsFalse(shop.TryBuyTier(index));

            Assert.AreEqual(350, session.Coins);
            Assert.AreEqual(1, session.TierOf(race));
        }

        [Test]
        public void 티어_구매는_건너뛰기_없이_진열된_다음_티어만_산다()
        {
            RunShop shop = RunShopKit.FindShopWith(Db, ERunShopKind.TierUp, null, 500, out RunSession session);
            int index = RunShopKit.IndexOf(shop, ERunShopKind.TierUp);
            ERace race = shop.Items[index].Race.Value;
            session.AdvanceTier(race);

            Assert.IsFalse(shop.TryBuyTier(index), "진열 후 티어가 바뀌면 낡은 칸은 거절");

            Assert.AreEqual(500, session.Coins);
            Assert.AreEqual(1, session.TierOf(race));
        }

        [Test]
        public void 같은_종_다음_방문에서_티어_가격은_260_그다음_200이다()
        {
            RunSession session = RunShopKit.Funded(Db, 1, 2000);
            session.AdvanceTier(ERace.Nox);
            session.AdvanceTier(ERace.Lemur);
            session.AdvanceTier(ERace.Lemur);
            session.AdvanceTier(ERace.Hexia);
            session.AdvanceTier(ERace.Hexia);
            session.AdvanceTier(ERace.Hexia);
            int bought = 0;

            for (int visit = 1; visit <= 60 && bought < 2; ++visit)
            {
                RunShop shop = new RunShop(Db, session);
                int index = RunShopKit.IndexOf(shop, ERunShopKind.TierUp);
                shop.Close();
                if (index < 0)
                    continue;
                RunShopSlot slot = shop.Items[index];
                Assert.AreNotEqual(ERace.Hexia, slot.Race.Value, "T3 몬스터는 대상 아님");
                Assert.AreEqual(slot.Race.Value == ERace.Nox ? 260 : 200, slot.Price);
                ++bought;
            }
            Assert.AreEqual(2, bought, "방문을 반복하면 TierUp 이 다시 진열됨");
        }

        [Test]
        public void T3_이후_티어_올리기는_거절되고_둥지_0곳이어도_티어는_보존된다()
        {
            RunSession session = RunShopKit.Funded(Db, 1, 0);
            Assert.IsTrue(session.AdvanceTier(ERace.Nox));
            Assert.IsTrue(session.AdvanceTier(ERace.Nox));
            Assert.IsTrue(session.AdvanceTier(ERace.Nox));
            Assert.IsFalse(session.AdvanceTier(ERace.Nox));
            Assert.AreEqual(3, session.TierOf(ERace.Nox));

            Assert.IsTrue(session.AdvanceTier(ERace.Phantas), "둥지가 한 곳도 없는 몬스터도 값은 보존");
            Assert.AreEqual(1, session.TierOf(ERace.Phantas));
        }

        [Test]
        public void 티어는_몬스터_단위라_둥지_티어와_카드_수와_ShopSkipStreak를_건드리지_않는다()
        {
            RunShop shop = RunShopKit.FindShopWith(Db, ERunShopKind.TierUp, null, 150, out RunSession session);
            int index = RunShopKit.IndexOf(shop, ERunShopKind.TierUp);
            ERace race = shop.Items[index].Race.Value;
            int cardsBefore = session.CardCountOf(race);

            shop.TryBuyTier(index);
            shop.Close();

            CollectionAssert.AreEqual(new[] { 0, 0, 0, 0, 0, 0 }, session.NestTiers.ToArray(), "둥지별 티어는 계속 0");
            Assert.AreEqual(cardsBefore, session.CardCountOf(race), "티어는 보유 카드 수에 세지 않음");
            Assert.AreEqual(0, session.Picks.Count);
            Assert.AreEqual(0, session.ShopSkipStreak, "티어 구매 1건도 구매다");
        }

        [Test]
        public void TryBuy는_TierUp_칸에_쓸_수_없다()
        {
            RunShop shop = RunShopKit.FindShopWith(Db, ERunShopKind.TierUp, null, 500, out RunSession session);
            int index = RunShopKit.IndexOf(shop, ERunShopKind.TierUp);

            Assert.IsFalse(shop.TryBuy(index, 0));

            Assert.AreEqual(500, session.Coins);
        }

        [Test]
        public void TryBuyTier는_TierUp이_아닌_칸과_범위_밖_인덱스에_거절한다()
        {
            RunShop shop = RunShopKit.FindShopWith(Db, ERunShopKind.SoulShard, null, 500, out RunSession session);
            int index = RunShopKit.IndexOf(shop, ERunShopKind.SoulShard);

            Assert.IsFalse(shop.TryBuyTier(index));
            Assert.IsFalse(shop.TryBuyTier(-1));
            Assert.IsFalse(shop.TryBuyTier(99));

            Assert.AreEqual(500, session.Coins);
        }

        //# ---------- 일반 상품 구매 (RB8) ----------

        [Test]
        public void 영혼_조각은_50엽전에_조각_1을_주고_칸은_1회만_산다()
        {
            RunShop shop = RunShopKit.FindShopWith(Db, ERunShopKind.SoulShard, null, 120, out RunSession session);
            int index = RunShopKit.IndexOf(shop, ERunShopKind.SoulShard);
            int shardsBefore = session.SoulShards;

            Assert.IsTrue(shop.TryBuy(index, 0));
            Assert.IsFalse(shop.TryBuy(index, 0), "같은 칸 재구매 불가");

            Assert.AreEqual(70, session.Coins);
            Assert.AreEqual(shardsBefore + 1, session.SoulShards);
            Assert.IsTrue(shop.Items[index].Bought);
        }

        [Test]
        public void 다시_뽑기권은_40엽전에_1장을_준다()
        {
            RunShop shop = RunShopKit.FindShopWith(Db, ERunShopKind.Reroll, null, 40, out RunSession session);
            int index = RunShopKit.IndexOf(shop, ERunShopKind.Reroll);

            Assert.IsTrue(shop.TryBuy(index, 0));

            Assert.AreEqual(0, session.Coins);
            Assert.AreEqual(1, session.Rerolls);
        }

        [Test]
        public void 엽전이_1_부족하면_구매가_거절되고_음수_잔액이_없다()
        {
            RunShop shop = RunShopKit.FindShopWith(Db, ERunShopKind.SoulShard, null, 49, out RunSession session);
            int index = RunShopKit.IndexOf(shop, ERunShopKind.SoulShard);
            int shardsBefore = session.SoulShards;

            Assert.IsFalse(shop.TryBuy(index, 0));

            Assert.AreEqual(49, session.Coins);
            Assert.AreEqual(shardsBefore, session.SoulShards);
            Assert.IsFalse(shop.Items[index].Bought);
        }

        [Test]
        public void 강화_카드는_90엽전에_진열된_몬스터의_카드를_중립_등급으로_얻는다()
        {
            RunShop shop = RunShopKit.FindShopWith(Db, ERunShopKind.BoostCard, null, 90, out RunSession session);
            int index = RunShopKit.IndexOf(shop, ERunShopKind.BoostCard);
            RunShopSlot slot = shop.Items[index];

            Assert.IsTrue(shop.TryBuy(index, 0));

            Assert.AreEqual(0, session.Coins);
            Assert.AreEqual(1, session.Picks.Count);
            Assert.AreEqual(slot.CardId, session.Picks[0].CardId);
            Assert.AreEqual(slot.Race, session.Picks[0].Race);
            Assert.AreEqual(Db.Slot.neutralGrade, session.Picks[0].Grade);
            CollectionAssert.Contains(RunSliceKit.Races, slot.Race.Value);
        }

        [Test]
        public void 둥지_증원은_둥지당_1회_한도이고_다른_둥지는_살_수_있다()
        {
            RunShop shop = RunShopKit.FindShopWith(Db, ERunShopKind.NestOutput, s => s.AddNestOutput(0, 1), 1000, out RunSession session);
            int index = RunShopKit.IndexOf(shop, ERunShopKind.NestOutput);

            Assert.IsFalse(shop.TryBuy(index, 0), "한도에 찬 둥지는 거절");
            Assert.AreEqual(1000, session.Coins);
            Assert.IsTrue(shop.TryBuy(index, 1));

            Assert.AreEqual(780, session.Coins);
            CollectionAssert.AreEqual(new[] { 1, 1, 0, 0, 0, 0 }, session.NestOutputBonus.ToArray());
        }

        [Test]
        public void 둥지_가속은_둥지당_2회_한도다()
        {
            RunShop shop = RunShopKit.FindShopWith(Db, ERunShopKind.NestHaste, s => s.AddNestHaste(0), 1000, out RunSession session);
            int index = RunShopKit.IndexOf(shop, ERunShopKind.NestHaste);

            Assert.IsTrue(shop.TryBuy(index, 0), "1회 산 둥지는 한 번 더 살 수 있다");
            Assert.AreEqual(2, session.NestHasteCount[0]);
            Assert.AreEqual(890, session.Coins);

            //# 다음 방문에 한도를 채운 둥지 0 은 거절, 둥지 1 은 허용.
            shop.Close();
            RunShop next = null;
            for (int visit = 1; visit <= 80 && next == null; ++visit)
            {
                RunShop candidate = new RunShop(Db, session);
                if (RunShopKit.IndexOf(candidate, ERunShopKind.NestHaste) >= 0)
                {
                    next = candidate;
                }
                else
                {
                    candidate.Close();
                }
            }
            Assert.IsNotNull(next, "가속 칸이 다시 진열됨");
            int nextIndex = RunShopKit.IndexOf(next, ERunShopKind.NestHaste);
            Assert.IsFalse(next.TryBuy(nextIndex, 0));
            Assert.AreEqual(890, session.Coins);
            Assert.IsTrue(next.TryBuy(nextIndex, 1));
            Assert.AreEqual(1, session.NestHasteCount[1]);
        }

        [TestCase(-1)]
        [TestCase(6)]
        [TestCase(99)]
        public void 증원과_가속은_범위_밖_둥지_번호를_거절한다(int nestIndex)
        {
            RunShop shop = RunShopKit.FindShopWith(Db, ERunShopKind.NestOutput, null, 1000, out RunSession session);
            int index = RunShopKit.IndexOf(shop, ERunShopKind.NestOutput);

            Assert.IsFalse(shop.TryBuy(index, nestIndex));

            Assert.AreEqual(1000, session.Coins);
            CollectionAssert.AreEqual(new[] { 0, 0, 0, 0, 0, 0 }, session.NestOutputBonus.ToArray());
        }

        [Test]
        public void 범위_밖_칸_번호는_구매가_거절된다()
        {
            RunShop shop = RunShopKit.FindShopWith(Db, ERunShopKind.SoulShard, null, 500, out RunSession session);

            Assert.IsFalse(shop.TryBuy(-1, 0));
            Assert.IsFalse(shop.TryBuy(4, 0));
            Assert.AreEqual(500, session.Coins);
        }

        //# ---------- 새로고침 ----------

        [Test]
        public void 새로고침_비용은_30_50_70으로_오르고_그만큼_차감된다()
        {
            RunSession session = RunShopKit.Funded(Db, 1, 1000);
            RunShop shop = new RunShop(Db, session);

            Assert.AreEqual(30, shop.RefreshCost);
            Assert.IsTrue(shop.TryRefresh());
            Assert.AreEqual(970, session.Coins);
            Assert.AreEqual(50, shop.RefreshCost);
            Assert.IsTrue(shop.TryRefresh());
            Assert.AreEqual(920, session.Coins);
            Assert.AreEqual(70, shop.RefreshCost);
            Assert.IsTrue(shop.TryRefresh());
            Assert.AreEqual(850, session.Coins);
            Assert.AreEqual(90, shop.RefreshCost, "그 뒤로도 20 씩 오른다");
        }

        [Test]
        public void 새로고침_잔액_부족은_거절되고_비용과_진열이_그대로다()
        {
            RunSession session = RunShopKit.Funded(Db, 1, 29);
            RunShop shop = new RunShop(Db, session);
            string[] before = RunShopKit.ItemIds(shop);

            Assert.IsFalse(shop.TryRefresh());

            Assert.AreEqual(29, session.Coins);
            Assert.AreEqual(30, shop.RefreshCost);
            CollectionAssert.AreEqual(before, RunShopKit.ItemIds(shop));
        }

        [Test]
        public void 새로고침_비용은_다음_방문에서_30으로_초기화된다()
        {
            RunSession session = RunShopKit.Funded(Db, 1, 1000);
            RunShop first = new RunShop(Db, session);
            first.TryRefresh();
            first.TryRefresh();
            Assert.AreEqual(70, first.RefreshCost);
            first.Close();

            RunShop second = new RunShop(Db, session);

            Assert.AreEqual(2, session.ShopVisitCount);
            Assert.AreEqual(30, second.RefreshCost);
        }

        [Test]
        public void 새로고침해도_4칸_중복_없음_TierUp_최대_1칸_규칙이_유지된다()
        {
            RunSession session = RunShopKit.Funded(Db, 7, 100000);
            RunShop shop = new RunShop(Db, session);

            for (int i = 0; i < 60; ++i)
            {
                Assert.IsTrue(shop.TryRefresh());

                Assert.AreEqual(4, shop.Items.Count);
                Assert.AreEqual(4, RunShopKit.ItemIds(shop).Distinct().Count());
                Assert.LessOrEqual(shop.Items.Count(slot => slot.Item.Kind == ERunShopKind.TierUp), 1);
                Assert.IsTrue(shop.Items.All(slot => slot.Bought == false), "새로고침은 새 진열(품절 없음)");
            }
        }

        [Test]
        public void 새로고침_결과는_같은_시드에서_같고_새로고침_전과는_달라질_수_있다()
        {
            int changed = 0;
            for (int seed = 1; seed <= 40; ++seed)
            {
                RunShop a = new RunShop(Db, RunShopKit.Funded(Db, seed, 100));
                RunShop b = new RunShop(Db, RunShopKit.Funded(Db, seed, 100));
                string[] before = RunShopKit.ItemIds(a);
                a.TryRefresh();
                b.TryRefresh();

                CollectionAssert.AreEqual(RunShopKit.ItemIds(a), RunShopKit.ItemIds(b), "seed " + seed);
                if (before.SequenceEqual(RunShopKit.ItemIds(a)) == false)
                {
                    ++changed;
                }
            }
            Assert.Greater(changed, 20, "새로고침으로 진열이 실제로 다시 뽑힘");
        }

        //# ---------- 방문·빈손 연속 ----------

        [Test]
        public void 구매_없이_닫은_방문이_이어지면_빈손_연속이_늘고_구매_1건이면_초기화된다()
        {
            RunSession session = RunShopKit.Funded(Db, 1, 50);
            session.CloseShopVisit(false);
            Assert.AreEqual(0, session.ShopSkipStreak, "열린 방문이 없는 CloseShopVisit 은 무시");

            new RunShop(Db, session).Close();
            Assert.AreEqual(1, session.ShopSkipStreak);

            new RunShop(Db, session).Close();
            Assert.AreEqual(2, session.ShopSkipStreak);

            RunShop buyer = RunShopKit.FindShopWith(Db, ERunShopKind.SoulShard, null, 50, out RunSession buyerSession);
            buyer.TryBuy(RunShopKit.IndexOf(buyer, ERunShopKind.SoulShard), 0);
            buyer.Close();
            Assert.AreEqual(0, buyerSession.ShopSkipStreak);
        }

        [Test]
        public void 새로고침만_한_방문은_빈손으로_센다()
        {
            RunSession session = RunShopKit.Funded(Db, 1, 500);
            RunShop shop = new RunShop(Db, session);
            shop.TryRefresh();
            shop.TryRefresh();

            shop.Close();

            Assert.AreEqual(1, session.ShopSkipStreak);
        }

        [Test]
        public void 중간에_구매한_방문은_연속을_끊는다()
        {
            RunSession session = RunShopKit.Funded(Db, 1, 0);
            new RunShop(Db, session).Close();
            new RunShop(Db, session).Close();
            Assert.AreEqual(2, session.ShopSkipStreak);

            session.AddCoins(1000);
            RunShop buyer = null;
            for (int visit = 1; visit <= 60 && buyer == null; ++visit)
            {
                RunShop candidate = new RunShop(Db, session);
                if (RunShopKit.IndexOf(candidate, ERunShopKind.SoulShard) >= 0)
                {
                    buyer = candidate;
                }
                else
                {
                    candidate.Close();
                }
            }
            Assert.IsNotNull(buyer);
            Assert.IsTrue(buyer.TryBuy(RunShopKit.IndexOf(buyer, ERunShopKind.SoulShard), 0));
            buyer.Close();

            Assert.AreEqual(0, session.ShopSkipStreak);
        }

        [Test]
        public void Close를_여러_번_불러도_한_번만_반영되고_닫힌_뒤에는_구매가_거절된다()
        {
            RunShop shop = RunShopKit.FindShopWith(Db, ERunShopKind.SoulShard, null, 500, out RunSession session);
            int index = RunShopKit.IndexOf(shop, ERunShopKind.SoulShard);

            shop.Close();
            shop.Close();
            shop.Close();

            Assert.AreEqual(1, session.ShopSkipStreak);
            Assert.IsFalse(shop.TryBuy(index, 0));
            Assert.AreEqual(500, session.Coins);
        }

        [Test]
        public void 방문_번호는_열릴_때마다_늘고_닫기_전_재진입은_같은_방문이다()
        {
            RunSession session = RunShopKit.Funded(Db, 5, 0);

            RunShop first = new RunShop(Db, session);
            RunShop reentry = new RunShop(Db, session);

            Assert.AreEqual(1, session.ShopVisitCount, "닫기 전 재진입은 새 방문이 아님");
            CollectionAssert.AreEqual(RunShopKit.ItemIds(first), RunShopKit.ItemIds(reentry), "같은 방문·새로고침 0회면 같은 진열");

            first.Close();
            new RunShop(Db, session);
            Assert.AreEqual(2, session.ShopVisitCount);
        }

        //# ---------- RunSession 상점 상태 ----------

        [Test]
        public void TrySpendCoins는_부족하거나_음수면_변경_없이_거절한다()
        {
            RunSession session = RunShopKit.Funded(Db, 1, 100);

            Assert.IsFalse(session.TrySpendCoins(101));
            Assert.IsFalse(session.TrySpendCoins(-1));
            Assert.AreEqual(100, session.Coins);
            Assert.IsTrue(session.TrySpendCoins(100));
            Assert.AreEqual(0, session.Coins);
            Assert.IsTrue(session.TrySpendCoins(0), "0 엽전 차감은 성공");
        }

        [Test]
        public void AddCoins는_0과_음수를_무시한다()
        {
            RunSession session = RunShopKit.Funded(Db, 1, 10);

            session.AddCoins(0);
            session.AddCoins(-5);

            Assert.AreEqual(10, session.Coins);
        }

        [Test]
        public void 유물_상인_판정_기록은_방문마다_1회만_받고_0_이하_방문은_거절한다()
        {
            RunSession session = RunShopKit.Funded(Db, 1, 0);

            Assert.IsNull(session.MerchantRollOf(1));
            Assert.IsTrue(session.RecordMerchantRoll(1, true, "RunRelic_Drum"));
            Assert.IsFalse(session.RecordMerchantRoll(1, false, null), "재판정(덮어쓰기) 거절");
            Assert.IsFalse(session.RecordMerchantRoll(0, true, "x"));
            Assert.IsFalse(session.RecordMerchantRoll(-1, true, "x"));

            RunMerchantRoll roll = session.MerchantRollOf(1).Value;
            Assert.IsTrue(roll.Appeared);
            Assert.AreEqual("RunRelic_Drum", roll.RelicId);
        }

        [Test]
        public void AddRelic은_중복과_빈_id를_무시한다()
        {
            RunSession session = RunShopKit.Funded(Db, 1, 0);

            session.AddRelic("RunRelic_Drum");
            session.AddRelic("RunRelic_Drum");
            session.AddRelic(null);
            session.AddRelic("");

            CollectionAssert.AreEqual(new[] { "RunRelic_Drum" }, session.OwnedRelicIds.ToArray());
        }
    }
}

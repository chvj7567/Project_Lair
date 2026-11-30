using System.Collections.Generic;
using System.Linq;
using Lair.Data;
using Lair.RunMode;
using NUnit.Framework;

namespace Lair.Tests.EditMode
{
    //# 2B 영입·합류 보정·합류 보장·종류 보너스·독 효과 검증 (run-roguelike-build §5.4·§5.5, 게이트 RB15 의 최소 정상 + 엣지). 본격 스위트는 test-engineer.
    public class RunRecruitTests
    {
        private RunDatabase _db;

        [OneTimeSetUp]
        public void 출하_런_데이터를_한_번_로드한다()
        {
            _db = RunShopKit.BuildRawShipped();
        }

        private RunSession Funded(int seed, int coins)
        {
            RunSession session = RunSliceKit.Session(_db, seed);
            session.AddCoins(coins);
            return session;
        }

        //# 슬라이스 기본 세션(망령·사신·저주술사)의 몬스터마다 "Boost_Hp" 를 rounds 장씩 획득시킨다.
        private static void PickEach(RunSession session, int rounds)
        {
            for (int i = 0; i < rounds; ++i)
            {
                RunSliceKit.PickBoostForEach(session);
            }
        }

        //# ---------- 영입 칸 ----------

        [Test]
        public void 영입_칸은_서로_다른_몬스터_2칸이고_가격은_80이다()
        {
            for (int seed = 1; seed <= 200; ++seed)
            {
                RunShop shop = new RunShop(_db, Funded(seed, 0));

                Assert.AreEqual(2, shop.Recruits.Count, "seed " + seed);
                Assert.AreNotEqual(shop.Recruits[0].Race, shop.Recruits[1].Race, "seed " + seed);
                Assert.IsTrue(shop.Recruits.All(r => r.Price == 80), "seed " + seed);
                Assert.AreEqual(2, shop.Items.Count, "일반 칸은 2칸");
            }
        }

        [Test]
        public void 출전하지_않은_몬스터가_출전_중인_몬스터보다_3대1로_자주_진열된다()
        {
            int fresh = 0;
            int total = 0;
            for (int seed = 1; seed <= 3000; ++seed)
            {
                RunShop shop = new RunShop(_db, Funded(RunShopKit.Scatter(seed), 0));
                RunRecruitSlot first = shop.Recruits[0];
                ++total;
                if (RunSliceKit.NewRaces.Contains(first.Race))
                {
                    ++fresh;
                }
            }

            //# 첫 칸 = 새 몬스터 3종(가중치 3) vs 출전 3종(가중치 1) → 9/12.
            Assert.AreEqual(0.75f, fresh / (float)total, 0.04f);
        }

        [Test]
        public void 영입하면_고른_둥지의_몬스터가_바뀌고_엽전이_한_번_차감되며_다시_살_수_없다()
        {
            RunSession session = Funded(1, 200);
            RunShop shop = new RunShop(_db, session);
            RunRecruitSlot slot = shop.Recruits[0];
            int nest = session.NestRace.ToList().FindIndex(r => r != slot.Race);

            Assert.IsTrue(shop.TryRecruit(0, nest));

            Assert.AreEqual(slot.Race, session.NestRace[nest]);
            Assert.AreEqual(120, session.Coins);
            Assert.IsTrue(slot.Bought);
            Assert.IsFalse(shop.TryRecruit(0, nest), "연타·재구매 거절");
            Assert.AreEqual(120, session.Coins);
        }

        [Test]
        public void 이미_그_몬스터인_둥지와_엽전_부족은_거절되고_상태가_변하지_않는다()
        {
            RunSession poor = Funded(1, 79);
            RunShop poorShop = new RunShop(_db, poor);
            ERace[] before = poor.NestRace.ToArray();

            Assert.IsFalse(poorShop.TryRecruit(0, 0), "엽전 79");
            CollectionAssert.AreEqual(before, poor.NestRace.ToArray());
            Assert.AreEqual(79, poor.Coins);

            RunSession rich = Funded(1, 200);
            RunShop richShop = new RunShop(_db, rich);
            int same = rich.NestRace.ToList().FindIndex(r => r == richShop.Recruits[0].Race);
            if (same >= 0)
            {
                Assert.IsFalse(richShop.CanRecruit(0, same));
                Assert.IsFalse(richShop.TryRecruit(0, same));
                Assert.AreEqual(200, rich.Coins);
            }
        }

        [Test]
        public void 영입은_증원_가속을_둥지에_남기고_구매_1건으로_빈손_연속을_끊는다()
        {
            RunSession session = Funded(1, 300);
            session.AddNestOutput(0, 1);
            session.AddNestHaste(0);
            RunShop shop = new RunShop(_db, session);
            int slot = shop.Recruits.ToList().FindIndex(r => r.Race != session.NestRace[0]);
            ERace race = shop.Recruits[slot].Race;

            Assert.IsTrue(shop.TryRecruit(slot, 0));
            shop.Close();

            Assert.AreEqual(race, session.NestRace[0]);
            Assert.AreEqual(1, session.NestOutputBonus[0]);
            Assert.AreEqual(1, session.NestHasteCount[0]);
            Assert.AreEqual(0, session.ShopSkipStreak);
        }

        [Test]
        public void 둥지를_모두_차지한_몬스터는_영입_후보가_아니다()
        {
            ERace[] all = { ERace.Lemur, ERace.Lemur, ERace.Lemur, ERace.Lemur, ERace.Lemur, ERace.Lemur };
            RunSession session = new RunSession(RunSliceKit.Races, all, 3, 1, _db.Cards, 1);
            session.AddCoins(100);

            RunShop shop = new RunShop(_db, session);

            Assert.AreEqual(2, shop.Recruits.Count);
            Assert.IsTrue(shop.Recruits.All(r => r.Race != ERace.Lemur));
        }

        //# ---------- 합류 보정·보장 ----------

        [Test]
        public void 처음_합류하는_몬스터는_출전_몬스터_보유_카드_평균_내림만큼_보정을_받고_재합류에는_더하지_않는다()
        {
            RunSession session = RunSliceKit.Session(_db);
            PickEach(session, 2);

            Assert.IsTrue(session.RecruitNest(0, ERace.Ignis));
            Assert.AreEqual(2, session.CardCountOf(ERace.Ignis), "카드 2장 x 3종 → 평균 2");
            Assert.AreEqual(0, session.PickCountOf("Boost_Hp", ERace.Ignis), "실제 획득 수는 보정이 아님");
            Assert.AreEqual(4, session.ActiveRaceCount);

            //# 사신(Nox)의 마지막 둥지까지 영입으로 덮어 0곳으로 만든 뒤 다시 영입한다.
            Assert.IsTrue(session.RecruitNest(3, ERace.Miar));
            Assert.AreEqual(0, session.NestCountOf(ERace.Nox));
            int ignisBefore = session.CardCountOf(ERace.Ignis);
            Assert.IsTrue(session.RecruitNest(3, ERace.Nox));

            Assert.AreEqual(2, session.CardCountOf(ERace.Nox), "카드·성장은 보존되고 재합류에는 보정이 더해지지 않는다");
            Assert.AreEqual(ignisBefore, session.CardCountOf(ERace.Ignis));
            CollectionAssert.AreEqual(new[] { ERace.Ignis, ERace.Miar }, session.PendingJoinRaces.ToArray());
        }

        [Test]
        public void 카드가_없을_때의_합류_보정은_하한_1이다()
        {
            RunSession session = RunSliceKit.Session(_db);

            session.RecruitNest(0, ERace.Phantas);

            Assert.AreEqual(1, session.CardCountOf(ERace.Phantas));
            Assert.AreEqual(1, RunGrowth.JoinCards(new int[0], 1));
            Assert.AreEqual(2, RunGrowth.JoinCards(new[] { 3, 2, 2 }, 1), "7/3 내림");
        }

        [Test]
        public void 합류_보장은_첫_제시의_첫_칸부터_영입_순서대로_그_몬스터의_강화_변신_카드로_채운다()
        {
            for (int seed = 1; seed <= 300; ++seed)
            {
                RunSession session = RunSliceKit.Session(_db, seed);
                PickEach(session, 1);
                session.RecruitNest(0, ERace.Ignis);
                session.RecruitNest(3, ERace.Miar);

                foreach (int reroll in new[] { 0, 1 })
                {
                    List<RunCardChoice> choices = RunCardOffer.Draw(_db, session, 0, reroll);

                    Assert.AreEqual(3, choices.Count);
                    Assert.AreEqual(ERace.Ignis, choices[0].Race, "seed " + seed);
                    Assert.AreEqual(ERace.Miar, choices[1].Race, "seed " + seed);
                    Assert.IsTrue(choices.Take(2).All(c => c.Card.Category == ERunCardCategory.Boost || c.Card.Category == ERunCardCategory.Evolve));
                    Assert.AreEqual(3, RunSliceKit.Keys(choices).Distinct().Count());
                }
            }
        }

        [Test]
        public void 보장은_첫_제시에만_걸리고_소멸_뒤에는_첫_칸이_고정되지_않는다()
        {
            bool alwaysIgnisAtSecond = true;
            bool alwaysIgnisAfterConsume = true;
            for (int seed = 1; seed <= 100; ++seed)
            {
                RunSession session = RunSliceKit.Session(_db, seed);
                PickEach(session, 1);
                session.RecruitNest(0, ERace.Ignis);
                alwaysIgnisAtSecond &= RunCardOffer.Draw(_db, session, 1, 0)[0].Race == ERace.Ignis;

                session.ConsumeJoinGuarantees();

                Assert.IsEmpty(session.PendingJoinRaces);
                alwaysIgnisAfterConsume &= RunCardOffer.Draw(_db, session, 0, 0)[0].Race == ERace.Ignis;
            }

            Assert.IsFalse(alwaysIgnisAtSecond, "합류 보장은 첫 제시(offerIndex 0)에만 걸린다");
            Assert.IsFalse(alwaysIgnisAfterConsume, "소멸 뒤에는 첫 칸이 고정되지 않는다");
        }

        //# ---------- 종류 보너스 ----------

        [TestCase(2, 1f)]
        [TestCase(3, 1f)]
        [TestCase(4, 1.12f)]
        [TestCase(5, 1.22f)]
        [TestCase(6, 1.35f)]
        public void 종류_보너스_배율은_3종_이하_1_4종_1_12_5종_1_22_6종_1_35다(int count, float expected)
        {
            RunTeamBonus bonus = RunSpeciesBonusRules.Resolve(_db, count);

            Assert.AreEqual(expected, bonus.HpMul, 1e-5f);
            Assert.AreEqual(expected, bonus.PowerMul, 1e-5f);
        }

        [TestCase(2, 4, 1.12f)]
        [TestCase(3, 4, 1.12f)]
        [TestCase(4, 5, 1.22f)]
        [TestCase(5, 6, 1.35f)]
        public void 상점_띠용_다음_보너스는_현재보다_큰_가장_작은_종류_수다(int count, int nextCount, float nextMul)
        {
            RunSpeciesBonusRow next = RunSpeciesBonusRules.Next(_db, count);

            Assert.AreEqual(nextCount, next.speciesCount);
            Assert.AreEqual(nextMul, next.hpMul, 1e-5f);
        }

        [Test]
        public void 여섯종이면_다음_보너스가_없다()
        {
            Assert.IsNull(RunSpeciesBonusRules.Next(_db, 6));
        }

        //# ---------- 로드 검증 ----------

        [Test]
        public void 독_효과는_역병귀_대상_줄에만_쓸_수_있다()
        {
            RunTestData data = RunTestData.Shipped();
            data.Cards.Ops.First(r => r.cardId == "Evolve_WraithSplit" && r.opIndex == 0).op = "PoisonDamageMul";

            ChapterDataException e = Assert.Throws<ChapterDataException>(() => data.Build());

            StringAssert.Contains("PoisonDamageMul", e.Message);
            StringAssert.Contains("Miar", e.Message);
        }

        [Test]
        public void 독_중첩_상한은_양의_정수여야_한다()
        {
            RunTestData data = RunTestData.Shipped();
            data.Cards.Ops.First(r => r.cardId == "Evolve_PlagueBloat" && r.op == "PoisonStackAdd").value = 1.5f;

            ChapterDataException e = Assert.Throws<ChapterDataException>(() => data.Build());

            StringAssert.Contains("PoisonStackAdd", e.Message);
        }

        [Test]
        public void 종류_보너스_행은_시작_선택_수_이하이거나_중복이거나_배율이_1_미만이면_예외다()
        {
            RunTestData belowStart = RunTestData.Shipped();
            belowStart.SpeciesBonus[0].speciesCount = 3;
            RunTestData weak = RunTestData.Shipped();
            weak.SpeciesBonus[0].hpMul = 0.9f;

            StringAssert.Contains("RunSpeciesBonus.json", Assert.Throws<ChapterDataException>(() => belowStart.Build()).Message);
            StringAssert.Contains("RunSpeciesBonus.json", Assert.Throws<ChapterDataException>(() => weak.Build()).Message);
        }

        [Test]
        public void 출하_종류_보너스와_합류_설정은_기획서_값이다()
        {
            Assert.AreEqual(1, _db.Config.joinCardsMin);
            Assert.AreEqual(1, _db.Config.joinGuaranteeCount);
            CollectionAssert.AreEqual(new[] { 4, 5, 6 }, _db.SpeciesBonuses.Select(r => r.speciesCount).ToArray());
            CollectionAssert.AreEqual(new[] { 1.12f, 1.22f, 1.35f }, _db.SpeciesBonuses.Select(r => r.hpMul).ToArray());
            CollectionAssert.AreEqual(new[] { 1.12f, 1.22f, 1.35f }, _db.SpeciesBonuses.Select(r => r.powerMul).ToArray());
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using Lair.Data;
using Lair.RunMode;
using NUnit.Framework;

namespace Lair.Tests.EditMode
{
    //# 제시 규칙 대량 검증 (run-roguelike-build §4.5, 게이트 RB2~RB5 의 3종 범위). 자격 기대값은 기획서 §4.1 을 손으로 옮긴 독립 판정.
    public class RunCardOfferTests
    {
        private RunDatabase _db;

        [OneTimeSetUp]
        public void 출하_런_데이터를_한_번_로드한다()
        {
            _db = RunTestKit.ShippedDb();
        }

        private int OwnedCards(RunSession session, ERace race)
        {
            return session.Picks.Count(p => p.Race == race || (p.Race == null && _db.Cards.GetCard(p.CardId).Races.Contains(race)));
        }

        //# 자격 위반 사유. 정상이면 null.
        private string Violation(RunCardChoice choice, RunSession session)
        {
            RunCard card = choice.Card;
            if (card.Category == ERunCardCategory.Filler)
                return choice.Race.HasValue ? "채움에 대상" : null;

            List<ERace> targets = choice.Race.HasValue ? new List<ERace> { choice.Race.Value } : card.Races;
            if (targets.Count != (card.Category == ERunCardCategory.Combo ? 2 : 1))
                return "대상 수";
            if (card.Target == ERunTarget.Species && choice.Race.HasValue && card.Races.Contains(choice.Race.Value) == false)
                return "대상이 아닌 몬스터";
            int minCards = card.Category == ERunCardCategory.Boost ? 0 : card.Category == ERunCardCategory.Evolve ? 1 : 2;
            foreach (ERace race in targets)
            {
                if (session.SelectedRaces.Contains(race) == false || session.NestRace.Contains(race) == false)
                    return "비출전 " + race;
                if (OwnedCards(session, race) < minCards)
                    return "보유 카드 부족 " + race;
            }
            int maxStack = card.Category == ERunCardCategory.Boost ? 3 : 1;
            if (session.Picks.Count(p => p.CardId == card.Id && p.Race == choice.Race) >= maxStack)
                return "중복 상한";
            if (card.Category == ERunCardCategory.Evolve
                && session.Picks.Any(p => p.Race == choice.Race && _db.Cards.GetCard(p.CardId).Category == ERunCardCategory.Evolve))
                return "두 번째 변신 갈래";
            return null;
        }

        [Test]
        public void RB2_RB3_무작위_10000런_9제시에서_자격_없는_카드와_중복이_없고_항상_3장이다()
        {
            List<List<ERace>> orders = RunTestKit.Permutations(RunSliceKit.Races);
            Random master = new Random(20261128);
            List<string> failures = new List<string>();
            for (int run = 0; run < 10000 && failures.Count < 10; ++run)
            {
                List<ERace> order = orders[run % orders.Count];
                ERace[] nests = RunTestKit.ExpectedNests(order).Select(n => n.Value).ToArray();
                RunSession session = new RunSession(order, nests, 3, 1, _db.Cards, master.Next(1, int.MaxValue));
                for (int offer = 0; offer < 9; ++offer)
                {
                    if (offer > 0 && offer % 3 == 0)
                    {
                        session.AdvanceStage();
                    }
                    List<RunCardChoice> choices = RunCardOffer.Draw(_db, session, offer % 3, 0);
                    if (choices.Count != 3 || RunSliceKit.Keys(choices).Distinct().Count() != 3)
                    {
                        failures.Add($"run {run} offer {offer}: {string.Join(",", RunSliceKit.Keys(choices))}");
                        break;
                    }
                    foreach (RunCardChoice choice in choices)
                    {
                        string violation = Violation(choice, session);
                        if (violation != null)
                        {
                            failures.Add($"run {run} offer {offer}: {choice.Card.Id}/{choice.Race} {violation}");
                        }
                    }
                    RunCardChoice picked = choices[master.Next(3)];
                    session.RecordPick(picked.Card.Id, picked.Race, 4);
                    session.CountOffer();
                    if (choices.Any(c => c.Card.Category == ERunCardCategory.Evolve))
                    {
                        session.MarkEvolveOffered();
                    }
                }
            }
            Assert.IsEmpty(failures, string.Join("\n", failures));
        }

        [Test]
        public void RB2_어떤_시작_순서도_조합_카드가_하나_이상_존재한다()
        {
            foreach (List<ERace> order in RunTestKit.KPermutations(_db.Races, _db.Config.pickCount))
            {
                Assert.IsTrue(_db.Cards.Cards.Any(c => c.Category == ERunCardCategory.Combo && c.Races.All(order.Contains)), string.Join(",", order));
            }
        }

        [Test]
        public void 둥지가_0곳인_몬스터의_카드는_조합까지_나오지_않는다()
        {
            ERace[] nests = { ERace.Nox, ERace.Lemur, ERace.Lemur, ERace.Nox, ERace.Nox, ERace.Lemur };
            for (int seed = 1; seed <= 1000; ++seed)
            {
                RunSession session = new RunSession(RunSliceKit.Races, nests, 3, 1, _db.Cards, seed);
                RunSliceKit.PickBoostForEach(session);
                RunSliceKit.PickBoostForEach(session);
                foreach (RunCardChoice choice in RunCardOffer.Draw(_db, session, 0, 0))
                {
                    Assert.AreNotEqual(ERace.Hexia, choice.Race, choice.Card.Id);
                    CollectionAssert.DoesNotContain(choice.Card.Races, ERace.Hexia, choice.Card.Id);
                }
            }
        }

        [Test]
        public void RB3_변신을_얻은_몬스터만_다른_갈래가_닫히고_나머지는_계속_나온다()
        {
            HashSet<ERace> offeredEvolve = new HashSet<ERace>();
            for (int seed = 1; seed <= 2000; ++seed)
            {
                RunSession session = RunSliceKit.Session(_db, seed);
                RunSliceKit.PickBoostForEach(session);
                session.RecordPick("Evolve_ReaperThrow", ERace.Nox, 4);
                foreach (RunCardChoice choice in RunCardOffer.Draw(_db, session, 0, 0))
                {
                    if (choice.Card.Category == ERunCardCategory.Evolve)
                    {
                        offeredEvolve.Add(choice.Race.Value);
                    }
                }
            }
            CollectionAssert.AreEquivalent(new[] { ERace.Lemur, ERace.Hexia }, offeredEvolve);
        }

        private RunSession PityReady(int seed, int offerCount)
        {
            RunSession session = RunSliceKit.Session(_db, seed);
            RunSliceKit.PickBoostForEach(session);
            for (int i = 0; i < offerCount; ++i)
            {
                session.CountOffer();
            }
            return session;
        }

        [Test]
        public void 변신_보장은_4번째_제시의_첫_칸이고_갈래는_무작위다()
        {
            HashSet<string> branches = new HashSet<string>();
            for (int seed = 1; seed <= 1000; ++seed)
            {
                RunCardChoice first = RunCardOffer.Draw(_db, PityReady(seed, 3), 0, 0)[0];
                Assert.AreEqual(ERunCardCategory.Evolve, first.Card.Category, "seed " + seed);
                branches.Add(first.Card.Id);
            }
            Assert.AreEqual(_db.Cards.Cards.Count(c => c.Category == ERunCardCategory.Evolve), branches.Count, "모든 갈래가 보장 칸에 나온다");
        }

        [TestCase(2, false)]
        [TestCase(4, false)]
        [TestCase(3, true)]
        public void 변신_보장은_다른_제시_번호나_이미_제시된_런에는_걸리지_않는다(int offerCount, bool evolveOffered)
        {
            bool anyOther = false;
            for (int seed = 1; seed <= 200; ++seed)
            {
                RunSession session = PityReady(seed, offerCount);
                if (evolveOffered)
                {
                    session.MarkEvolveOffered();
                }
                anyOther |= RunCardOffer.Draw(_db, session, 0, 0)[0].Card.Category != ERunCardCategory.Evolve;
            }
            Assert.IsTrue(anyOther);
        }

        [Test]
        public void 자격_있는_변신이_없는_4번째_제시는_일반_추첨_3장이다()
        {
            for (int seed = 1; seed <= 200; ++seed)
            {
                RunSession session = RunSliceKit.Session(_db, seed);
                for (int i = 0; i < 3; ++i)
                {
                    session.CountOffer();
                }

                List<RunCardChoice> choices = RunCardOffer.Draw(_db, session, 0, 0);

                Assert.AreEqual(3, choices.Count);
                Assert.IsTrue(choices.All(c => c.Card.Category == ERunCardCategory.Boost));
            }
        }

        [Test]
        public void RB4_팝업_흐름_10000런_모두_4번째_제시까지_변신이_한_번_이상_보인다()
        {
            Random master = new Random(4);
            int missed = 0;
            for (int run = 0; run < 10000; ++run)
            {
                RunSession session = RunSliceKit.Session(_db, master.Next(1, int.MaxValue));
                for (int offer = 0; offer < 4; ++offer)
                {
                    RunCardPopupViewModel vm = new RunCardPopupViewModel(session, _db, new FakeSoulRandom(), offer % 3, string.Empty,
                        id => "{0}{1}{2}{3}{4}", race => string.Empty, null);
                    vm.Acquire(master.Next(vm.ChoiceCount));
                }
                if (session.EvolveOffered == false)
                {
                    ++missed;
                }
            }
            Assert.AreEqual(0, missed);
        }

        [Test]
        public void RB5_같은_상태의_두_세션은_같은_3장이다()
        {
            for (int seed = 1; seed <= 300; ++seed)
            {
                RunSession a = PityReady(seed, 1);
                RunSession b = PityReady(seed, 1);

                CollectionAssert.AreEqual(RunSliceKit.Keys(RunCardOffer.Draw(_db, a, 2, 1)), RunSliceKit.Keys(RunCardOffer.Draw(_db, b, 2, 1)));
            }
        }

        [TestCase(1, 0, false)]
        [TestCase(0, 1, false)]
        [TestCase(0, 0, true)]
        public void RB5_제시_순번_다시_뽑기_스테이지가_다르면_다른_추첨이_된다(int offerIndex, int rerollCount, bool advance)
        {
            int different = 0;
            for (int seed = 1; seed <= 100; ++seed)
            {
                string[] before = RunSliceKit.Keys(RunCardOffer.Draw(_db, RunSliceKit.Session(_db, seed), 0, 0));
                RunSession changed = RunSliceKit.Session(_db, seed);
                if (advance)
                {
                    changed.AdvanceStage();
                }
                if (before.SequenceEqual(RunSliceKit.Keys(RunCardOffer.Draw(_db, changed, offerIndex, rerollCount))) == false)
                {
                    ++different;
                }
            }
            Assert.Greater(different, 50);
        }

        //# 100,000 제시의 "카드/몬스터" 등장 비율.
        private Dictionary<string, double> Frequencies(Func<int, RunSession> session, bool firstSlotOnly)
        {
            const int Offers = 100000;
            Random master = new Random(9);
            Dictionary<string, int> counts = new Dictionary<string, int>();
            for (int i = 0; i < Offers; ++i)
            {
                List<RunCardChoice> choices = RunCardOffer.Draw(_db, session(master.Next(1, int.MaxValue)), 0, 0);
                foreach (string key in RunSliceKit.Keys(firstSlotOnly ? choices.Take(1) : choices))
                {
                    counts[key] = counts.TryGetValue(key, out int count) ? count + 1 : 1;
                }
            }
            return counts.ToDictionary(p => p.Key, p => p.Value / (double)Offers);
        }

        [Test]
        public void RB2_둥지_2곳_몬스터의_강화_카드는_시작_제시에서_25퍼센트다()
        {
            Dictionary<string, double> frequencies = Frequencies(seed => RunSliceKit.Session(_db, seed), false);

            Assert.AreEqual(12, frequencies.Count, "공통 3 x 3종 + 고유 3");
            foreach (KeyValuePair<string, double> pair in frequencies)
            {
                Assert.AreEqual(0.25, pair.Value, 0.015, pair.Key);
            }
        }

        [Test]
        public void RB2_변신이_열린_뒤의_강화_카드는_18점75퍼센트다()
        {
            Dictionary<string, double> frequencies = Frequencies(seed =>
            {
                RunSession session = RunSliceKit.Session(_db, seed);
                RunSliceKit.PickBoostForEach(session);
                return session;
            }, false);

            foreach (KeyValuePair<string, double> pair in frequencies.Where(p => p.Key.StartsWith("Boost_")))
            {
                Assert.AreEqual(0.1875, pair.Value, 0.015, pair.Key);
            }
        }

        [Test]
        public void RB2_첫_칸의_강화_카드_확률은_둥지_수에_비례한다()
        {
            ERace[] nests = { ERace.Nox, ERace.Nox, ERace.Nox, ERace.Nox, ERace.Lemur, ERace.Hexia };
            Dictionary<string, double> frequencies = Frequencies(seed => new RunSession(RunSliceKit.Races, nests, 3, 1, _db.Cards, seed), true);

            Assert.AreEqual(12, frequencies.Count);
            foreach (KeyValuePair<string, double> pair in frequencies)
            {
                double expected = pair.Key.EndsWith("/Nox") ? 4.0 / 24 : 1.0 / 24;
                Assert.AreEqual(expected, pair.Value, 0.015, pair.Key);
            }
        }

        //# 강화·변신·조합을 상한까지 획득한 상태. skip 카드/몬스터 한 장만 한 번 덜 얻는다.
        private RunSession Exhausted(int seed, string skip = null)
        {
            RunSession session = RunSliceKit.Session(_db, seed);
            foreach (RunCard card in _db.Cards.Cards.Where(c => c.Category == ERunCardCategory.Boost))
            {
                foreach (ERace race in card.Target == ERunTarget.EachSpecies ? RunSliceKit.Races : card.Races.ToArray())
                {
                    int times = card.Id + "/" + race == skip ? card.MaxStack - 1 : card.MaxStack;
                    for (int i = 0; i < times; ++i)
                    {
                        session.RecordPick(card.Id, race, 4);
                    }
                }
            }
            session.RecordPick("Evolve_WraithSplit", ERace.Lemur, 4);
            session.RecordPick("Evolve_ReaperThrow", ERace.Nox, 4);
            session.RecordPick("Evolve_HexSnipe", ERace.Hexia, 4);
            foreach (RunCard card in _db.Cards.Cards.Where(c => c.Category == ERunCardCategory.Combo))
            {
                session.RecordPick(card.Id, null, 4);
            }
            session.MarkEvolveOffered();
            return session;
        }

        [Test]
        public void 카드_풀이_바닥나면_채움_3장이_중복_없이_나온다()
        {
            for (int seed = 1; seed <= 100; ++seed)
            {
                List<RunCardChoice> choices = RunCardOffer.Draw(_db, Exhausted(seed), 0, 0);

                CollectionAssert.AreEquivalent(new[] { "Filler_Hp/", "Filler_Power/", "Filler_Coin/" }, RunSliceKit.Keys(choices));
            }
        }

        [Test]
        public void 비채움_후보가_1장이면_그_카드와_채움_2장이다()
        {
            for (int seed = 1; seed <= 100; ++seed)
            {
                List<RunCardChoice> choices = RunCardOffer.Draw(_db, Exhausted(seed, "Boost_Hp/Nox"), 0, 0);

                Assert.AreEqual("Boost_Hp/Nox", RunSliceKit.Keys(choices)[0]);
                Assert.AreEqual(2, choices.Count(c => c.Card.Category == ERunCardCategory.Filler));
                Assert.AreEqual(3, RunSliceKit.Keys(choices).Distinct().Count());
            }
        }
    }
}

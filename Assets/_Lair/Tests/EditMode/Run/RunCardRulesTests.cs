using System.Collections.Generic;
using System.Linq;
using Lair.Battle;
using Lair.Card;
using Lair.Data;
using Lair.RunMode;
using Lair.Tests.Helpers;
using NUnit.Framework;

namespace Lair.Tests.EditMode
{
    //# RS5·RS6(카드 후보 충분성·룰렛 대상 비율)·RS17(기존 모드 회귀) + IsCandidate 판정 — run-start-formation-soul-slot §5.3.
    public class RunCardRulesTests
    {
        private RunDatabase _db;
        private FormationDatabase _formation;
        private FormationCardSpecies _anyOf;
        private RunDatabase _prevRunDb;
        private FormationCardSpecies _prevAnyOf;

        [OneTimeSetUp]
        public void 출하_데이터를_한_번_로드한다()
        {
            _db = RunTestKit.ShippedDb();
            _formation = FormationTestKit.ShippedDb();
            _anyOf = FormationTestKit.ShippedCards(_formation);
        }

        [SetUp]
        public void 정적_Current를_저장하고_출하값으로_세팅한다()
        {
            _prevRunDb = RunDatabase.Current;
            _prevAnyOf = FormationCardSpecies.Current;
            RunDatabase.Current = _db;
            FormationCardSpecies.Current = _anyOf;
        }

        [TearDown]
        public void 정적_Current를_원복한다()
        {
            RunDatabase.Current = _prevRunDb;
            FormationCardSpecies.Current = _prevAnyOf;
        }

        private bool Candidate(ECardId card, params EMonster[] deployed)
        {
            return RunCardRules.IsCandidate(card, new HashSet<EMonster>(deployed), _anyOf, _db);
        }

        private List<EMonster> Deployed(IReadOnlyList<ERace> combo)
        {
            EMonster?[] formation = RunNestLayout.ToFormation(RunNestLayout.Assign(combo, _db.Races, 3, _db.NestMap), _formation);
            return formation.Select(m => m.Value).ToList();
        }

        [Test]
        public void 공용_카드는_출전_종과_무관하게_항상_후보다()
        {
            Assert.IsTrue(Candidate(ECardId.HeroAttackDown));
            Assert.IsTrue(Candidate(ECardId.LingeringCurse, EMonster.Phantom));
            Assert.IsTrue(Candidate(ECardId.SpawnerHaste, EMonster.Hex, EMonster.Plague));
            Assert.IsTrue(Candidate(ECardId.WallOfWisps, EMonster.Reaper));
        }

        [Test]
        public void runSpecies가_null이면_후보가_아니다()
        {
            Assert.IsFalse(RunCardRules.IsCandidate(ECardId.HeroAttackDown, null, _anyOf, _db));
        }

        [Test]
        public void any_of_종_카드는_해당_종이_하나라도_출전하면_후보다()
        {
            Assert.IsTrue(Candidate(ECardId.WispHpBoost, EMonster.Wisp));
            Assert.IsFalse(Candidate(ECardId.WispHpBoost, EMonster.Reaper, EMonster.Hex));
            Assert.IsFalse(Candidate(ECardId.WispHpBoost), "출전 종이 없으면 종 카드는 후보가 아니다");
            Assert.IsTrue(Candidate(ECardId.Berserk, EMonster.Wraith), "Berserk 는 도깨비불·망령 any-of");
            Assert.IsTrue(Candidate(ECardId.Berserk, EMonster.Wisp));
            Assert.IsFalse(Candidate(ECardId.Berserk, EMonster.Hex));
            Assert.IsTrue(Candidate(ECardId.Multiply, EMonster.Phantom));
            Assert.IsFalse(Candidate(ECardId.Multiply, EMonster.Wisp));
            Assert.IsTrue(Candidate(ECardId.PlagueSlowBoost, EMonster.Plague));
            Assert.IsFalse(Candidate(ECardId.PlagueSlowBoost, EMonster.Phantom));
        }

        [Test]
        public void 등급_몬스터가_출전해도_종족_단위로_비교한다()
        {
            Assert.IsTrue(Candidate(ECardId.WispHpBoost, EMonster.WispG3));
            Assert.IsTrue(Candidate(ECardId.SpawnPhantoms, EMonster.PhantomG5));
            Assert.IsFalse(Candidate(ECardId.SpawnWisps, EMonster.ReaperG2));
        }

        [Test]
        public void all_of_Replace_카드는_두_종이_모두_출전해야_후보다()
        {
            Assert.IsFalse(Candidate(ECardId.ReplaceWispsToWraith, EMonster.Wisp));
            Assert.IsFalse(Candidate(ECardId.ReplaceWispsToWraith, EMonster.Wraith));
            Assert.IsTrue(Candidate(ECardId.ReplaceWispsToWraith, EMonster.Wisp, EMonster.Wraith));
            Assert.IsTrue(Candidate(ECardId.ReplaceWispsToWraith, EMonster.WispG2, EMonster.WraithG5), "등급 몬스터도 종족 단위");
            Assert.IsFalse(Candidate(ECardId.ReplaceReapersToHex, EMonster.Reaper));
            Assert.IsFalse(Candidate(ECardId.ReplaceReapersToHex, EMonster.Hex));
            Assert.IsTrue(Candidate(ECardId.ReplaceReapersToHex, EMonster.Reaper, EMonster.Hex));
            Assert.IsFalse(Candidate(ECardId.ReplaceReapersToHex, EMonster.Wisp, EMonster.Wraith), "다른 쌍으로는 안 열린다");
        }

        [Test]
        public void anyOf나_run_데이터가_null이면_해당_표_판정은_건너뛴다()
        {
            HashSet<EMonster> none = new HashSet<EMonster>();

            Assert.IsTrue(RunCardRules.IsCandidate(ECardId.WispHpBoost, none, null, _db), "any-of 표 없으면 통과");
            Assert.IsFalse(RunCardRules.IsCandidate(ECardId.ReplaceWispsToWraith, none, null, _db), "all-of 는 여전히 적용");
            Assert.IsTrue(RunCardRules.IsCandidate(ECardId.ReplaceWispsToWraith, none, _anyOf, null), "all-of 표 없으면 통과(Replace 는 any-of 행도 없음)");
            Assert.IsTrue(RunCardRules.IsCandidate(ECardId.WispHpBoost, none, null, null));
        }

        [Test]
        public void RS5_20조합_모두_패시브_액티브_후보가_3장_이상이고_Replace는_쌍을_가진_조합에서만_후보다()
        {
            ECardId[] passive = FormationTestKit.Passives().Select(FormationTestKit.Card).ToArray();
            ECardId[] active = FormationTestKit.Actives().Select(FormationTestKit.Card).ToArray();
            int undersupplied = 0;
            foreach (List<ERace> combo in RunTestKit.Combinations(RunTestKit.Order, 3))
            {
                List<EMonster> deployed = Deployed(combo);
                HashSet<EMonster> set = new HashSet<EMonster>(deployed);
                int passiveCount = passive.Count(c => RunCardRules.IsCandidate(c, set, _anyOf, _db));
                int activeCount = active.Count(c => RunCardRules.IsCandidate(c, set, _anyOf, _db));
                if (passiveCount < 3 || activeCount < 3)
                {
                    ++undersupplied;
                }

                bool wispPair = combo.Contains(ERace.Ignis) && combo.Contains(ERace.Lemur);
                bool reaperPair = combo.Contains(ERace.Nox) && combo.Contains(ERace.Hexia);
                Assert.AreEqual(wispPair, RunCardRules.IsCandidate(ECardId.ReplaceWispsToWraith, set, _anyOf, _db), string.Join(",", combo));
                Assert.AreEqual(reaperPair, RunCardRules.IsCandidate(ECardId.ReplaceReapersToHex, set, _anyOf, _db), string.Join(",", combo));
            }
            Assert.AreEqual(0, undersupplied, "후보 3장 미만 조합 수");
        }

        [Test]
        public void RS6_조합별_패시브_후보_중_등급_영향_카드_비율이_40퍼센트_이상이다()
        {
            ECardId[] passive = FormationTestKit.Passives().Select(FormationTestKit.Card).ToArray();
            foreach (List<ERace> combo in RunTestKit.Combinations(RunTestKit.Order, 3))
            {
                HashSet<EMonster> set = new HashSet<EMonster>(Deployed(combo));
                List<ECardId> candidates = passive.Where(c => RunCardRules.IsCandidate(c, set, _anyOf, _db)).ToList();
                int scalable = candidates.Count(_db.IsScalable);

                Assert.GreaterOrEqual(scalable / (double)candidates.Count, 0.4, $"{string.Join(",", combo)} {scalable}/{candidates.Count}");
            }
        }

        [Test]
        public void Run_추첨은_100회_시드_반복에서_후보_아닌_카드를_절대_제시하지_않는다()
        {
            List<ERace> noPair = new List<ERace> { ERace.Hexia, ERace.Miar, ERace.Phantas };
            HashSet<EMonster> set = new HashSet<EMonster>(Deployed(noPair));
            List<CardData> pool = FormationTestKit.Passives().Select(n => FakeCardData.Create(FormationTestKit.Card(n))).ToList();
            CardPickCounter counter = new CardPickCounter();

            for (int seed = 1; seed <= 100; ++seed)
            {
                CardDeck deck = new CardDeck(pool, seed);

                IReadOnlyList<CardData> drawn = deck.Draw(3, id => BattleController.IsCardExcluded(counter, id, set));

                Assert.AreEqual(3, drawn.Count, "seed " + seed);
                foreach (CardData card in drawn)
                {
                    Assert.IsTrue(RunCardRules.IsCandidate(card.Id, set, _anyOf, _db), card.Id + " seed " + seed);
                    Assert.AreNotEqual(ECardId.ReplaceWispsToWraith, card.Id);
                    Assert.AreNotEqual(ECardId.ReplaceReapersToHex, card.Id);
                    Assert.AreNotEqual(ECardId.WispHpBoost, card.Id, "도깨비불 미출전");
                    Assert.AreNotEqual(ECardId.SpawnReapers, card.Id, "사신 미출전");
                }
            }
        }

        [Test]
        public void IsCardExcluded_Run_확장은_3픽_캡과_후보_판정을_모두_적용한다()
        {
            CardPickCounter counter = new CardPickCounter();
            HashSet<EMonster> set = new HashSet<EMonster> { EMonster.Reaper };

            Assert.IsFalse(BattleController.IsCardExcluded(counter, ECardId.ReaperAtkSpeed, set));
            Assert.IsTrue(BattleController.IsCardExcluded(counter, ECardId.WispHpBoost, set), "미출전 종 카드");
            Assert.IsFalse(BattleController.IsCardExcluded(counter, ECardId.HeroAttackDown, set), "공용 카드");
            for (int i = 0; i < CardPickCounter.Cap; ++i)
            {
                counter.RecordPick(ECardId.HeroAttackDown);
            }
            Assert.IsTrue(BattleController.IsCardExcluded(counter, ECardId.HeroAttackDown, set), "후보여도 캡 도달이면 제외");
        }

        [Test]
        public void RS17_비Run_모드는_runSpecies가_null이라_종_필터_없이_기존과_같고_Replace도_제외되지_않는다()
        {
            CardPickCounter counter = new CardPickCounter();
            foreach (ECardId card in System.Enum.GetValues(typeof(ECardId)))
            {
                Assert.AreEqual(BattleController.IsCardExcluded(counter, card), BattleController.IsCardExcluded(counter, card, null), card.ToString());
                Assert.IsFalse(BattleController.IsCardExcluded(counter, card, null), card + " 캡 전에는 어떤 카드도 제외되지 않는다");
            }
            for (int i = 0; i < CardPickCounter.Cap; ++i)
            {
                counter.RecordPick(ECardId.WispHpBoost);
            }
            Assert.IsTrue(BattleController.IsCardExcluded(counter, ECardId.WispHpBoost, null), "3픽 캡은 그대로");
            Assert.IsTrue(BattleController.IsCardExcluded(counter, ECardId.WispHpBoost));
        }
    }
}

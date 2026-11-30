using System.Collections.Generic;
using System.Linq;
using Lair.Data;
using Lair.RunMode;
using NUnit.Framework;

namespace Lair.Tests.EditMode
{
    //# RunCardApplier 의 대상 분기·효과 종류·등급 배율(RB7)·성장 등급·숨은 능력 보상 경로 (run-roguelike-build §4·§11.4).
    public class RunCardApplierTests
    {
        private RunDatabase _db;
        private FormationDatabase _formation;
        private RunSession _session;
        private RecordingBattle _battle;
        private RunCardApplier _applier;

        [OneTimeSetUp]
        public void 출하_데이터를_한_번_로드한다()
        {
            _db = RunTestKit.ShippedDb();
            _formation = FormationTestKit.ShippedDb();
        }

        [SetUp]
        public void 전투를_새로_만든다()
        {
            _session = RunSliceKit.Session(_db);
            _battle = new RecordingBattle();
            _applier = new RunCardApplier(_battle, _session, _db, _formation);
        }

        private EMonster Base(ERace race) => _formation.MonstersOf(race)[0];

        private void Acquire(string cardId, ERace? race, int grade = 4)
        {
            _session.RecordPick(cardId, race, grade);
            _applier.ApplyCard(_db.Cards.GetCard(cardId), race, grade);
        }

        private string[] Stats() => _battle.Calls.Where(c => c.Method != "Replace").Select(c => c.Method + ":" + c.Monster + ":" + c.Stat).ToArray();

        [Test]
        public void 공통_강화는_고른_몬스터에게만_적용된다()
        {
            Acquire("Boost_Power", ERace.Hexia);

            CollectionAssert.AreEqual(new[] { "Buff:Hex:Power" }, Stats());
        }

        [Test]
        public void 조합의_몬스터_지정_효과_줄은_그_몬스터에게만_적용된다()
        {
            Acquire("Combo_WallCurse", null);

            CollectionAssert.AreEqual(new[] { "Buff:Wraith:Hp", "Buff:Hex:Power" }, Stats());
        }

        [Test]
        public void 지정이_없는_조합_효과는_두_몬스터_모두에게_적용되고_셋째는_받지_않는다()
        {
            Acquire("Combo_CursedBlade", null);

            CollectionAssert.AreEquivalent(new[] { "Buff:Reaper:Cooldown", "Buff:Hex:Cooldown" }, Stats());
        }

        [Test]
        public void 팀_채움은_출전_전원에게_고른_순서로_적용된다()
        {
            Acquire("Filler_Hp", null);

            CollectionAssert.AreEqual(new[] { "Buff:Wraith:Hp", "Buff:Reaper:Hp", "Buff:Hex:Hp" }, Stats());
        }

        [Test]
        public void 엽전은_획득_순간마다_한_번_지급되고_전투에는_닿지_않는다()
        {
            Acquire("Filler_Coin", null);
            Assert.AreEqual(40, _session.Coins);

            Acquire("Filler_Hp", null);
            Assert.AreEqual(40, _session.Coins, "다른 카드를 얻어도 재지급 없음");

            Acquire("Filler_Coin", null);
            Assert.AreEqual(80, _session.Coins);
            Assert.AreEqual(3, _battle.Calls.Count, "Hp 채움 3건뿐");
        }

        [Test]
        public void 발사_연출_카드는_대상_몬스터에게만_연출을_켠다()
        {
            Acquire("Evolve_ReaperThrow", ERace.Nox);

            Call shot = _battle.Calls.Single(c => c.Method == "Shot");
            Assert.AreEqual(EMonster.Reaper, shot.Monster);
            Assert.AreEqual(EVisual.ArcherArrowFx.ToString(), shot.Stat);
        }

        [Test]
        public void 발사_연출이_없는_카드는_연출을_건드리지_않는다()
        {
            Acquire("Evolve_ReaperFrenzy", ERace.Nox);

            Assert.IsFalse(_battle.Calls.Any(c => c.Method == "Shot"));
        }

        [TestCase(ERunOp.HpMul, "Buff", "Hp", 1.5f, 1)]
        [TestCase(ERunOp.PowerMul, "Buff", "Power", 1.5f, 1)]
        [TestCase(ERunOp.CooldownMul, "Buff", "Cooldown", 0.5f, 1)]
        [TestCase(ERunOp.RangeMul, "Buff", "Range", 4.5f, 1)]
        [TestCase(ERunOp.MoveSpeedMul, "Buff", "MoveSpeed", 0.75f, 1)]
        [TestCase(ERunOp.DamageTakenMul, "Buff", "DamageTaken", 0.85f, 1)]
        [TestCase(ERunOp.PeriodMul, "Period", "", 1.25f, 1)]
        [TestCase(ERunOp.OutputAdd, "Output", "", 2f, 2)]
        [TestCase(ERunOp.SizeMul, "Size", "", 0.65f, 1)]
        [TestCase(ERunOp.TraitTier, "Trait", "", 3f, 1)]
        public void 효과_종류마다_정해진_전투_표면을_호출한다(ERunOp op, string method, string stat, float value, int calls)
        {
            RunSecret secret = new RunSecret { Id = "synthetic", Race = ERace.Nox };
            secret.Rewards.Add(new RunOp { Op = op, Value = value });

            _applier.ApplySecret(secret);

            Assert.AreEqual(calls, _battle.Calls.Count);
            foreach (Call call in _battle.Calls)
            {
                Assert.AreEqual(method, call.Method);
                Assert.AreEqual(EMonster.Reaper, call.Monster);
                Assert.AreEqual(stat, call.Stat);
                if (method != "Output")
                {
                    Assert.AreEqual(value, call.Value, 1e-5f);
                }
            }
        }

        [Test]
        public void 독_피해_배율은_역병귀_독_스탯에_독_중첩_상한은_전투_표면에_닿는다()
        {
            RunSecret secret = new RunSecret { Id = "synthetic", Race = ERace.Miar };
            secret.Rewards.Add(new RunOp { Op = ERunOp.PoisonDamageMul, Value = 1.2f });
            secret.Rewards.Add(new RunOp { Op = ERunOp.PoisonStackAdd, Value = 2f });

            _applier.ApplySecret(secret);

            CollectionAssert.AreEqual(new[] { "Buff:Plague:PoisonDamage", "PoisonStack:Plague:" }, Stats());
            Assert.AreEqual(1.2f, _battle.Calls[0].Value, 1e-5f);
            Assert.AreEqual(2f, _battle.Calls[1].Value, 1e-5f);
        }

        [Test]
        public void 종류_보너스는_4종_이상일_때_출전_몬스터_전부의_HP_공격에_한_번씩_곱한다()
        {
            RunSession session = RunSliceKit.Session(_db);
            session.RecruitNest(0, ERace.Ignis);
            RunCardApplier applier = new RunCardApplier(_battle, session, _db, _formation);

            applier.ApplySpeciesBonus();

            Assert.AreEqual(4, session.ActiveRaceCount);
            Assert.AreEqual(8, _battle.Calls.Count, "4종 x (HP, 공격)");
            Assert.IsTrue(_battle.Calls.All(c => c.Method == "Buff" && System.Math.Abs(c.Value - 1.12f) < 1e-5f));
            CollectionAssert.AreEquivalent(new[] { "Hp", "Power" }, _battle.Calls.Select(c => c.Stat).Distinct().ToArray());
        }

        [Test]
        public void 종류_보너스는_3종_이하면_아무것도_하지_않는다()
        {
            _applier.ApplySpeciesBonus();

            Assert.AreEqual(3, _session.ActiveRaceCount);
            Assert.IsEmpty(_battle.Calls);
        }

        [Test]
        public void 출하_카드_전부는_자기_대상에게만_닿고_효과_줄_수만큼_호출한다()
        {
            foreach (RunCard card in _db.Cards.Cards)
            {
                전투를_새로_만든다();
                ERace? race = card.Target == ERunTarget.EachSpecies ? ERace.Nox : card.Races.Count == 1 ? card.Races[0] : (ERace?)null;
                List<ERace> targets = race.HasValue ? new List<ERace> { race.Value }
                    : card.Target == ERunTarget.Team ? RunSliceKit.Races.ToList() : card.Races;

                Acquire(card.Id, race);

                int expected = card.Ops.Where(o => o.Op != ERunOp.Coin).Sum(o => o.OnlyRace.HasValue ? 1 : targets.Count);
                List<Call> effects = _battle.Calls.Where(c => c.Method != "Replace" && c.Method != "Shot").ToList();
                Assert.AreEqual(expected, effects.Count, card.Id);
                Assert.IsTrue(_battle.Calls.All(c => targets.Any(t => Base(t) == c.Monster)), card.Id);
            }
        }

        [Test]
        public void RB7_강화_카드는_7등급_모두_1에서의_차이에_배율을_곱하고_결과가_0보다_크다()
        {
            foreach (RunCard card in _db.Cards.Cards.Where(c => c.Category == ERunCardCategory.Boost))
            {
                foreach (SoulGradeRow grade in _db.Grades)
                {
                    전투를_새로_만든다();
                    ERace race = card.Target == ERunTarget.EachSpecies ? ERace.Nox : card.Races[0];

                    Acquire(card.Id, race, grade.grade);

                    float expected = 1f + (card.Ops[0].Value - 1f) * grade.effectMul;
                    Assert.AreEqual(expected, _battle.Calls[0].Value, 1e-5f, card.Id + " 등급 " + grade.grade);
                    Assert.Greater(_battle.Calls[0].Value, 0f);
                }
            }
        }

        [Test]
        public void 강화가_아닌_카드는_어떤_등급으로_와도_원래_수치다()
        {
            foreach (RunCard card in _db.Cards.Cards.Where(c => c.Category != ERunCardCategory.Boost && c.Category != ERunCardCategory.Filler))
            {
                전투를_새로_만든다();
                ERace? race = card.Races.Count == 1 ? card.Races[0] : (ERace?)null;

                Acquire(card.Id, race, 7);

                foreach (Call call in _battle.Calls.Where(c => c.Method == "Buff"))
                {
                    Assert.IsTrue(card.Ops.Any(o => o.Value == call.Value), card.Id + " " + call.Stat + " " + call.Value);
                }
            }
        }

        [Test]
        public void 성장_등급은_2_4_6_8장째에만_기준_몬스터에서_다음_등급으로_바꾼다()
        {
            string[] cards = { "Boost_Hp", "Boost_Hp", "Boost_Hp", "Boost_Power", "Boost_Power", "Boost_Power", "Boost_Period", "Boost_Period", "Boost_Period" };
            List<int> replacedAt = new List<int>();
            for (int i = 0; i < cards.Length; ++i)
            {
                int before = _battle.Calls.Count(c => c.Method == "Replace");
                Acquire(cards[i], ERace.Nox);
                if (_battle.Calls.Count(c => c.Method == "Replace") > before)
                {
                    replacedAt.Add(i + 1);
                }
            }

            CollectionAssert.AreEqual(new[] { 2, 4, 6, 8 }, replacedAt);
            List<Call> replaced = _battle.Calls.Where(c => c.Method == "Replace").ToList();
            for (int i = 0; i < replaced.Count; ++i)
            {
                Assert.AreEqual(EMonster.Reaper, replaced[i].Monster);
                Assert.AreEqual(_formation.MonstersOf(ERace.Nox)[i + 1], replaced[i].To);
            }
        }

        [Test]
        public void 조합은_두_몬스터의_보유_수를_올려_둘_다_성장시키고_채움은_올리지_않는다()
        {
            Acquire("Boost_Hp", ERace.Lemur);
            Acquire("Boost_Hp", ERace.Nox);
            Acquire("Filler_Hp", null);
            Assert.IsFalse(_battle.Calls.Any(c => c.Method == "Replace"));

            Acquire("Combo_DeathMarch", null);

            CollectionAssert.AreEquivalent(new[] { EMonster.Wraith, EMonster.Reaper },
                _battle.Calls.Where(c => c.Method == "Replace").Select(c => c.Monster).ToArray());
        }

        [Test]
        public void 숨은_능력_보상은_자기_몬스터에게만_적용되고_보유_카드_수와_성장을_바꾸지_않는다()
        {
            Assert.IsNotEmpty(_db.Cards.Secrets);
            foreach (RunSecret secret in _db.Cards.Secrets)
            {
                전투를_새로_만든다();
                _session.RecordPick("Boost_Hp", secret.Race, 4);

                _applier.ApplySecret(secret);

                Assert.IsNotEmpty(_battle.Calls);
                Assert.IsTrue(_battle.Calls.All(c => c.Monster == Base(secret.Race) && c.Method != "Replace"));
                Assert.AreEqual(1, _session.CardCountOf(secret.Race));
                Assert.AreEqual(1, _session.Picks.Count);
                Assert.AreEqual(0, _session.Coins);
            }
        }

        private sealed class Call
        {
            public string Method;
            public EMonster Monster;
            public string Stat = "";
            public float Value;
            public EMonster To;
        }

        private sealed class RecordingBattle : IRunBattleEffects
        {
            public readonly List<Call> Calls = new List<Call>();

            private void Add(string method, EMonster monster, float value = 0f, string stat = "", EMonster to = default)
                => Calls.Add(new Call { Method = method, Monster = monster, Value = value, Stat = stat, To = to });

            public void RegisterMonsterTypeBuff(EMonster type, EMonsterStatKind stat, float multiplier) => Add("Buff", type, multiplier, stat.ToString());
            public void IncrementSpawnerOutput(EMonster type) => Add("Output", type);
            public void ScaleSpawnerPeriodForType(EMonster type, float mul) => Add("Period", type, mul);
            public void ReplaceSpawnerOutput(EMonster from, EMonster to) => Add("Replace", from, to: to);
            public void ScaleRunMonsterSize(EMonster species, float mul) => Add("Size", species, mul);
            public void SetRunShotFx(EMonster species, EVisual fx) => Add("Shot", species, stat: fx.ToString());
            public void SetRunTraitTier(EMonster species, int tier) => Add("Trait", species, tier);
            public void AddPlagueToxinMaxStack(int bonus) => Add("PoisonStack", EMonster.Plague, bonus);
        }
    }
}

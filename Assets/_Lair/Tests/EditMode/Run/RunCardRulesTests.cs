using System.Collections.Generic;
using System.Linq;
using Lair.Data;
using Lair.RunMode;
using NUnit.Framework;

namespace Lair.Tests.EditMode
{
    //# 카드로 키우는 런(run-roguelike-build 슬라이스 1)의 최소 확인 — 자격·제시·성장·숨은 능력·효과 적용·팝업 VM.
    public class RunCardRulesTests
    {
        private RunDatabase _db;
        private FormationDatabase _formation;

        [OneTimeSetUp]
        public void 출하_런_데이터를_한_번_로드한다()
        {
            _db = RunTestKit.ShippedDb();
            _formation = FormationTestKit.ShippedDb();
        }

        private RunSession Session(int seed = 1)
        {
            ERace[] selected = { ERace.Lemur, ERace.Nox, ERace.Hexia };
            ERace[] nests = { ERace.Nox, ERace.Lemur, ERace.Lemur, ERace.Nox, ERace.Hexia, ERace.Hexia };
            return new RunSession(selected, nests, 3, 1, _db.Cards, seed);
        }

        private bool Eligible(string cardId, ERace? race, RunSession session)
            => RunCardRules.IsEligible(_db.Cards.GetCard(cardId), race, session, _db.Cards);

        [Test]
        public void 변신은_카드_1장부터이고_하나를_얻으면_같은_몬스터의_다른_갈래는_닫힌다()
        {
            RunSession session = Session();
            Assert.IsFalse(Eligible("Evolve_ReaperThrow", ERace.Nox, session));

            session.RecordPick("Boost_Hp", ERace.Nox, 4);
            Assert.IsTrue(Eligible("Evolve_ReaperThrow", ERace.Nox, session));

            session.RecordPick("Evolve_ReaperThrow", ERace.Nox, 4);
            Assert.IsFalse(Eligible("Evolve_ReaperFrenzy", ERace.Nox, session));
        }

        [Test]
        public void 조합은_두_몬스터가_2장씩이고_강화는_몬스터별_3장까지다()
        {
            RunSession session = Session();
            session.RecordPick("Boost_Hp", ERace.Lemur, 4);
            session.RecordPick("Boost_Hp", ERace.Lemur, 4);
            session.RecordPick("Boost_Hp", ERace.Nox, 4);
            Assert.IsFalse(Eligible("Combo_DeathMarch", null, session));

            session.RecordPick("Boost_Hp", ERace.Nox, 4);
            Assert.IsTrue(Eligible("Combo_DeathMarch", null, session));

            session.RecordPick("Boost_Hp", ERace.Lemur, 4);
            Assert.IsFalse(Eligible("Boost_Hp", ERace.Lemur, session));
            Assert.IsTrue(Eligible("Boost_Hp", ERace.Nox, session));
        }

        [Test]
        public void 제시는_항상_자격_있는_서로_다른_3장이고_같은_상태면_같다()
        {
            for (int seed = 1; seed <= 200; ++seed)
            {
                RunSession session = Session(seed);
                List<RunCardChoice> first = RunCardOffer.Draw(_db, session, 0, 0);
                List<RunCardChoice> again = RunCardOffer.Draw(_db, session, 0, 0);

                Assert.AreEqual(3, first.Count);
                Assert.AreEqual(3, first.Select(c => c.Card.Id + c.Race).Distinct().Count());
                Assert.IsTrue(first.All(c => c.Card.Category == ERunCardCategory.Boost), "카드가 없으면 강화만 자격");
                CollectionAssert.AreEqual(first.Select(c => c.Card.Id + c.Race), again.Select(c => c.Card.Id + c.Race));
            }
        }

        [Test]
        public void 변신이_한_번도_없었으면_4번째_제시의_첫_칸은_변신이다()
        {
            for (int seed = 1; seed <= 100; ++seed)
            {
                RunSession session = Session(seed);
                session.RecordPick("Boost_Hp", ERace.Nox, 4);
                for (int i = 0; i < 3; ++i)
                {
                    session.CountOffer();
                }

                Assert.AreEqual(ERunCardCategory.Evolve, RunCardOffer.Draw(_db, session, 0, 0)[0].Card.Category);
            }
        }

        [TestCase(0, 1)]
        [TestCase(1, 1)]
        [TestCase(2, 2)]
        [TestCase(7, 4)]
        [TestCase(8, 5)]
        [TestCase(20, 5)]
        public void 성장_등급은_보유_카드_수를_따른다(int cards, int grade)
        {
            Assert.AreEqual(grade, RunGrowth.GradeOf(cards, _db.Config.growthCardCounts));
        }

        [Test]
        public void 숨은_능력은_조건_직전에는_없고_충족하면_한_번만_깨어난다()
        {
            RunSecret secret = _db.Cards.Secrets[0];
            RunSecretCondition condition = secret.Conditions[0];
            RunSession session = Session();
            for (int i = 0; i < condition.Value - 1; ++i)
            {
                session.RecordPick(condition.CardId, secret.Race, 4);
            }
            CollectionAssert.IsEmpty(RunSecretRules.FindNew(_db.Cards, session));

            session.RecordPick(condition.CardId, secret.Race, 4);
            CollectionAssert.AreEqual(new[] { secret.Id }, RunSecretRules.FindNew(_db.Cards, session));

            session.MarkAwakened(secret.Id);
            CollectionAssert.IsEmpty(RunSecretRules.FindNew(_db.Cards, session));
        }

        [Test]
        public void 강화는_등급_배율로_적용되고_2장째에_둥지가_2등급으로_바뀐다()
        {
            RunSession session = Session();
            FakeRunBattle battle = new FakeRunBattle();
            RunCardApplier applier = new RunCardApplier(battle, session, _db, _formation);
            RunCard boost = _db.Cards.GetCard("Boost_Hp");

            session.RecordPick(boost.Id, ERace.Nox, 7);
            applier.ApplyCard(boost, ERace.Nox, 7);
            session.RecordPick(boost.Id, ERace.Nox, 4);
            applier.ApplyCard(boost, ERace.Nox, 4);

            float high = 1f + 0.3f * _db.EffectMulOf(7);
            Assert.AreEqual(string.Format("Reaper Hp {0:0.00}", high), battle.Calls[0]);
            Assert.AreEqual("Reaper Hp 1.30", battle.Calls[1]);
            Assert.AreEqual("Reaper -> ReaperG2", battle.Calls[2]);
            Assert.AreEqual(3, battle.Calls.Count);
        }

        [Test]
        public void 팝업_VM은_모든_카드_문구를_만들고_획득은_1회이며_뽑기권이_없으면_다시_뽑지_못한다()
        {
            RunSession session = Session();
            int acquired = 0;
            RunCardPopupViewModel vm = new RunCardPopupViewModel(session, _db, new FakeSoulRandom(), 0, "부제",
                WorldMapTestSupport.Text, race => race.ToString(), (choice, grade) => ++acquired);

            for (int i = 0; i < vm.ChoiceCount; ++i)
            {
                Assert.IsNotEmpty(vm.Card(i).DescriptionText);
            }
            Assert.IsFalse(vm.RerollInteractable);
            vm.Acquire(0);
            vm.Acquire(1);

            Assert.AreEqual(1, acquired);
            Assert.AreEqual(1, session.Picks.Count);
            Assert.AreEqual(1, session.OfferCount);
            foreach (RunCard card in _db.Cards.Cards)
            {
                object[] values = card.Ops.Select(o => (object)"1").ToArray();
                Assert.DoesNotThrow(() => string.Format(WorldMapTestSupport.Text(card.DescKey), values), card.Id);
            }
        }

        [Test]
        public void 카드_효과_줄에_특성_단계를_쓰면_로드가_실패한다()
        {
            RunTestData data = RunTestData.Shipped();
            data.Cards.Ops[0].op = "TraitTier";
            data.Cards.Ops[0].value = 3f;

            ChapterDataException e = Assert.Throws<ChapterDataException>(() => data.Build());

            StringAssert.Contains("RunSecret_Reward", e.Message);
        }

        [Test]
        public void 설명의_자리표시자가_효과_줄_수와_다르면_로드가_실패한다()
        {
            RunTestData data = RunTestData.Shipped();
            //# 첫 카드의 효과 줄은 1개인데 설명을 효과 줄 4개짜리 카드의 문구로 바꾼다.
            data.Cards.Cards[0].descKey = data.Cards.Cards.First(c => c.cardId == "Evolve_ReaperFrenzy").descKey;

            ChapterDataException e = Assert.Throws<ChapterDataException>(() => data.Build());

            StringAssert.Contains("RunCard_Op", e.Message);
        }

        private sealed class FakeRunBattle : IRunBattleEffects
        {
            public readonly List<string> Calls = new List<string>();

            public void RegisterMonsterTypeBuff(EMonster type, EMonsterStatKind stat, float multiplier)
                => Calls.Add(string.Format("{0} {1} {2:0.00}", type, stat, multiplier));
            public void IncrementSpawnerOutput(EMonster type) => Calls.Add(type + " +1");
            public void ScaleSpawnerPeriodForType(EMonster type, float mul) => Calls.Add(type + " period");
            public void ReplaceSpawnerOutput(EMonster from, EMonster to) => Calls.Add(from + " -> " + to);
            public void ScaleRunMonsterSize(EMonster species, float mul) => Calls.Add(species + " size");
            public void SetRunShotFx(EMonster species, EVisual fx) => Calls.Add(species + " " + fx);
            public void SetRunTraitTier(EMonster species, int tier) => Calls.Add(species + " trait " + tier);
        }
    }
}

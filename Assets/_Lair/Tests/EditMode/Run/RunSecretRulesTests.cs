using System.Collections.Generic;
using System.Linq;
using Lair.Data;
using Lair.RunMode;
using NUnit.Framework;

namespace Lair.Tests.EditMode
{
    //# 숨은 능력 판정 경계 (run-roguelike-build §4.8, RB13 의 슬라이스 1 범위). 특정 능력의 내용을 적지 않고 데이터를 순회한다.
    public class RunSecretRulesTests
    {
        private RunDatabase _db;

        [OneTimeSetUp]
        public void 출하_런_데이터를_한_번_로드한다()
        {
            _db = RunTestKit.ShippedDb();
        }

        //# 능력의 몬스터가 시작 3종에 들어 있는 세션 — 망령·사신·저주술사 삼각형이 아니면 도깨비불·역병귀·환령 삼각형으로.
        private RunSession SessionFor(RunSecret secret, ERace[] nests = null)
        {
            ERace[] picks = RunSliceKit.Races.Contains(secret.Race) ? RunSliceKit.Races : RunSliceKit.NewRaces;
            RunSession session = RunSliceKit.SessionOf(_db, picks);
            return nests == null ? session : new RunSession(picks, nests, 3, 1, _db.Cards, 1);
        }

        //# 능력 몬스터의 둥지가 target 곳이 되도록 다른 몬스터의 둥지를 바꾼다. 출전하지 않은 몬스터(0곳)는 건드리지 않는다.
        private static void RaiseNests(RunSession session, ERace race, int target)
        {
            for (int i = 0; i < session.NestRace.Count && session.NestCountOf(race) > 0 && session.NestCountOf(race) < target; ++i)
            {
                if (session.NestRace[i] != race)
                {
                    session.RecruitNest(i, race);
                }
            }
        }

        //# 조건 종류별 한 걸음. SpeciesCardsAtMost 는 시작 상태가 이미 충족이라 할 일이 없다.
        private static void Step(RunSession session, RunSecret secret, RunSecretCondition condition)
        {
            switch (condition.Kind)
            {
                case ERunSecretCondition.NestCountAtLeast:
                    RaiseNests(session, secret.Race, session.NestCountOf(secret.Race) + 1);
                    break;
                case ERunSecretCondition.CardPickAtLeast:
                    session.RecordPick(condition.CardId, secret.Race, 4);
                    break;
                case ERunSecretCondition.StageAtLeast:
                    session.AdvanceStage();
                    break;
                case ERunSecretCondition.ShopSkipStreakAtLeast:
                    session.BeginShopVisit();
                    session.CloseShopVisit(false);
                    break;
            }
        }

        private static void Meet(RunSession session, RunSecret secret, int shortBy = 0)
        {
            foreach (RunSecretCondition condition in secret.Conditions)
            {
                if (condition.Kind == ERunSecretCondition.NestCountAtLeast)
                {
                    RaiseNests(session, secret.Race, condition.Value - shortBy);
                    continue;
                }
                //# 스테이지 번호는 1 부터라 남은 걸음만 센다.
                int done = condition.Kind == ERunSecretCondition.StageAtLeast ? session.StageLinear : 0;
                for (int i = 0; i < condition.Value - done - shortBy; ++i)
                {
                    Step(session, secret, condition);
                }
            }
        }

        private IEnumerable<RunSecret> CardSecrets => _db.Cards.Secrets.Where(s => s.Conditions.All(c => c.Kind == ERunSecretCondition.CardPickAtLeast));

        private List<string> Find(RunSession session) => RunSecretRules.FindNew(_db.Cards, session);

        [Test]
        public void 아무것도_얻지_않은_런에서는_깨어나지_않는다()
        {
            Assert.IsNotEmpty(_db.Cards.Secrets);
            Assert.IsEmpty(Find(RunSliceKit.Session(_db)));
        }

        [Test]
        public void 각_능력은_경계_직전_0회이고_충족하면_자기만_1회다()
        {
            foreach (RunSecret secret in _db.Cards.Secrets)
            {
                RunSession session = SessionFor(secret);
                Meet(session, secret, 1);
                CollectionAssert.DoesNotContain(Find(session), secret.Id);

                foreach (RunSecretCondition condition in secret.Conditions)
                {
                    Step(session, secret, condition);
                }
                CollectionAssert.AreEqual(new[] { secret.Id }, Find(session));
                CollectionAssert.AreEqual(new[] { secret.Id }, Find(session), "판정은 상태를 바꾸지 않는다");

                session.MarkAwakened(secret.Id);
                session.MarkAwakened(secret.Id);
                Assert.IsEmpty(Find(session));
                Assert.AreEqual(1, session.AwakenedSecrets.Count);

                Meet(session, secret);
                session.AdvanceStage();
                Assert.IsEmpty(Find(session), "다음 전투에서도 다시 깨어나지 않는다");
            }
        }

        [Test]
        public void 같은_카드라도_다른_몬스터가_얻은_것은_세지_않는다()
        {
            Assert.IsNotEmpty(CardSecrets);
            foreach (RunSecret secret in CardSecrets)
            {
                RunSession session = SessionFor(secret);
                Meet(session, secret, 1);
                foreach (ERace other in session.SelectedRaces.Where(r => r != secret.Race))
                {
                    foreach (RunSecretCondition condition in secret.Conditions)
                    {
                        session.RecordPick(condition.CardId, other, 4);
                        session.RecordPick(condition.CardId, other, 4);
                    }
                }

                CollectionAssert.DoesNotContain(Find(session), secret.Id);
            }
        }

        [Test]
        public void 같은_몬스터의_다른_카드는_세지_않는다()
        {
            Assert.IsNotEmpty(CardSecrets);
            foreach (RunSecret secret in CardSecrets)
            {
                RunSession session = SessionFor(secret);
                Meet(session, secret, 1);
                string[] conditionCards = secret.Conditions.Select(c => c.CardId).ToArray();
                foreach (RunCard card in _db.Cards.Cards.Where(c => conditionCards.Contains(c.Id) == false))
                {
                    session.RecordPick(card.Id, secret.Race, 4);
                }

                CollectionAssert.DoesNotContain(Find(session), secret.Id);
            }
        }

        [Test]
        public void 출전하지_않은_몬스터의_능력은_조건을_채워도_깨어나지_않는다()
        {
            foreach (RunSecret secret in _db.Cards.Secrets)
            {
                ERace other = SessionFor(secret).SelectedRaces.First(r => r != secret.Race);
                ERace[] nests = { other, other, other, other, other, other };
                RunSession session = SessionFor(secret, nests);
                Meet(session, secret);

                CollectionAssert.DoesNotContain(Find(session), secret.Id);
            }
        }

        [Test]
        public void 동시에_충족하면_데이터_행_순서로_나오고_깨어난_것만_빠진다()
        {
            RunTestData data = RunTestData.Shipped();
            RunSecretRow first = data.Cards.Secrets[0];
            List<RunSecretRow> secrets = new List<RunSecretRow>(data.Cards.Secrets)
            {
                new RunSecretRow { secretId = "ZZ_Copy", race = first.race, nameKey = first.nameKey, descKey = first.descKey },
                new RunSecretRow { secretId = "AA_Copy", race = first.race, nameKey = first.nameKey, descKey = first.descKey },
            };
            data.Cards.Secrets = secrets.ToArray();
            foreach (string id in new[] { "ZZ_Copy", "AA_Copy" })
            {
                data.Cards.Conditions = data.Cards.Conditions.Concat(data.Cards.Conditions.Where(r => r.secretId == first.secretId)
                    .Select(r => new RunSecret_ConditionRow { secretId = id, conditionIndex = r.conditionIndex, kind = r.kind, value = r.value }).ToArray()).ToArray();
                data.Cards.ConditionCards = data.Cards.ConditionCards.Concat(data.Cards.ConditionCards.Where(r => r.secretId == first.secretId)
                    .Select(r => new RunSecret_Condition_CardRow { secretId = id, conditionIndex = r.conditionIndex, cardId = r.cardId }).ToArray()).ToArray();
                data.Cards.Rewards = data.Cards.Rewards.Concat(data.Cards.Rewards.Where(r => r.secretId == first.secretId)
                    .Select(r => new RunSecret_RewardRow { secretId = id, rewardIndex = r.rewardIndex, op = r.op, value = r.value }).ToArray()).ToArray();
            }
            RunDatabase db = data.Build();
            RunSession session = RunSliceKit.Session(db);
            Meet(session, db.Cards.GetSecret(first.secretId));

            CollectionAssert.AreEqual(new[] { first.secretId, "ZZ_Copy", "AA_Copy" }, RunSecretRules.FindNew(db.Cards, session));
            session.MarkAwakened("ZZ_Copy");
            CollectionAssert.AreEqual(new[] { first.secretId, "AA_Copy" }, RunSecretRules.FindNew(db.Cards, session));
        }

        [Test]
        public void 조합_카드를_가리키는_조건은_대상_두_몬스터_모두의_획득으로_센다()
        {
            RunTestData data = RunTestData.Shipped();
            RunSecretRow secret = data.Cards.Secrets[0];
            string combo = data.Cards.Species.First(s => s.race == secret.race && s.cardId.StartsWith("Combo_")).cardId;
            foreach (RunSecret_Condition_CardRow row in data.Cards.ConditionCards.Where(r => r.secretId == secret.secretId))
            {
                row.cardId = combo;
            }
            foreach (RunSecret_ConditionRow row in data.Cards.Conditions.Where(r => r.secretId == secret.secretId))
            {
                row.value = 1;
            }
            RunDatabase db = data.Build();
            RunSession session = RunSliceKit.Session(db);

            session.RecordPick(combo, null, 4);

            CollectionAssert.Contains(RunSecretRules.FindNew(db.Cards, session), secret.secretId);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using Lair.Data;
using Lair.RunMode;
using NUnit.Framework;

namespace Lair.Tests.EditMode
{
    //# 2B 6종 출하 데이터 정합·독 효과 로드 검증·새 숨은 능력 3개·RB2 20조합 x 영입 대량 검증 (run-roguelike-build §4·§9.3, 게이트 RB2·RB13·RB15).
    public class RunSixSpeciesDataTests
    {
        private RunDatabase _db;
        private FormationDatabase _formation;

        [OneTimeSetUp]
        public void 출하_런_데이터를_한_번_로드한다()
        {
            _db = RunShopKit.BuildRawShipped();
            _formation = FormationTestKit.ShippedDb();
        }

        private static void PickEach(RunSession session, int rounds)
        {
            for (int i = 0; i < rounds; ++i)
            {
                RunSliceKit.PickBoostForEach(session);
            }
        }

        private static void AssertBuildFails(RunTestData data, params string[] fragments)
        {
            ChapterDataException e = Assert.Throws<ChapterDataException>(() => data.Build());
            foreach (string fragment in fragments)
            {
                StringAssert.Contains(fragment, e.Message);
            }
        }

        private static RunCard_OpRow OpRow(RunTestData data, string cardId, string op)
        {
            return data.Cards.Ops.First(r => r.cardId == cardId && r.op == op);
        }

        //# ---------- 6종 출하 데이터 정합 (RB1·RB2) ----------

        [Test]
        public void 출하_카드는_30장이고_숨은_능력_6개는_후보_6종에_하나씩_붙는다()
        {
            Assert.AreEqual(30, _db.Cards.Cards.Count, "공통 강화 3 + 종 강화 6 + 변신 12 + 조합 6 + 채움 3");
            Assert.AreEqual(6, _db.Races.Count);
            Assert.AreEqual(6, _db.Cards.Secrets.Count);
            CollectionAssert.AreEquivalent(_db.Races.ToArray(), _db.Cards.Secrets.Select(s => s.Race).ToArray(), "후보 6종 모두에게 정확히 하나");
            foreach (RunSecret secret in _db.Cards.Secrets)
            {
                Assert.IsNotEmpty(secret.Conditions, secret.Id);
                Assert.IsTrue(secret.Rewards.Any(r => r.Op == ERunOp.TraitTier), secret.Id + " 특성 단계 보상");
            }
        }

        [Test]
        public void RB2_시작_20조합과_조합_카드_모두가_실제_제시에_한_번은_나온다()
        {
            List<List<ERace>> triples = RunTestKit.Combinations(_db.Races, 3);
            Assert.AreEqual(20, triples.Count);
            int searched = 0;
            foreach (List<ERace> triple in triples)
            {
                List<RunCard> combos = _db.Cards.Cards.Where(c => c.Category == ERunCardCategory.Combo && c.Races.All(triple.Contains)).ToList();
                Assert.IsNotEmpty(combos, "조합 카드가 하나도 없는 시작 조합 " + string.Join(",", triple));
                foreach (RunCard combo in combos)
                {
                    ++searched;
                    bool found = false;
                    for (int seed = 1; seed <= 20000 && found == false; ++seed)
                    {
                        RunSession session = RunSliceKit.SessionOf(_db, triple.ToArray(), seed);
                        PickEach(session, 2);
                        found = RunCardOffer.Draw(_db, session, 0, 0).Any(c => c.Card.Id == combo.Id);
                    }
                    Assert.IsTrue(found, combo.Id + " 가 " + string.Join(",", triple) + " 시작의 제시에 한 번도 안 나옴");
                }
            }
            Assert.GreaterOrEqual(searched, 20);
        }

        //# 기획서 §4.1 을 손으로 옮긴 독립 판정 — 영입으로 합류한 몬스터(JoinedRaces)·합류 보정(CardCountOf)을 반영한다.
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
                if (session.JoinedRaces.Contains(race) == false || session.NestCountOf(race) == 0)
                    return "비출전 " + race;
                if (session.CardCountOf(race) < minCards)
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
        public void RB2_시작_20조합_무작위_영입_10000런_9제시에서_자격_없는_카드와_중복이_없고_항상_3장이며_보장이_첫_칸부터_채워진다()
        {
            List<List<ERace>> starts = RunTestKit.Combinations(_db.Races, 3);
            Random master = new Random(20261130);
            List<string> failures = new List<string>();
            for (int run = 0; run < 10000 && failures.Count < 10; ++run)
            {
                List<ERace> order = new List<ERace>(starts[run % starts.Count]);
                for (int i = order.Count - 1; i > 0; --i)
                {
                    int j = master.Next(i + 1);
                    ERace temp = order[i];
                    order[i] = order[j];
                    order[j] = temp;
                }
                ERace[] nests = RunTestKit.ExpectedNests(order).Select(n => n.Value).ToArray();
                RunSession session = new RunSession(order, nests, 3, 1, _db.Cards, master.Next(1, int.MaxValue), _db.Config.joinCardsMin);
                for (int offer = 0; offer < 9; ++offer)
                {
                    int offerIndex = offer % 3;
                    if (offer > 0 && offerIndex == 0)
                    {
                        session.AdvanceStage();
                        int recruits = master.Next(0, 3);
                        for (int r = 0; r < recruits; ++r)
                        {
                            session.RecruitNest(master.Next(session.NestRace.Count), _db.Races[master.Next(_db.Races.Count)]);
                        }
                    }
                    //# 둥지가 남아 있는 대기 보장 몬스터만 첫 칸부터 영입 순서대로 채워져야 한다.
                    List<ERace> guaranteed = session.PendingJoinRaces.Where(race => session.NestCountOf(race) > 0).ToList();
                    List<RunCardChoice> choices = RunCardOffer.Draw(_db, session, offerIndex, 0);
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
                    if (offerIndex == 0)
                    {
                        for (int k = 0; k < Math.Min(guaranteed.Count, 3); ++k)
                        {
                            if (choices[k].Race != guaranteed[k])
                            {
                                failures.Add($"run {run} offer {offer}: 보장 칸 {k} 이 {guaranteed[k]} 가 아님({choices[k].Card.Id}/{choices[k].Race})");
                            }
                        }
                    }
                    RunCardChoice picked = choices[master.Next(3)];
                    session.RecordPick(picked.Card.Id, picked.Race, 4);
                    session.ConsumeJoinGuarantees();
                }
            }
            Assert.IsEmpty(failures, string.Join("\n", failures));
        }

        //# ---------- 독 효과 로드 검증 (§9.3) — 한 케이스에 규칙 하나만 어긴다 ----------

        [Test]
        public void 독_효과는_공통_강화_줄에_쓸_수_없다()
        {
            RunTestData data = RunTestData.Shipped();
            data.Cards.Ops.First(r => r.cardId == "Boost_Hp" && r.opIndex == 0).op = "PoisonDamageMul";

            AssertBuildFails(data, "Boost_Hp", "PoisonDamageMul", "Miar 대상");
        }

        [Test]
        public void 독_효과는_역병귀가_아닌_몬스터가_낀_조합의_지정_없는_줄과_다른_종_지정_줄에_쓸_수_없다()
        {
            RunTestData noOnly = RunTestData.Shipped();
            noOnly.Cards.Ops.First(r => r.cardId == "Combo_Epidemic" && r.opIndex == 0).op = "PoisonDamageMul";
            AssertBuildFails(noOnly, "Combo_Epidemic", "PoisonDamageMul");

            RunTestData otherRace = RunTestData.Shipped();
            otherRace.Cards.OpRaces.First(r => r.cardId == "Combo_RottenLight" && r.opIndex == 1).race = "Ignis";
            AssertBuildFails(otherRace, "Combo_RottenLight", "PoisonDamageMul", "Miar");
        }

        [Test]
        public void 독_효과는_채움_카드_줄에_쓸_수_없다()
        {
            RunTestData data = RunTestData.Shipped();
            RunCard_OpRow row = data.Cards.Ops.First(r => r.cardId == "Filler_Hp");
            row.op = "PoisonStackAdd";
            row.value = 1f;

            AssertBuildFails(data, "Filler_Hp", "PoisonStackAdd");
        }

        [Test]
        public void 출하_독_효과는_역병귀_대상_줄과_역병귀_숨은_능력에만_있다()
        {
            int poisonOps = 0;
            foreach (RunCard card in _db.Cards.Cards)
            {
                foreach (RunOp op in card.Ops)
                {
                    if (op.Op != ERunOp.PoisonDamageMul && op.Op != ERunOp.PoisonStackAdd)
                        continue;
                    ++poisonOps;
                    IEnumerable<ERace> targets = op.OnlyRace.HasValue ? new[] { op.OnlyRace.Value } : (IEnumerable<ERace>)card.Races;
                    Assert.IsNotEmpty(targets, card.Id);
                    Assert.IsTrue(targets.All(t => t == RunCardDatabase.PoisonRace), card.Id);
                    Assert.IsFalse(card.Category == ERunCardCategory.Boost && op.Op == ERunOp.PoisonStackAdd, card.Id + " 강화 카드의 독 중첩");
                }
            }
            Assert.AreEqual(4, poisonOps, "독 강화 1 + 변신 2 + 조합 1");
            foreach (RunSecret secret in _db.Cards.Secrets.Where(s => s.Rewards.Any(r => r.Op == ERunOp.PoisonDamageMul || r.Op == ERunOp.PoisonStackAdd)))
            {
                Assert.AreEqual(RunCardDatabase.PoisonRace, secret.Race, secret.Id);
            }
        }

        [TestCase("Evolve_PlagueBloat", "PoisonStackAdd", 0f)]
        [TestCase("Evolve_PlagueBloat", "PoisonStackAdd", -1f)]
        [TestCase("Evolve_PlagueSpit", "PoisonDamageMul", 0f)]
        [TestCase("Evolve_PlagueSpit", "PoisonDamageMul", -0.5f)]
        public void 독_효과_수치가_0_이하면_로드에_실패한다(string cardId, string op, float value)
        {
            RunTestData data = RunTestData.Shipped();
            OpRow(data, cardId, op).value = value;

            AssertBuildFails(data, cardId, "맞지 않음");
        }

        [Test]
        public void 독_중첩_상한_카드는_강화_분류에_쓸_수_없다()
        {
            RunTestData data = RunTestData.Shipped();
            RunCard_OpRow row = OpRow(data, "Boost_PlagueVenom", "PoisonDamageMul");
            row.op = "PoisonStackAdd";
            row.value = 2f;

            AssertBuildFails(data, "Boost_PlagueVenom", "배율 효과만");
        }

        [TestCase("PoisonDamageMul", 1.2f)]
        [TestCase("PoisonStackAdd", 2f)]
        public void 독_효과는_역병귀가_아닌_숨은_능력_보상에_쓸_수_없다(string op, float value)
        {
            RunTestData data = RunTestData.Shipped();
            RunSecret_RewardRow row = data.Cards.Rewards.First(r => r.secretId == "Secret_Wraith");
            row.op = op;
            row.value = value;

            AssertBuildFails(data, "Secret_Wraith", "Miar 숨은 능력에만");
        }

        [Test]
        public void 역병귀_숨은_능력_보상의_독_중첩은_양의_정수만_통과한다()
        {
            RunTestData ok = RunTestData.Shipped();
            RunSecret_RewardRow okRow = ok.Cards.Rewards.First(r => r.secretId == "Secret_Plague" && r.rewardIndex == 1);
            okRow.op = "PoisonStackAdd";
            okRow.value = 2f;
            Assert.DoesNotThrow(() => ok.Build());

            foreach (float bad in new[] { 1.5f, 0f, -1f })
            {
                RunTestData data = RunTestData.Shipped();
                RunSecret_RewardRow row = data.Cards.Rewards.First(r => r.secretId == "Secret_Plague" && r.rewardIndex == 1);
                row.op = "PoisonStackAdd";
                row.value = bad;

                AssertBuildFails(data, "Secret_Plague", "쓸 수 없음");
            }
        }

        [Test]
        public void ERunOp에는_넉백_첫_소환_강타_같은_유물_티어_전용_값이_없고_독_2종은_끝에_붙어_정수가_고정이다()
        {
            string[] names = Enum.GetNames(typeof(ERunOp));

            foreach (string forbidden in new[] { "Knockback", "FirstSpawn", "Strike", "Burn", "HeroAttack" })
            {
                Assert.IsFalse(names.Any(n => n.Contains(forbidden)), forbidden);
            }
            Assert.AreEqual(9, (int)ERunOp.TraitTier);
            Assert.AreEqual(10, (int)ERunOp.Coin);
            Assert.AreEqual(11, (int)ERunOp.PoisonDamageMul);
            Assert.AreEqual(12, (int)ERunOp.PoisonStackAdd);
            Assert.AreEqual(13, names.Length);
        }

        //# ---------- 독 효과 적용 경로 (카드 → 전투 표면) ----------

        private RunCardApplier ApplierWith(RunEffectRecorder battle)
        {
            return new RunCardApplier(battle, RunSliceKit.Session(_db), _db, _formation);
        }

        [Test]
        public void 변신_카드의_독_중첩은_정수로_전투_표면에_닿고_나머지_줄은_역병귀에게만_간다()
        {
            RunEffectRecorder battle = new RunEffectRecorder();
            RunCardApplier applier = ApplierWith(battle);

            applier.ApplyCard(_db.Cards.GetCard("Evolve_PlagueBloat"), ERace.Miar, 4);

            EffectCall stack = battle.Calls.Single(c => c.Method == "PoisonStack");
            Assert.AreEqual(2f, stack.Value, 1e-5f);
            Assert.IsTrue(battle.Calls.Where(c => c.Method != "Replace").All(c => c.Monster == _formation.MonstersOf(ERace.Miar)[0]));
            Assert.AreEqual(5, battle.Calls.Count(c => c.Method != "Replace"), "크기·HP·독 중첩·이동·주기");
        }

        [Test]
        public void 독_조합_카드는_지정_줄대로_도깨비불_HP와_역병귀_독_피해에만_닿는다()
        {
            RunEffectRecorder battle = new RunEffectRecorder();
            RunCardApplier applier = ApplierWith(battle);

            applier.ApplyCard(_db.Cards.GetCard("Combo_RottenLight"), null, 4);

            List<EffectCall> effects = battle.Calls.Where(c => c.Method != "Replace").ToList();
            Assert.AreEqual(2, effects.Count);
            Assert.AreEqual(_formation.MonstersOf(ERace.Ignis)[0], effects[0].Monster);
            Assert.AreEqual("Hp", effects[0].Stat);
            Assert.AreEqual(_formation.MonstersOf(ERace.Miar)[0], effects[1].Monster);
            Assert.AreEqual("PoisonDamage", effects[1].Stat);
            Assert.AreEqual(1.35f, effects[1].Value, 1e-5f);
        }

        [Test]
        public void 출하_숨은_능력_6개의_보상은_자기_몬스터에게만_닿고_보유_카드_수와_획득_기록을_바꾸지_않는다()
        {
            foreach (RunSecret secret in _db.Cards.Secrets)
            {
                ERace[] picks = RunSliceKit.Races.Contains(secret.Race) ? RunSliceKit.Races : RunSliceKit.NewRaces;
                RunSession session = RunSliceKit.SessionOf(_db, picks);
                PickEach(session, 1);
                RunEffectRecorder battle = new RunEffectRecorder();
                int cards = session.CardCountOf(secret.Race);
                int pickCount = session.Picks.Count;

                new RunCardApplier(battle, session, _db, _formation).ApplySecret(secret);

                Assert.AreEqual(secret.Rewards.Count, battle.Calls.Count, secret.Id);
                EMonster own = _formation.MonstersOf(secret.Race)[0];
                Assert.IsTrue(battle.Calls.All(c => c.Monster == own), secret.Id);
                Assert.AreEqual(cards, session.CardCountOf(secret.Race), secret.Id);
                Assert.AreEqual(pickCount, session.Picks.Count, secret.Id);
                Assert.IsTrue(battle.Calls.Any(c => c.Method == "Trait" && Math.Abs(c.Value - 3f) < 1e-5f), secret.Id + " 특성 3단계");
            }
        }

        //# ---------- 새 숨은 능력 3개 (RB13) ----------

        private List<string> Find(RunSession session) => RunSecretRules.FindNew(_db.Cards, session);

        [Test]
        public void 도깨비불_능력은_영입으로_채운_둥지가_2곳에서는_아직이고_3곳에서_깨어난다()
        {
            RunSession session = RunSliceKit.Session(_db);
            Assert.IsTrue(session.RecruitNest(0, ERace.Ignis));
            Assert.IsTrue(session.RecruitNest(1, ERace.Ignis));
            Assert.AreEqual(2, session.NestCountOf(ERace.Ignis));
            CollectionAssert.DoesNotContain(Find(session), "Secret_Wisp");

            Assert.IsFalse(session.RecruitNest(1, ERace.Ignis), "이미 도깨비불인 둥지는 늘지 않는다");
            CollectionAssert.DoesNotContain(Find(session), "Secret_Wisp");
            Assert.IsTrue(session.RecruitNest(3, ERace.Ignis));

            CollectionAssert.AreEqual(new[] { "Secret_Wisp" }, Find(session));
        }

        [Test]
        public void 도깨비불_둥지가_모두_벤치되면_충족했던_능력도_판정하지_않는다()
        {
            RunSession session = RunSliceKit.Session(_db);
            session.RecruitNest(0, ERace.Ignis);
            session.RecruitNest(1, ERace.Ignis);
            session.RecruitNest(3, ERace.Ignis);
            Assert.IsNotEmpty(Find(session));
            session.RecruitNest(0, ERace.Nox);
            session.RecruitNest(1, ERace.Nox);
            session.RecruitNest(3, ERace.Nox);

            Assert.AreEqual(0, session.NestCountOf(ERace.Ignis));
            CollectionAssert.DoesNotContain(Find(session), "Secret_Wisp");
        }

        [TestCase(ERace.Miar, "Boost_Hp", "Secret_Plague")]
        [TestCase(ERace.Phantas, "Boost_PhantomStep", "Secret_Phantom")]
        public void 합류_보정은_카드_획득_조건에_세지_않고_실제_획득_2장에서만_깨어난다(ERace race, string cardId, string secretId)
        {
            RunSession session = RunSliceKit.Session(_db);
            PickEach(session, 3);
            Assert.IsTrue(session.RecruitNest(0, race));
            Assert.GreaterOrEqual(session.CardCountOf(race), 3, "합류 보정으로 보유 카드 수는 이미 충분하다");
            CollectionAssert.DoesNotContain(Find(session), secretId);

            session.RecordPick(cardId == "Boost_Hp" ? "Boost_Power" : "Boost_Hp", race, 4);
            session.RecordPick(cardId, race, 4);
            CollectionAssert.DoesNotContain(Find(session), secretId, "조건 카드 1장 + 다른 카드는 부족");

            session.RecordPick(cardId, race, 4);

            Assert.AreEqual(1, Find(session).Count(id => id == secretId));
        }

        [Test]
        public void 깨어난_능력은_몬스터가_벤치됐다_돌아와도_다시_깨어나지_않는다()
        {
            RunSession session = RunSliceKit.Session(_db);
            session.RecruitNest(0, ERace.Miar);
            session.RecordPick("Boost_Hp", ERace.Miar, 4);
            session.RecordPick("Boost_Hp", ERace.Miar, 4);
            CollectionAssert.Contains(Find(session), "Secret_Plague");
            session.MarkAwakened("Secret_Plague");

            session.RecruitNest(0, ERace.Nox);
            Assert.AreEqual(0, session.NestCountOf(ERace.Miar));
            session.RecruitNest(0, ERace.Miar);

            CollectionAssert.DoesNotContain(Find(session), "Secret_Plague");
            CollectionAssert.Contains(session.AwakenedSecrets, "Secret_Plague");
        }
    }
}

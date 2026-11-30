using System;
using System.Collections.Generic;
using System.Linq;
using Lair.Data;
using Lair.RunMode;
using NUnit.Framework;

namespace Lair.Tests.EditMode
{
    //# 2B 영입·합류·벤치·티어·종류 보너스·영입 가중치의 엣지 (run-roguelike-build §5.4·§5.5, 게이트 RB15·RB16 ③⑤). 정상 케이스는 RunRecruitTests 가 맡는다.
    public class RunRecruitEdgeTests
    {
        private RunDatabase _db;
        private FormationDatabase _formation;
        private readonly List<string> _acquired = new List<string>();

        [OneTimeSetUp]
        public void 출하_런_데이터를_한_번_로드한다()
        {
            _db = RunShopKit.BuildRawShipped();
            _formation = FormationTestKit.ShippedDb();
        }

        [SetUp]
        public void 획득_기록을_비운다()
        {
            _acquired.Clear();
        }

        private static void PickEach(RunSession session, int rounds)
        {
            for (int i = 0; i < rounds; ++i)
            {
                RunSliceKit.PickBoostForEach(session);
            }
        }

        private RunSession Funded(int seed, int coins) => RunShopKit.Funded(_db, seed, coins);

        private EMonster Base(ERace race) => _formation.MonstersOf(race)[0];

        private static int NestOf(RunSession session, ERace race)
        {
            for (int i = 0; i < session.NestRace.Count; ++i)
            {
                if (session.NestRace[i] == race)
                    return i;
            }
            return -1;
        }

        private static int NestNot(RunSession session, ERace race)
        {
            for (int i = 0; i < session.NestRace.Count; ++i)
            {
                if (session.NestRace[i] != race)
                    return i;
            }
            return -1;
        }

        //# 카드·티어·변신·숨은 능력을 쌓은 사신(Nox)의 둥지 2곳을 영입으로 덮어 벤치한 세션. 대기 보장 = [도깨비불, 역병귀].
        private RunSession BenchedNox(int seed)
        {
            RunSession session = RunSliceKit.Session(_db, seed);
            session.AddCoins(500);
            PickEach(session, 2);
            session.RecordPick("Evolve_ReaperThrow", ERace.Nox, 4);
            session.AdvanceTier(ERace.Nox);
            session.AdvanceTier(ERace.Nox);
            session.MarkAwakened("Secret_Reaper");
            session.RecruitNest(0, ERace.Ignis);
            session.RecruitNest(3, ERace.Miar);
            return session;
        }

        //# ---------- 영입 칸 엣지 ----------

        [Test]
        public void 재합류는_합류_목록과_보장_대기와_카드_보정을_다시_만들지_않는다()
        {
            RunSession session = RunSliceKit.Session(_db);
            PickEach(session, 2);
            Assert.IsTrue(session.RecruitNest(0, ERace.Ignis));
            session.ConsumeJoinGuarantees();
            int bonus = session.CardCountOf(ERace.Ignis);
            Assert.IsTrue(session.RecruitNest(0, ERace.Nox), "도깨비불을 벤치");
            Assert.AreEqual(0, session.NestCountOf(ERace.Ignis));
            PickEach(session, 1);

            Assert.IsTrue(session.RecruitNest(0, ERace.Ignis));

            Assert.IsEmpty(session.PendingJoinRaces, "재합류는 보장을 다시 걸지 않는다");
            Assert.AreEqual(bonus, session.CardCountOf(ERace.Ignis), "다른 몬스터의 카드가 늘어도 재합류 보정은 없다");
            Assert.AreEqual(1, session.JoinedRaces.Count(r => r == ERace.Ignis));
            Assert.AreEqual(4, session.JoinedRaces.Count);
        }

        [Test]
        public void 세션은_같은_몬스터_영입과_범위_밖_둥지를_거절하고_아무것도_바꾸지_않는다()
        {
            RunSession session = RunSliceKit.Session(_db);
            ERace[] before = session.NestRace.ToArray();

            Assert.IsFalse(session.RecruitNest(0, ERace.Nox), "둥지 0 은 이미 사신");
            Assert.IsFalse(session.RecruitNest(-1, ERace.Ignis));
            Assert.IsFalse(session.RecruitNest(6, ERace.Ignis));

            CollectionAssert.AreEqual(before, session.NestRace.ToArray());
            Assert.IsEmpty(session.PendingJoinRaces);
            Assert.AreEqual(3, session.JoinedRaces.Count);
            Assert.AreEqual(0, session.CardCountOf(ERace.Ignis), "거절된 영입은 합류 보정을 남기지 않는다");
        }

        [Test]
        public void 영입_칸과_같은_몬스터인_둥지는_결정적으로_선택_불가이고_엽전이_그대로다()
        {
            bool found = false;
            for (int seed = 1; seed <= 600 && found == false; ++seed)
            {
                RunSession session = Funded(seed, 500);
                RunShop shop = new RunShop(_db, session);
                for (int slot = 0; slot < shop.Recruits.Count && found == false; ++slot)
                {
                    int same = NestOf(session, shop.Recruits[slot].Race);
                    if (same < 0)
                        continue;
                    found = true;
                    ERace[] before = session.NestRace.ToArray();

                    Assert.IsFalse(shop.CanRecruit(slot, same));
                    Assert.IsFalse(shop.TryRecruit(slot, same));

                    Assert.AreEqual(500, session.Coins);
                    Assert.IsFalse(shop.Recruits[slot].Bought);
                    CollectionAssert.AreEqual(before, session.NestRace.ToArray());
                    Assert.IsTrue(shop.CanRecruit(slot, NestNot(session, shop.Recruits[slot].Race)), "다른 몬스터의 둥지는 선택 가능");
                }
            }
            Assert.IsTrue(found, "출전 중 몬스터가 영입 칸에 나오는 시드를 못 찾음");
        }

        [Test]
        public void 범위_밖_칸_번호와_둥지_번호와_닫은_뒤의_영입은_거절된다()
        {
            RunSession session = Funded(1, 500);
            RunShop shop = new RunShop(_db, session);
            int nest = NestNot(session, shop.Recruits[0].Race);

            Assert.IsFalse(shop.TryRecruit(-1, nest));
            Assert.IsFalse(shop.TryRecruit(2, nest));
            Assert.IsFalse(shop.TryRecruit(0, -1));
            Assert.IsFalse(shop.TryRecruit(0, 6));
            Assert.IsFalse(shop.CanRecruit(-1, nest));
            Assert.IsFalse(shop.CanRecruit(0, 6));
            Assert.AreEqual(500, session.Coins);

            shop.Close();

            Assert.IsFalse(shop.CanRecruit(0, nest));
            Assert.IsFalse(shop.TryRecruit(0, nest));
            Assert.AreEqual(500, session.Coins);
        }

        [Test]
        public void 엽전이_부족한_영입은_엽전_둥지_합류_보정_구매_표시를_모두_그대로_둔다()
        {
            for (int seed = 1; seed <= 50; ++seed)
            {
                RunSession session = Funded(seed, 79);
                RunShop shop = new RunShop(_db, session);
                ERace race = shop.Recruits[0].Race;
                int nest = NestNot(session, race);
                ERace[] nests = session.NestRace.ToArray();
                ERace[] joined = session.JoinedRaces.ToArray();
                Assert.IsTrue(shop.CanRecruit(0, nest), "엽전만 모자란 상태 seed " + seed);

                Assert.IsFalse(shop.TryRecruit(0, nest), "seed " + seed);

                Assert.AreEqual(79, session.Coins);
                CollectionAssert.AreEqual(nests, session.NestRace.ToArray());
                CollectionAssert.AreEqual(joined, session.JoinedRaces.ToArray());
                Assert.IsEmpty(session.PendingJoinRaces);
                if (joined.Contains(race) == false)
                {
                    Assert.AreEqual(0, session.CardCountOf(race), "새 몬스터의 합류 보정이 새지 않는다");
                }
                Assert.IsFalse(shop.Recruits[0].Bought);

                shop.Close();
                Assert.AreEqual(1, session.ShopSkipStreak, "구매가 없었으니 빈손 연속 +1");
            }
        }

        [Test]
        public void 엽전이_정확히_80이면_영입되고_잔액이_0이며_다음_영입은_거절된다()
        {
            RunSession session = Funded(3, 80);
            RunShop shop = new RunShop(_db, session);
            ERace race = shop.Recruits[0].Race;
            int nest = NestNot(session, race);

            Assert.IsTrue(shop.TryRecruit(0, nest));

            Assert.AreEqual(0, session.Coins);
            Assert.AreEqual(race, session.NestRace[nest]);
            Assert.IsFalse(shop.TryRecruit(1, NestNot(session, shop.Recruits[1].Race)));
            Assert.AreEqual(0, session.Coins);
        }

        [Test]
        public void 새로고침은_영입_칸을_다시_추첨하고_구매_표시를_지우며_유물_칸은_그대로다()
        {
            bool changedByRefresh = false;
            for (int seed = 1; seed <= 200; ++seed)
            {
                RunSession session = Funded(seed, 500);
                RunShop shop = new RunShop(_db, session);
                ERace[] before = shop.Recruits.Select(r => r.Race).ToArray();
                string relicBefore = shop.MerchantRelic == null ? null : shop.MerchantRelic.Relic.Id;

                Assert.IsTrue(shop.TryRefresh());
                ERace[] after = shop.Recruits.Select(r => r.Race).ToArray();

                Assert.AreEqual(2, after.Length);
                Assert.AreNotEqual(after[0], after[1]);
                string relicAfter = shop.MerchantRelic == null ? null : shop.MerchantRelic.Relic.Id;
                Assert.AreEqual(relicBefore, relicAfter);
                changedByRefresh |= after.SequenceEqual(before) == false;

                RunSession twin = Funded(seed, 500);
                RunShop twinShop = new RunShop(_db, twin);
                twinShop.TryRefresh();
                CollectionAssert.AreEqual(after, twinShop.Recruits.Select(r => r.Race).ToArray(), "같은 시드·같은 새로고침 횟수는 같은 영입 칸 seed " + seed);
            }
            Assert.IsTrue(changedByRefresh, "200 시드 중 한 번도 영입 칸이 바뀌지 않음");

            RunSession buyer = Funded(7, 500);
            RunShop buyerShop = new RunShop(_db, buyer);
            Assert.IsTrue(buyerShop.TryRecruit(0, NestNot(buyer, buyerShop.Recruits[0].Race)));
            Assert.IsTrue(buyerShop.Recruits[0].Bought);

            Assert.IsTrue(buyerShop.TryRefresh());

            Assert.AreEqual(2, buyerShop.Recruits.Count);
            Assert.IsTrue(buyerShop.Recruits.All(r => r.Bought == false), "새로고침으로 다시 뽑은 영입 칸은 구매 전");
        }

        [Test]
        public void 영입_칸_추첨은_일반_칸_진열을_바꾸지_않는다()
        {
            RunDatabase with = RunShopKit.Build(s =>
            {
                s.Shop.generalSlotCount = 2;
                s.Shop.recruitSlotCount = 2;
            });
            RunDatabase without = RunShopKit.Build(s =>
            {
                s.Shop.generalSlotCount = 2;
                s.Shop.recruitSlotCount = 0;
            });
            for (int seed = 1; seed <= 100; ++seed)
            {
                RunShop a = new RunShop(with, RunShopKit.Funded(with, seed, 100));
                RunShop b = new RunShop(without, RunShopKit.Funded(without, seed, 100));

                Assert.AreEqual(2, a.Recruits.Count);
                Assert.AreEqual(0, b.Recruits.Count);
                CollectionAssert.AreEqual(RunShopKit.ItemIds(b), RunShopKit.ItemIds(a), "seed " + seed);

                a.TryRefresh();
                b.TryRefresh();
                CollectionAssert.AreEqual(RunShopKit.ItemIds(b), RunShopKit.ItemIds(a), "새로고침 후 seed " + seed);
            }
        }

        //# ---------- 벤치(둥지 0곳) 보존·복원 (RB15) ----------

        [Test]
        public void 벤치된_몬스터는_카드_티어_변신_숨은_능력을_보존하고_재영입에서_그대로_돌아온다()
        {
            RunSession session = BenchedNox(1);
            int cards = session.CardCountOf(ERace.Nox);
            int grade = RunGrowth.GradeOf(cards, _db.Config.growthCardCounts);

            Assert.AreEqual(3, cards, "강화 2 + 변신 1");
            Assert.AreEqual(0, session.NestCountOf(ERace.Nox));
            Assert.AreEqual(4, session.ActiveRaceCount, "벤치된 몬스터는 종류 수에서 빠진다");
            CollectionAssert.Contains(session.JoinedRaces, ERace.Nox);
            Assert.AreEqual(2, session.TierOf(ERace.Nox));
            CollectionAssert.Contains(session.AwakenedSecrets, "Secret_Reaper");

            Assert.IsTrue(session.RecruitNest(3, ERace.Nox));

            Assert.AreEqual(1, session.NestCountOf(ERace.Nox));
            Assert.AreEqual(cards, session.CardCountOf(ERace.Nox));
            Assert.AreEqual(grade, RunGrowth.GradeOf(session.CardCountOf(ERace.Nox), _db.Config.growthCardCounts));
            Assert.AreEqual(2, session.TierOf(ERace.Nox));
            CollectionAssert.AreEqual(new[] { ERace.Ignis, ERace.Miar }, session.PendingJoinRaces.ToArray(), "재합류는 보장을 늘리지 않는다");
            Assert.IsFalse(RunCardRules.IsEligible(_db.Cards.GetCard("Evolve_ReaperFrenzy"), ERace.Nox, session, _db.Cards), "변신 갈래는 복원 뒤에도 닫혀 있다");
            Assert.IsFalse(RunCardRules.IsEligible(_db.Cards.GetCard("Evolve_ReaperThrow"), ERace.Nox, session, _db.Cards));
            Assert.IsTrue(RunCardRules.IsEligible(_db.Cards.GetCard("Boost_Hp"), ERace.Nox, session, _db.Cards), "강화는 상한 3 미만이라 다시 나온다");
            CollectionAssert.DoesNotContain(RunSecretRules.FindNew(_db.Cards, session), "Secret_Reaper", "깨어난 능력은 다시 깨어나지 않는다");
        }

        [Test]
        public void 벤치된_몬스터는_영입_후보로_다시_나오고_영입하면_상태가_복원된다()
        {
            bool found = false;
            for (int seed = 1; seed <= 400 && found == false; ++seed)
            {
                RunSession session = BenchedNox(seed);
                RunShop shop = new RunShop(_db, session);
                int slot = -1;
                for (int i = 0; i < shop.Recruits.Count; ++i)
                {
                    if (shop.Recruits[i].Race == ERace.Nox)
                    {
                        slot = i;
                    }
                }
                if (slot < 0)
                    continue;
                found = true;
                int cards = session.CardCountOf(ERace.Nox);

                Assert.IsTrue(shop.TryRecruit(slot, 3));

                Assert.AreEqual(ERace.Nox, session.NestRace[3]);
                Assert.AreEqual(cards, session.CardCountOf(ERace.Nox));
                Assert.AreEqual(2, session.TierOf(ERace.Nox));
                CollectionAssert.AreEqual(new[] { ERace.Ignis, ERace.Miar }, session.PendingJoinRaces.ToArray());
                CollectionAssert.Contains(session.AwakenedSecrets, "Secret_Reaper");
            }
            Assert.IsTrue(found, "벤치된 몬스터가 영입 칸에 나오는 시드를 못 찾음");
        }

        [Test]
        public void 벤치된_몬스터는_카드_제시와_상점_강화_카드_티어_상품_대상에서_빠진다()
        {
            for (int seed = 1; seed <= 300; ++seed)
            {
                RunSession session = BenchedNox(seed);
                for (int offerIndex = 0; offerIndex < 3; ++offerIndex)
                {
                    foreach (RunCardChoice choice in RunCardOffer.Draw(_db, session, offerIndex, 0))
                    {
                        Assert.AreNotEqual(ERace.Nox, choice.Race, "seed " + seed + " " + choice.Card.Id);
                        CollectionAssert.DoesNotContain(choice.Card.Races, ERace.Nox, choice.Card.Id);
                    }
                }
            }
            for (int seed = 1; seed <= 200; ++seed)
            {
                RunShop shop = new RunShop(_db, BenchedNox(seed));
                foreach (RunShopSlot slot in shop.Items)
                {
                    if (slot.Item.Kind == ERunShopKind.BoostCard || slot.Item.Kind == ERunShopKind.TierUp)
                    {
                        Assert.AreNotEqual(ERace.Nox, slot.Race, "seed " + seed);
                    }
                }
            }
        }

        [Test]
        public void 합류_보장은_둥지_0곳이_된_영입_몬스터를_건너뛰고_다음_영입_몬스터가_첫_칸을_채운다()
        {
            for (int seed = 1; seed <= 200; ++seed)
            {
                RunSession session = RunSliceKit.Session(_db, seed);
                session.RecruitNest(0, ERace.Ignis);
                session.RecruitNest(0, ERace.Miar);

                List<RunCardChoice> choices = RunCardOffer.Draw(_db, session, 0, 0);

                CollectionAssert.AreEqual(new[] { ERace.Ignis, ERace.Miar }, session.PendingJoinRaces.ToArray());
                Assert.AreEqual(0, session.NestCountOf(ERace.Ignis));
                Assert.AreEqual(3, choices.Count, "seed " + seed);
                Assert.AreEqual(ERace.Miar, choices[0].Race, "seed " + seed);
                Assert.IsTrue(choices.All(c => c.Race != ERace.Ignis), "seed " + seed);
                Assert.AreEqual(3, RunSliceKit.Keys(choices).Distinct().Count());
            }
        }

        //# ---------- 합류 보정이 자격·성장에 미치는 영향 ----------

        [Test]
        public void 합류_보정은_영입_즉시_변신과_조합_자격을_열고_카드가_없으면_조합은_열리지_않는다()
        {
            RunSession rich = RunSliceKit.Session(_db);
            PickEach(rich, 2);
            RunCard evolve = _db.Cards.GetCard("Evolve_WispShot");
            RunCard combo = _db.Cards.GetCard("Combo_RottenLight");
            Assert.IsFalse(RunCardRules.IsEligible(evolve, ERace.Ignis, rich, _db.Cards), "출전 전");

            Assert.IsTrue(rich.RecruitNest(0, ERace.Ignis));
            Assert.IsFalse(RunCardRules.IsEligible(combo, null, rich, _db.Cards), "역병귀가 아직 출전 전");
            Assert.IsTrue(rich.RecruitNest(4, ERace.Miar));

            Assert.AreEqual(2, rich.CardCountOf(ERace.Ignis), "카드 2장 x 4종 평균 2");
            Assert.AreEqual(2, rich.CardCountOf(ERace.Miar));
            Assert.IsTrue(RunCardRules.IsEligible(evolve, ERace.Ignis, rich, _db.Cards));
            Assert.IsTrue(RunCardRules.IsEligible(combo, null, rich, _db.Cards), "보정 2장씩이라 조합 자격 충족");

            RunSession poor = RunSliceKit.Session(_db);
            poor.RecruitNest(0, ERace.Ignis);
            poor.RecruitNest(4, ERace.Miar);

            Assert.AreEqual(1, poor.CardCountOf(ERace.Ignis), "하한 1");
            Assert.IsTrue(RunCardRules.IsEligible(evolve, ERace.Ignis, poor, _db.Cards), "변신은 1장부터");
            Assert.IsFalse(RunCardRules.IsEligible(combo, null, poor, _db.Cards), "조합은 2장부터");
        }

        [Test]
        public void 합류_보정만으로_오른_성장_등급은_동기화가_둥지_출력에_반영하고_보정_1이면_반영하지_않는다()
        {
            RunSession boosted = RunSliceKit.Session(_db);
            PickEach(boosted, 2);
            boosted.RecruitNest(0, ERace.Ignis);
            RunEffectRecorder battle = new RunEffectRecorder();

            new RunCardApplier(battle, boosted, _db, _formation).SyncGrowth();

            EffectCall replace = battle.Calls.Single(c => c.Method == "Replace" && c.Monster == Base(ERace.Ignis));
            Assert.AreEqual(_formation.MonstersOf(ERace.Ignis)[1], replace.To, "보정 2장 = 성장 2등급");

            RunSession plain = RunSliceKit.Session(_db);
            plain.RecruitNest(0, ERace.Ignis);
            RunEffectRecorder quiet = new RunEffectRecorder();

            new RunCardApplier(quiet, plain, _db, _formation).SyncGrowth();

            Assert.IsFalse(quiet.Calls.Any(c => c.Method == "Replace" && c.Monster == Base(ERace.Ignis)));
        }

        //# ---------- 티어 (RB16 ③⑤) ----------

        [Test]
        public void 처음_합류한_몬스터는_T0이고_합류_보정은_티어를_올리지_않으며_첫_티어_상품은_150이다()
        {
            RunSession probe = RunSliceKit.Session(_db);
            PickEach(probe, 4);
            probe.RecruitNest(0, ERace.Ignis);
            Assert.AreEqual(0, probe.TierOf(ERace.Ignis));
            Assert.AreEqual(4, probe.CardCountOf(ERace.Ignis), "보정은 카드 수만 올린다");

            RunShop shop = RunShopKit.FindShop(_db,
                s => s.Items.Any(i => i.Item.Kind == ERunShopKind.TierUp && i.Race == ERace.Ignis),
                s =>
                {
                    PickEach(s, 4);
                    s.RecruitNest(0, ERace.Ignis);
                }, 500, out RunSession session);
            int index = shop.Items.ToList().FindIndex(i => i.Item.Kind == ERunShopKind.TierUp && i.Race == ERace.Ignis);

            Assert.AreEqual(1, shop.Items[index].NextTier);
            Assert.AreEqual(150, shop.Items[index].Price);
            Assert.IsTrue(shop.TryBuyTier(index));
            Assert.AreEqual(1, session.TierOf(ERace.Ignis));
            Assert.AreEqual(0, session.TierOf(ERace.Lemur));
            Assert.AreEqual(350, session.Coins);
        }

        [Test]
        public void 티어는_영입으로_둥지가_늘고_성장_등급이_올라도_몬스터_단위로_유지된다()
        {
            RunSession session = RunSliceKit.Session(_db);
            session.AdvanceTier(ERace.Lemur);
            Assert.IsTrue(session.RecruitNest(0, ERace.Lemur));
            PickEach(session, 4);
            RunEffectRecorder battle = new RunEffectRecorder();

            new RunCardApplier(battle, session, _db, _formation).SyncGrowth();

            Assert.AreEqual(3, session.NestCountOf(ERace.Lemur));
            Assert.IsTrue(battle.Calls.Any(c => c.Method == "Replace" && c.Monster == Base(ERace.Lemur)), "성장 등급이 올랐다");
            Assert.AreEqual(1, session.TierOf(ERace.Lemur));
            Assert.AreEqual(0, session.TierOf(ERace.Nox));
            Assert.AreEqual(0, session.TierOf(ERace.Hexia));
        }

        [Test]
        public void 벤치에서_돌아온_몬스터는_티어가_복원되고_상점은_그_다음_티어를_가격과_함께_진열한다()
        {
            RunShop shop = RunShopKit.FindShop(_db,
                s => s.Items.Any(i => i.Item.Kind == ERunShopKind.TierUp && i.Race == ERace.Nox),
                s =>
                {
                    s.AdvanceTier(ERace.Nox);
                    s.AdvanceTier(ERace.Nox);
                    s.RecruitNest(0, ERace.Ignis);
                    s.RecruitNest(3, ERace.Miar);
                    s.RecruitNest(3, ERace.Nox);
                }, 500, out RunSession session);
            int index = shop.Items.ToList().FindIndex(i => i.Item.Kind == ERunShopKind.TierUp && i.Race == ERace.Nox);

            Assert.AreEqual(2, session.TierOf(ERace.Nox));
            Assert.AreEqual(3, shop.Items[index].NextTier);
            Assert.AreEqual(200, shop.Items[index].Price);
            Assert.IsTrue(shop.TryBuyTier(index));
            Assert.AreEqual(3, session.TierOf(ERace.Nox));
            Assert.IsFalse(session.AdvanceTier(ERace.Nox), "T3 가 최대");
        }

        //# ---------- 합류 보장 (VM) ----------

        private RunCardPopupViewModel MakeVm(RunSession session, int offerIndex, params int[] percents)
        {
            return new RunCardPopupViewModel(session, _db, new FakeSoulRandom(percents), offerIndex, "부제",
                WorldMapTestSupport.Text, race => race.ToString(), (choice, grade) => _acquired.Add(choice.Card.Id));
        }

        private RunSession RecruitedIgnis(int seed)
        {
            RunSession session = RunSliceKit.Session(_db, seed);
            session.RecruitNest(0, ERace.Ignis);
            return session;
        }

        //# 도깨비불 보장 제시 중 강화 칸이 있는 첫 시드의 세션과 그 칸 번호.
        private RunSession RecruitedWithBoost(out int boostIndex)
        {
            for (int seed = 1; seed <= 300; ++seed)
            {
                RunSession session = RecruitedIgnis(seed);
                List<RunCardChoice> choices = RunCardOffer.Draw(_db, session, 0, 0);
                for (int i = 0; i < choices.Count; ++i)
                {
                    if (choices[i].Card.Category == ERunCardCategory.Boost)
                    {
                        boostIndex = i;
                        return session;
                    }
                }
            }
            throw new InvalidOperationException("강화 칸이 있는 보장 제시를 만드는 시드를 찾지 못함");
        }

        [Test]
        public void 다시_뽑기를_해도_합류_보장이_첫_칸에_다시_걸리고_대기는_유지된다()
        {
            for (int seed = 1; seed <= 100; ++seed)
            {
                RunSession session = RecruitedIgnis(seed);
                session.AddRerolls(2);
                RunCardPopupViewModel vm = MakeVm(session, 0);
                Assert.AreEqual(ERace.Ignis, vm.Card(0).Race, "seed " + seed);

                vm.Reroll();
                Assert.AreEqual(1, session.Rerolls);
                Assert.AreEqual(ERace.Ignis, vm.Card(0).Race, "첫 다시 뽑기 seed " + seed);

                vm.Reroll();
                Assert.AreEqual(0, session.Rerolls);
                Assert.AreEqual(ERace.Ignis, vm.Card(0).Race, "둘째 다시 뽑기 seed " + seed);
                CollectionAssert.AreEqual(new[] { ERace.Ignis }, session.PendingJoinRaces.ToArray());
            }
        }

        [Test]
        public void 룰렛_대상_지정과_회전과_공개_동안_보장은_유지되고_획득_확정에서만_소멸한다()
        {
            RunSession session = RecruitedWithBoost(out int boost);
            RunCardPopupViewModel vm = MakeVm(session, 0, 50);

            vm.SelectTarget(boost);
            CollectionAssert.AreEqual(new[] { ERace.Ignis }, session.PendingJoinRaces.ToArray());
            vm.Spin();
            Assert.IsTrue(vm.IsSpinning);
            CollectionAssert.AreEqual(new[] { ERace.Ignis }, session.PendingJoinRaces.ToArray());
            vm.CompleteSpin();
            CollectionAssert.AreEqual(new[] { ERace.Ignis }, session.PendingJoinRaces.ToArray());
            Assert.AreEqual(0, _acquired.Count);

            vm.Acquire(boost);

            Assert.IsEmpty(session.PendingJoinRaces);
            Assert.AreEqual(1, _acquired.Count);
        }

        [Test]
        public void 거절되는_획득은_보장을_소멸시키지_않고_확정_뒤_재획득은_거절된다()
        {
            RunSession session = RecruitedWithBoost(out int boost);
            RunCardPopupViewModel vm = MakeVm(session, 0, 50);

            vm.Acquire(-1);
            vm.Acquire(3);
            vm.SelectTarget(boost);
            vm.Spin();
            vm.Acquire(0);

            CollectionAssert.AreEqual(new[] { ERace.Ignis }, session.PendingJoinRaces.ToArray(), "회전 중·범위 밖 획득은 거절");
            Assert.AreEqual(0, _acquired.Count);

            vm.CompleteSpin();
            vm.Acquire(boost);
            vm.Acquire(0);

            Assert.IsEmpty(session.PendingJoinRaces);
            Assert.AreEqual(1, _acquired.Count, "확정 뒤 두 번째 획득은 거절");
        }

        [Test]
        public void 첫_제시가_아닌_제시의_획득도_대기_중인_보장을_소멸시킨다_현재_구현()
        {
            RunSession session = RecruitedIgnis(1);
            RunCardPopupViewModel vm = MakeVm(session, 1);
            CollectionAssert.AreEqual(new[] { ERace.Ignis }, session.PendingJoinRaces.ToArray());

            vm.Acquire(0);

            //# 합류 보장은 제시 순번 0 에서만 걸리지만 소멸은 어느 제시의 획득이든 한다(Acquire 가 무조건 호출).
            Assert.IsEmpty(session.PendingJoinRaces);
        }

        //# ---------- 종류 보너스 (RB15) ----------

        //# 기본 [사신, 망령, 망령, 사신, 저주술사, 저주술사] 에서 종류 수를 만든다 — 4종 0→도깨비불, 5종 1→역병귀, 6종 5→환령.
        private RunSession WithKinds(int kinds)
        {
            RunSession session = RunSliceKit.Session(_db);
            if (kinds >= 4)
            {
                session.RecruitNest(0, ERace.Ignis);
            }
            if (kinds >= 5)
            {
                session.RecruitNest(1, ERace.Miar);
            }
            if (kinds >= 6)
            {
                session.RecruitNest(5, ERace.Phantas);
            }
            return session;
        }

        [TestCase(3, 0f)]
        [TestCase(4, 1.12f)]
        [TestCase(5, 1.22f)]
        [TestCase(6, 1.35f)]
        public void 종류_보너스는_출전_종류_수만큼_몬스터의_HP_공격에_정확히_한_번씩_곱한다(int kinds, float mul)
        {
            RunSession session = WithKinds(kinds);
            RunEffectRecorder battle = new RunEffectRecorder();

            new RunCardApplier(battle, session, _db, _formation).ApplySpeciesBonus();

            Assert.AreEqual(kinds, session.ActiveRaceCount);
            if (mul == 0f)
            {
                Assert.IsEmpty(battle.Calls, "3종 이하는 보너스 없음");
                return;
            }
            Assert.AreEqual(kinds * 2, battle.Calls.Count);
            foreach (EffectCall call in battle.Calls)
            {
                Assert.AreEqual("Buff", call.Method);
                Assert.AreEqual(mul, call.Value, 1e-5f);
            }
            Assert.AreEqual(kinds * 2, battle.Calls.Select(c => c.Monster + ":" + c.Stat).Distinct().Count(), "몬스터 x 능력마다 한 번");
            HashSet<EMonster> expected = new HashSet<EMonster>(session.NestRace.Select(r => Base(r)));
            Assert.IsTrue(battle.Calls.All(c => expected.Contains(c.Monster)));
        }

        [Test]
        public void 벤치된_몬스터는_종류_수와_보너스_대상에서_빠지고_종류가_줄면_배율이_내려간다()
        {
            RunSession session = RunSliceKit.Session(_db);
            session.RecruitNest(0, ERace.Ignis);
            session.RecruitNest(3, ERace.Miar);
            Assert.AreEqual(0, session.NestCountOf(ERace.Nox));
            Assert.AreEqual(5, session.JoinedRaces.Count, "합류한 몬스터는 5종이지만");
            Assert.AreEqual(4, session.ActiveRaceCount, "출전 종류는 4종");
            RunEffectRecorder four = new RunEffectRecorder();

            new RunCardApplier(four, session, _db, _formation).ApplySpeciesBonus();

            Assert.AreEqual(8, four.Calls.Count, "5종(1.22)이 아니라 4종(1.12) 분");
            Assert.IsTrue(four.Calls.All(c => Math.Abs(c.Value - 1.12f) < 1e-5f));
            Assert.IsFalse(four.Calls.Any(c => c.Monster == Base(ERace.Nox)), "벤치된 사신은 보너스를 받지 않는다");

            session.RecruitNest(4, ERace.Ignis);
            session.RecruitNest(5, ERace.Miar);
            Assert.AreEqual(3, session.ActiveRaceCount);
            RunEffectRecorder three = new RunEffectRecorder();

            new RunCardApplier(three, session, _db, _formation).ApplySpeciesBonus();

            Assert.IsEmpty(three.Calls);
        }

        [Test]
        public void 출전_종류는_같은_몬스터의_여러_둥지를_한_번만_세고_행이_없는_수의_배율은_1이다()
        {
            ERace[] same = { ERace.Nox, ERace.Nox, ERace.Nox, ERace.Nox, ERace.Nox, ERace.Nox };
            Assert.AreEqual(1, new RunSession(RunSliceKit.Races, same, 3, 1, _db.Cards, 1).ActiveRaceCount);
            Assert.AreEqual(6, new RunSession(RunSliceKit.Races, RunTestKit.Order, 3, 1, _db.Cards, 1).ActiveRaceCount);

            foreach (int count in new[] { 0, 1, 7 })
            {
                RunTeamBonus bonus = RunSpeciesBonusRules.Resolve(_db, count);
                Assert.AreEqual(1f, bonus.HpMul, "종류 " + count);
                Assert.AreEqual(1f, bonus.PowerMul, "종류 " + count);
            }
            Assert.AreEqual(1f, RunSpeciesBonusRules.Resolve(null, 6).HpMul, "DB 가 없으면 보너스 없음");
        }

        //# ---------- 영입 가중치 0·음수 (code-reviewer MINOR 4) — 현재 구현을 그대로 기록한다 ----------

        [TestCase("recruitNewWeight", 0)]
        [TestCase("recruitNewWeight", -1)]
        [TestCase("recruitOwnedWeight", 0)]
        [TestCase("recruitOwnedWeight", -1)]
        public void 영입_가중치가_1_미만이면_로더가_예외로_막는다(string field, int value)
        {
            ChapterDataException e = Assert.Throws<ChapterDataException>(() => RunShopKit.Build(s =>
            {
                if (field == "recruitNewWeight")
                {
                    s.Shop.recruitNewWeight = value;
                }
                else
                {
                    s.Shop.recruitOwnedWeight = value;
                }
            }));

            StringAssert.Contains("recruitPrice·recruitNewWeight·recruitOwnedWeight", e.Message);
        }

        private static RunDatabase WithWeights(int newWeight, int ownedWeight)
        {
            //# 로더를 우회해 빌드 뒤 값을 바꾼다 — 캐시되지 않는 새 DB 라 다른 테스트로 새지 않는다.
            RunDatabase db = RunShopKit.BuildRawShipped();
            db.Shop.Shop.recruitNewWeight = newWeight;
            db.Shop.Shop.recruitOwnedWeight = ownedWeight;
            return db;
        }

        [Test]
        public void 우회로_새_몬스터_가중치만_0이면_영입_칸은_출전_중_몬스터만_나온다_현재_구현()
        {
            RunDatabase db = WithWeights(0, 1);
            for (int seed = 1; seed <= 200; ++seed)
            {
                RunShop shop = new RunShop(db, RunShopKit.Funded(db, seed, 0));

                Assert.AreEqual(2, shop.Recruits.Count);
                Assert.IsTrue(shop.Recruits.All(r => RunSliceKit.Races.Contains(r.Race)), "seed " + seed);
                Assert.AreNotEqual(shop.Recruits[0].Race, shop.Recruits[1].Race);
            }
        }

        [Test]
        public void 우회로_출전_중_가중치만_0이면_영입_칸은_새_몬스터만_나온다_현재_구현()
        {
            RunDatabase db = WithWeights(1, 0);
            for (int seed = 1; seed <= 200; ++seed)
            {
                RunShop shop = new RunShop(db, RunShopKit.Funded(db, seed, 0));

                Assert.AreEqual(2, shop.Recruits.Count);
                Assert.IsTrue(shop.Recruits.All(r => RunSliceKit.NewRaces.Contains(r.Race)), "seed " + seed);
            }
        }

        [Test]
        public void 우회로_두_가중치가_모두_0이면_시드와_무관하게_후보_목록_맨_뒤_두_몬스터가_나온다_현재_구현()
        {
            RunDatabase db = WithWeights(0, 0);
            ERace last = db.Races[db.Races.Count - 1];
            ERace beforeLast = db.Races[db.Races.Count - 2];
            for (int seed = 1; seed <= 50; ++seed)
            {
                RunShop shop = new RunShop(db, RunShopKit.Funded(db, seed, 0));

                Assert.AreEqual(2, shop.Recruits.Count);
                Assert.AreEqual(last, shop.Recruits[0].Race, "합이 0 이면 rng.Next(0) = 0 이라 마지막 후보");
                Assert.AreEqual(beforeLast, shop.Recruits[1].Race);
            }
        }

        [Test]
        public void 우회로_가중치_합이_음수면_상점_생성이_인자_예외로_실패한다_현재_구현()
        {
            RunDatabase db = WithWeights(-5, 1);

            Assert.Catch<ArgumentException>(() => new RunShop(db, RunShopKit.Funded(db, 1, 0)));
        }
    }

    //# 전투 표면 호출을 순서대로 기록하는 테스트 더블 — IRunBattleEffects 8개 멤버 전부 구현.
    public sealed class EffectCall
    {
        public string Method;
        public EMonster Monster;
        public string Stat = "";
        public float Value;
        public EMonster To;
    }

    public sealed class RunEffectRecorder : IRunBattleEffects
    {
        public readonly List<EffectCall> Calls = new List<EffectCall>();

        private void Add(string method, EMonster monster, float value = 0f, string stat = "", EMonster to = default)
        {
            Calls.Add(new EffectCall { Method = method, Monster = monster, Value = value, Stat = stat, To = to });
        }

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

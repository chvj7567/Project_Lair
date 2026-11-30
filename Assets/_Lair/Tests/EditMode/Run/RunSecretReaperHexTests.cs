using System.Collections.Generic;
using System.Linq;
using Lair.Data;
using Lair.RunMode;
using NUnit.Framework;

namespace Lair.Tests.EditMode
{
    //# 사신(잊힌 낫)·저주술사(빈손의 저주) 숨은 능력의 조건 경계·상점 경로·출하 행·로드 검증·노출 규칙 (run-roguelike-build §4.8, RB19).
    public class RunSecretReaperHexTests
    {
        private const string Reaper = "Secret_Reaper";
        private const string Hex = "Secret_Hex";

        //# 사신(Nox) 둥지 2곳(0·3) — 슬라이스 기본 배치.
        private static readonly ERace[] TwoNox = { ERace.Nox, ERace.Lemur, ERace.Lemur, ERace.Nox, ERace.Hexia, ERace.Hexia };
        private static readonly ERace[] OneNox = { ERace.Nox, ERace.Lemur, ERace.Lemur, ERace.Lemur, ERace.Hexia, ERace.Hexia };
        private static readonly ERace[] NoNox = { ERace.Lemur, ERace.Lemur, ERace.Lemur, ERace.Lemur, ERace.Hexia, ERace.Hexia };
        private static readonly ERace[] NoHex = { ERace.Nox, ERace.Lemur, ERace.Lemur, ERace.Nox, ERace.Lemur, ERace.Lemur };

        //# 출하 상점 JSON 그대로(3종).
        private RunDatabase _db;

        [OneTimeSetUp]
        public void 출하_런_데이터를_한_번_로드한다()
        {
            _db = RunShopKit.BuildRawShipped();
        }

        private RunSession Session(int stage, ERace[] nests = null)
        {
            return new RunSession(RunSliceKit.Races, nests ?? TwoNox, 3, stage, _db.Cards, 1);
        }

        private List<string> Find(RunSession session) => RunSecretRules.FindNew(_db.Cards, session);

        //# 상점 방문 1번 — buy 면 다시 뽑기권을 포함해 살 수 있는 첫 일반 칸 하나를 산다.
        private void Visit(RunSession session, bool buy, bool refresh = false)
        {
            session.AddCoins(1000);
            RunShop shop = new RunShop(_db, session);
            if (refresh)
            {
                Assert.IsTrue(shop.TryRefresh(), "전제 - 새로고침 성공");
            }
            if (buy)
            {
                bool bought = false;
                for (int i = 0; i < shop.Items.Count && bought == false; ++i)
                {
                    bought = shop.Items[i].Item.Kind == ERunShopKind.TierUp ? shop.TryBuyTier(i) : shop.TryBuy(i, 0);
                }
                Assert.IsTrue(bought, "전제 - 구매 성공");
            }
            RunShopFlow.Finish(shop, session);
        }

        //# ---------- 출하 행 ----------

        [Test]
        public void 출하_숨은_능력은_망령_사신_저주술사_도깨비불_역병귀_환령_순이고_대상_몬스터와_문구가_기획서와_같다()
        {
            CollectionAssert.AreEqual(new[] { "Secret_Wraith", Reaper, Hex, "Secret_Wisp", "Secret_Plague", "Secret_Phantom" }, _db.Cards.Secrets.Select(s => s.Id).ToArray());
            Assert.AreEqual(ERace.Nox, _db.Cards.GetSecret(Reaper).Race);
            Assert.AreEqual(ERace.Hexia, _db.Cards.GetSecret(Hex).Race);
            Assert.AreEqual("잊힌 낫", WorldMapTestSupport.Text(_db.Cards.GetSecret(Reaper).NameKey));
            Assert.AreEqual("빈손의 저주", WorldMapTestSupport.Text(_db.Cards.GetSecret(Hex).NameKey));
            Assert.IsNotEmpty(WorldMapTestSupport.Text(_db.Cards.GetSecret(Reaper).DescKey));
            Assert.IsNotEmpty(WorldMapTestSupport.Text(_db.Cards.GetSecret(Hex).DescKey));
        }

        [Test]
        public void 출하_조건은_사신_3줄_저주술사_1줄이다()
        {
            CollectionAssert.AreEqual(
                new[] { "SpeciesCardsAtMost:0", "StageAtLeast:3", "NestCountAtLeast:2" },
                _db.Cards.GetSecret(Reaper).Conditions.Select(c => c.Kind + ":" + c.Value).ToArray());
            CollectionAssert.AreEqual(
                new[] { "ShopSkipStreakAtLeast:2" },
                _db.Cards.GetSecret(Hex).Conditions.Select(c => c.Kind + ":" + c.Value).ToArray());
        }

        [Test]
        public void RB19_보상은_사신_특성_3단계_저주술사_특성_3단계와_공격력_1_25배다()
        {
            List<RunOp> reaper = _db.Cards.GetSecret(Reaper).Rewards;
            List<RunOp> hex = _db.Cards.GetSecret(Hex).Rewards;

            Assert.AreEqual(1, reaper.Count);
            Assert.AreEqual(ERunOp.TraitTier, reaper[0].Op);
            Assert.AreEqual(3f, reaper[0].Value);
            Assert.AreEqual(2, hex.Count);
            Assert.AreEqual(ERunOp.TraitTier, hex[0].Op);
            Assert.AreEqual(3f, hex[0].Value);
            Assert.AreEqual(ERunOp.PowerMul, hex[1].Op);
            Assert.AreEqual(1.25f, hex[1].Value, 1e-5f);
        }

        //# ---------- 사신: 스테이지·둥지 경계 ----------

        [TestCase(1, false)]
        [TestCase(2, false)]
        [TestCase(3, true)]
        [TestCase(4, true)]
        public void RB19_사신은_선형_3스테이지부터_깨어난다(int stage, bool expected)
        {
            Assert.AreEqual(expected, Find(Session(stage)).Contains(Reaper));
        }

        [Test]
        public void RB19_사신_둥지가_2곳이면_깨어나고_1곳이나_0곳이면_깨어나지_않는다()
        {
            CollectionAssert.AreEqual(new[] { Reaper }, Find(Session(3, TwoNox)));
            CollectionAssert.IsEmpty(Find(Session(3, OneNox)));
            CollectionAssert.IsEmpty(Find(Session(3, NoNox)));
        }

        [Test]
        public void 사신_둥지가_3곳_이상이어도_깨어난다()
        {
            ERace[] nests = { ERace.Nox, ERace.Nox, ERace.Nox, ERace.Nox, ERace.Hexia, ERace.Hexia };

            CollectionAssert.AreEqual(new[] { Reaper }, Find(Session(3, nests)));
        }

        //# ---------- 사신: 실제 획득 카드 0장 ----------

        [TestCase("Boost_Hp")]
        [TestCase("Boost_ReaperSwing")]
        [TestCase("Evolve_ReaperThrow")]
        public void RB19_사신_대상_전투_카드_1장이면_깨어나지_않는다(string cardId)
        {
            Assert.IsNotNull(_db.Cards.GetCard(cardId), cardId);
            RunSession session = Session(3);

            session.RecordPick(cardId, ERace.Nox, _db.Slot.neutralGrade);

            CollectionAssert.DoesNotContain(Find(session), Reaper);
        }

        [TestCase("Combo_DeathMarch")]
        [TestCase("Combo_CursedBlade")]
        public void RB19_사신이_들어가는_조합_카드는_사신_획득으로_센다(string cardId)
        {
            CollectionAssert.Contains(_db.Cards.GetCard(cardId).Races, ERace.Nox);
            RunSession session = Session(3);

            session.RecordPick(cardId, null, _db.Slot.neutralGrade);

            CollectionAssert.DoesNotContain(Find(session), Reaper);
        }

        [TestCase("Combo_WallCurse")]
        [TestCase("Filler_Hp")]
        [TestCase("Filler_Power")]
        [TestCase("Filler_Coin")]
        public void 사신이_없는_조합과_전원_대상_채움_카드는_세지_않는다(string cardId)
        {
            Assert.IsNotNull(_db.Cards.GetCard(cardId), cardId);
            RunSession session = Session(3);

            session.RecordPick(cardId, null, _db.Slot.neutralGrade);

            CollectionAssert.Contains(Find(session), Reaper);
        }

        [Test]
        public void 다른_몬스터가_얻은_강화_카드는_사신_획득이_아니다()
        {
            RunSession session = Session(3);

            session.RecordPick("Boost_Hp", ERace.Lemur, _db.Slot.neutralGrade);
            session.RecordPick("Boost_Hp", ERace.Hexia, _db.Slot.neutralGrade);

            CollectionAssert.Contains(Find(session), Reaper);
        }

        [Test]
        public void RB19_상점에서_산_사신_강화_카드_1장이면_깨어나지_않는다()
        {
            RunShop shop = RunShopKit.FindShop(_db,
                s => s.Items.Any(i => i.Item.Kind == ERunShopKind.BoostCard && i.Race == ERace.Nox),
                s =>
                {
                    s.AdvanceStage();
                    s.AdvanceStage();
                }, 1000, out RunSession session);
            CollectionAssert.Contains(Find(session), Reaper, "전제 - 구매 전에는 충족");
            int index = Enumerable.Range(0, shop.Items.Count)
                .First(i => shop.Items[i].Item.Kind == ERunShopKind.BoostCard && shop.Items[i].Race == ERace.Nox);

            Assert.IsTrue(shop.TryBuy(index, 0));

            CollectionAssert.DoesNotContain(Find(session), Reaper);
        }

        //# ---------- 저주술사: 상점 지나감 ----------

        [Test]
        public void RB19_상점을_1번_지나가면_아직이고_2번_연속이면_깨어난다()
        {
            RunSession session = Session(1);

            Visit(session, false);
            CollectionAssert.DoesNotContain(Find(session), Hex);

            Visit(session, false);
            CollectionAssert.Contains(Find(session), Hex);
            Assert.AreEqual(3, session.StageLinear, "1-3 전투 시작 시점");
        }

        [Test]
        public void RB19_새로고침만_한_방문도_지나감이다()
        {
            RunSession session = Session(1);

            Visit(session, false, true);
            Visit(session, false, true);

            CollectionAssert.Contains(Find(session), Hex);
        }

        [Test]
        public void RB19_중간에_구매하면_초기화되어_다시_2번_연속이_필요하다()
        {
            RunSession session = Session(1);

            Visit(session, false);
            Visit(session, true);
            CollectionAssert.DoesNotContain(Find(session), Hex);

            Visit(session, false);
            CollectionAssert.DoesNotContain(Find(session), Hex);

            Visit(session, false);
            CollectionAssert.Contains(Find(session), Hex);
        }

        [Test]
        public void 같은_방문을_두_번_닫아도_지나감은_1회다()
        {
            RunSession session = Session(1);
            RunShop shop = new RunShop(_db, session);

            shop.Close();
            shop.Close();
            session.CloseShopVisit(false);

            CollectionAssert.DoesNotContain(Find(session), Hex);
        }

        [Test]
        public void 저주술사_둥지가_0곳이면_2번_지나가도_깨어나지_않는다()
        {
            RunSession session = Session(1, NoHex);

            Visit(session, false);
            Visit(session, false);

            CollectionAssert.DoesNotContain(Find(session), Hex);
        }

        //# ---------- 동시 충족 ----------

        [Test]
        public void RB19_같은_전투_시작에_둘_다_충족하면_사신_다음_저주술사_순이다()
        {
            RunSession session = Session(1);

            Visit(session, false);
            Visit(session, false);

            CollectionAssert.AreEqual(new[] { Reaper, Hex }, Find(session));
        }

        //# ---------- 로드 검증 (§9.3) ----------

        [TestCase(Reaper, 0)]
        [TestCase(Reaper, 1)]
        [TestCase(Reaper, 2)]
        [TestCase(Hex, 0)]
        public void RB19_카드_조건이_아닌_줄에_카드_행이_붙으면_예외다(string secretId, int conditionIndex)
        {
            RunTestData data = RunTestData.Shipped();
            data.Cards.ConditionCards = data.Cards.ConditionCards
                .Concat(new[] { new RunSecret_Condition_CardRow { secretId = secretId, conditionIndex = conditionIndex, cardId = "Boost_Hp" } })
                .ToArray();

            ChapterDataException e = Assert.Throws<ChapterDataException>(() => data.Build());

            StringAssert.Contains($"({secretId}, {conditionIndex})", e.Message);
            StringAssert.Contains("카드 행을 둘 수 없음", e.Message);
        }

        //# ---------- 노출 규칙 (§4.8) ----------

        [Test]
        public void 조건을_채워도_깨어나기_전에는_결과창_숨은_능력_목록이_비어_있다()
        {
            RunSession session = Session(1);
            Visit(session, false);
            Visit(session, false);
            Assert.AreEqual(2, Find(session).Count, "전제 - 둘 다 충족");

            RunResultData result = RunResultBuilder.Build(_db, session, true, WorldMapTestSupport.Text, race => race.ToString());

            CollectionAssert.IsEmpty(result.SecretCells);
        }

        [Test]
        public void 런_카드와_상점_상품_유물_문구에_숨은_능력_이름과_설명이_나오지_않는다()
        {
            List<int> keys = new List<int>();
            keys.AddRange(_db.Cards.Cards.SelectMany(c => new[] { c.NameKey, c.DescKey }));
            keys.AddRange(_db.Shop.Items.SelectMany(i => new[] { i.NameKey, i.DescKey }));
            keys.AddRange(_db.Shop.Relics.SelectMany(r => new[] { r.NameKey, r.DescKey }));

            foreach (RunSecret secret in _db.Cards.Secrets)
            {
                CollectionAssert.DoesNotContain(keys, secret.NameKey, secret.Id);
                CollectionAssert.DoesNotContain(keys, secret.DescKey, secret.Id);
                string name = WorldMapTestSupport.Text(secret.NameKey);
                string desc = WorldMapTestSupport.Text(secret.DescKey);
                foreach (int key in keys)
                {
                    StringAssert.DoesNotContain(name, WorldMapTestSupport.Text(key), $"{secret.Id} 이름이 문구 {key} 에 노출");
                    StringAssert.DoesNotContain(desc, WorldMapTestSupport.Text(key), $"{secret.Id} 설명이 문구 {key} 에 노출");
                }
            }
        }
    }
}

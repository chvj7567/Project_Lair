using System;
using Lair.Data;
using NUnit.Framework;

namespace Lair.Tests.EditMode
{
    //# 런 상점·티어 강타·유물 상인 데이터 — 출하 값, 강타 산식, 로드 검증 위반(§9.3, RB16⑧·RB17⑦).
    public class RunShopDatabaseTests
    {
        private static void AssertFails(Action<RunShopDataSet> edit, params string[] fragments)
        {
            ChapterDataException e = Assert.Throws<ChapterDataException>(() => RunShopKit.Build(edit));
            foreach (string fragment in fragments)
            {
                StringAssert.Contains(fragment, e.Message);
            }
        }

        private static void AssertRunFails(Action<RunTestData> edit, params string[] fragments)
        {
            ChapterDataException e = Assert.Throws<ChapterDataException>(() => RunShopKit.Build(null, edit));
            foreach (string fragment in fragments)
            {
                StringAssert.Contains(fragment, e.Message);
            }
        }

        //# ---------- 출하 값 ----------

        [Test]
        public void 출하_JSON_그대로_6종_기준으로_부팅_검증을_통과한다()
        {
            RunDatabase db = null;
            Assert.DoesNotThrow(() => db = RunShopKit.BuildRawShipped());

            Assert.AreEqual(6, db.Races.Count);
            Assert.AreEqual(6, RunShopKit.RawShippedShopSet().Strikes.Length);
            Assert.IsNotNull(db.Shop);
            Assert.AreEqual(6, db.Shop.Items.Count);
        }

        [Test]
        public void 출하_상점_JSON은_검증을_통과하고_행_수가_기획서와_같다()
        {
            RunDatabase db = RunShopKit.BuildRawShipped();

            Assert.IsNotNull(db.Shop);
            Assert.AreEqual(2, db.Shop.Shop.generalSlotCount);
            Assert.AreEqual(2, db.Shop.Shop.recruitSlotCount);
            Assert.AreEqual(80, db.Shop.Shop.recruitPrice);
            Assert.AreEqual(6, db.Shop.Items.Count);
            Assert.AreEqual(4, db.Shop.Relics.Count);
            Assert.AreEqual(50, db.Config.relicMerchantChance);
        }

        [Test]
        public void 출하_상품_가격과_가중치와_한도가_기획서_5_3과_같다()
        {
            RunShopDatabase shop = RunShopKit.WithChance(50).Shop;

            (string id, ERunShopKind kind, int weight, int price, int maxPerNest)[] expected =
            {
                ("NestOutput", ERunShopKind.NestOutput, 20, 220, 1),
                ("NestHaste", ERunShopKind.NestHaste, 25, 110, 2),
                ("BoostCard", ERunShopKind.BoostCard, 25, 90, 0),
                ("SoulShard", ERunShopKind.SoulShard, 15, 50, 0),
                ("Reroll", ERunShopKind.Reroll, 15, 40, 0),
                ("TierUp", ERunShopKind.TierUp, 12, 0, 0),
            };
            Assert.AreEqual(expected.Length, shop.Items.Count);
            for (int i = 0; i < expected.Length; ++i)
            {
                RunShopItemDef item = shop.Items[i];
                Assert.AreEqual(expected[i].id, item.Id);
                Assert.AreEqual(expected[i].kind, item.Kind, item.Id);
                Assert.AreEqual(expected[i].weight, item.Weight, item.Id);
                Assert.AreEqual(expected[i].price, item.Price, item.Id + " 가격(TierUp 은 단일 가격 없음)");
                Assert.AreEqual(expected[i].maxPerNest, item.MaxPerNest, item.Id);
            }
            Assert.AreEqual(0.85f, shop.GetItem("NestHaste").Value, 1e-5f);
            Assert.AreEqual(1f, shop.GetItem("NestOutput").Value, 1e-5f);
            Assert.AreEqual(0f, shop.GetItem("BoostCard").Value, "BoostCard 는 Value 행 없음");
        }

        [Test]
        public void 출하_티어_단계_가격은_150_260_200이고_강타_기준값이_맞다()
        {
            RunShopDatabase shop = RunShopKit.WithChance(50).Shop;

            (int tier, int price, int baseHits, float ratio)[] expected = { (1, 150, 5, 0.40f), (2, 260, 4, 0.85f), (3, 200, 3, 1.15f) };
            foreach ((int tier, int price, int baseHits, float ratio) e in expected)
            {
                Assert.IsTrue(shop.TryGetTierStep(e.tier, out RunTierStep step), "tier " + e.tier);
                Assert.AreEqual(e.price, step.Price, "tier " + e.tier);
                Assert.AreEqual(e.baseHits, step.BaseHits, "tier " + e.tier);
                Assert.AreEqual(e.ratio, step.ExtraRatio, 1e-5f, "tier " + e.tier);
            }
            Assert.IsFalse(shop.TryGetTierStep(0, out RunTierStep _), "T0 은 구매 단계가 아님");
            Assert.IsFalse(shop.TryGetTierStep(4, out RunTierStep _), "T3 이후는 단계 없음");
        }

        [Test]
        public void 출하_유물_4종은_가격_220_220_240_110이고_효과_값이_기획서와_같다()
        {
            RunShopDatabase shop = RunShopKit.WithChance(50).Shop;

            (string id, ERelicEffectKind kind, int price)[] expected =
            {
                ("RunRelic_Ember", ERelicEffectKind.HeroBurn, 220),
                ("RunRelic_Banner", ERelicEffectKind.HeroAttackDown, 220),
                ("RunRelic_Stake", ERelicEffectKind.MonsterStat, 240),
                ("RunRelic_Drum", ERelicEffectKind.SpawnPrelude, 110),
            };
            Assert.AreEqual(expected.Length, shop.Relics.Count);
            for (int i = 0; i < expected.Length; ++i)
            {
                RunRelicDef relic = shop.GetRelic(expected[i].id);
                Assert.IsNotNull(relic, expected[i].id);
                Assert.AreEqual(expected[i].kind, relic.EffectKind, expected[i].id);
                Assert.AreEqual(expected[i].price, relic.Price, expected[i].id);
                Assert.AreEqual(1, relic.Weight, expected[i].id);
            }
            Assert.AreEqual(0.002f, shop.GetRelic("RunRelic_Ember").Param("hpRatioPerSec"), 1e-6f);
            Assert.AreEqual(0.35f, shop.GetRelic("RunRelic_Banner").Param("amount"), 1e-6f);
            Assert.AreEqual((float)(int)EMonsterStatKind.KnockbackTaken, shop.GetRelic("RunRelic_Stake").Param("statKind"), 1e-6f);
            Assert.AreEqual(-1f, shop.GetRelic("RunRelic_Stake").Param("amount"), 1e-6f, "쇠말뚝 곱 1+amount = 0 은 허용");
            Assert.AreEqual(20f, shop.GetRelic("RunRelic_Drum").Param("advanceSec"), 1e-6f);
            Assert.IsNull(shop.GetRelic("없는유물"));
        }

        //# ---------- 강타 규칙 (§5.6 종족 표) ----------

        [Test]
        public void 강타_규칙은_종족_표_18개_횟수와_추가_배율과_같다()
        {
            RunShopDatabase shop = RunShopKit.WithChance(50).Shop;
            ERace[] races = { ERace.Ignis, ERace.Lemur, ERace.Nox, ERace.Hexia, ERace.Miar, ERace.Phantas };
            int[][] hits =
            {
                new[] { 5, 4, 3 }, new[] { 5, 4, 3 }, new[] { 8, 6, 5 }, new[] { 5, 4, 3 }, new[] { 5, 4, 3 }, new[] { 6, 5, 4 },
            };
            float[][] ratio =
            {
                new[] { 2.80f, 4.76f, 4.83f }, new[] { 1.40f, 2.38f, 2.415f }, new[] { 1.92f, 3.06f, 3.45f },
                new[] { 1.60f, 2.72f, 2.76f }, new[] { 6.80f, 11.56f, 11.73f }, new[] { 6.48f, 11.475f, 12.42f },
            };

            for (int r = 0; r < races.Length; ++r)
            {
                for (int tier = 1; tier <= 3; ++tier)
                {
                    Assert.IsTrue(shop.TryGetStrike(races[r], tier, out RunStrikeRule rule), races[r] + " T" + tier);
                    Assert.AreEqual(hits[r][tier - 1], rule.Hits, races[r] + " T" + tier + " 횟수");
                    Assert.AreEqual(ratio[r][tier - 1], rule.ExtraRatio, 0.006f, races[r] + " T" + tier + " 추가 배율");
                }
            }
        }

        [Test]
        public void 강타_이름_키는_종족_행의_nameKey_그대로다()
        {
            RunShopDatabase shop = RunShopKit.WithChance(50).Shop;

            Assert.AreEqual(2060, shop.StrikeNameKey(ERace.Ignis));
            Assert.AreEqual(2065, shop.StrikeNameKey(ERace.Phantas));
            Assert.IsTrue(shop.TryGetStrike(ERace.Nox, 1, out RunStrikeRule rule));
            Assert.AreEqual(2062, rule.NameKey);
            Assert.AreEqual(0, shop.StrikeNameKey((ERace)99), "행 없는 종은 0");
        }

        [Test]
        public void 강타_티어_0과_범위_밖과_행_없는_종은_false다()
        {
            RunShopDatabase shop = RunShopKit.WithChance(50).Shop;

            Assert.IsFalse(shop.TryGetStrike(ERace.Lemur, 0, out RunStrikeRule _), "T0 은 강타 없음");
            Assert.IsFalse(shop.TryGetStrike(ERace.Lemur, 4, out RunStrikeRule _));
            Assert.IsFalse(shop.TryGetStrike((ERace)99, 1, out RunStrikeRule _));
        }

        [Test]
        public void 강타_횟수는_0_5를_올림하고_최소_1이다()
        {
            RunDatabase half = RunShopKit.Build(s =>
            {
                foreach (Race_Run_StrikeRow row in s.Strikes)
                {
                    row.hitsScale = 0.5f;
                }
            });
            //# baseHits 5·4·3 x 0.5 = 2.5·2.0·1.5 -> 3·2·2 (0.5 올림)
            Assert.IsTrue(half.Shop.TryGetStrike(ERace.Lemur, 1, out RunStrikeRule t1));
            Assert.IsTrue(half.Shop.TryGetStrike(ERace.Lemur, 2, out RunStrikeRule t2));
            Assert.IsTrue(half.Shop.TryGetStrike(ERace.Lemur, 3, out RunStrikeRule t3));
            Assert.AreEqual(3, t1.Hits);
            Assert.AreEqual(2, t2.Hits);
            Assert.AreEqual(2, t3.Hits);

            RunDatabase tiny = RunShopKit.Build(s =>
            {
                foreach (Race_Run_StrikeRow row in s.Strikes)
                {
                    row.hitsScale = 0.1f;
                }
            });
            for (int tier = 1; tier <= 3; ++tier)
            {
                Assert.IsTrue(tiny.Shop.TryGetStrike(ERace.Nox, tier, out RunStrikeRule rule));
                Assert.AreEqual(1, rule.Hits, "0.5 이하로 줄어도 최소 1 — T" + tier);
            }
        }

        //# ---------- 로드 검증 위반 (§9.3) ----------

        [Test]
        public void 일반_상품의_가격_행이_없으면_예외다()
        {
            AssertFails(s => s.Prices = RunShopKit.Without(s.Prices, p => p.itemId == "Reroll"), "RunShopItem Reroll 에 RunShopItem_Price 행이 없음");
        }

        [Test]
        public void TierUp_행에_단일_가격을_주면_예외다()
        {
            AssertFails(s => s.Prices = RunShopKit.Append(s.Prices, new RunShopItem_PriceRow { itemId = "TierUp", price = 100 }), "TierUp 행(TierPrice 를 써야 함)");
        }

        [Test]
        public void 일반_상품에_티어_가격을_주면_예외다()
        {
            AssertFails(s => s.TierPrices = RunShopKit.Append(s.TierPrices, new RunShopItem_TierPriceRow { itemId = "Reroll", tier = 4, price = 10 }),
                "RunShopItem_TierPrice.json itemId 'Reroll' 가 TierUp 행이 아님");
        }

        [Test]
        public void 티어_가격의_tier_가_불연속이면_예외다()
        {
            AssertFails(s => s.TierPrices[2].tier = 4, "tier 는 둘 다 1~3 연속이고 같은 집합이어야 함");
        }

        [Test]
        public void 티어_효과의_tier_집합이_가격과_다르면_예외다()
        {
            AssertFails(s => s.TierEffects[2].tier = 4, "tier 는 둘 다 1~3 연속이고 같은 집합이어야 함");
        }

        [Test]
        public void 티어_가격이_중복이거나_0이면_예외다()
        {
            AssertFails(s => s.TierPrices = RunShopKit.Append(s.TierPrices, new RunShopItem_TierPriceRow { itemId = "TierUp", tier = 1, price = 10 }), "tier 1 가 1 미만·중복");
            AssertFails(s => s.TierPrices[0].price = 0, "price 0 < 1");
        }

        [Test]
        public void 티어_효과의_baseHits가_이전보다_크면_예외이고_같으면_통과한다()
        {
            AssertFails(s => s.TierEffects[1].baseHits = 6, "tier 2 baseHits 6 가 이전 단계보다 큼");
            //# tier 3 baseHits 도 5 로 맞춰 종별 N x extraRatio 단조(§5.6)를 유지 — tier 3 만 3 이면 N x ratio 가 줄어든다.
            Assert.DoesNotThrow(() => RunShopKit.Build(s =>
            {
                s.TierEffects[1].baseHits = 5;
                s.TierEffects[2].baseHits = 5;
            }), "baseHits 같은 값은 허용(extraRatio 가 커야 함)");
        }

        [Test]
        public void 티어_효과의_extraRatio가_이전보다_작거나_같으면_예외다()
        {
            AssertFails(s => s.TierEffects[1].extraRatio = 0.3f, "tier 2 extraRatio");
            AssertFails(s => s.TierEffects[1].extraRatio = s.TierEffects[0].extraRatio, "tier 2 extraRatio");
        }

        [Test]
        public void 티어_효과의_extraRatio_0과_baseHits_0은_예외다()
        {
            AssertFails(s => s.TierEffects[0].extraRatio = 0f, "baseHits 는 1 이상, extraRatio 는 0 초과여야 함");
            AssertFails(s => s.TierEffects[0].baseHits = 0, "baseHits 는 1 이상, extraRatio 는 0 초과여야 함");
        }

        [Test]
        public void TierUp_행이_둘이면_예외다()
        {
            AssertFails(s => s.Items = RunShopKit.Append(s.Items, new RunShopItemRow { itemId = "TierUp2", kind = "TierUp", weight = 1, nameKey = 2050, descKey = 2051 }),
                "TierUp 행은 최대 1개");
        }

        [Test]
        public void 강타_종_행이_없거나_중복이거나_후보_밖이면_예외다()
        {
            AssertFails(s => s.Strikes = RunShopKit.Without(s.Strikes, r => r.race == "Phantas"), "Race_Run_Strike.json 에 Phantas 행이 없음");
            AssertFails(s => s.Strikes = RunShopKit.Append(s.Strikes, new Race_Run_StrikeRow { race = "Ignis", hitsScale = 1f, powerFactor = 1f, nameKey = 2060 }), "race Ignis 중복");
            AssertFails(s => s.Strikes = RunShopKit.Append(s.Strikes, new Race_Run_StrikeRow { race = "Foo", hitsScale = 1f, powerFactor = 1f, nameKey = 2060 }), "race 'Foo' 가 Race_Run 에 없음");
        }

        [Test]
        public void 강타_보정이_0이하이거나_이름_문구가_없으면_예외다()
        {
            AssertFails(s => s.Strikes[0].hitsScale = 0f, "hitsScale·powerFactor 는 0 보다 커야 함");
            AssertFails(s => s.Strikes[0].powerFactor = 0f, "hitsScale·powerFactor 는 0 보다 커야 함");
            AssertFails(s => s.Strikes[0].nameKey = 99999, "nameKey 99999 가 Strings_Ko 에 없음");
        }

        [Test]
        public void 같은_종의_추가_배율이_티어가_오를수록_작아지면_예외다()
        {
            AssertFails(s => s.TierEffects[0].baseHits = 100, "추가 배율이 tier 2 에서 이전 단계보다 작아짐");
        }

        [Test]
        public void 상점_단일_객체가_비면_예외다()
        {
            AssertFails(s => s.Shop = null, "런 상점 데이터(RunShop)가 비어 있음");
        }

        [Test]
        public void 상점_전역값_위반은_한_번에_모여서_예외가_된다()
        {
            AssertFails(s =>
            {
                s.Shop.generalSlotCount = 7;
                s.Shop.recruitSlotCount = 7;
                s.Shop.recruitPrice = 0;
                s.Shop.refreshBaseCost = -1;
            }, "generalSlotCount 7", "recruitSlotCount 7", "recruitPrice·recruitNewWeight·recruitOwnedWeight", "refreshBaseCost·refreshStepCost");
        }

        [Test]
        public void 둥지_한도_행과_수치_행이_없으면_예외다()
        {
            AssertFails(s => s.NestLimits = RunShopKit.Without(s.NestLimits, r => r.itemId == "NestOutput"), "RunShopItem NestOutput 에 RunShopItem_NestLimit 행이 없음");
            AssertFails(s => s.Values = RunShopKit.Without(s.Values, r => r.itemId == "SoulShard"), "RunShopItem SoulShard 에 RunShopItem_Value 행이 없음");
        }

        [Test]
        public void 가속_주기_배율이_1_이상이거나_개수_상품이_정수가_아니면_예외다()
        {
            AssertFails(s => Array.Find(s.Values, v => v.itemId == "NestHaste").value = 1f, "NestHaste) value 는 1 미만이어야 함");
            AssertFails(s => Array.Find(s.Values, v => v.itemId == "SoulShard").value = 1.5f, "SoulShard value 는 정수여야 함");
        }

        [Test]
        public void 상품_행의_알_수_없는_kind_중복_itemId_weight_0은_예외다()
        {
            AssertFails(s => s.Items[0].kind = "Foo", "kind 'Foo' 가 알 수 없는 값");
            AssertFails(s => s.Items = RunShopKit.Append(s.Items, new RunShopItemRow { itemId = "Reroll", kind = "Reroll", weight = 1, nameKey = 2048, descKey = 2049 }), "가 비었거나 중복");
            AssertFails(s => s.Items[0].weight = 0, "NestOutput weight 는 1 이상이어야 함");
        }

        [Test]
        public void 관계_행이_없는_상품을_가리키면_예외다()
        {
            AssertFails(s => s.Values = RunShopKit.Append(s.Values, new RunShopItem_ValueRow { itemId = "Nope", value = 1f }), "RunShopItem_Value.json itemId 'Nope'");
            AssertFails(s => s.NestLimits = RunShopKit.Append(s.NestLimits, new RunShopItem_NestLimitRow { itemId = "Nope", maxPerNest = 1 }), "RunShopItem_NestLimit.json itemId 'Nope'");
        }

        [TestCase(-1)]
        [TestCase(101)]
        public void 유물_상인_확률이_0에서_100_밖이면_예외다(int chance)
        {
            AssertRunFails(run => run.Config.relicMerchantChance = chance, "relicMerchantChance 는 0~100 정수여야 함");
        }

        [TestCase(0)]
        [TestCase(100)]
        public void 유물_상인_확률_경계_0과_100은_통과한다(int chance)
        {
            Assert.DoesNotThrow(() => RunShopKit.WithChance(chance));
        }

        [TestCase("RunRelic_Ember", "hpRatioPerSec")]
        [TestCase("RunRelic_Banner", "amount")]
        [TestCase("RunRelic_Stake", "statKind")]
        [TestCase("RunRelic_Stake", "amount")]
        [TestCase("RunRelic_Drum", "advanceSec")]
        public void 유물_필수_paramKey가_없으면_예외다(string relicId, string paramKey)
        {
            AssertFails(s => s.RelicParams = RunShopKit.Without(s.RelicParams, p => p.relicId == relicId && p.paramKey == paramKey),
                relicId, "RunRelic_Param '" + paramKey + "' 가 없음");
        }

        [Test]
        public void 알_수_없는_relicId의_Param은_예외다()
        {
            AssertFails(s => s.RelicParams = RunShopKit.Append(s.RelicParams, new RunRelic_ParamRow { relicId = "Nope", paramKey = "x", value = 1f }),
                "RunRelic_Param.json relicId 'Nope' 가 RunRelic 에 없음");
        }

        [TestCase("HeroLightning")]
        [TestCase("SpawnerPeriod")]
        [TestCase("Foo")]
        public void 허용_밖_effectKind는_예외다(string kind)
        {
            AssertFails(s => s.Relics[0].effectKind = kind, "effectKind '" + kind + "' 는 HeroBurn·HeroAttackDown·MonsterStat·SpawnPrelude 만 허용");
        }

        [Test]
        public void 몬스터_스탯_유물의_statKind가_KnockbackTaken이_아니면_예외다()
        {
            AssertFails(s => RunShopKit.SetParam(s, "RunRelic_Stake", "statKind", (float)(int)EMonsterStatKind.Hp), "statKind 는 KnockbackTaken(" + (int)EMonsterStatKind.KnockbackTaken + ") 만 허용");
        }

        [TestCase(-1f, true)]
        [TestCase(-0.4f, true)]
        [TestCase(-0.49f, true)]
        [TestCase(-0.5f, false)]
        [TestCase(-0.7f, false)]
        [TestCase(0f, false)]
        [TestCase(0.2f, false)]
        public void 몬스터_스탯_유물의_곱은_0이거나_0_5초과_1미만만_통과한다(float amount, bool ok)
        {
            Action<RunShopDataSet> edit = s => RunShopKit.SetParam(s, "RunRelic_Stake", "amount", amount);

            if (ok)
            {
                Assert.DoesNotThrow(() => RunShopKit.Build(edit), "amount " + amount);
            }
            else
            {
                AssertFails(edit, "0 이거나 0.5 초과 1 미만이어야 함");
            }
        }

        [TestCase("RunRelic_Ember", "hpRatioPerSec", 0f, false)]
        [TestCase("RunRelic_Ember", "hpRatioPerSec", 1f, false)]
        [TestCase("RunRelic_Ember", "hpRatioPerSec", 0.5f, true)]
        [TestCase("RunRelic_Banner", "amount", 0f, false)]
        [TestCase("RunRelic_Banner", "amount", 1f, false)]
        [TestCase("RunRelic_Banner", "amount", 0.99f, true)]
        [TestCase("RunRelic_Drum", "advanceSec", 0f, false)]
        [TestCase("RunRelic_Drum", "advanceSec", -3f, false)]
        [TestCase("RunRelic_Drum", "advanceSec", 0.1f, true)]
        public void 유물_효과_수치_범위를_지킨다(string relicId, string paramKey, float value, bool ok)
        {
            Action<RunShopDataSet> edit = s => RunShopKit.SetParam(s, relicId, paramKey, value);

            if (ok)
            {
                Assert.DoesNotThrow(() => RunShopKit.Build(edit), relicId + "." + paramKey + "=" + value);
            }
            else
            {
                AssertFails(edit, relicId);
            }
        }

        [Test]
        public void 유물_가격과_가중치가_1_미만이거나_id가_중복이면_예외다()
        {
            AssertFails(s => s.Relics[0].price = 0, "price·weight 는 1 이상이어야 함");
            AssertFails(s => s.Relics[0].weight = 0, "price·weight 는 1 이상이어야 함");
            AssertFails(s => s.Relics = RunShopKit.Append(s.Relics, new RunRelicRow { relicId = "RunRelic_Ember", effectKind = "HeroBurn", price = 1, weight = 1, nameKey = 2070, descKey = 2071 }),
                "RunRelic.json relicId");
        }

        [Test]
        public void 유물이_0행이면_예외_없이_상인이_나타나지_않는다()
        {
            RunDatabase db = RunShopKit.Build(s =>
            {
                s.Relics = new RunRelicRow[0];
                s.RelicParams = new RunRelic_ParamRow[0];
            }, run => run.Config.relicMerchantChance = 100);

            Assert.AreEqual(0, db.Shop.Relics.Count);
            for (int seed = 1; seed <= 200; ++seed)
            {
                Assert.IsFalse(Lair.RunMode.RunRelicMerchant.Roll(db, RunShopKit.Funded(db, seed, 0), 1).Appeared, "seed " + seed);
            }
        }

        [Test]
        public void 서로_다른_위반이_한_예외에_전부_모인다()
        {
            ChapterDataException e = Assert.Throws<ChapterDataException>(() => RunShopKit.Build(s =>
            {
                s.Prices = RunShopKit.Without(s.Prices, p => p.itemId == "Reroll");
                s.TierPrices[2].tier = 4;
                s.Strikes = RunShopKit.Without(s.Strikes, r => r.race == "Phantas");
                RunShopKit.SetParam(s, "RunRelic_Stake", "statKind", 0f);
                s.Relics[0].price = 0;
            }, run => run.Config.relicMerchantChance = 101));

            StringAssert.Contains("RunShopItem Reroll 에 RunShopItem_Price 행이 없음", e.Message);
            StringAssert.Contains("tier 는 둘 다 1~3 연속", e.Message);
            StringAssert.Contains("Race_Run_Strike.json 에 Phantas 행이 없음", e.Message);
            StringAssert.Contains("statKind 는 KnockbackTaken", e.Message);
            StringAssert.Contains("price·weight 는 1 이상이어야 함", e.Message);
            StringAssert.Contains("relicMerchantChance 는 0~100", e.Message);
        }
    }
}

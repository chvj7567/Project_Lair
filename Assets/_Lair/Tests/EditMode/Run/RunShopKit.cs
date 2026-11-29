using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ChvjUnityInfra;
using Lair.Data;
using Lair.RunMode;
using UnityEngine;

namespace Lair.Tests.EditMode
{
    //# 런 상점·유물 상인 스위트 공용 — 출하 상점 JSON 10종을 읽어 한 곳만 비틀어 RunDatabase 를 만든다(Race_Run 은 Strike 6행에 맞춰 6종 후보).
    public static class RunShopKit
    {
        private static readonly Dictionary<int, RunDatabase> ChanceCache = new Dictionary<int, RunDatabase>();

        private static string Dir => WorldMapTestSupport.JsonDir;

        private static T[] Rows<T>(string name)
        {
            return JsonArrayUtility.FromJsonArray<T>(File.ReadAllText(Dir + name + ".json"));
        }

        //# 출하 Strike 는 Race_Run 3종(Lemur/Nox/Hexia)뿐 — 6종 픽스처용 3행(Ignis/Miar/Phantas)은 테스트에서만 덧붙인다(슬라이스 2B 에서 출하 JSON 으로 이동).
        private static readonly (string race, float hitsScale, float powerFactor, int nameKey)[] SixRaceExtraStrikes =
        {
            ("Ignis", 1.0f, 1.4f, 2060),
            ("Miar", 1.0f, 3.4f, 2064),
            ("Phantas", 1.2f, 2.7f, 2065),
        };

        //# 출하 JSON 그대로(Strike 3행) — 출하 Race_Run 3종과 짝. 6종 픽스처는 ShippedShopSet 을 쓴다.
        public static RunShopDataSet RawShippedShopSet()
        {
            return new RunShopDataSet
            {
                Shop = JsonUtility.FromJson<RunShopRow>(File.ReadAllText(Dir + "RunShop.json")),
                Items = Rows<RunShopItemRow>("RunShopItem"),
                Prices = Rows<RunShopItem_PriceRow>("RunShopItem_Price"),
                TierPrices = Rows<RunShopItem_TierPriceRow>("RunShopItem_TierPrice"),
                TierEffects = Rows<RunShopItem_TierEffectRow>("RunShopItem_TierEffect"),
                Values = Rows<RunShopItem_ValueRow>("RunShopItem_Value"),
                NestLimits = Rows<RunShopItem_NestLimitRow>("RunShopItem_NestLimit"),
                Strikes = Rows<Race_Run_StrikeRow>("Race_Run_Strike"),
                Relics = Rows<RunRelicRow>("RunRelic"),
                RelicParams = Rows<RunRelic_ParamRow>("RunRelic_Param"),
            };
        }

        public static RunShopDataSet ShippedShopSet()
        {
            RunShopDataSet set = RawShippedShopSet();
            foreach ((string race, float hitsScale, float powerFactor, int nameKey) extra in SixRaceExtraStrikes)
            {
                if (Array.Exists(set.Strikes, s => s.race == extra.race) == false)
                {
                    //# 호출마다 새 행 — 테스트가 값을 바꿔도 다른 테스트로 새지 않게.
                    set.Strikes = Append(set.Strikes, new Race_Run_StrikeRow { race = extra.race, hitsScale = extra.hitsScale, powerFactor = extra.powerFactor, nameKey = extra.nameKey });
                }
            }
            return set;
        }

        //# 실제 부팅 검증과 같은 경로 — 출하 Race_Run(3종)+출하 상점 JSON 그대로, 6종 픽스처 없음.
        public static RunDatabase BuildRawShipped()
        {
            RunTestData run = RunTestData.Shipped();
            RunDataSet set = run.ToSet();
            set.Shop = RawShippedShopSet();
            return RunDatabase.Build(set, FormationTestKit.ShippedDb(), WorldMapTestSupport.ShippedCards(), id => WorldMapTestSupport.Text(id).Length > 0,
                WorldMapTestSupport.FullDb(), WorldMapTestSupport.ShippedHeroSkills(), text: WorldMapTestSupport.Text);
        }

        //# Strings_Ko 존재 검사 포함. 위반이면 ChapterDataException.
        public static RunDatabase Build(Action<RunShopDataSet> editShop = null, Action<RunTestData> editRun = null)
        {
            RunTestData run = RunTestData.Shipped().UseSixRaces();
            RunShopDataSet shop = ShippedShopSet();
            editRun?.Invoke(run);
            editShop?.Invoke(shop);
            RunDataSet set = run.ToSet();
            set.Shop = shop;
            return RunDatabase.Build(set, FormationTestKit.ShippedDb(), WorldMapTestSupport.ShippedCards(), id => WorldMapTestSupport.Text(id).Length > 0,
                WorldMapTestSupport.FullDb(), WorldMapTestSupport.ShippedHeroSkills(), text: WorldMapTestSupport.Text);
        }

        //# relicMerchantChance 만 바꾼 읽기 전용 DB — 같은 값은 캐시한다.
        public static RunDatabase WithChance(int chance)
        {
            if (ChanceCache.TryGetValue(chance, out RunDatabase cached))
                return cached;
            RunDatabase db = Build(null, run => run.Config.relicMerchantChance = chance);
            ChanceCache[chance] = db;
            return db;
        }

        //# 통계 테스트용 — System.Random 은 연속 시드의 첫 출력이 상관되므로 인덱스를 흩뿌려 실제 런 시드(무작위)와 같은 조건으로 만든다.
        public static int Scatter(int index)
        {
            return (int)(unchecked((uint)index * 2654435761u) & 0x7FFFFFFFu);
        }

        public static RunSession Funded(RunDatabase db, int seed, int coins)
        {
            RunSession session = RunSliceKit.Session(db, seed);
            session.AddCoins(coins);
            return session;
        }

        public static int IndexOf(RunShop shop, ERunShopKind kind)
        {
            for (int i = 0; i < shop.Items.Count; ++i)
            {
                if (shop.Items[i].Item.Kind == kind)
                    return i;
            }
            return -1;
        }

        //# prepare 를 적용한 시드 1~maxSeed 세션 중 첫 방문 진열이 match 를 만족하는 첫 상점. 못 찾으면 예외.
        public static RunShop FindShop(RunDatabase db, Func<RunShop, bool> match, Action<RunSession> prepare, int coins, out RunSession session, int maxSeed = 3000)
        {
            for (int seed = 1; seed <= maxSeed; ++seed)
            {
                RunSession candidate = Funded(db, seed, coins);
                prepare?.Invoke(candidate);
                RunShop shop = new RunShop(db, candidate);
                if (match(shop))
                {
                    session = candidate;
                    return shop;
                }
            }
            throw new InvalidOperationException("조건에 맞는 상점 진열을 만드는 시드를 찾지 못함");
        }

        public static RunShop FindShopWith(RunDatabase db, ERunShopKind kind, Action<RunSession> prepare, int coins, out RunSession session)
        {
            return FindShop(db, shop => IndexOf(shop, kind) >= 0, prepare, coins, out session);
        }

        public static string[] ItemIds(RunShop shop)
        {
            return shop.Items.Select(slot => slot.Item.Id).ToArray();
        }

        public static T[] Without<T>(T[] source, Func<T, bool> drop)
        {
            return source.Where(item => drop(item) == false).ToArray();
        }

        public static T[] Append<T>(T[] source, T item)
        {
            return source.Concat(new[] { item }).ToArray();
        }

        public static void SetParam(RunShopDataSet set, string relicId, string paramKey, float value)
        {
            RunRelic_ParamRow row = Array.Find(set.RelicParams, p => p.relicId == relicId && p.paramKey == paramKey);
            row.value = value;
        }
    }
}

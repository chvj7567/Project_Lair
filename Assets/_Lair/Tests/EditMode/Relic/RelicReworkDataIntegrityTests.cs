using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Lair.Data;
using NUnit.Framework;
using UnityEditor;

namespace Lair.Tests.EditMode
{
    //# 유물 개편 데이터 무결성(relic-rework §5, §7.4, §11.1 "데이터"·"문자열") — 효과 구성표 · 폐기 잔재 0건 · 신규 문구 인자 · 아이콘 규격. 기본 값 표는 RelicDataTests.
    public class RelicReworkDataIntegrityTests
    {
        private const string IconDir = "Assets/_Lair/Art/Sprites/Relic/";

        //# 유물별 (효과 종류, 파라미터 키 집합) — 효과 행 순서(effectIndex 1부터). §5.2 표와 §3 표.
        private static readonly Dictionary<string, (ERelicEffectKind kind, string[] keys)[]> Expected = new Dictionary<string, (ERelicEffectKind, string[])[]>
        {
            ["HeartOfStone"] = new[] { (ERelicEffectKind.MonsterStat, new[] { "amount", "statKind" }) },
            ["RustyBlade"] = new[] { (ERelicEffectKind.MonsterStat, new[] { "amount", "statKind" }) },
            ["SwiftBoots"] = new[] { (ERelicEffectKind.MonsterStat, new[] { "amount", "statKind" }) },
            ["EmberBrand"] = new[] { (ERelicEffectKind.HeroBurn, new[] { "hpRatioPerSec" }) },
            ["AmbushHorn"] = new[] { (ERelicEffectKind.OpeningBuff, new[] { "amount", "durationSec", "statKind" }) },
            ["SoulPurse"] = new[] { (ERelicEffectKind.SoulBonus, new[] { "amount" }) },
            ["LordsTome"] = new[] { (ERelicEffectKind.XpBonus, new[] { "amount" }) },
            ["ConsolationFeather"] = new[] { (ERelicEffectKind.LoseSoulBonus, new[] { "amount" }) },
            ["BrokenHourglass"] = new[] { (ERelicEffectKind.MonsterStat, new[] { "amount", "statKind" }) },
            ["BreedingCharm"] = new[] { (ERelicEffectKind.SpawnerPeriod, new[] { "amount" }) },
            ["ThunderShard"] = new[] { (ERelicEffectKind.HeroLightning, new[] { "hpRatio", "intervalSec" }) },
            ["CursedBanner"] = new[] { (ERelicEffectKind.HeroAttackDown, new[] { "amount" }) },
            ["HasteHourglass"] = new[] { (ERelicEffectKind.BattleSpeed, new[] { "speedScale" }) },
            ["SpawnPrelude"] = new[] { (ERelicEffectKind.SpawnPrelude, new[] { "advanceSec" }) },
            ["KingsCrownShard"] = new[]
            {
                (ERelicEffectKind.MonsterStat, new[] { "amount", "statKind" }),
                (ERelicEffectKind.MonsterStat, new[] { "amount", "statKind" }),
            },
            ["WrathSpirit"] = new[]
            {
                (ERelicEffectKind.LostHpEmpower, new[] { "amountPerStep", "statKind", "stepFraction" }),
                (ERelicEffectKind.LostHpEmpower, new[] { "amountPerStep", "statKind", "stepFraction" }),
            },
        };

        [Test]
        public void 유물별_효과_종류와_파라미터_키_구성이_기획서_5_2와_정확히_같다()
        {
            RelicDatabase db = RelicDataSet.Shipped().Build();

            Assert.AreEqual(16, Expected.Count);
            foreach (KeyValuePair<string, (ERelicEffectKind kind, string[] keys)[]> pair in Expected)
            {
                RelicData data = db.Get(pair.Key);
                Assert.IsNotNull(data, pair.Key);
                Assert.AreEqual(pair.Value.Length, data.Effects.Count, pair.Key + " 효과 행 수");
                for (int i = 0; i < pair.Value.Length; ++i)
                {
                    Assert.AreEqual(pair.Value[i].kind, data.Effects[i].Kind, $"{pair.Key}[{i}] 효과 종류");
                    string[] actualKeys = data.Effects[i].Params.Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray();
                    CollectionAssert.AreEqual(pair.Value[i].keys, actualKeys, $"{pair.Key}[{i}] 파라미터 키 (여분·누락 없음)");
                }
            }
        }

        [Test]
        public void 효과_18행_파라미터_31행이고_행_수가_유물별_구성표_합과_같다()
        {
            RelicDataSet set = RelicDataSet.Shipped();

            Assert.AreEqual(18, set.Effects.Count);
            Assert.AreEqual(31, set.Params.Count);
            Assert.AreEqual(Expected.Values.Sum(v => v.Length), set.Effects.Count);
            Assert.AreEqual(Expected.Values.Sum(v => v.Sum(e => e.keys.Length)), set.Params.Count);
        }

        [Test]
        public void 신규_효과_두_종은_AmbushHorn_WrathSpirit_세_행에만_쓰이고_폐기_종류는_없다()
        {
            RelicDataSet set = RelicDataSet.Shipped();

            Assert.AreEqual(1, set.Effects.Count(e => e.effectKind == "OpeningBuff"));
            Assert.AreEqual(2, set.Effects.Count(e => e.effectKind == "LostHpEmpower"));
            Assert.AreEqual(0, set.Effects.Count(e => e.effectKind == "OpeningSummon"));
            Assert.AreEqual(0, set.Effects.Count(e => e.effectKind == "LowHpFrenzy"));
            Assert.IsFalse(Enum.GetNames(typeof(ERelicEffectKind)).Contains("OpeningSummon"));
            Assert.IsFalse(Enum.GetNames(typeof(ERelicEffectKind)).Contains("LowHpFrenzy"));
        }

        [Test]
        public void 중첩과_교환_잔재가_파일_Enum_행에_하나도_없다()
        {
            string dir = WorldMapTestSupport.JsonDir;
            string relicJson = File.ReadAllText(dir + "Relic.json");
            string paramJson = File.ReadAllText(dir + "Relic_Effect_Param.json");
            string[] eData = Enum.GetNames(typeof(EData));

            Assert.IsFalse(File.Exists(dir + "RelicStack.json"), "RelicStack.json 삭제");
            Assert.IsFalse(File.Exists(dir + "Currency_Exchange.json"), "Currency_Exchange.json 삭제");
            Assert.IsFalse(eData.Contains("RelicStack"), "EData.RelicStack 삭제");
            Assert.IsFalse(eData.Contains("Currency_Exchange"), "EData.Currency_Exchange 삭제");
            StringAssert.DoesNotContain("maxStack", relicJson);
            foreach (string legacyKey in new[] { "countPerStack", "hpFraction", "\"monster\"" })
            {
                StringAssert.DoesNotContain(legacyKey, paramJson, "구 중첩·소환·광폭화 파라미터 키");
            }
            Assert.IsFalse(typeof(RelicRow).GetFields().Any(f => f.Name == "maxStack"), "RelicRow.maxStack 삭제");
        }

        //# --- 문구 ---

        [Test]
        public void 신규_문구_1900에서_1917은_기획서_인자_개수대로_포맷된다()
        {
            Dictionary<int, int> argCounts = new Dictionary<int, int>
            {
                [1900] = 0, [1901] = 0, [1902] = 1, [1903] = 2, [1904] = 2, [1905] = 2, [1906] = 0, [1907] = 1, [1908] = 0,
                [1909] = 0, [1910] = 0, [1911] = 1, [1912] = 1, [1913] = 0, [1914] = 3, [1915] = 1, [1916] = 3, [1917] = 0,
            };

            foreach (KeyValuePair<int, int> pair in argCounts)
            {
                string text = WorldMapTestSupport.Text(pair.Key);
                MatchCollection matches = Regex.Matches(text, @"\{(\d+)\}");
                int needed = matches.Count == 0 ? 0 : matches.Cast<Match>().Max(m => int.Parse(m.Groups[1].Value)) + 1;
                object[] args = Enumerable.Range(0, pair.Value).Select(i => (object)(i + 7)).ToArray();

                Assert.AreEqual(pair.Value, needed, $"id {pair.Key} 필요 인자 수");
                string formatted = null;
                Assert.DoesNotThrow(() => formatted = string.Format(text, args), $"id {pair.Key} 포맷");
                StringAssert.DoesNotContain("{", formatted, $"id {pair.Key} 남은 자리표시자");
            }
        }

        [Test]
        public void 개정된_문구_1357_1367_1383_1386_1392_1469_1476_1477이_새_의미를_가진다()
        {
            Assert.AreEqual("개전의 뿔피리", WorldMapTestSupport.Text(1367));
            Assert.AreEqual("유물 조각", WorldMapTestSupport.Text(1469));
            Assert.AreEqual("유물 조각 +7", string.Format(WorldMapTestSupport.Text(1476), 7));
            Assert.AreEqual("이미 가진 유물이라 조각으로 분해되었다", WorldMapTestSupport.Text(1477));
            StringAssert.Contains("조각으로 제작", WorldMapTestSupport.Text(1357));
            StringAssert.Contains("조각", WorldMapTestSupport.Text(1392));
            StringAssert.DoesNotContain("잔해", WorldMapTestSupport.Text(1469));
            StringAssert.DoesNotContain("중첩", WorldMapTestSupport.Text(1392));
            Assert.AreEqual(2, RequiredArgs(WorldMapTestSupport.Text(1383)), "개전 버프: durationSec, amount%");
            Assert.AreEqual(3, RequiredArgs(WorldMapTestSupport.Text(1386)), "잃은 HP 강화: stepFraction%, amountPerStep%, 최대%");
        }

        [Test]
        public void 유물_관련_문구_어디에도_구_잔해_교환_표현이_남아_있지_않다()
        {
            for (int id = 1338; id <= 1392; ++id)
            {
                if (WorldMapTestSupport.Strings().ContainsKey(id) == false)
                    continue;
                string text = WorldMapTestSupport.Text(id);
                StringAssert.DoesNotContain("잔해", text, $"id {id}");
                StringAssert.DoesNotContain("최대 중첩", text, $"id {id}");
            }
        }

        private static int RequiredArgs(string text)
        {
            MatchCollection matches = Regex.Matches(text, @"\{(\d+)\}");
            return matches.Count == 0 ? 0 : matches.Cast<Match>().Max(m => int.Parse(m.Groups[1].Value)) + 1;
        }

        //# --- 아이콘 ---

        [Test]
        public void 아이콘_16장은_파일명이_relicId이고_AmbushHorn을_포함하며_512x512_PPU_800이다()
        {
            RelicDatabase db = RelicDataSet.Shipped().Build();

            Assert.AreEqual(16, db.Relics.Count);
            Assert.IsTrue(File.Exists(IconDir + "AmbushHorn.png"), "AmbushHorn 아이콘 존재");
            foreach (RelicData data in db.Relics)
            {
                string path = IconDir + data.RelicId + ".png";
                Assert.IsTrue(File.Exists(path), path + " 없음");

                byte[] header = new byte[24];
                using (FileStream stream = File.OpenRead(path))
                {
                    Assert.AreEqual(24, stream.Read(header, 0, 24), path);
                }
                int width = (header[16] << 24) | (header[17] << 16) | (header[18] << 8) | header[19];
                int height = (header[20] << 24) | (header[21] << 16) | (header[22] << 8) | header[23];
                Assert.AreEqual(512, width, path + " 가로");
                Assert.AreEqual(512, height, path + " 세로");

                TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
                Assert.IsNotNull(importer, path + " 임포터");
                Assert.AreEqual(TextureImporterType.Sprite, importer.textureType, path);
                Assert.AreEqual(800f, importer.spritePixelsPerUnit, 1e-3f, path + " PPU");
            }
        }

    }
}

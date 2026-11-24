using System.Collections.Generic;
using Lair.Data;
using Lair.Meta;
using NUnit.Framework;
using UnityEngine;

namespace Lair.Tests.EditMode
{
    //# 유물 개편 이행(relic-rework §6.2, §11.1 "이행") 엣지 — 멱등 · 환산 경계 · 클라우드 복원 · DB 지연 재시도 · 안내 플래그. 기본 케이스는 RelicMetaProfileTests.
    public class RelicReworkMigrationEdgeTests : ChapterStaticStateTestBase
    {
        private RelicDatabase _db;
        private GrowthDatabase _growth;

        [SetUp]
        public void 출하_DB를_만든다()
        {
            _db = RelicTestSupport.ShippedDb();
            _growth = GrowthTestKit.Shipped();
        }

        private static string HeroOf(int linear) => "Knight";

        private static void Legacy(MetaProfile p, string id, int stack)
        {
            p.Relics.Add(new RelicEntry { RelicId = id, Stack = stack });
        }

        //# 구 v14 클라우드 문서 — EquippedRelics·RelicReworkDone 키가 없고 Stack 중첩이 있다.
        private static MetaProfile CloudV14(string relicsJson, int shardAmount)
        {
            string currencies = shardAmount > 0
                ? ",\"Currencies\":[{\"CurrencyId\":\"RelicShard\",\"Amount\":" + shardAmount + ",\"TotalEarned\":" + shardAmount + "}]"
                : string.Empty;
            return JsonUtility.FromJson<MetaProfile>("{\"Version\":14,\"Relics\":" + relicsJson + currencies + "}");
        }

        //# --- 멱등 ---

        [Test]
        public void 이행은_두번째_호출에서_조각_장착_보유_행을_전혀_바꾸지_않는다()
        {
            MetaProfile p = new MetaProfile();
            Legacy(p, "KingsCrownShard", 1);
            Legacy(p, "HeartOfStone", 3);
            Legacy(p, "BrokenHourglass", 2);
            RelicRework.ConvertLegacy(p, _db, _growth);
            p.ClearEquippedSlot(1);
            int shards = p.GetCurrency(ECurrency.RelicShard);
            int earned = p.GetCurrencyTotalEarned(ECurrency.RelicShard);
            int relicRows = p.Relics.Count;
            string slot0 = p.GetEquippedRelicAt(0);
            string slot2 = p.GetEquippedRelicAt(2);

            bool second = RelicRework.ConvertLegacy(p, _db, _growth);

            Assert.IsFalse(second);
            Assert.AreEqual(shards, p.GetCurrency(ECurrency.RelicShard));
            Assert.AreEqual(earned, p.GetCurrencyTotalEarned(ECurrency.RelicShard));
            Assert.AreEqual(relicRows, p.Relics.Count);
            Assert.AreEqual(slot0, p.GetEquippedRelicAt(0));
            Assert.IsNull(p.GetEquippedRelicAt(1), "한 번 비운 칸을 두 번째 이행이 다시 채우지 않는다");
            Assert.AreEqual(slot2, p.GetEquippedRelicAt(2));
        }

        [Test]
        public void 이행_후_Apply를_반복해도_조각과_장착이_그대로다()
        {
            MetaProfile p = new MetaProfile();
            Legacy(p, "HeartOfStone", 5);
            RelicRework.ConvertLegacy(p, _db, _growth);

            MetaProfileMigration.Apply(p, HeroOf);
            MetaProfileMigration.Apply(p, HeroOf);
            RelicRework.ConvertLegacy(p, _db, _growth);

            Assert.AreEqual(4, p.GetCurrency(ECurrency.RelicShard));
            Assert.AreEqual("HeartOfStone", p.GetEquippedRelicAt(0));
            Assert.AreEqual(1, p.Relics[0].Stack);
        }

        //# --- 환산식 경계 ---

        [Test]
        public void 중첩_초과분_환산은_등급별_분해량에_min_Stack_5_빼기_1을_곱한다()
        {
            (string id, int amount)[] relics = { ("HeartOfStone", 1), ("BrokenHourglass", 3), ("KingsCrownShard", 8) };
            (int stack, int extra)[] cases = { (1, 0), (2, 1), (5, 4), (9, 4) };

            foreach ((string id, int amount) relic in relics)
            {
                foreach ((int stack, int extra) c in cases)
                {
                    MetaProfile p = new MetaProfile();
                    Legacy(p, relic.id, c.stack);

                    RelicRework.ConvertLegacy(p, _db, _growth);

                    Assert.AreEqual(c.extra * relic.amount, p.GetCurrency(ECurrency.RelicShard), $"{relic.id} Stack {c.stack}");
                    Assert.AreEqual(c.extra * relic.amount, RelicRework.LastShardsGranted, $"{relic.id} Stack {c.stack} LastShardsGranted");
                    Assert.AreEqual(1, p.Relics[0].Stack, $"{relic.id} Stack {c.stack} 이행 후 1");
                }
            }
        }

        [Test]
        public void 구_잔액_위에_환산분만_더하고_안내용_지급량은_환산분만_센다()
        {
            MetaProfile p = new MetaProfile();
            p.AddCurrency(ECurrency.RelicShard, 7);
            Legacy(p, "HeartOfStone", 3);

            RelicRework.ConvertLegacy(p, _db, _growth);

            Assert.AreEqual(9, p.GetCurrency(ECurrency.RelicShard), "7 + (3-1) x 1");
            Assert.AreEqual(2, RelicRework.LastShardsGranted, "E-18: 새로 지급한 양만");
        }

        [Test]
        public void 환산분이_없으면_안내용_지급량은_0으로_갱신된다()
        {
            MetaProfile big = new MetaProfile();
            Legacy(big, "HeartOfStone", 5);
            RelicRework.ConvertLegacy(big, _db, _growth);
            MetaProfile single = new MetaProfile();
            Legacy(single, "HeartOfStone", 1);

            RelicRework.ConvertLegacy(single, _db, _growth);

            Assert.AreEqual(0, RelicRework.LastShardsGranted, "이전 이행의 값이 남지 않는다");
            Assert.AreEqual(0, single.GetCurrency(ECurrency.RelicShard));
            Assert.IsTrue(single.RelicReworkNoticePending, "유물 1개 이상 보유면 조각이 없어도 안내");
        }

        //# --- 자동 장착 정렬 ---

        [Test]
        public void 같은_등급은_이행_전_Stack이_큰_유물이_json_순서보다_먼저_장착된다()
        {
            MetaProfile p = new MetaProfile();
            Legacy(p, "HeartOfStone", 1);
            Legacy(p, "RustyBlade", 1);
            Legacy(p, "SwiftBoots", 4);
            Legacy(p, "EmberBrand", 2);
            Legacy(p, "SoulPurse", 1);

            RelicRework.ConvertLegacy(p, _db, _growth);

            Assert.AreEqual("SwiftBoots", p.GetEquippedRelicAt(0), "Stack 4");
            Assert.AreEqual("EmberBrand", p.GetEquippedRelicAt(1), "Stack 2");
            Assert.AreEqual("HeartOfStone", p.GetEquippedRelicAt(2), "Stack 1 동률은 json 순서");
            Assert.AreEqual("RustyBlade", p.GetEquippedRelicAt(3));
            Assert.AreEqual(-1, p.GetEquippedSlotOf("SoulPurse"), "E-20: 4개 초과분은 보유·미장착");
            Assert.IsTrue(p.HasRelic("SoulPurse"));
            Assert.AreEqual(4, p.EquippedRelics.Count);
        }

        [Test]
        public void 보유가_칸_수보다_적으면_앞_칸부터_채우고_나머지는_빈_칸이다()
        {
            MetaProfile p = new MetaProfile();
            Legacy(p, "SoulPurse", 1);
            Legacy(p, "WrathSpirit", 1);

            RelicRework.ConvertLegacy(p, _db, _growth);

            Assert.AreEqual("WrathSpirit", p.GetEquippedRelicAt(0));
            Assert.AreEqual("SoulPurse", p.GetEquippedRelicAt(1));
            Assert.IsNull(p.GetEquippedRelicAt(2));
            Assert.IsNull(p.GetEquippedRelicAt(3));
        }

        [Test]
        public void 이행은_기존_장착_행을_비우고_다시_채운다()
        {
            MetaProfile p = new MetaProfile();
            Legacy(p, "HeartOfStone", 1);
            Legacy(p, "KingsCrownShard", 1);
            p.SetEquippedRelic(3, "HeartOfStone");

            RelicRework.ConvertLegacy(p, _db, _growth);

            Assert.AreEqual("KingsCrownShard", p.GetEquippedRelicAt(0));
            Assert.AreEqual("HeartOfStone", p.GetEquippedRelicAt(1));
            Assert.IsNull(p.GetEquippedRelicAt(3));
        }

        //# --- 미지 id ---

        [Test]
        public void 미지_유물_id만_있으면_조각_장착_안내가_없고_가드만_닫히며_행은_보존된다()
        {
            MetaProfile p = new MetaProfile();
            Legacy(p, "GhostRelic", 7);

            bool converted = RelicRework.ConvertLegacy(p, _db, _growth);

            Assert.IsTrue(converted);
            Assert.IsTrue(p.RelicReworkDone);
            Assert.AreEqual(0, p.GetCurrency(ECurrency.RelicShard));
            Assert.AreEqual(0, p.EquippedRelics.Count);
            Assert.IsFalse(p.RelicReworkNoticePending);
            Assert.IsTrue(p.HasRelic("GhostRelic"));
            Assert.AreEqual(7, p.Relics[0].Stack, "DB 에 없는 행의 Stack 은 이행이 건드리지 않는다");

            MetaProfileMigration.Apply(p, HeroOf);

            Assert.AreEqual(1, p.Relics[0].Stack, "이행 완료 뒤 정규화가 1 로 강제");
            Assert.AreEqual(0, p.GetCurrency(ECurrency.RelicShard), "미지 id 의 초과분은 어떤 경로로도 조각이 되지 않는다");
        }

        //# --- DB 지연 재시도 ---

        [Test]
        public void DB가_늦게_로드돼도_Version이_이미_15여도_이행은_뒤늦게_수행된다()
        {
            MetaProfile p = new MetaProfile { Version = 14 };
            Legacy(p, "HeartOfStone", 3);

            bool beforeDb = RelicRework.ConvertLegacy(p, null, _growth);
            MetaProfileMigration.Apply(p, HeroOf);
            bool stillNoDb = RelicRework.ConvertLegacy(p, _db, null);

            Assert.IsFalse(beforeDb);
            Assert.IsFalse(stillNoDb);
            Assert.AreEqual(15, p.Version, "Apply 가 Version 을 올려도 가드(RelicReworkDone)는 독립");
            Assert.IsFalse(p.RelicReworkDone);
            Assert.AreEqual(3, p.Relics[0].Stack, "미이행이므로 Apply 가 Stack 을 1 로 깎지 않는다");
            Assert.AreEqual(0, p.GetCurrency(ECurrency.RelicShard));

            bool done = RelicRework.ConvertLegacy(p, _db, _growth);

            Assert.IsTrue(done);
            Assert.AreEqual(2, p.GetCurrency(ECurrency.RelicShard));
            Assert.AreEqual("HeartOfStone", p.GetEquippedRelicAt(0));
        }

        [Test]
        public void 조각_데이터가_비어_있으면_이행을_하지_않고_재시도를_기다린다()
        {
            MetaProfile p = new MetaProfile();
            Legacy(p, "HeartOfStone", 3);
            GrowthDatabase noShards = GrowthTestKit.ShippedWith(null);

            bool converted = RelicRework.ConvertLegacy(p, _db, noShards);

            Assert.IsFalse(converted);
            Assert.IsFalse(p.RelicReworkDone);
            Assert.AreEqual(3, p.Relics[0].Stack);
        }

        [Test]
        public void profile이_null이면_이행은_false이고_예외가_없다()
        {
            Assert.IsFalse(RelicRework.ConvertLegacy(null, _db, _growth));
        }

        //# --- 클라우드 복원 ---

        [Test]
        public void v14_구문서를_복원하면_CopyFrom_Apply_뒤_이행이_다시_수행된다()
        {
            MetaProfile live = new MetaProfile();
            Legacy(live, "SoulPurse", 5);
            RelicRework.ConvertLegacy(live, _db, _growth);
            Assert.IsTrue(live.RelicReworkDone);
            Assert.AreEqual(4, live.GetCurrency(ECurrency.RelicShard));
            live.RelicReworkNoticePending = false;
            MetaProfile cloud = CloudV14("[{\"RelicId\":\"KingsCrownShard\",\"Stack\":1},{\"RelicId\":\"HeartOfStone\",\"Stack\":3}]", 10);

            live.CopyFrom(cloud);
            MetaProfileMigration.Apply(live, HeroOf);

            Assert.IsFalse(live.RelicReworkDone, "v14 문서는 가드 필드가 없어 false 로 복원");
            Assert.IsFalse(live.HasRelic("SoulPurse"), "복원은 전체 대체");
            Assert.AreEqual(3, live.Relics.Find(e => e.RelicId == "HeartOfStone").Stack, "복원 직후 Apply 는 이행 전 Stack 을 보존");

            bool converted = RelicRework.ConvertLegacy(live, _db, _growth);

            Assert.IsTrue(converted);
            Assert.AreEqual(12, live.GetCurrency(ECurrency.RelicShard), "클라우드 잔액 10 + (3-1) x 1, 지금 기기의 이행 결과 4 는 덮어써짐");
            Assert.AreEqual("KingsCrownShard", live.GetEquippedRelicAt(0));
            Assert.AreEqual("HeartOfStone", live.GetEquippedRelicAt(1));
            Assert.IsTrue(live.RelicReworkNoticePending);
        }

        [Test]
        public void v15_문서를_복원하면_이행을_생략하고_문서의_조각과_장착을_그대로_쓴다()
        {
            MetaProfile cloud = new MetaProfile { RelicReworkDone = true };
            cloud.AddRelic("SoulPurse");
            cloud.AddRelic("LordsTome");
            cloud.SetEquippedRelic(2, "LordsTome");
            cloud.AddCurrency(ECurrency.RelicShard, 6);
            MetaProfile live = new MetaProfile();
            Legacy(live, "HeartOfStone", 5);

            live.CopyFrom(cloud);
            MetaProfileMigration.Apply(live, HeroOf);
            bool converted = RelicRework.ConvertLegacy(live, _db, _growth);

            Assert.IsFalse(converted);
            Assert.IsTrue(live.RelicReworkDone);
            Assert.AreEqual(6, live.GetCurrency(ECurrency.RelicShard));
            Assert.AreEqual(1, live.EquippedRelics.Count);
            Assert.AreEqual("LordsTome", live.GetEquippedRelicAt(2));
            Assert.IsFalse(live.HasRelic("HeartOfStone"));
        }

        [Test]
        public void 복원_뒤_이행은_복원_문서의_조각_잔액_위에_더해진다()
        {
            MetaProfile live = new MetaProfile();
            MetaProfile cloud = CloudV14("[{\"RelicId\":\"BrokenHourglass\",\"Stack\":4}]", 0);

            live.CopyFrom(cloud);
            MetaProfileMigration.Apply(live, HeroOf);
            RelicRework.ConvertLegacy(live, _db, _growth);

            Assert.AreEqual(9, live.GetCurrency(ECurrency.RelicShard), "희귀 (4-1) x 3");
        }

        //# --- 안내 플래그 ---

        [Test]
        public void 안내_플래그는_이행이_올리고_확인하면_내리며_재호출해도_다시_오르지_않는다()
        {
            MetaProfile p = new MetaProfile();
            Legacy(p, "HeartOfStone", 2);

            RelicRework.ConvertLegacy(p, _db, _growth);
            Assert.IsTrue(p.RelicReworkNoticePending);
            p.RelicReworkNoticePending = false;
            RelicRework.ConvertLegacy(p, _db, _growth);
            MetaProfileMigration.Apply(p, HeroOf);

            Assert.IsFalse(p.RelicReworkNoticePending);
        }

        [Test]
        public void 안내_플래그는_JSON_저장에서_보존되고_CopyFrom은_복사하지_않는다()
        {
            MetaProfile p = new MetaProfile { RelicReworkNoticePending = true, RelicReworkDone = true };

            MetaProfile loaded = JsonUtility.FromJson<MetaProfile>(JsonUtility.ToJson(p));
            MetaProfile other = new MetaProfile();
            other.CopyFrom(p);

            Assert.IsTrue(loaded.RelicReworkNoticePending);
            Assert.IsTrue(loaded.RelicReworkDone);
            Assert.IsFalse(other.RelicReworkNoticePending);
            Assert.IsTrue(other.RelicReworkDone);
        }

        [Test]
        public void 안내_문구는_지급량이_있으면_조각_문장을_넣고_없으면_조각_문장이_없다()
        {
            string withShards = RelicRework.BuildNoticeMessage(WorldMapTestSupport.Text, 4, 52, 4);
            string withoutShards = RelicRework.BuildNoticeMessage(WorldMapTestSupport.Text, 3, 0, 4);

            StringAssert.Contains("4칸", withShards);
            StringAssert.Contains("기존 유물 4개", withShards);
            StringAssert.Contains("조각 52개", withShards);
            StringAssert.Contains("기존 유물 3개", withoutShards);
            StringAssert.DoesNotContain("조각 0개", withoutShards);
            StringAssert.DoesNotContain("드렸습니다", withoutShards);
        }
    }
}

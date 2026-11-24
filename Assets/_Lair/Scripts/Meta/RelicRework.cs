using System.Collections.Generic;
using Lair.Data;

namespace Lair.Meta
{
    //# 유물 개편 데이터 의존 이행 (relic-rework §6.2) — 구 중첩 초과분을 조각으로 환산하고 등급 높은 순으로 칸을 채운다.
    //# 유일한 가드는 RelicReworkDone(Version 과 독립). 조각 지급은 이 한 곳뿐이라 재호출해도 이중 지급이 없다. Unity 비의존.
    public static class RelicRework
    {
        //# 구 RelicStack.json 최대 단계 — 변조 세이브의 Stack 클램프 상한.
        public const int LegacyMaxStack = 5;

        //# 이번 실행에서 환산으로 새로 지급한 조각 — 이행 안내 문구의 {m}(E-18). 저장하지 않는 세션 값.
        public static int LastShardsGranted { get; private set; }

        private struct Candidate
        {
            public RelicData Data;
            public int LegacyStack;
            public int Order;
        }

        //# 이행을 수행했으면 true(호출부가 저장). 가드가 닫혀 있거나 데이터가 아직 없으면 아무것도 바꾸지 않고 false(다음 기회에 재시도).
        public static bool ConvertLegacy(MetaProfile profile, RelicDatabase db, GrowthDatabase growth)
        {
            if (profile == null || profile.RelicReworkDone || db == null || growth == null || growth.HasShards == false)
                return false;

            MetaProfileMigration.NormalizeRelics(profile);
            List<Candidate> candidates = new List<Candidate>();
            int totalShards = 0;
            foreach (RelicEntry entry in profile.Relics)
            {
                RelicData data = db.Get(entry.RelicId);
                if (data == null)
                    continue;
                int legacy = System.Math.Max(1, System.Math.Min(entry.Stack, LegacyMaxStack));
                totalShards += (legacy - 1) * growth.ShardAmount(data.Rarity);
                entry.Stack = 1;
                candidates.Add(new Candidate { Data = data, LegacyStack = legacy, Order = IndexOf(db, data) });
            }

            //# 등급 높은 순 → 이행 전 중첩 큰 순 → Relic.json 행 순서.
            candidates.Sort((a, b) =>
            {
                int byRarity = ((int)b.Data.Rarity).CompareTo((int)a.Data.Rarity);
                if (byRarity != 0)
                    return byRarity;
                int byStack = b.LegacyStack.CompareTo(a.LegacyStack);
                return byStack != 0 ? byStack : a.Order.CompareTo(b.Order);
            });
            profile.EquippedRelics = new List<EquippedRelicEntry>();
            int slots = RelicEquipment.SlotCount(db);
            for (int i = 0; i < candidates.Count && i < slots; ++i)
            {
                profile.SetEquippedRelic(i, candidates[i].Data.RelicId);
            }

            profile.AddCurrency(ECurrency.RelicShard, totalShards);
            profile.RelicReworkNoticePending = candidates.Count > 0 || totalShards > 0 || profile.GetCurrency(ECurrency.RelicShard) > 0;
            profile.RelicReworkDone = true;
            LastShardsGranted = totalShards;
            return true;
        }

        //# 부팅·전투 시작용 — 현재 세션 프로필·로드된 DB 로 이행하고 수행했으면 저장한다. 가드 true 면 즉시 반환.
        public static void RunIfNeeded()
        {
            MetaProfile profile = MetaSession.GetOrLoad();
            if (profile.RelicReworkDone)
                return;
            if (ConvertLegacy(profile, RelicDatabase.Current, GrowthDatabase.Current))
            {
                MetaSession.Store?.Save(profile);
            }
        }

        //# 이행 안내 문구 — 조각 지급이 0(재시작 뒤 세션 값 소실 포함)이면 조각 문장이 없는 1916 을 쓴다.
        public static string BuildNoticeMessage(System.Func<int, string> text, int equippedCount, int shardsGranted, int slotCount)
        {
            string format = text(shardsGranted > 0 ? NoticeBodyId : NoticeBodyNoShardId);
            return string.Format(format, equippedCount, shardsGranted, slotCount);
        }

        public const int NoticeTitleId = 1913;
        public const int NoticeBodyId = 1914;
        public const int NoticeBodyNoShardId = 1916;

        private static int IndexOf(RelicDatabase db, RelicData data)
        {
            for (int i = 0; i < db.Relics.Count; ++i)
            {
                if (db.Relics[i] == data)
                    return i;
            }
            return db.Relics.Count;
        }
    }
}

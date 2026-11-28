using System;
using System.Collections.Generic;
using Lair.Data;

namespace Lair.RunMode
{
    //# 유물 상인 판정 (run-roguelike-build §5.7). 같은 상태·방문이면 같은 결과. 방문끼리 독립, 보장 장치 없음. Unity 비의존.
    public static class RunRelicMerchant
    {
        public static RunMerchantRoll Roll(RunDatabase db, IRunSession session, int visit)
        {
            RunMerchantRoll none = new RunMerchantRoll(false, null);
            if (db == null || db.Shop == null || session == null)
                return none;
            List<RunRelicDef> candidates = new List<RunRelicDef>();
            int totalWeight = 0;
            foreach (RunRelicDef relic in db.Shop.Relics)
            {
                if (OwnsRelic(session, relic.Id) == false)
                {
                    candidates.Add(relic);
                    totalWeight += relic.Weight;
                }
            }
            //# 미보유 유물이 없으면 등장으로 치지 않는다.
            if (candidates.Count == 0)
                return none;
            int appearRoll = new Random(session.RunSeed ^ (visit * 104729) ^ 0x4D45).Next(100);
            if (appearRoll >= db.Config.relicMerchantChance)
                return none;
            int pick = new Random(session.RunSeed ^ (visit * 130363) ^ 0x4D46).Next(totalWeight);
            foreach (RunRelicDef relic in candidates)
            {
                pick -= relic.Weight;
                if (pick < 0)
                    return new RunMerchantRoll(true, relic.Id);
            }
            return none;
        }

        private static bool OwnsRelic(IRunSession session, string relicId)
        {
            foreach (string owned in session.OwnedRelicIds)
            {
                if (owned == relicId)
                    return true;
            }
            return false;
        }
    }
}

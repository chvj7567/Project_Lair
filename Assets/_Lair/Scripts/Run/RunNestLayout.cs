using System.Collections.Generic;
using Lair.Data;

namespace Lair.RunMode
{
    //# 런 둥지 배정 순수 함수 (run-start-formation-soul-slot §4). 미리보기와 전투 스포너가 같은 함수를 쓴다. Unity 비의존.
    public static class RunNestLayout
    {
        //# 확정 배정 — picksInOrder(고른 순서 그대로, 정렬 금지)가 서로 다르고 모두 candidates 에 있으며 개수가 정확히 pickCount 일 때만 성공, 아니면 null.
        //# k 번째로 고른 종족은 nestMap 에서 pickIndex == k 인 모든 행의 둥지에 놓인다. 결과 인덱스 = 둥지 번호 - 1.
        public static ERace?[] Assign(IReadOnlyList<ERace> picksInOrder, IReadOnlyList<ERace> candidates, int pickCount, IReadOnlyList<RunConfig_NestRow> nestMap)
        {
            if (picksInOrder == null || candidates == null || nestMap == null || nestMap.Count == 0 || pickCount < 1 || picksInOrder.Count != pickCount)
                return null;
            HashSet<ERace> distinct = new HashSet<ERace>();
            foreach (ERace race in picksInOrder)
            {
                if (candidates.Contains(race) == false || distinct.Add(race) == false)
                    return null;
            }
            return Place(picksInOrder, nestMap);
        }

        //# 미리보기 — 3종 미만도 허용: 고른 만큼만 같은 규칙으로 놓고 나머지는 빈 둥지(null). 후보 밖·중복·초과는 무시하므로 더 골라도 앞선 종의 둥지는 움직이지 않는다.
        public static ERace?[] Preview(IReadOnlyList<ERace> picksInOrder, IReadOnlyList<ERace> candidates, int pickCount, IReadOnlyList<RunConfig_NestRow> nestMap)
        {
            List<ERace> valid = new List<ERace>();
            if (picksInOrder != null && candidates != null)
            {
                foreach (ERace race in picksInOrder)
                {
                    if (valid.Count < pickCount && candidates.Contains(race) && valid.Contains(race) == false)
                    {
                        valid.Add(race);
                    }
                }
            }
            return Place(valid, nestMap);
        }

        //# 배정 결과(종족) → 둥지별 1등급(풋내기) 몬스터. 빈 둥지는 null.
        public static EMonster?[] ToFormation(IReadOnlyList<ERace?> nests, FormationDatabase formation)
        {
            EMonster?[] result = new EMonster?[nests.Count];
            for (int i = 0; i < nests.Count; ++i)
            {
                if (nests[i].HasValue == false)
                    continue;
                IReadOnlyList<EMonster> members = formation.MonstersOf(nests[i].Value);
                result[i] = members.Count > 0 ? members[0] : (EMonster?)null;
            }
            return result;
        }

        //# 런 세션의 둥지 배정(빈 둥지 없음) → 둥지별 풋내기 몬스터.
        public static EMonster?[] ToFormation(IReadOnlyList<ERace> nests, FormationDatabase formation)
        {
            ERace?[] wrapped = new ERace?[nests.Count];
            for (int i = 0; i < nests.Count; ++i)
            {
                wrapped[i] = nests[i];
            }
            return ToFormation(wrapped, formation);
        }

        private static ERace?[] Place(IReadOnlyList<ERace> picks, IReadOnlyList<RunConfig_NestRow> nestMap)
        {
            ERace?[] nests = new ERace?[nestMap != null ? nestMap.Count : 0];
            for (int i = 0; i < nests.Length; ++i)
            {
                RunConfig_NestRow row = nestMap[i];
                if (row != null && row.pickIndex >= 0 && row.pickIndex < picks.Count && row.slot >= 1 && row.slot <= nests.Length)
                {
                    nests[row.slot - 1] = picks[row.pickIndex];
                }
            }
            return nests;
        }

        private static bool Contains(this IReadOnlyList<ERace> list, ERace race)
        {
            for (int i = 0; i < list.Count; ++i)
            {
                if (list[i] == race)
                    return true;
            }
            return false;
        }
    }
}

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

        //# 전투 HUD 스포너 칸 표시 순서 — 표시 위치 -> 스포너 인덱스(둥지 번호 - 1). 고른 순서(pickIndex)별 묶음, 같은 pickIndex 는 nestMap 행 순서. 행이 비었거나 둥지 번호가 범위 밖·중복이면 null(기본 순서).
        public static int[] DisplayOrder(IReadOnlyList<RunConfig_NestRow> nestMap)
        {
            if (nestMap == null || nestMap.Count == 0)
                return null;
            List<int> rows = new List<int>();
            bool[] seen = new bool[nestMap.Count];
            for (int i = 0; i < nestMap.Count; ++i)
            {
                RunConfig_NestRow row = nestMap[i];
                if (row == null || row.slot < 1 || row.slot > nestMap.Count || seen[row.slot - 1])
                    return null;
                seen[row.slot - 1] = true;
                rows.Add(i);
            }
            //# 삽입 정렬(안정) — pickIndex 오름차순, 같으면 원래 행 순서.
            for (int i = 1; i < rows.Count; ++i)
            {
                int key = rows[i];
                int j = i - 1;
                while (j >= 0 && nestMap[rows[j]].pickIndex > nestMap[key].pickIndex)
                {
                    rows[j + 1] = rows[j];
                    --j;
                }
                rows[j + 1] = key;
            }
            int[] order = new int[rows.Count];
            for (int i = 0; i < order.Length; ++i)
            {
                order[i] = nestMap[rows[i]].slot - 1;
            }
            return order;
        }

        //# 사용자에게 보이는 둥지 번호(1~6, 읽기 순서) — 스포너 인덱스가 displayOrder 에서 놓인 위치 + 1. displayOrder 가 없거나 못 찾으면 인덱스 + 1.
        public static int DisplayNumber(int spawnerIndex, IReadOnlyList<int> displayOrder)
        {
            if (displayOrder != null)
            {
                for (int i = 0; i < displayOrder.Count; ++i)
                {
                    if (displayOrder[i] == spawnerIndex)
                        return i + 1;
                }
            }
            return spawnerIndex + 1;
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

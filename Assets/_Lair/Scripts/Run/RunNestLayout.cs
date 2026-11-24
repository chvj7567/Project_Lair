using System.Collections.Generic;
using Lair.Data;

namespace Lair.RunMode
{
    //# 런 둥지 배정 순수 함수 (run-start-formation-soul-slot §4). 미리보기와 전투 스포너가 같은 슬롯 공식을 쓴다. Unity 비의존.
    public static class RunNestLayout
    {
        //# 정렬 순번 k 의 j 번째 둥지(0 기반) — slot(k, j) = k + 1 + j x pickCount 의 0 기반 형태.
        public static int SlotIndex(int k, int j, int pickCount) => k + j * pickCount;

        //# 확정 배정 — selected 가 서로 다르고 모두 candidates(order 순 목록)에 있으며 개수가 정확히 pickCount 일 때만 성공, 아니면 null.
        //# 선택 순서는 결과에 영향이 없다(candidates 순서로 정규화).
        public static ERace?[] Assign(IReadOnlyList<ERace> selected, IReadOnlyList<ERace> candidates, int pickCount, int nestsPerRace)
        {
            if (selected == null || candidates == null || pickCount < 1 || nestsPerRace < 1 || selected.Count != pickCount)
                return null;
            HashSet<ERace> distinct = new HashSet<ERace>();
            foreach (ERace race in selected)
            {
                if (candidates.Contains(race) == false || distinct.Add(race) == false)
                    return null;
            }
            return Place(Sorted(distinct, candidates), pickCount, nestsPerRace);
        }

        //# 미리보기 — 3종 미만이어도 지금까지 고른 종을 같은 공식으로 놓고 나머지는 빈 둥지(null). 후보 밖·중복·초과는 무시한다.
        public static ERace?[] Preview(IReadOnlyList<ERace> selected, IReadOnlyList<ERace> candidates, int pickCount, int nestsPerRace)
        {
            HashSet<ERace> distinct = new HashSet<ERace>();
            if (selected != null && candidates != null)
            {
                foreach (ERace race in selected)
                {
                    if (distinct.Count < pickCount && candidates.Contains(race))
                    {
                        distinct.Add(race);
                    }
                }
            }
            return Place(Sorted(distinct, candidates), pickCount, nestsPerRace);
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

        private static List<ERace> Sorted(HashSet<ERace> chosen, IReadOnlyList<ERace> candidates)
        {
            List<ERace> sorted = new List<ERace>();
            if (candidates == null)
                return sorted;
            foreach (ERace race in candidates)
            {
                if (chosen.Contains(race))
                {
                    sorted.Add(race);
                }
            }
            return sorted;
        }

        private static ERace?[] Place(List<ERace> sorted, int pickCount, int nestsPerRace)
        {
            ERace?[] nests = new ERace?[pickCount * nestsPerRace];
            for (int k = 0; k < sorted.Count; ++k)
            {
                for (int j = 0; j < nestsPerRace; ++j)
                {
                    nests[SlotIndex(k, j, pickCount)] = sorted[k];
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

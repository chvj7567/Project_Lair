using System.Collections.Generic;
using Lair.Data;

namespace Lair.RunMode
{
    //# Run 모드 카드 후보 판정 (run-start-formation-soul-slot §5.3). Unity 비의존 순수 함수 — 챕터·탑·데일리는 호출하지 않는다.
    public static class RunCardRules
    {
        //# runSpecies = 이번 런 출전 6둥지의 몬스터(등급 몬스터여도 종족 단위로 비교). 두 표 모두 행이 없는 공용 카드는 항상 후보.
        //# 1) Card_Species any-of — anyOf 가 null 이면 행이 없는 것으로 본다(로더가 이 표 없이 Run 을 열지 않는다).
        //# 2) Card_SpeciesAll all-of — 행의 몬스터가 전부 출전 종이어야 후보.
        public static bool IsCandidate(ECardId card, IReadOnlyCollection<EMonster> runSpecies, FormationCardSpecies anyOf, RunDatabase run)
        {
            if (runSpecies == null)
                return false;
            if (anyOf != null && anyOf.IsAvailable(card, monster => IsDeployed(runSpecies, monster)) == false)
                return false;
            if (run != null && run.IsAllAvailable(card, monster => IsDeployed(runSpecies, monster)) == false)
                return false;
            return true;
        }

        private static bool IsDeployed(IReadOnlyCollection<EMonster> runSpecies, EMonster monster)
        {
            foreach (EMonster deployed in runSpecies)
            {
                if (MonsterGrades.SameSpecies(deployed, monster))
                    return true;
            }
            return false;
        }
    }
}

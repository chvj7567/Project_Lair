using System;
using System.Collections.Generic;
using Lair.Data;

namespace Lair.RunMode
{
    //# 런의 수치 규칙 (run-roguelike-build §4.6·§4.7·§6.2). Unity 비의존 순수 함수.
    public static class RunGrowth
    {
        //# 성장 등급 = 1 + 보유 카드 수가 넘긴 임계값 개수.
        public static int GradeOf(int speciesCardCount, int[] growthCardCounts)
        {
            int grade = MonsterGrades.MinGrade;
            foreach (int threshold in growthCardCounts)
            {
                if (speciesCardCount >= threshold)
                {
                    ++grade;
                }
            }
            return grade;
        }

        //# 합류 보정 (§5.4) — 영입으로 처음 합류하는 몬스터가 받는 보유 카드 수 = max(min, floor(출전 몬스터들의 보유 카드 수 합 / 출전 종류 수)). 출전 몬스터가 없으면 min.
        public static int JoinCards(IReadOnlyList<int> activeCardCounts, int min)
        {
            if (activeCardCounts == null || activeCardCounts.Count == 0)
                return min;
            int sum = 0;
            foreach (int count in activeCardCounts)
            {
                sum += count;
            }
            return Math.Max(min, sum / activeCardCounts.Count);
        }
    }

    //# 종류 보너스 배율 — 보너스가 없으면 둘 다 1.
    public readonly struct RunTeamBonus
    {
        public readonly float HpMul;
        public readonly float PowerMul;

        public RunTeamBonus(float hpMul, float powerMul)
        {
            HpMul = hpMul;
            PowerMul = powerMul;
        }
    }

    //# 종류 보너스 (run-roguelike-build §5.5) — 출전 몬스터 종류 수별 팀 HP·공격 배율. Unity 비의존 순수 함수.
    public static class RunSpeciesBonusRules
    {
        //# 그 종류 수의 행이 있으면 그 배율, 없으면(3종 이하 등) 1.
        public static RunTeamBonus Resolve(RunDatabase db, int activeRaceCount)
        {
            if (db != null)
            {
                foreach (RunSpeciesBonusRow row in db.SpeciesBonuses)
                {
                    if (row.speciesCount == activeRaceCount)
                        return new RunTeamBonus(row.hpMul, row.powerMul);
                }
            }
            return new RunTeamBonus(1f, 1f);
        }

        //# 상점 띠용 — 현재 종류 수보다 큰 가장 작은 보너스 행. 없으면 null.
        public static RunSpeciesBonusRow Next(RunDatabase db, int activeRaceCount)
        {
            if (db == null)
                return null;
            foreach (RunSpeciesBonusRow row in db.SpeciesBonuses)
            {
                if (row.speciesCount > activeRaceCount)
                    return row;
            }
            return null;
        }
    }

    //# 영웅 배율 — 반올림은 호출부가 StageProgress.RoundHeroStat 로 1회.
    public static class RunDifficulty
    {
        public static decimal HeroHpMul(RunConfigRow config, int stageLinear, bool isBoss)
        {
            decimal mul = (decimal)config.heroHpBase + (decimal)config.heroHpStep * (stageLinear - 1);
            return isBoss ? mul * (decimal)config.bossHpMul : mul;
        }

        public static decimal HeroPowerMul(RunConfigRow config, int stageLinear)
        {
            return (decimal)config.heroPowerBase + (decimal)config.heroPowerStep * (stageLinear - 1);
        }
    }

    //# 영혼 등급이 강화 카드 수치에 주는 배율: 1 + (value - 1) x effectMul.
    public static class RunCardScale
    {
        public static float Apply(float value, float effectMul) => SoulGradeRules.ScaleParam(ECardGradeScaleMode.Delta, value, effectMul);
    }
}

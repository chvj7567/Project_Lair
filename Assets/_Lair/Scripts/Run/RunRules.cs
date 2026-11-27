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

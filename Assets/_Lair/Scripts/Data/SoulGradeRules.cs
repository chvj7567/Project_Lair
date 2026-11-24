using System.Collections.Generic;

namespace Lair.Data
{
    //# 영혼 등급 순수 규칙 (run-start-formation-soul-slot §7) — 가중 추첨과 카드 수치 배율. Unity 비의존.
    public static class SoulGradeRules
    {
        //# Delta: 1 + (v - 1) x mul (배율형 값) / Linear: v x mul (양 자체가 수치인 값).
        public static float ScaleParam(ECardGradeScaleMode mode, float value, float effectMul)
        {
            return mode == ECardGradeScaleMode.Delta ? 1f + (value - 1f) * effectMul : value * effectMul;
        }

        //# 0~99 정수 하나를 누적 weight 구간에 대어 등급을 정한다. 범위 밖 입력은 0~(합-1)로 클램프.
        public static int Roll(RunDatabase db, int percent)
        {
            int total = 0;
            foreach (SoulGradeRow row in db.Grades)
            {
                total += row.weight;
            }
            int target = percent < 0 ? 0 : (percent >= total ? total - 1 : percent);
            int cumulative = 0;
            int last = db.MinGrade;
            foreach (SoulGradeRow row in db.Grades)
            {
                cumulative += row.weight;
                last = row.grade;
                if (target < cumulative)
                    return row.grade;
            }
            return last;
        }

        //# 카드 수치 묶음에 등급 배율을 적용한 "새" 묶음 — 원본(DB 공유 객체)은 절대 바꾸지 않는다. 대상 행이 없거나 중립 등급이면 원본 그대로.
        public static CardParams ScaleParams(ECardId card, CardParams original, int grade, RunDatabase db)
        {
            if (original == null || db == null || db.IsScalable(card) == false)
                return original;
            float effectMul = db.EffectMulOf(grade);
            Dictionary<string, float> scaled = new Dictionary<string, float>();
            foreach (KeyValuePair<string, float> pair in original.Values)
            {
                scaled[pair.Key] = pair.Value;
            }
            foreach (KeyValuePair<string, ECardGradeScaleMode> scale in db.ScalesOf(card))
            {
                if (scaled.TryGetValue(scale.Key, out float value))
                {
                    scaled[scale.Key] = ScaleParam(scale.Value, value, effectMul);
                }
            }
            return new CardParams(scaled);
        }
    }
}

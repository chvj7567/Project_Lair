using System;
using System.Globalization;

namespace Lair.Data
{
    //# 유물 효과 설명문 조립 (relics §7.2, relic-rework §7.4) — descKey 문구의 {0}/{1}/{2} 에 고정값을 채운다. Unity 비의존 순수 함수.
    //# 문구 인자는 "주 효과(첫 효과)" 기준이다(KingsCrownShard 는 HP·공격력이 같은 값이라 하나로 충분).
    public static class RelicText
    {
        //# 설명문. 문구가 없거나 포맷 인자가 안 맞으면 원문을 그대로 반환.
        public static string Describe(RelicData data, Func<int, string> text)
        {
            if (data == null || text == null || data.Effects.Count == 0)
                return string.Empty;
            string format = text(data.DescKey);
            if (string.IsNullOrEmpty(format))
                return string.Empty;
            object[] args = BuildArgs(data.Effects[0]);
            try
            {
                return string.Format(format, args);
            }
            catch (FormatException)
            {
                return format;
            }
        }

        //# 효과 종류별 문구 인자 — 퍼센트류는 절댓값 x 100, 정수류는 정수 문자열.
        public static object[] BuildArgs(RelicEffectData effect)
        {
            switch (effect.Kind)
            {
                case ERelicEffectKind.MonsterStat:
                case ERelicEffectKind.SpawnerPeriod:
                case ERelicEffectKind.HeroAttackDown:
                case ERelicEffectKind.SoulBonus:
                case ERelicEffectKind.XpBonus:
                case ERelicEffectKind.LoseSoulBonus:
                    return new object[] { Number(Math.Abs(effect.Get("amount")) * 100f) };
                case ERelicEffectKind.HeroBurn:
                    return new object[] { Number(effect.Get("hpRatioPerSec") * 100f) };
                case ERelicEffectKind.OpeningBuff:
                    return new object[] { Number(effect.Get("durationSec")), Number(effect.Get("amount") * 100f) };
                case ERelicEffectKind.LostHpEmpower:
                {
                    float perStep = effect.Get("amountPerStep") * 100f;
                    int steps = (int)Math.Round(1f / effect.Get("stepFraction"));
                    return new object[] { Number(effect.Get("stepFraction") * 100f), Number(perStep), Number(perStep * steps) };
                }
                case ERelicEffectKind.HeroLightning:
                    return new object[] { Number(effect.Get("intervalSec")), Number(effect.Get("hpRatio") * 100f) };
                case ERelicEffectKind.BattleSpeed:
                    return new object[] { Number(effect.Get("speedScale")) };
                case ERelicEffectKind.SpawnPrelude:
                    return new object[] { Number(effect.Get("advanceSec")) };
                default:
                    return Array.Empty<object>();
            }
        }

        //# 소수 셋째 자리까지(불필요한 0 제거) — 0.056 / 8.4 / 52.5 / 3 형태. 부동소수 잔여 오차는 반올림으로 제거.
        public static string Number(float value)
        {
            return Math.Round((double)value, 3).ToString("0.###", CultureInfo.InvariantCulture);
        }
    }
}

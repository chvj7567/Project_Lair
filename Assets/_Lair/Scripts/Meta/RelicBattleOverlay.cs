using System;
using System.Collections.Generic;
using Lair.Data;

namespace Lair.Meta
{
    //# 전투 중 변하는 유물 몬스터 효과의 현재 배율 (relic-rework §4) — 개전 버프(시한)와 잃은 HP 비례 강화(상시).
    //# BattleController 가 Tick/SetHeroHp 로 갱신하고 MonsterBuffService 가 PowerMul/SpeedMul 을 매 tick 곱한다. Unity 비의존.
    public class RelicBattleOverlay
    {
        private readonly List<RelicBattleBonus.OpeningBuffSpec> _openings;
        private readonly float[] _openingRemain;
        private readonly List<RelicBattleBonus.LostHpEmpowerSpec> _empowers;
        private readonly int[] _empowerSteps;

        public float PowerMul { get; private set; } = 1f;
        public float SpeedMul { get; private set; } = 1f;

        public RelicBattleOverlay(RelicBattleBonus bonus)
        {
            _openings = bonus != null ? bonus.OpeningBuffs : new List<RelicBattleBonus.OpeningBuffSpec>();
            _empowers = bonus != null ? bonus.LostHpEmpowers : new List<RelicBattleBonus.LostHpEmpowerSpec>();
            _openingRemain = new float[_openings.Count];
            for (int i = 0; i < _openings.Count; ++i)
            {
                _openingRemain[i] = _openings[i].DurationSec;
            }
            _empowerSteps = new int[_empowers.Count];
            Recompute();
        }

        //# 적용할 효과가 하나라도 있는가 — 없으면 호출부가 오버레이를 만들지 않아도 된다.
        public bool HasEffects => _openings.Count > 0 || _empowers.Count > 0;

        //# 게임 시간 dt(초) 경과 — 정지 중(dt 0)에는 변하지 않는다.
        public void Tick(float dt)
        {
            if (dt <= 0f || _openings.Count == 0)
                return;
            for (int i = 0; i < _openingRemain.Length; ++i)
            {
                _openingRemain[i] = Math.Max(0f, _openingRemain[i] - dt);
            }
            Recompute();
        }

        //# 영웅 HP 변화 — 양방향(회복하면 단계가 내려간다). 최대 HP 가 바뀌어도 같은 정수식으로 다시 계산한다.
        public void SetHeroHp(int current, int max)
        {
            if (_empowers.Count == 0)
                return;
            for (int i = 0; i < _empowers.Count; ++i)
            {
                _empowerSteps[i] = StepsOf(current, max, _empowers[i].StepFraction);
            }
            Recompute();
        }

        //# 잃은 HP 단계 = clamp((max-cur) x totalSteps / max 의 정수 몫, 0, totalSteps), totalSteps = round(1/stepFraction). 정수 연산이라 경계 오차가 없다.
        public static int StepsOf(int current, int max, float stepFraction)
        {
            if (max <= 0 || stepFraction > 0f == false)
                return 0;
            int totalSteps = (int)Math.Round(1f / stepFraction);
            long lost = Math.Max(0, Math.Min(max, max - current));
            return (int)Math.Max(0L, Math.Min(totalSteps, lost * totalSteps / max));
        }

        private void Recompute()
        {
            float power = 1f;
            float speed = 1f;
            for (int i = 0; i < _openings.Count; ++i)
            {
                if (_openingRemain[i] <= 0f)
                    continue;
                Multiply(ref power, ref speed, _openings[i].Stat, 1f + _openings[i].Amount);
            }
            for (int i = 0; i < _empowers.Count; ++i)
            {
                Multiply(ref power, ref speed, _empowers[i].Stat, 1f + _empowers[i].AmountPerStep * _empowerSteps[i]);
            }
            PowerMul = power;
            SpeedMul = speed;
        }

        private static void Multiply(ref float power, ref float speed, EMonsterStatKind stat, float mul)
        {
            if (stat == EMonsterStatKind.Power)
            {
                power *= mul;
            }
            else if (stat == EMonsterStatKind.MoveSpeed)
            {
                speed *= mul;
            }
        }
    }
}

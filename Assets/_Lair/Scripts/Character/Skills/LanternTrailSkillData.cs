using System.Collections.Generic;
using ChvjUnityInfra;
using Lair.Data;
using UnityEngine;

namespace Lair.Character
{
    public sealed class LanternTrailSkillData : HeroSkillData
    {
        public int DamagePerTick { get; }
        public int TickCount { get; }
        public float TickIntervalSec { get; }
        public float Cooldown { get; }
        public float TriggerRadius { get; }
        public float LeapDistance { get; }
        public float LeapDurationSec { get; }
        public float LineHalfWidth { get; }

        public LanternTrailSkillData(string displayName, HeroSkillParams p) : base(displayName)
        {
            DamagePerTick = p.GetInt("damagePerTick");
            TickCount = p.GetInt("tickCount");
            TickIntervalSec = p.Get("tickIntervalSec");
            Cooldown = p.Get("cooldown");
            TriggerRadius = p.Get("triggerRadius");
            LeapDistance = p.Get("leapDistance");
            LeapDurationSec = p.Get("leapDurationSec");
            LineHalfWidth = p.Get("lineHalfWidth");
        }

        public override int CastPriority => 10;
        public override IHeroSkillRuntime CreateRuntime() => new LanternTrailRuntime(this);
    }

    public sealed class LanternTrailRuntime : IHeroSkillRuntime
    {
        private readonly LanternTrailSkillData _data;
        private readonly List<CHPoolable> _lights = new();
        private float _cooldownRemain;
        private bool _retreating;
        private float _tickRemain;
        private int _ticksLeft;
        private Vector3 _start;
        private Vector3 _end;

        public LanternTrailRuntime(LanternTrailSkillData data)
        {
            _data = data;
            _cooldownRemain = data.Cooldown;
        }

        public void Tick(IHeroSkillContext ctx, float dt)
        {
            if (dt <= 0f || ctx is not ILanternkeeperSkillContext lantern)
                return;

            _cooldownRemain -= dt;
            if (_retreating)
            {
                if (lantern.IsHeroLeaping)
                    return;
                _retreating = false;
                _end = lantern.HeroPosition;
                _tickRemain = _data.TickIntervalSec;
                _ticksLeft = _data.TickCount;
                LanternSkillFx.ShowPath(_lights, _start, _end, _data.LineHalfWidth);
                return;
            }

            TickTrail(lantern, dt);
            if (_ticksLeft > 0 || _cooldownRemain > 0f || lantern.IsHeroActive == false || lantern.IsHeroLeaping ||
                lantern.TryFindNearestLanternTarget(_data.TriggerRadius, out ISkillTarget target) == false)
                return;

            _start = lantern.HeroPosition;
            Vector3 away = EvadeRuntime.ComputeLeapDirection(_start, target.Position);
            Vector3 destination = lantern.ClampToArena(_start + away * _data.LeapDistance);
            _cooldownRemain = _data.Cooldown;
            _retreating = true;
            lantern.BeginLeap(destination, _data.LeapDurationSec);
        }

        private void TickTrail(ILanternkeeperSkillContext lantern, float dt)
        {
            _tickRemain -= dt;
            while (_ticksLeft > 0 && _tickRemain <= 0f)
            {
                lantern.DamageMonstersInCapsule(_start, _end, _data.LineHalfWidth, _data.DamagePerTick);
                LanternSkillFx.BurnPath(_start, _end, _data.LineHalfWidth);
                _ticksLeft--;
                _tickRemain += _data.TickIntervalSec;
                if (_ticksLeft == 0)
                {
                    LanternSkillFx.ReleasePath(_lights);
                }
            }
        }

        public void OnDeactivate()
        {
            _retreating = false;
            _ticksLeft = 0;
            LanternSkillFx.ReleasePath(_lights);
        }
    }
}

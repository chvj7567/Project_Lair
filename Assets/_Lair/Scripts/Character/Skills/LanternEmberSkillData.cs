using ChvjUnityInfra;
using Lair.Data;
using UnityEngine;

namespace Lair.Character
{
    public sealed class LanternEmberSkillData : HeroSkillData
    {
        public int Damage { get; }
        public int DamagePerTick { get; }
        public int TickCount { get; }
        public float TickIntervalSec { get; }
        public float Radius { get; }
        public float Cooldown { get; }
        public float TargetSearchRadius { get; }
        public float TravelSec { get; }

        public LanternEmberSkillData(string displayName, HeroSkillParams p) : base(displayName)
        {
            Damage = p.GetInt("damage");
            DamagePerTick = p.GetInt("damagePerTick");
            TickCount = p.GetInt("tickCount");
            TickIntervalSec = p.Get("tickIntervalSec");
            Radius = p.Get("radius");
            Cooldown = p.Get("cooldown");
            TargetSearchRadius = p.Get("targetSearchRadius");
            TravelSec = p.Get("travelSec");
        }

        public override IHeroSkillRuntime CreateRuntime() => new LanternEmberRuntime(this);
    }

    public sealed class LanternEmberRuntime : IHeroSkillRuntime
    {
        private readonly LanternEmberSkillData _data;
        private Vector3 _ground;
        private float _cooldownRemain;
        private float _flightRemain;
        private float _tickRemain;
        private int _ticksLeft;
        private ISkillTarget _target;
        private Vector3 _throwOrigin;
        private CHPoolable _projectile;

        public LanternEmberRuntime(LanternEmberSkillData data)
        {
            _data = data;
            _cooldownRemain = data.Cooldown;
        }

        public void Tick(IHeroSkillContext ctx, float dt)
        {
            if (dt <= 0f || ctx is not ILanternkeeperSkillContext lantern)
                return;

            _cooldownRemain -= dt;
            if (_target != null)
            {
                _flightRemain -= dt;
                if (_flightRemain > 0f)
                {
                    UpdateProjectile();
                    return;
                }

                Arrive(lantern);
                TickGround(lantern, -_flightRemain);
                return;
            }

            TickGround(lantern, dt);
            if (_ticksLeft > 0 || _cooldownRemain > 0f || lantern.IsHeroActive == false ||
                lantern.TryFindNearestLanternTarget(_data.TargetSearchRadius, out _target) == false)
                return;

            _ground = _target.Position;
            _throwOrigin = lantern.HeroPosition + Vector3.up * 0.8f;
            _cooldownRemain = _data.Cooldown;
            _flightRemain = _data.TravelSec;
            _projectile = LanternSkillFx.NewLight(_throwOrigin, 0.35f);
        }

        private void UpdateProjectile()
        {
            if (_projectile == null)
                return;
            float progress = 1f - _flightRemain / _data.TravelSec;
            _projectile.transform.position = Vector3.Lerp(_throwOrigin, _ground, progress) +
                Vector3.up * (1.2f * progress * (1f - progress));
        }

        private void Arrive(ILanternkeeperSkillContext lantern)
        {
            if (_target.IsAlive && SkillGeometry.InSphere(_target.Position, _ground, _data.Radius))
            {
                lantern.DamageMonster(_target.Health, _data.Damage);
            }
            ReleaseProjectile();
            _target = null;
            _ticksLeft = _data.TickCount;
            _tickRemain = _data.TickIntervalSec;
            LanternSkillFx.Burn(_ground, _data.Radius);
        }

        private void TickGround(ILanternkeeperSkillContext lantern, float dt)
        {
            _tickRemain -= dt;
            while (_ticksLeft > 0 && _tickRemain <= 0f)
            {
                lantern.DamageMonstersInCapsule(_ground, _ground, _data.Radius, _data.DamagePerTick);
                LanternSkillFx.Burn(_ground, _data.Radius);
                _ticksLeft--;
                _tickRemain += _data.TickIntervalSec;
            }
        }

        public void OnDeactivate()
        {
            _target = null;
            _ticksLeft = 0;
            ReleaseProjectile();
        }

        private void ReleaseProjectile()
        {
            LanternSkillFx.Release(_projectile);
            _projectile = null;
        }
    }
}

using System.Collections.Generic;
using ChvjUnityInfra;
using Lair.Data;
using UnityEngine;

namespace Lair.Character
{
    public sealed class GuidingLanternsSkillData : HeroSkillData
    {
        public int Damage { get; }
        public float Cooldown { get; }
        public float TargetSearchRadius { get; }
        public float NearDistance { get; }
        public float FarDistance { get; }
        public float LineHalfWidth { get; }
        public float WarningSec { get; }

        public GuidingLanternsSkillData(string displayName, HeroSkillParams p) : base(displayName)
        {
            Damage = p.GetInt("damage");
            Cooldown = p.Get("cooldown");
            TargetSearchRadius = p.Get("targetSearchRadius");
            NearDistance = p.Get("nearDistance");
            FarDistance = p.Get("farDistance");
            LineHalfWidth = p.Get("lineHalfWidth");
            WarningSec = p.Get("warningSec");
        }

        public override IHeroSkillRuntime CreateRuntime() => new GuidingLanternsRuntime(this);
    }

    public sealed class GuidingLanternsRuntime : IHeroSkillRuntime
    {
        private readonly GuidingLanternsSkillData _data;
        private readonly List<CHPoolable> _lights = new();
        private float _cooldownRemain;
        private float _warningRemain;
        private bool _warning;
        private Vector3 _start;
        private Vector3 _end;

        public GuidingLanternsRuntime(GuidingLanternsSkillData data)
        {
            _data = data;
            _cooldownRemain = data.Cooldown;
        }

        public void Tick(IHeroSkillContext ctx, float dt)
        {
            if (dt <= 0f || ctx is not ILanternkeeperSkillContext lantern)
                return;

            _cooldownRemain -= dt;
            if (_warning)
            {
                _warningRemain -= dt;
                if (_warningRemain > 0f)
                    return;
                OnDeactivate();
                lantern.DamageMonstersInCapsule(_start, _end, _data.LineHalfWidth, _data.Damage);
                LanternSkillFx.BurnPath(_start, _end, _data.LineHalfWidth);
                return;
            }

            if (_cooldownRemain > 0f || lantern.IsHeroActive == false || lantern.IsHeroLeaping ||
                lantern.TryFindNearestLanternTarget(_data.TargetSearchRadius, out ISkillTarget target) == false)
                return;

            Vector3 origin = lantern.HeroPosition;
            Vector3 direction = target.Position - origin;
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f)
                return;
            direction.Normalize();

            _start = lantern.ClampToArena(origin + direction * _data.NearDistance);
            _end = lantern.ClampToArena(origin + direction * _data.FarDistance);
            _warningRemain = _data.WarningSec;
            _warning = true;
            _cooldownRemain = _data.Cooldown;
            LanternSkillFx.ShowPath(_lights, _start, _end, _data.LineHalfWidth);
        }

        public void OnDeactivate()
        {
            _warning = false;
            LanternSkillFx.ReleasePath(_lights);
        }
    }
}

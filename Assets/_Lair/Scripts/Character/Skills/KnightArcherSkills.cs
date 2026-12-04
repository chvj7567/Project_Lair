using System.Collections.Generic;
using ChvjUnityInfra;
using Lair.Data;
using UnityEngine;

namespace Lair.Character
{
    //# ===== 1장 종지기 =====

    //# 종 후려치기 — 최근접 방향 부채꼴 1회.
    public sealed class BellSmashRuntime : CombatSkillRuntime
    {
        public BellSmashRuntime(HeroSkillParams p) : base(p) { }

        protected override bool TryCast()
        {
            ISkillTarget target = Nearest(P.Get("range"));
            if (target == null)
                return false;
            Vector3 direction = DirectionTo(target.Position);
            HeroSkillFx.PlaySound(EAudio.P1Skill);
            SkillFx.Cone(EVisual.SkillBellSmashFx, Ctx.HeroPosition, direction, P.Get("range"));
            Ctx.DamageMonstersInCone(direction, P.Get("range"), P.Get("halfAngleDeg"), P.GetInt("damage"), P.Get("knockback"));
            return true;
        }
    }

    //# 귀울림 — 원형 피해 후 표식(재적중 시 갱신).
    public sealed class EarRingingRuntime : CombatSkillRuntime
    {
        public EarRingingRuntime(HeroSkillParams p) : base(p) { }

        protected override void Persist(float dt) => Ctx.Board.EarMarks.Tick(dt);

        protected override bool TryCast()
        {
            if (Within(P.Get("radius")) < P.GetInt("triggerMonsterCount"))
                return false;
            HeroSkillFx.PlaySound(EAudio.P2Skill);
            SkillFx.Burst(EVisual.SkillEarRingingFx, Ctx.HeroPosition, P.Get("radius"));
            foreach (ISkillTarget target in Targets)
            {
                Ctx.Damage(target, P.GetInt("damage"));
                if (target.IsAlive)
                {
                    Ctx.Board.EarMarks.Set(target, P.Get("markSec"));
                }
            }
            return true;
        }

        public override void OnDeactivate() => Ctx?.Board.EarMarks.Clear();
    }

    //# 대종 울림 — 제자리 예고 후 원형 1회. 표식 대상은 배수 피해 + 기절, 표식 소모.
    public sealed class GreatTollRuntime : CombatSkillRuntime
    {
        private CHPoolable _warning;
        private float _chargeRemain;
        private bool _casting;

        public GreatTollRuntime(HeroSkillParams p) : base(p) { }

        protected override bool Busy => _casting;

        protected override bool TryCast()
        {
            if (Ctx.IsHeroLeaping || Within(P.Get("radius")) == 0)
                return false;
            HeroSkillFx.PlaySound(EAudio.P3Skill);
            _casting = true;
            _chargeRemain = P.Get("chargeSec");
            Root(_chargeRemain);
            _warning = SkillFx.Circle(Ctx.HeroPosition, P.Get("radius"));
            return true;
        }

        protected override void Progress(float dt)
        {
            _chargeRemain -= dt;
            if (_chargeRemain > 0f)
                return;

            End();
            SkillFx.Burst(EVisual.SkillGreatTollFx, Ctx.HeroPosition, P.Get("radius"));
            Within(P.Get("radius"));
            SkillMarks marks = Ctx.Board.EarMarks;
            foreach (ISkillTarget target in Targets)
            {
                if (marks.Has(target) == false)
                {
                    Ctx.Damage(target, P.GetInt("damage"));
                    continue;
                }
                marks.Remove(target);
                Ctx.Damage(target, Mathf.RoundToInt(P.Get("damage") * P.Get("markedMul")));
                Ctx.Stun(target, P.Get("stunSec"));
            }
        }

        private void End()
        {
            _casting = false;
            SkillFx.Release(_warning);
            _warning = null;
        }

        public override void OnDeactivate() => End();
    }

    //# ===== 2장 묘등지기 =====

    //# 지대를 남기는 스킬 공통 — 자기 지대의 틱을 진행하고 해제 때 걷는다.
    public abstract class ZoneSkillRuntime : CombatSkillRuntime
    {
        private readonly EVisual _zoneFx;

        protected ZoneSkillRuntime(HeroSkillParams p, EVisual zoneFx) : base(p)
        {
            _zoneFx = zoneFx;
        }

        protected override void Persist(float dt) => Ctx.Board.TickZones(this, Ctx, dt);

        protected HeroSkillZone AddZone(Vector3 start, Vector3 end, float radius, float tickInterval, int tickDamage)
        {
            float duration = P.Get("durationSec");
            HeroSkillZone zone = new HeroSkillZone
            {
                Owner = this,
                Start = start,
                End = end,
                Radius = radius,
                Remain = duration,
                TickInterval = tickInterval,
                TickRemain = tickInterval,
                TicksLeft = tickInterval > 0f ? Mathf.FloorToInt(duration / tickInterval + 0.001f) : 0,
                TickDamage = tickDamage,
            };
            SkillFx.Zone(zone.Fx, _zoneFx, start, end, radius);
            Ctx.Board.Zones.Add(zone);
            return zone;
        }

        public override void OnDeactivate() => Ctx?.Board.RemoveZones(this);
    }

    //# 불씨 던지기 — 최근접 몬스터의 현재 위치에 고정 착탄해 불길을 남긴다.
    public sealed class LanternEmberRuntime : ZoneSkillRuntime
    {
        private ISkillTarget _target;
        private CHPoolable _projectile;
        private Vector3 _origin;
        private Vector3 _ground;
        private float _flightRemain;

        public LanternEmberRuntime(HeroSkillParams p) : base(p, EVisual.SkillZoneFireFx) { }

        protected override bool Busy => _target != null;

        protected override bool TryCast()
        {
            _target = Nearest(P.Get("targetSearchRadius"), false);
            if (_target == null)
                return false;
            _origin = Ctx.HeroPosition + Vector3.up * 0.8f;
            _ground = _target.Position;
            _flightRemain = P.Get("travelSec");
            _projectile = SkillFx.Loop(EVisual.SkillEmberFx, _origin, Vector3.one, Quaternion.identity);
            return true;
        }

        protected override void Progress(float dt)
        {
            _flightRemain -= dt;
            if (_flightRemain > 0f)
            {
                if (_projectile != null)
                {
                    float progress = 1f - _flightRemain / P.Get("travelSec");
                    _projectile.transform.position = Vector3.Lerp(_origin, _ground, progress) +
                        Vector3.up * (1.2f * progress * (1f - progress));
                }
                return;
            }

            float radius = P.Get("radius");
            if (_target.IsAlive && SkillGeometry.InSphere(_target.Position, _ground, radius))
            {
                Ctx.Damage(_target, P.GetInt("damage"));
            }
            ReleaseProjectile();
            SkillFx.Burst(EVisual.SkillLanternEmberFx, _ground, radius);
            AddZone(_ground, _ground, radius, P.Get("tickIntervalSec"), P.GetInt("damagePerTick"));
        }

        private void ReleaseProjectile()
        {
            SkillFx.Release(_projectile);
            _projectile = null;
            _target = null;
        }

        public override void OnDeactivate()
        {
            base.OnDeactivate();
            ReleaseProjectile();
        }
    }

    //# 물러서는 등불 — 후퇴한 실제 이동 선분에 불길.
    public sealed class LanternTrailRuntime : ZoneSkillRuntime
    {
        private bool _retreating;
        private Vector3 _start;

        public LanternTrailRuntime(HeroSkillParams p) : base(p, EVisual.SkillZoneFireFx) { }

        protected override bool Busy => _retreating;

        protected override bool TryCast()
        {
            if (Ctx.IsHeroLeaping)
                return false;
            ISkillTarget threat = Nearest(P.Get("triggerRadius"), false);
            if (threat == null)
                return false;
            _start = Ctx.HeroPosition;
            _retreating = true;
            Ctx.Board.LandingPending = true;
            SkillFx.Burst(EVisual.SkillLanternTrailFx, _start, P.Get("lineHalfWidth"));
            Ctx.BeginLeap(SkillGeometry.LeapDestination(_start, threat.Position, P.Get("leapDistance"), Ctx.ClampToArena), P.Get("leapDurationSec"));
            return true;
        }

        protected override void Progress(float dt)
        {
            if (Ctx.IsHeroLeaping)
                return;
            _retreating = false;
            Ctx.Board.LandingPending = false;
            AddZone(_start, Ctx.HeroPosition, P.Get("lineHalfWidth"), P.Get("tickIntervalSec"), P.GetInt("damagePerTick"));
        }

        public override void OnDeactivate()
        {
            base.OnDeactivate();
            if (_retreating)
            {
                Ctx.Board.LandingPending = false;
            }
            _retreating = false;
        }
    }
}

using System.Collections.Generic;
using ChvjUnityInfra;
using Lair.Data;
using UnityEngine;

namespace Lair.Character
{
    //# ===== 3장 균열 봉합사 =====

    //# 바늘 던지기 — 가장 먼 몬스터 피해 + 실 표식.
    public sealed class NeedleThrowRuntime : CombatSkillRuntime
    {
        public NeedleThrowRuntime(HeroSkillParams p) : base(p) { }

        protected override void Persist(float dt) => Ctx.Board.ThreadMarks.Tick(dt);

        protected override bool TryCast()
        {
            ISkillTarget target = Farthest(P.Get("targetSearchRadius"));
            if (target == null)
                return false;
            SkillFx.Stretch(EVisual.SkillNeedleThrowFx, Ctx.HeroPosition, DirectionTo(target.Position), 1f, Distance(target));
            Ctx.Damage(target, P.GetInt("damage"));
            if (target.IsAlive)
            {
                Ctx.Board.ThreadMarks.Set(target, P.Get("threadSec"));
            }
            return true;
        }

        public override void OnDeactivate() => Ctx?.Board.ThreadMarks.Clear();
    }

    //# 실 타기 — 살아 있는 실 대상 곁으로 이동. 실은 유지.
    public sealed class ThreadRideRuntime : CombatSkillRuntime
    {
        public ThreadRideRuntime(HeroSkillParams p) : base(p) { }

        protected override bool TryCast()
        {
            if (Ctx.IsHeroLeaping || Ctx.Board.ThreadMarks.TryGetLatest(out ISkillTarget target) == false)
                return false;
            Vector3 origin = Ctx.HeroPosition;
            Vector3 destination = Ctx.ClampToArena(SkillGeometry.Arrival(origin, target.Position, P.Get("arriveOffset")));
            SkillFx.Burst(EVisual.SkillThreadRideFx, origin, SkillFx.TargetRadius);
            Ctx.TeleportHero(destination);
            SkillFx.Burst(EVisual.SkillThreadRideFx, destination, SkillFx.TargetRadius);
            Ctx.GrantHeroInvulnerability(P.Get("invulnerableSec"));
            Ctx.Damage(target, P.GetInt("damage"));
            return true;
        }
    }

    //# 매듭 당기기 — 실 대상 우선 maxTargets 체를 예고 후 무게중심으로 당기고 1회 피해.
    public sealed class KnotPullRuntime : CombatSkillRuntime
    {
        private enum EStep { None, Warning, Pulling }

        private readonly List<ISkillTarget> _tied = new List<ISkillTarget>();
        private readonly List<CHPoolable> _warning = new List<CHPoolable>();
        private readonly SkillMotion _motion = new SkillMotion();
        private EStep _step;
        private float _warningRemain;

        public KnotPullRuntime(HeroSkillParams p) : base(p) { }

        protected override bool Busy => _step != EStep.None;

        protected override bool TryCast()
        {
            if (Within(P.Get("targetSearchRadius")) == 0)
                return false;
            SkillMarks marks = Ctx.Board.ThreadMarks;
            Targets.Sort((a, b) =>
            {
                int marked = marks.Has(b).CompareTo(marks.Has(a));
                return marked != 0 ? marked : Distance(a).CompareTo(Distance(b));
            });
            _tied.Clear();
            for (int i = 0; i < Targets.Count && i < P.GetInt("maxTargets"); ++i)
            {
                _tied.Add(Targets[i]);
            }
            Vector3 center = Centroid();
            foreach (ISkillTarget target in _tied)
            {
                SkillFx.Telegraph(_warning, target.Position, center, 0.2f);
            }
            _step = EStep.Warning;
            _warningRemain = P.Get("warningSec");
            return true;
        }

        protected override void Progress(float dt)
        {
            if (_step == EStep.Warning)
            {
                _warningRemain -= dt;
                if (_warningRemain > 0f)
                    return;
                SkillFx.Release(_warning);
                _tied.RemoveAll(t => t.IsAlive == false);
                Vector3 center = Centroid();
                SkillFx.Burst(EVisual.SkillKnotPullFx, center, SkillFx.TargetRadius);
                foreach (ISkillTarget target in _tied)
                {
                    _motion.Add(Ctx, target, center, P.Get("pullDurationSec"));
                }
                _step = EStep.Pulling;
                return;
            }

            _motion.Tick(Ctx, dt);
            if (_motion.Active)
                return;
            _step = EStep.None;
            foreach (ISkillTarget target in _tied)
            {
                Ctx.Damage(target, P.GetInt("damage"));
            }
        }

        private Vector3 Centroid()
        {
            Vector3 sum = Vector3.zero;
            foreach (ISkillTarget target in _tied)
            {
                sum += target.Position;
            }
            return _tied.Count > 0 ? sum / _tied.Count : Ctx.HeroPosition;
        }

        public override void OnDeactivate()
        {
            _step = EStep.None;
            SkillFx.Release(_warning);
            if (Ctx != null)
            {
                _motion.Finish(Ctx);
            }
        }
    }

    //# ===== 4장 석묘 운반인 =====

    //# 석관 쓸기 — 부채꼴 피해 후 좌우 바깥으로 밀침.
    public sealed class CoffinSweepRuntime : CombatSkillRuntime
    {
        public CoffinSweepRuntime(HeroSkillParams p) : base(p) { }

        protected override bool TryCast()
        {
            ISkillTarget nearest = Nearest(P.Get("range"));
            if (nearest == null)
                return false;
            Vector3 origin = Ctx.HeroPosition;
            Vector3 forward = DirectionTo(nearest.Position);
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            SkillFx.Cone(EVisual.SkillCoffinSweepFx, origin, forward, P.Get("range"));
            foreach (ISkillTarget target in Targets)
            {
                if (SkillGeometry.InCone(target.Position, origin, forward, P.Get("range"), P.Get("halfAngleDeg")) == false)
                    continue;
                float side = Vector3.Dot(target.Position - origin, right) >= 0f ? 1f : -1f;
                Ctx.Damage(target, P.GetInt("damage"));
                Ctx.Push(target, right * (side * P.Get("knockback")));
            }
            return true;
        }
    }

    //# 석관 낙하 — 밀집 지점으로 도약, 착지 피해·밀침 후 정지.
    public sealed class CoffinDropRuntime : CombatSkillRuntime
    {
        private CHPoolable _warning;
        private bool _leaping;

        public CoffinDropRuntime(HeroSkillParams p) : base(p) { }

        protected override bool Busy => _leaping;

        protected override bool TryCast()
        {
            if (Ctx.IsHeroLeaping)
                return false;
            Within(P.Get("targetSearchRadius"));
            if (SkillGeometry.TryDensePoint(Targets, Ctx.HeroPosition, P.Get("radius"), null, out Vector3 point) == false)
                return false;
            Vector3 destination = Ctx.ClampToArena(point);
            _warning = SkillFx.Circle(destination, P.Get("radius"));
            _leaping = true;
            Ctx.Board.LandingPending = true;
            Ctx.BeginLeap(destination, P.Get("leapDurationSec"));
            return true;
        }

        protected override void Progress(float dt)
        {
            if (Ctx.IsHeroLeaping)
                return;
            End();
            SkillFx.Burst(EVisual.SkillCoffinDropFx, Ctx.HeroPosition, P.Get("radius"));
            Ctx.DamageMonstersInRing(0f, P.Get("radius"), P.GetInt("damage"), P.Get("knockback"));
            Root(P.Get("recoverySec"));
        }

        private void End()
        {
            if (_leaping)
            {
                Ctx.Board.LandingPending = false;
            }
            _leaping = false;
            SkillFx.Release(_warning);
            _warning = null;
        }

        public override void OnDeactivate() => End();
    }

    //# 석관 방벽 — 제자리 버티기(받는 피해 감소) 후 원형 폭발.
    public sealed class CoffinBulwarkRuntime : CombatSkillRuntime
    {
        private CHPoolable _warning;
        private float _remain;
        private bool _guarding;

        public CoffinBulwarkRuntime(HeroSkillParams p) : base(p) { }

        protected override bool Busy => _guarding;

        protected override bool TryCast()
        {
            if (Ctx.IsHeroLeaping || Within(P.Get("radius")) < P.GetInt("triggerMonsterCount"))
                return false;
            _guarding = true;
            _remain = P.Get("durationSec");
            Root(_remain);
            Ctx.MultiplyHeroDamageTaken(P.Get("damageTakenMul"));
            _warning = SkillFx.Circle(Ctx.HeroPosition, P.Get("radius"));
            return true;
        }

        protected override void Progress(float dt)
        {
            _remain -= dt;
            if (_remain > 0f)
                return;
            End();
            SkillFx.Burst(EVisual.SkillCoffinBulwarkFx, Ctx.HeroPosition, P.Get("radius"));
            Ctx.DamageMonstersInRing(0f, P.Get("radius"), P.GetInt("damage"), P.Get("knockback"));
        }

        private void End()
        {
            if (_guarding == false)
                return;
            _guarding = false;
            Ctx.MultiplyHeroDamageTaken(1f / P.Get("damageTakenMul"));
            SkillFx.Release(_warning);
            _warning = null;
        }

        public override void OnDeactivate() => End();
    }

    //# ===== 5장 유리 연금술사 =====

    //# 부식 병 — 밀집 지점에 지속 피해 웅덩이.
    public sealed class CorrosiveFlaskRuntime : ZoneSkillRuntime
    {
        public CorrosiveFlaskRuntime(HeroSkillParams p) : base(p, EVisual.SkillZoneCorrosiveFx) { }

        protected override bool TryCast()
        {
            Within(P.Get("targetSearchRadius"));
            if (SkillGeometry.TryDensePoint(Targets, Ctx.HeroPosition, P.Get("radius"), null, out Vector3 point) == false)
                return false;
            SkillFx.Burst(EVisual.SkillCorrosiveFlaskFx, point, P.Get("radius"));
            AddZone(point, point, P.Get("radius"), P.Get("tickIntervalSec"), P.GetInt("damagePerTick"));
            return true;
        }
    }

    //# 응고 시약 — 밀집 지점에 감속 웅덩이.
    public sealed class CoagulantFlaskRuntime : ZoneSkillRuntime
    {
        private HeroSkillZone _zone;

        public CoagulantFlaskRuntime(HeroSkillParams p) : base(p, EVisual.SkillZoneCoagulantFx) { }

        protected override void Persist(float dt)
        {
            base.Persist(dt);
            if (_zone == null)
                return;
            //# 수명 만료 또는 연쇄 반응 폭발로 사라졌으면 감속 원복.
            if (Ctx.Board.Zones.Contains(_zone) == false)
            {
                _zone = null;
                Ctx.ClearMonsterSlowZone();
                return;
            }
            Ctx.ApplyMonsterSlowZone(_zone.Start, _zone.Radius, P.Get("monsterSpeedMul"));
        }

        protected override bool TryCast()
        {
            Within(P.Get("targetSearchRadius"));
            if (SkillGeometry.TryDensePoint(Targets, Ctx.HeroPosition, P.Get("radius"), null, out Vector3 point) == false)
                return false;
            SkillFx.Burst(EVisual.SkillCoagulantFlaskFx, point, P.Get("radius"));
            _zone = AddZone(point, point, P.Get("radius"), 0f, 0);
            return true;
        }

        public override void OnDeactivate()
        {
            base.OnDeactivate();
            _zone = null;
            Ctx?.ClearMonsterSlowZone();
        }
    }
}

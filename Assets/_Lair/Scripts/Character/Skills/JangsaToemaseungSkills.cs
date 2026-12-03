using System.Collections.Generic;
using ChvjUnityInfra;
using Lair.Data;
using UnityEngine;

namespace Lair.Character
{
    //# ===== 9장 장사 =====

    //# 밧줄 낚기 — 부채꼴 전원 피해 후 pullToDistance 까지 당김.
    public sealed class RopeHookRuntime : CombatSkillRuntime
    {
        private readonly SkillMotion _motion = new SkillMotion();

        public RopeHookRuntime(HeroSkillParams p) : base(p) { }

        protected override bool Busy => _motion.Active;

        protected override bool TryCast()
        {
            ISkillTarget nearest = Nearest(P.Get("range"));
            if (nearest == null)
                return false;
            Vector3 origin = Ctx.HeroPosition;
            Vector3 forward = DirectionTo(nearest.Position);
            SkillFx.Cone(origin, forward, P.Get("range"));
            foreach (ISkillTarget target in Targets)
            {
                if (SkillGeometry.InCone(target.Position, origin, forward, P.Get("range"), P.Get("halfAngleDeg")) == false)
                    continue;
                Ctx.Damage(target, P.GetInt("damage"));
                if (target.IsAlive)
                {
                    _motion.Pull(Ctx, target, origin, P.Get("pullToDistance"), P.Get("pullDurationSec"));
                }
            }
            return true;
        }

        protected override void Progress(float dt) => _motion.Tick(Ctx, dt);

        public override void OnDeactivate()
        {
            if (Ctx != null)
            {
                _motion.Finish(Ctx);
            }
        }
    }

    //# 메치기 — 최대 HP 최고 1체를 (자신을 뺀) 밀집 지점으로 던지고, 착지 원 안 전원과 던진 대상에게 피해.
    public sealed class ThrowRuntime : CombatSkillRuntime
    {
        private const float ArcHeight = 1.6f;

        private readonly SkillMotion _motion = new SkillMotion();
        private ISkillTarget _thrown;
        private Vector3 _landing;
        private CHPoolable _warning;

        public ThrowRuntime(HeroSkillParams p) : base(p) { }

        protected override bool Busy => _thrown != null;

        protected override bool TryCast()
        {
            ISkillTarget grabbed = Best(P.Get("grabRadius"), MaxHpOf);
            if (grabbed == null)
                return false;
            Within(P.Get("targetSearchRadius"));
            if (SkillGeometry.TryDensePoint(Targets, Ctx.HeroPosition, P.Get("radius"), grabbed, out Vector3 point) == false)
                return false;
            _thrown = grabbed;
            //# 몬스터가 공중에 있는 동안 당김이 끼어들면 뜬 높이를 물려받는다.
            Ctx.Board.LandingPending = true;
            _motion.Add(Ctx, grabbed, point, P.Get("throwDurationSec"), ArcHeight);
            _landing = Ctx.ResolveMoveDestination(grabbed, new Vector3(point.x, grabbed.Position.y, point.z));
            Ctx.Stun(grabbed, P.Get("throwDurationSec"));
            _warning = SkillFx.Circle(_landing, P.Get("radius"));
            return true;
        }

        //# 공중에 뜬 몬스터는 영웅이 시간 정지여도 내려온다. 착지 피해는 영웅이 풀린 뒤.
        protected override void Persist(float dt) => _motion.Tick(Ctx, dt);

        protected override void Progress(float dt)
        {
            if (_motion.Active)
                return;
            ISkillTarget thrown = _thrown;
            End();
            SkillFx.Burst(_landing, P.Get("radius"));
            Ctx.CollectTargets(Targets, true);
            foreach (ISkillTarget target in Targets)
            {
                if (target.Equals(thrown) == false && SkillGeometry.InSphere(target.Position, _landing, P.Get("radius")))
                {
                    Ctx.Damage(target, P.GetInt("damage"));
                }
            }
            Ctx.Damage(thrown, P.GetInt("damage"));
        }

        private static float MaxHpOf(ISkillTarget target)
            => target.Health is Health health ? health.EffectiveMaxHp : target.Health.Max;

        private void End()
        {
            if (_thrown != null)
            {
                Ctx.Board.LandingPending = false;
            }
            _thrown = null;
            SkillFx.Release(_warning);
            _warning = null;
        }

        public override void OnDeactivate()
        {
            if (Ctx != null)
            {
                _motion.Finish(Ctx);
            }
            End();
        }
    }

    //# 회오리 망치 — 당긴 뒤 예고, 원형 1회.
    public sealed class WhirlwindRuntime : CombatSkillRuntime
    {
        private readonly SkillMotion _motion = new SkillMotion();
        private CHPoolable _warning;
        private float _warningRemain;
        private bool _casting;

        public WhirlwindRuntime(HeroSkillParams p) : base(p) { }

        protected override bool Busy => _casting;

        protected override bool TryCast()
        {
            if (Within(P.Get("radius")) < P.GetInt("triggerMonsterCount"))
                return false;
            foreach (ISkillTarget target in Targets)
            {
                _motion.Pull(Ctx, target, Ctx.HeroPosition, P.Get("pullToDistance"), P.Get("pullDurationSec"));
            }
            SkillFx.Flash(EVisual.HeroChainPullFx, Ctx.HeroPosition, P.Get("radius") / 5f);
            _casting = true;
            _warningRemain = P.Get("warningSec");
            return true;
        }

        protected override void Progress(float dt)
        {
            if (_motion.Active)
            {
                _motion.Tick(Ctx, dt);
                if (_motion.Active == false)
                {
                    _warning = SkillFx.Circle(Ctx.HeroPosition, P.Get("radius"));
                }
                return;
            }
            //# 당길 대상이 없어 이동이 없었던 경우에도 예고 원을 띄운다.
            if (_warning == null)
            {
                _warning = SkillFx.Circle(Ctx.HeroPosition, P.Get("radius"));
            }
            SkillFx.Move(_warning, Ctx.HeroPosition);
            _warningRemain -= dt;
            if (_warningRemain > 0f)
                return;
            End();
            SkillFx.Burst(Ctx.HeroPosition, P.Get("radius"));
            Ctx.DamageMonstersInRing(0f, P.Get("radius"), P.GetInt("damage"), P.Get("knockback"));
        }

        private void End()
        {
            _casting = false;
            SkillFx.Release(_warning);
            _warning = null;
        }

        public override void OnDeactivate()
        {
            if (Ctx != null)
            {
                _motion.Finish(Ctx);
            }
            End();
        }
    }

    //# ===== 10장 퇴마승 =====

    //# 석장 파동 — 원형 1회.
    public sealed class StaffWaveRuntime : CombatSkillRuntime
    {
        public StaffWaveRuntime(HeroSkillParams p) : base(p) { }

        protected override bool TryCast()
        {
            if (Within(P.Get("radius")) == 0)
                return false;
            HeroSkillFx.SpawnAt(EVisual.HeroNovaFx, Ctx.HeroPosition, P.Get("radius") * 2f);
            Ctx.DamageMonstersInRing(0f, P.Get("radius"), P.GetInt("damage"), P.Get("knockback"));
            return true;
        }
    }

    //# 봉인 부적 — 위협 점수 최상위 1체 피해 + 기절.
    public sealed class SealTalismanRuntime : CombatSkillRuntime
    {
        public SealTalismanRuntime(HeroSkillParams p) : base(p) { }

        protected override bool TryCast()
        {
            ISkillTarget target = Best(P.Get("targetSearchRadius"), Ctx.ThreatScore);
            if (target == null)
                return false;
            SkillFx.Flash(EVisual.HeroJudgmentHammerFx, target.Position);
            Ctx.Damage(target, P.GetInt("damage"));
            if (target.IsAlive)
            {
                Ctx.Stun(target, P.Get("stunSec"));
            }
            return true;
        }
    }

    //# 천도재 — 시한 디버프를 지우고 지운 수(maxCount 상한)만큼 회복·광역 피해 증가.
    public sealed class GreatRiteRuntime : CombatSkillRuntime
    {
        private CHPoolable _warning;
        private float _warningRemain;
        private bool _casting;

        public GreatRiteRuntime(HeroSkillParams p) : base(p) { }

        protected override bool Busy => _casting;

        protected override bool TryCast()
        {
            if (Within(P.Get("radius")) == 0 && Ctx.CountTimedDebuffs() == 0)
                return false;
            _casting = true;
            _warningRemain = P.Get("warningSec");
            _warning = SkillFx.Circle(Ctx.HeroPosition, P.Get("radius"));
            return true;
        }

        protected override void Progress(float dt)
        {
            SkillFx.Move(_warning, Ctx.HeroPosition);
            _warningRemain -= dt;
            if (_warningRemain > 0f)
                return;
            End();
            int count = Mathf.Min(Ctx.ClearTimedDebuffs(), P.GetInt("maxCount"));
            if (count > 0)
            {
                Ctx.HealHeroPercent(P.Get("healPercentPerDebuff") * count);
            }
            SkillFx.Flash(EVisual.HeroPurifyingLightFx, Ctx.HeroPosition);
            SkillFx.Burst(Ctx.HeroPosition, P.Get("radius"));
            Ctx.DamageMonstersInRing(0f, P.Get("radius"), P.GetInt("damage") + P.GetInt("damagePerDebuff") * count, 0f);
        }

        private void End()
        {
            _casting = false;
            SkillFx.Release(_warning);
            _warning = null;
        }

        public override void OnDeactivate() => End();
    }
}

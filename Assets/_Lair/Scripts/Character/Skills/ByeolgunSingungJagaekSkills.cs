using System.Collections.Generic;
using ChvjUnityInfra;
using Lair.Data;
using UnityEngine;

namespace Lair.Character
{
    //# ===== 6장 별군관 =====

    //# 방패 돌진 — 돌진 선분 반폭 안 전원 1회.
    public sealed class ShieldChargeRuntime : CombatSkillRuntime
    {
        //# 돌진 띠 그림의 scale 1 월드 크기 — 폭은 판정(캡슐) 지름, 길이는 실제 돌진 거리에 맞춘다.
        private const float ArtWidth = 0.317f;
        private const float ArtLength = 0.96f;

        public ShieldChargeRuntime(HeroSkillParams p) : base(p) { }

        protected override bool TryCast()
        {
            if (Ctx.IsHeroLeaping)
                return false;
            ISkillTarget nearest = Nearest(P.Get("dashLength"));
            if (nearest == null)
                return false;
            Vector3 origin = Ctx.HeroPosition;
            Vector3 forward = DirectionTo(nearest.Position);
            Vector3 destination = Ctx.ClampToArena(origin + forward * P.Get("dashLength"));
            Ctx.CollectTargets(Targets, true);
            foreach (ISkillTarget target in Targets)
            {
                if (SkillGeometry.InCapsule(target.Position, origin, destination, P.Get("lineHalfWidth")) == false)
                    continue;
                Ctx.Damage(target, P.GetInt("damage"));
                Ctx.Push(target, forward * P.Get("knockback"));
            }
            SkillFx.Stretch(EVisual.SkillShieldChargeFx, origin, forward, P.Get("lineHalfWidth") * 2f / ArtWidth,
                SkillGeometry.PlanarDistance(origin, destination) / ArtLength);
            Ctx.BeginLeap(destination, P.Get("leapDurationSec"));
            return true;
        }
    }

    //# 방패 세우기 — 방향 고정 제자리. 정면 피해 감소, 정면 피격 1회당 1중첩.
    public sealed class ShieldStanceRuntime : CombatSkillRuntime
    {
        //# 방패 판정에는 거리가 없다(정면 반평면) — 표시 길이.
        private const float FxLength = 1.6f;

        private CHPoolable _fx;
        private float _remain;
        private bool _standing;

        public ShieldStanceRuntime(HeroSkillParams p) : base(p) { }

        protected override bool Busy => _standing;

        protected override bool TryCast()
        {
            if (Ctx.IsHeroLeaping)
                return false;
            ISkillTarget nearest = Nearest(P.Get("range"));
            if (nearest == null)
                return false;
            Vector3 forward = DirectionTo(nearest.Position);
            _standing = true;
            _remain = P.Get("durationSec");
            Root(_remain);
            Ctx.SetDirectionalGuard(forward, P.Get("damageTakenMul"));
            SkillFx.Cone(EVisual.SkillShieldStanceFx, Ctx.HeroPosition, forward, FxLength);
            //# 서 있는 동안 막는 방향이 보이게 영웅 앞에 원을 남긴다.
            _fx = SkillFx.Circle(Ctx.HeroPosition + forward * 0.8f, 0.7f);
            return true;
        }

        protected override void Progress(float dt)
        {
            Ctx.Board.GuardStacks = Mathf.Min(P.GetInt("maxStack"), Ctx.Board.GuardStacks + Ctx.ConsumeDirectionalGuardHits());
            _remain -= dt;
            if (_remain <= 0f)
            {
                End();
            }
        }

        private void End()
        {
            if (_standing == false)
                return;
            _standing = false;
            Ctx.ClearDirectionalGuard();
            SkillFx.Release(_fx);
            _fx = null;
        }

        public override void OnDeactivate()
        {
            End();
            if (Ctx != null)
            {
                Ctx.Board.GuardStacks = 0;
            }
        }
    }

    //# 환도 되갚기 — 모은 중첩만큼 강한 부채꼴. 사용 후 중첩 0.
    public sealed class RiposteRuntime : CombatSkillRuntime
    {
        public RiposteRuntime(HeroSkillParams p) : base(p) { }

        protected override bool TryCast()
        {
            ISkillTarget nearest = Nearest(P.Get("range"));
            if (nearest == null)
                return false;
            Vector3 forward = DirectionTo(nearest.Position);
            int amount = P.GetInt("damage") + P.GetInt("damagePerStack") * Ctx.Board.GuardStacks;
            Ctx.Board.GuardStacks = 0;
            SkillFx.Cone(EVisual.SkillRiposteFx, Ctx.HeroPosition, forward, P.Get("range"));
            Ctx.DamageMonstersInCone(forward, P.Get("range"), P.Get("halfAngleDeg"), amount, P.Get("knockback"));
            return true;
        }
    }

    //# ===== 7장 신궁 =====

    //# 직선 예고 후 1회 사격 공통 — 발사 원점·방향을 시전 때 고정.
    public abstract class AimedShotRuntime : CombatSkillRuntime
    {
        private readonly List<CHPoolable> _warning = new List<CHPoolable>();
        private readonly EVisual _shotFx;
        //# 직선 그림의 scale 1 반폭 — 판정 반폭에 맞춰 폭을 늘린다.
        private readonly float _artHalfWidth;
        private Vector3 _origin;
        private Vector3 _direction;
        private float _length;
        private float _remain;
        private bool _aiming;

        protected AimedShotRuntime(HeroSkillParams p, EVisual shotFx, float artHalfWidth) : base(p)
        {
            _shotFx = shotFx;
            _artHalfWidth = artHalfWidth;
        }

        protected override bool Busy => _aiming;

        protected void Aim(Vector3 direction, float length, float seconds)
        {
            _origin = Ctx.HeroPosition;
            _direction = direction;
            _length = length;
            _remain = seconds;
            _aiming = true;
            SkillFx.Telegraph(_warning, _origin, _origin + direction * length, P.Get("lineHalfWidth"));
        }

        protected override void Progress(float dt)
        {
            _remain -= dt;
            if (_remain > 0f)
                return;
            End();
            SkillFx.Stretch(_shotFx, _origin, _direction, P.Get("lineHalfWidth") / _artHalfWidth, _length);
            Ctx.CollectTargets(Targets, true);
            foreach (ISkillTarget target in Targets)
            {
                if (SkillGeometry.InLine(target.Position, _origin, _direction, _length, P.Get("lineHalfWidth")))
                {
                    Ctx.Damage(target, P.GetInt("damage"));
                }
            }
        }

        private void End()
        {
            _aiming = false;
            SkillFx.Release(_warning);
        }

        public override void OnDeactivate() => End();
    }

    //# 꿰뚫는 살 — 최다 적중 방향 조준선 후 1회.
    public sealed class PiercingLineRuntime : AimedShotRuntime
    {
        public PiercingLineRuntime(HeroSkillParams p) : base(p, EVisual.SkillPiercingLineFx, 0.134f) { }

        protected override bool TryCast()
        {
            float length = P.Get("lineLength");
            if (Within(length) == 0)
                return false;
            Vector3 origin = Ctx.HeroPosition;
            Vector3 best = Vector3.forward;
            int bestCount = 0;
            foreach (ISkillTarget candidate in Targets)
            {
                Vector3 direction = DirectionTo(candidate.Position);
                int count = 0;
                foreach (ISkillTarget other in Targets)
                {
                    if (SkillGeometry.InLine(other.Position, origin, direction, length, P.Get("lineHalfWidth")))
                    {
                        ++count;
                    }
                }
                if (count > bestCount)
                {
                    bestCount = count;
                    best = direction;
                }
            }
            Aim(best, length, P.Get("warningSec"));
            return true;
        }
    }

    //# 물러 쏘기 — 전방 부채꼴 피해·밀침 후 후퇴.
    public sealed class StepBackShotRuntime : CombatSkillRuntime
    {
        public StepBackShotRuntime(HeroSkillParams p) : base(p) { }

        protected override bool TryCast()
        {
            if (Ctx.IsHeroLeaping)
                return false;
            ISkillTarget threat = Nearest(P.Get("triggerRadius"));
            if (threat == null)
                return false;
            Vector3 origin = Ctx.HeroPosition;
            Vector3 threatPosition = threat.Position;
            Vector3 forward = DirectionTo(threatPosition);
            SkillFx.Cone(EVisual.SkillStepBackShotFx, origin, forward, P.Get("range"));
            Ctx.DamageMonstersInCone(forward, P.Get("range"), P.Get("halfAngleDeg"), P.GetInt("damage"), P.Get("knockback"));
            Ctx.BeginLeap(SkillGeometry.LeapDestination(origin, threatPosition, P.Get("leapDistance"), Ctx.ClampToArena), P.Get("leapDurationSec"));
            return true;
        }
    }

    //# 천 보 일시 — 가장 먼 몬스터 방향 고정, 제자리 조준 후 선상 전원 1회.
    public sealed class ThousandPaceRuntime : AimedShotRuntime
    {
        public ThousandPaceRuntime(HeroSkillParams p) : base(p, EVisual.SkillThousandPaceFx, 0.112f) { }

        protected override bool TryCast()
        {
            if (Ctx.IsHeroLeaping)
                return false;
            ISkillTarget target = Farthest(P.Get("targetSearchRadius"));
            if (target == null)
                return false;
            Aim(DirectionTo(target.Position), P.Get("targetSearchRadius"), P.Get("aimSec"));
            Root(P.Get("aimSec"));
            return true;
        }
    }

    //# ===== 8장 자객 =====

    //# 그림자 습격 — HP 최저 몬스터 뒤로 순간이동.
    public sealed class ShadowCutRuntime : CombatSkillRuntime
    {
        public ShadowCutRuntime(HeroSkillParams p) : base(p) { }

        protected override bool TryCast()
        {
            if (Ctx.IsHeroLeaping)
                return false;
            ISkillTarget target = LowestHp(P.Get("blinkRange"));
            if (target == null)
                return false;
            Vector3 origin = Ctx.HeroPosition;
            //# 음수 offset = 대상 너머(등 뒤).
            Vector3 destination = Ctx.ClampToArena(SkillGeometry.Arrival(origin, target.Position, -P.Get("arriveOffset")));
            SkillFx.Burst(EVisual.SkillShadowCutFx, origin, SkillFx.TargetRadius);
            Ctx.TeleportHero(destination);
            SkillFx.Burst(EVisual.SkillShadowCutFx, destination, SkillFx.TargetRadius);
            Ctx.GrantHeroInvulnerability(P.Get("invulnerableSec"));
            Ctx.Damage(target, P.GetInt("damage"));
            return true;
        }
    }

    //# 비수 뿌리기 — 원형 피해 후 몬스터 무게중심 반대로 후퇴.
    public sealed class KnifeScatterRuntime : CombatSkillRuntime
    {
        public KnifeScatterRuntime(HeroSkillParams p) : base(p) { }

        protected override bool TryCast()
        {
            float radius = P.Get("radius");
            if (Ctx.IsHeroLeaping || Within(radius) < P.GetInt("triggerMonsterCount"))
                return false;
            Vector3 origin = Ctx.HeroPosition;
            //# 피해로 죽기 전의 배치를 기준으로 후퇴 방향을 잡는다.
            Vector3 centroid = Ctx.MonsterCentroid(radius);
            SkillFx.Burst(EVisual.SkillKnifeScatterFx, origin, radius);
            Ctx.DamageMonstersInRing(0f, radius, P.GetInt("damage"), 0f);
            Ctx.BeginLeap(SkillGeometry.LeapDestination(origin, centroid, P.Get("leapDistance"), Ctx.ClampToArena), P.Get("leapDurationSec"));
            return true;
        }
    }

    //# 숨통 끊기 — HP 최저 타격, 처치할 때만 다음 대상(총 maxChain 타).
    public sealed class FinishingStrikeRuntime : CombatSkillRuntime
    {
        private int _strikes;
        private float _chainRemain;
        private bool _chaining;

        public FinishingStrikeRuntime(HeroSkillParams p) : base(p) { }

        protected override bool Busy => _chaining;

        protected override bool TryCast()
        {
            _strikes = 0;
            return Strike();
        }

        protected override void Progress(float dt)
        {
            _chainRemain -= dt;
            if (_chainRemain > 0f || Ctx.IsHeroLeaping)
                return;
            Strike();
        }

        private bool Strike()
        {
            _chaining = false;
            if (Ctx.IsHeroLeaping)
                return false;
            ISkillTarget target = LowestHp(P.Get("blinkRange"));
            if (target == null)
                return false;
            Vector3 destination = Ctx.ClampToArena(SkillGeometry.Arrival(Ctx.HeroPosition, target.Position, P.Get("arriveOffset")));
            Ctx.TeleportHero(destination);
            SkillFx.Burst(EVisual.SkillFinishingStrikeFx, target.Position, SkillFx.TargetRadius);
            Ctx.Damage(target, P.GetInt("damage"));
            ++_strikes;
            if (target.IsAlive == false && _strikes < P.GetInt("maxChain"))
            {
                _chaining = true;
                _chainRemain = P.Get("chainIntervalSec");
            }
            return true;
        }

        public override void OnDeactivate() => _chaining = false;
    }
}

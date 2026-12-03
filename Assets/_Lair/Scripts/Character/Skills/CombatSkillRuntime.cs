using System.Collections.Generic;
using ChvjUnityInfra;
using Lair.Data;
using UnityEngine;

namespace Lair.Character
{
    //# 영웅 스킬 공통 골격 — 첫 대기 = 쿨다운, 조건 미충족이면 쿨다운 미소비, 행동 불가면 시전·진행 보류.
    public abstract class CombatSkillRuntime : IHeroSkillRuntime
    {
        protected readonly HeroSkillParams P;
        protected readonly List<ISkillTarget> Targets = new List<ISkillTarget>();
        protected ICombatSkillContext Ctx;

        private float _cooldownRemain;

        protected CombatSkillRuntime(HeroSkillParams p)
        {
            P = p;
            _cooldownRemain = p.Get("cooldown");
        }

        public void Tick(IHeroSkillContext ctx, float dt)
        {
            if (dt <= 0f || ctx is not ICombatSkillContext combat)
                return;

            Ctx = combat;
            Persist(dt);
            if (combat.IsHeroActive == false)
                return;

            _cooldownRemain -= dt;
            if (Busy)
            {
                Progress(dt);
                return;
            }
            if (_cooldownRemain <= 0f && combat.Board.LandingPending == false && TryCast())
            {
                _cooldownRemain = P.Get("cooldown");
            }
        }

        public virtual void OnDeactivate() { }

        //# 시전 후 아직 끝나지 않은 단계가 있는가.
        protected virtual bool Busy => false;

        //# 세상에 남긴 것(지대·표식) 진행 — 영웅이 행동 불가여도 흐른다.
        protected virtual void Persist(float dt) { }

        //# 영웅의 시전 진행(예고·도약·연쇄) — Busy 일 때만.
        protected virtual void Progress(float dt) { }

        //# 조건이 맞으면 시전하고 true.
        protected abstract bool TryCast();

        //# 영웅 중심 radius 안 몬스터를 Targets 에 담고 수를 반환.
        protected int Within(float radius, bool requireEngaging = true)
        {
            Ctx.CollectTargets(Targets, requireEngaging);
            Vector3 origin = Ctx.HeroPosition;
            for (int i = Targets.Count - 1; i >= 0; --i)
            {
                if (SkillGeometry.InSphere(Targets[i].Position, origin, radius) == false)
                {
                    Targets.RemoveAt(i);
                }
            }
            return Targets.Count;
        }

        //# radius 안에서 score 가 가장 큰 몬스터. 없으면 null. Targets 는 radius 안 전체로 남는다.
        protected ISkillTarget Best(float radius, System.Func<ISkillTarget, float> score, bool requireEngaging = true)
        {
            Within(radius, requireEngaging);
            ISkillTarget best = null;
            float bestScore = float.NegativeInfinity;
            foreach (ISkillTarget target in Targets)
            {
                float value = score(target);
                if (value > bestScore)
                {
                    bestScore = value;
                    best = target;
                }
            }
            return best;
        }

        protected ISkillTarget Nearest(float radius, bool requireEngaging = true) => Best(radius, t => -Distance(t), requireEngaging);

        protected ISkillTarget Farthest(float radius) => Best(radius, Distance);

        protected ISkillTarget LowestHp(float radius) => Best(radius, t => -t.Health.Current);

        protected float Distance(ISkillTarget target) => SkillGeometry.PlanarDistance(Ctx.HeroPosition, target.Position);

        //# 영웅 → position 의 XZ 방향. 겹치면 앞.
        protected Vector3 DirectionTo(Vector3 position)
        {
            Vector3 direction = position - Ctx.HeroPosition;
            direction.y = 0f;
            return direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.forward;
        }

        //# 제자리 대기 — 도약 잠금을 현재 위치에 건다.
        protected void Root(float seconds) => Ctx.BeginLeap(Ctx.HeroPosition, seconds);
    }

    //# 몬스터를 정해진 시간에 걸쳐 옮긴다(당김·던지기). 죽거나 풀로 돌아간 대상은 빠진다.
    internal sealed class SkillMotion
    {
        private sealed class Move
        {
            public ISkillTarget Target;
            public Vector3 Start;
            public Vector3 End;
            public float Elapsed;
            public float Duration;
            public float ArcHeight;
        }

        private readonly List<Move> _moves = new List<Move>();

        public bool Active => _moves.Count > 0;

        public void Add(ICombatSkillContext ctx, ISkillTarget target, Vector3 destination, float duration, float arcHeight = 0f)
        {
            destination.y = target.Position.y;
            _moves.Add(new Move
            {
                Target = target,
                Start = target.Position,
                End = ctx.ResolveMoveDestination(target, destination),
                Duration = Mathf.Max(0.01f, duration),
                ArcHeight = arcHeight,
            });
        }

        //# toward 로부터 distance 거리까지 당긴다 — 이미 안쪽이면 제자리.
        public void Pull(ICombatSkillContext ctx, ISkillTarget target, Vector3 toward, float distance, float duration)
        {
            Vector3 away = target.Position - toward;
            away.y = 0f;
            if (away.magnitude <= distance)
                return;
            Add(ctx, target, toward + away.normalized * distance, duration);
        }

        public void Tick(ICombatSkillContext ctx, float dt)
        {
            for (int i = _moves.Count - 1; i >= 0; --i)
            {
                Move move = _moves[i];
                if (move.Target.IsAlive == false)
                {
                    Ground(move);
                    _moves.RemoveAt(i);
                    continue;
                }
                move.Elapsed += dt;
                float progress = Mathf.Clamp01(move.Elapsed / move.Duration);
                ctx.MoveTarget(move.Target, Vector3.Lerp(move.Start, move.End, progress) +
                    Vector3.up * (move.ArcHeight * 4f * progress * (1f - progress)));
                if (progress >= 1f)
                {
                    _moves.RemoveAt(i);
                }
            }
        }

        //# 중단 — 공중에 남지 않게 도착점에 내려놓고 비운다.
        public void Finish(ICombatSkillContext ctx)
        {
            foreach (Move move in _moves)
            {
                if (move.Target.IsAlive)
                {
                    ctx.MoveTarget(move.Target, move.End);
                    continue;
                }
                Ground(move);
            }
            _moves.Clear();
        }

        //# 던지던 중 죽은 몸이 공중에 남지 않게 높이만 되돌린다.
        private static void Ground(Move move)
        {
            Transform body = move.Target.Transform;
            if (move.ArcHeight <= 0f || body == null)
                return;
            Vector3 position = body.position;
            position.y = move.Start.y;
            body.position = position;
        }
    }

    //# 지대·예고·착탄 비주얼. 기존 FX 프리팹 재사용, 풀 미가용(EditMode)이면 무동작.
    internal static class SkillFx
    {
        //# 원형 FX 프리팹의 루트 스케일 1 이 나타내는 반경(아트 규격).
        private const float PrefabRadius = 2.6f;
        private const float GroundY = 0.1f;

        //# 직접 Release 해야 하는 바닥 원 1개.
        public static CHPoolable Circle(Vector3 center, float radius)
        {
            CHPoolable fx = HeroSkillFx.SpawnTracked(EVisual.HeroSanctuaryFx);
            if (fx == null)
                return null;
            fx.transform.SetPositionAndRotation(OnGround(center), Quaternion.identity);
            fx.transform.localScale = Vector3.one * (radius / PrefabRadius);
            return fx;
        }

        public static void Circle(List<CHPoolable> into, Vector3 center, float radius) => into.Add(Circle(center, radius));

        //# 선(캡슐) 지대·조준선 — 원을 이어 깐다.
        public static void Line(List<CHPoolable> into, Vector3 start, Vector3 end, float halfWidth)
        {
            int segments = Mathf.CeilToInt(SkillGeometry.PlanarDistance(start, end) / (halfWidth * 1.5f));
            for (int i = 0; i <= segments; i++)
            {
                into.Add(Circle(Vector3.Lerp(start, end, segments > 0 ? i / (float)segments : 0f), halfWidth));
            }
        }

        public static void Move(CHPoolable fx, Vector3 position)
        {
            if (fx != null)
            {
                fx.transform.position = OnGround(position);
            }
        }

        public static void Release(CHPoolable fx)
        {
            if (fx != null)
            {
                CHMPool.Instance?.Push(fx);
            }
        }

        public static void Release(List<CHPoolable> list)
        {
            foreach (CHPoolable fx in list)
            {
                Release(fx);
            }
            list.Clear();
        }

        //# 1회 착탄·폭발(자동 반환).
        public static void Burst(Vector3 center, float radius)
        {
            HeroSkillFx.SpawnAtRequired(EVisual.HeroCrushingLeapFx, OnGround(center), radius / PrefabRadius, Quaternion.identity);
        }

        //# scale 1 의 크기는 프리팹마다 다르다 — 범위를 보여줄 때는 호출부가 그 규격에 맞춰 넘긴다.
        public static void Flash(EVisual key, Vector3 position, float scale = 1f)
        {
            HeroSkillFx.SpawnAtRequired(key, position, scale, Quaternion.identity);
        }

        public static void Cone(Vector3 origin, Vector3 direction, float length)
        {
            HeroSkillFx.SpawnCone(EVisual.HeroDashConeFx, origin, direction, length);
        }

        public static void Shot(Vector3 origin, Vector3 direction, float length)
        {
            HeroSkillFx.SpawnLineRequired(EVisual.HeroPiercingShotFx, origin, direction, length);
        }

        private static Vector3 OnGround(Vector3 position) => new Vector3(position.x, GroundY, position.z);
    }

    //# 남은 지대를 모두 넓혀 1회 폭발시키는 3번 스킬 — 일제 점등·연쇄 반응. 몬스터당 1회.
    public sealed class DetonateZonesRuntime : CombatSkillRuntime
    {
        private readonly List<CHPoolable> _warning = new List<CHPoolable>();
        private float _warningRemain;
        private bool _casting;

        public DetonateZonesRuntime(HeroSkillParams p) : base(p) { }

        protected override bool Busy => _casting;

        protected override bool TryCast()
        {
            List<HeroSkillZone> zones = Ctx.Board.Zones;
            if (zones.Count == 0)
                return false;
            foreach (HeroSkillZone zone in zones)
            {
                zone.Held = true;
                SkillFx.Line(_warning, zone.Start, zone.End, zone.Radius * P.Get("widthMul"));
            }
            _casting = true;
            _warningRemain = P.Get("warningSec");
            return true;
        }

        protected override void Progress(float dt)
        {
            _warningRemain -= dt;
            if (_warningRemain > 0f)
                return;

            _casting = false;
            SkillFx.Release(_warning);
            float widthMul = P.Get("widthMul");
            Ctx.CollectTargets(Targets, false);
            List<HeroSkillZone> zones = Ctx.Board.Zones;
            foreach (ISkillTarget target in Targets)
            {
                if (zones.Exists(zone => zone.Contains(target.Position, widthMul)))
                {
                    Ctx.Damage(target, P.GetInt("damage"));
                }
            }
            while (zones.Count > 0)
            {
                HeroSkillZone zone = zones[zones.Count - 1];
                SkillFx.Burst(zone.Start, zone.Radius * widthMul);
                SkillFx.Burst(zone.End, zone.Radius * widthMul);
                Ctx.Board.RemoveZone(zone);
            }
        }

        public override void OnDeactivate()
        {
            _casting = false;
            SkillFx.Release(_warning);
            Ctx?.Board.Zones.ForEach(zone => zone.Held = false);
        }
    }
}

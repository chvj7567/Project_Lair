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

    //# 스킬 전용 FX 스폰. 프리팹 규격: 원 = 스케일이 곧 반경, 부채꼴 = 균일 스케일이 곧 사거리, 직선 = 로컬 +Z 길이 1.
    //# EditMode 에서는 무동작, Play 중 에셋·풀이 없으면 LogError(키별 1회).
    internal static class SkillFx
    {
        private const float GroundY = 0.1f;
        //# 판정 반경이 없는 단일 대상 스킬의 표시 반경.
        public const float TargetRadius = 1.3f;

        //# 1회 원형(자동 반환).
        public static void Burst(EVisual key, Vector3 center, float radius)
        {
            Spawn(key, OnGround(center), Vector3.one * radius, Quaternion.identity);
        }

        //# 1회 부채꼴 — 각도는 그림에 들어 있다.
        public static void Cone(EVisual key, Vector3 origin, Vector3 direction, float length)
        {
            Spawn(key, OnGround(origin), Vector3.one * length, Facing(direction));
        }

        //# 1회 직선 — widthScale 은 그림 폭 배율, length 는 길이.
        public static void Stretch(EVisual key, Vector3 origin, Vector3 direction, float widthScale, float length)
        {
            Spawn(key, OnGround(origin), new Vector3(widthScale, 1f, length), Facing(direction));
        }

        //# 직접 Release 해야 하는 루프 FX 1개.
        public static CHPoolable Loop(EVisual key, Vector3 position, Vector3 scale, Quaternion rotation)
        {
            if (Application.isPlaying == false)
                return null;
            CHPoolable fx = HeroSkillFx.SpawnTracked(key);
            if (fx == null)
            {
                HeroSkillFx.LogMissing(key);
                return null;
            }
            fx.transform.SetPositionAndRotation(position, rotation);
            fx.transform.localScale = scale;
            return fx;
        }

        //# 직접 Release 해야 하는 예고 원.
        public static CHPoolable Circle(Vector3 center, float radius)
        {
            return Loop(EVisual.SkillTelegraphFx, OnGround(center), Vector3.one * radius, Quaternion.identity);
        }

        //# 예고 선(캡슐) — 반폭 이하 간격으로 원을 겹쳐 깐다. 양 끝에 1개씩, 점이면 1개.
        public static void Telegraph(List<CHPoolable> into, Vector3 start, Vector3 end, float halfWidth)
        {
            int segments = Mathf.CeilToInt(SkillGeometry.PlanarDistance(start, end) / halfWidth);
            for (int i = 0; i <= segments; i++)
            {
                into.Add(Circle(Vector3.Lerp(start, end, segments > 0 ? i / (float)segments : 0f), halfWidth));
            }
        }

        //# 선(캡슐) 지대 — 원을 이어 깐다.
        public static void Zone(List<CHPoolable> into, EVisual key, Vector3 start, Vector3 end, float halfWidth)
        {
            int segments = Segments(start, end, halfWidth);
            for (int i = 0; i <= segments; i++)
            {
                Vector3 point = Vector3.Lerp(start, end, segments > 0 ? i / (float)segments : 0f);
                into.Add(Loop(key, OnGround(point), Vector3.one * halfWidth, Quaternion.identity));
            }
        }

        //# 선(캡슐)을 따라 1회 원형을 이어 터뜨린다.
        public static void BurstAlong(EVisual key, Vector3 start, Vector3 end, float halfWidth)
        {
            int segments = Segments(start, end, halfWidth);
            for (int i = 0; i <= segments; i++)
            {
                Burst(key, Vector3.Lerp(start, end, segments > 0 ? i / (float)segments : 0f), halfWidth);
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

        //# 이 스킬이 쓰는 FX 와 워밍 수를 into 에 더한다(키별 최댓값). 루프 FX 는 워밍해야 표시된다.
        public static void CollectWarm(EHeroSkill skill, Dictionary<EVisual, int> into)
        {
            bool detonate = skill == EHeroSkill.LanternIgnition || skill == EHeroSkill.ChainReaction;
            Want(into, (EVisual)System.Enum.Parse(typeof(EVisual), $"Skill{skill}Fx"), detonate ? 8 : 2);
            Want(into, EVisual.SkillTelegraphFx, 8);
            switch (skill)
            {
                //# 선 예고는 원 여러 개 — 직선 사격 최대 19+21개, 매듭 실은 대상 4체 합산.
                case EHeroSkill.PiercingLine:
                case EHeroSkill.ThousandPace:
                    Want(into, EVisual.SkillTelegraphFx, 40);
                    break;
                case EHeroSkill.KnotPull:
                    Want(into, EVisual.SkillTelegraphFx, 64);
                    break;
                case EHeroSkill.LanternEmber:
                    Want(into, EVisual.SkillEmberFx, 1);
                    Want(into, EVisual.SkillZoneFireFx, 24);
                    break;
                case EHeroSkill.LanternTrail:
                    Want(into, EVisual.SkillZoneFireFx, 24);
                    break;
                case EHeroSkill.CorrosiveFlask:
                    Want(into, EVisual.SkillZoneCorrosiveFx, 4);
                    break;
                case EHeroSkill.CoagulantFlask:
                    Want(into, EVisual.SkillZoneCoagulantFx, 4);
                    break;
            }
        }

        private static void Want(Dictionary<EVisual, int> into, EVisual key, int count)
        {
            into.TryGetValue(key, out int current);
            into[key] = Mathf.Max(current, count);
        }

        private static void Spawn(EVisual key, Vector3 position, Vector3 scale, Quaternion rotation)
        {
            if (Application.isPlaying == false)
                return;
            HeroSkillFx.SpawnAtRequired(key, position, scale, rotation);
        }

        private static int Segments(Vector3 start, Vector3 end, float halfWidth)
            => Mathf.CeilToInt(SkillGeometry.PlanarDistance(start, end) / (halfWidth * 1.5f));

        private static Quaternion Facing(Vector3 direction)
        {
            direction.y = 0f;
            return direction.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(direction.normalized, Vector3.up) : Quaternion.identity;
        }

        private static Vector3 OnGround(Vector3 position) => new Vector3(position.x, GroundY, position.z);
    }

    //# 남은 지대를 모두 넓혀 1회 폭발시키는 3번 스킬 — 일제 점등·연쇄 반응. 몬스터당 1회.
    public sealed class DetonateZonesRuntime : CombatSkillRuntime
    {
        private readonly List<CHPoolable> _warning = new List<CHPoolable>();
        private readonly EVisual _burst;
        private float _warningRemain;
        private bool _casting;

        public DetonateZonesRuntime(HeroSkillParams p, EVisual burst) : base(p)
        {
            _burst = burst;
        }

        protected override bool Busy => _casting;

        protected override bool TryCast()
        {
            List<HeroSkillZone> zones = Ctx.Board.Zones;
            if (zones.Count == 0)
                return false;
            foreach (HeroSkillZone zone in zones)
            {
                zone.Held = true;
                SkillFx.Telegraph(_warning, zone.Start, zone.End, zone.Radius * P.Get("widthMul"));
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
                SkillFx.BurstAlong(_burst, zone.Start, zone.End, zone.Radius * widthMul);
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

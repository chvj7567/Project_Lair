using System.Collections.Generic;
using Lair.Character;
using Lair.Tests.Helpers;
using UnityEngine;

namespace Lair.Tests.EditMode
{
    //# 스킬 대상 더블 — Transform 을 주면 위치를 그쪽에 둔다(던지기 착지 높이 확인용).
    public class FakeSkillTarget : ISkillTarget
    {
        public readonly FakeHealth Hp = new FakeHealth();
        public bool Engaging = true;
        public float Threat;
        private Vector3 _position;

        public FakeSkillTarget(Vector3 position, int hp, Transform transform = null)
        {
            Hp.SetMax(hp);
            Transform = transform;
            Position = position;
        }

        public Transform Transform { get; }

        public Vector3 Position
        {
            get => Transform != null ? Transform.position : _position;
            set
            {
                _position = value;
                if (Transform != null)
                {
                    Transform.position = value;
                }
            }
        }

        public bool IsAlive => Hp.IsAlive;
        public IHealth Health => Hp;
    }

    //# ICombatSkillContext 테스트 더블 — 받은 피해는 배율 적용 전 값 그대로 기록한다.
    //# 도약은 StepLeap 으로 시간을 흘려 착지시킨다(실게임의 AI 가 스킬 Tick 앞에서 이동하는 순서).
    public class FakeCombatSkillContext : ICombatSkillContext
    {
        public readonly List<FakeSkillTarget> Monsters = new List<FakeSkillTarget>();
        public readonly List<(ISkillTarget target, int amount)> Damages = new List<(ISkillTarget, int)>();
        public readonly List<(ISkillTarget target, float seconds)> Stuns = new List<(ISkillTarget, float)>();
        public readonly List<float> Heals = new List<float>();

        //# 영웅이 한 일의 횟수(이동·방어·해제 등) — 피해·지대와 합쳐 "시전했는가"를 본다.
        public int Actions;
        public float LeapRemain;
        public Vector3 LeapDestinationPoint;
        public int Teleports;
        public float Invulnerable;
        public float DamageTakenProduct = 1f;
        public bool GuardActive;
        public float GuardMul;
        public int PendingGuardHits;
        public int TimedDebuffs;
        public bool SlowActive;
        public Vector3 SlowCenter;
        public float SlowMul;

        public Vector3 HeroPosition { get; set; }
        public HeroSkillBoard Board { get; } = new HeroSkillBoard();
        public Transform HeroTransform => null;
        public bool IsHeroActive { get; set; } = true;
        public bool IsHeroLeaping => LeapRemain > 0f;
        public bool HasEffect => Actions > 0 || Damages.Count > 0 || Board.Zones.Count > 0;

        public FakeSkillTarget Add(float x, float z, int hp = 100000)
        {
            FakeSkillTarget target = new FakeSkillTarget(new Vector3(x, 0f, z), hp);
            Monsters.Add(target);
            return target;
        }

        public List<int> DamagesOn(ISkillTarget target) => Damages.FindAll(d => d.target == target).ConvertAll(d => d.amount);

        public void StepLeap(float dt)
        {
            if (LeapRemain <= 0f)
                return;
            LeapRemain -= dt;
            if (LeapRemain <= 0f)
            {
                HeroPosition = LeapDestinationPoint;
            }
        }

        public void CollectTargets(List<ISkillTarget> targets, bool requireEngaging)
        {
            targets.Clear();
            foreach (FakeSkillTarget monster in Monsters)
            {
                if (monster.IsAlive && (requireEngaging == false || monster.Engaging))
                {
                    targets.Add(monster);
                }
            }
        }

        public void Damage(ISkillTarget target, int amount)
        {
            if (target.IsAlive == false)
                return;
            Damages.Add((target, amount));
            target.Health.TakeDamage(amount);
        }

        public int DamageMonstersInRing(float innerRadius, float outerRadius, int amount, float knockbackStrength)
        {
            return DamageWhere(m => SkillGeometry.InRing(m.Position, HeroPosition, innerRadius, outerRadius), amount);
        }

        public int DamageMonstersInCone(Vector3 direction, float length, float halfAngleDeg, int amount, float knockbackStrength)
        {
            return DamageWhere(m => SkillGeometry.InCone(m.Position, HeroPosition, direction, length, halfAngleDeg), amount);
        }

        private int DamageWhere(System.Predicate<FakeSkillTarget> match, int amount)
        {
            List<FakeSkillTarget> hit = Monsters.FindAll(m => m.IsAlive && m.Engaging && match(m));
            foreach (FakeSkillTarget monster in hit)
            {
                Damage(monster, amount);
            }
            return hit.Count;
        }

        public Vector3 MonsterCentroid(float radius)
        {
            Vector3 sum = Vector3.zero;
            int count = 0;
            foreach (FakeSkillTarget monster in Monsters)
            {
                if (monster.IsAlive && SkillGeometry.InSphere(monster.Position, HeroPosition, radius))
                {
                    sum += monster.Position;
                    ++count;
                }
            }
            return count > 0 ? sum / count : HeroPosition;
        }

        public void Push(ISkillTarget target, Vector3 offset) => MoveTarget(target, target.Position + offset);

        public Vector3 ResolveMoveDestination(ISkillTarget target, Vector3 destination) => destination;

        public void MoveTarget(ISkillTarget target, Vector3 position)
        {
            if (target.IsAlive)
            {
                ((FakeSkillTarget)target).Position = position;
            }
        }

        public void Stun(ISkillTarget target, float seconds) => Stuns.Add((target, seconds));

        public float ThreatScore(ISkillTarget target) => ((FakeSkillTarget)target).Threat;

        public Vector3 ClampToArena(Vector3 position) => position;

        public void BeginLeap(Vector3 destination, float duration)
        {
            ++Actions;
            LeapDestinationPoint = destination;
            LeapRemain = duration;
        }

        public void TeleportHero(Vector3 destination)
        {
            ++Actions;
            ++Teleports;
            LeapRemain = 0f;
            HeroPosition = destination;
        }

        public void GrantHeroInvulnerability(float seconds) => Invulnerable = seconds;

        public void MultiplyHeroDamageTaken(float mul)
        {
            ++Actions;
            DamageTakenProduct *= mul;
        }

        public void SetDirectionalGuard(Vector3 direction, float damageMultiplier)
        {
            ++Actions;
            GuardActive = true;
            GuardMul = damageMultiplier;
            PendingGuardHits = 0;
        }

        public int ConsumeDirectionalGuardHits()
        {
            int hits = PendingGuardHits;
            PendingGuardHits = 0;
            return hits;
        }

        public void ClearDirectionalGuard() => GuardActive = false;

        public int CountTimedDebuffs() => TimedDebuffs;

        public int ClearTimedDebuffs()
        {
            int cleared = TimedDebuffs;
            TimedDebuffs = 0;
            return cleared;
        }

        public void HealHeroPercent(float percent) => Heals.Add(percent);

        public void ApplyMonsterSlowZone(Vector3 center, float radius, float speedMul)
        {
            SlowActive = true;
            SlowCenter = center;
            SlowMul = speedMul;
        }

        public void ClearMonsterSlowZone() => SlowActive = false;
    }
}

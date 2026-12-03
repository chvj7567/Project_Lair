using System.Collections.Generic;
using UnityEngine;

namespace Lair.Character
{
    //# IHeroSkillContext 실구현 — CharacterRegistry.Monsters(살아있음+교전)를 SkillGeometry 로 필터링해 데미지/넉백.
    public class HeroSkillContext : ICombatSkillContext
    {
        private readonly Transform _hero;

        //# 영웅 공격 배율 소스 — 스킬 데미지에 PowerScale 을 입혀 근접과 일관. 생성자 1회 캐싱.
        private readonly IAttacker _heroAttacker;

        //# 회피 도약 이동 소유자 — 영웅 AutoCombatAI(없으면 위치를 직접 옮긴다). 생성자 1회 캐싱(Rule 02 §5).
        private readonly AutoCombatAI _heroAi;

        //# 암살자 스킬용 — 영웅 Health(무적·받는 피해 배율)·생존 판정·충돌 반경. 생성자 1회 캐싱.
        private readonly Health _heroHealth;
        //# 넉백 도착점 보정 — 전장 클램프가 없으면(테스트 등) null.
        private readonly IMoveClamp _moveClamp;
        //# 성기사 스킬용 - 영웅 디버프 슬롯 제어(HeroAuraRunner 는 스폰 시점에 추가될 수 있어 첫 사용 때 1회 캐싱)·기절 대상 AI 캐시.
        private IHeroDebuffControl _debuffs;
        private readonly Dictionary<Transform, AutoCombatAI> _stunCache = new Dictionary<Transform, AutoCombatAI>();

        //# 감속 지대 영향권 — Transform → 이동 컴포넌트 1회 캐시(풀 재사용 인스턴스는 같은 Transform).
        private readonly Dictionary<Transform, SimpleMover> _moverCache = new Dictionary<Transform, SimpleMover>();
        private readonly List<SimpleMover> _slowed = new List<SimpleMover>();

        //# 타겟 스냅샷 재사용 버퍼 — 데미지로 몬스터 사망 시 Monsters 리스트가 수정되므로
        //# 열거(수집)와 변형(데미지/넉백)을 분리한다. 메인스레드 전용 → 재진입 없음.
        private readonly List<CharacterRegistry.Entry> _buffer = new();

        public HeroSkillContext(Transform hero)
        {
            _hero = hero;
            _heroAttacker = _hero != null ? _hero.GetComponent<LairCharacter>()?.Get<IAttacker>() : null;
            _heroAi = _hero != null ? _hero.GetComponent<AutoCombatAI>() : null;
            _heroHealth = _hero != null ? _hero.GetComponent<Health>() : null;
            _moveClamp = _hero != null ? _hero.GetComponent<LairCharacter>()?.Get<IMoveClamp>() : null;
        }

        public Transform HeroTransform => _hero;

        public HeroSkillBoard Board { get; } = new HeroSkillBoard();

        private IHeroDebuffControl Debuffs
        {
            get
            {
                if (_debuffs == null && _hero != null)
                {
                    _debuffs = _hero.GetComponent<Lair.Battle.HeroAuraRunner>();
                }
                return _debuffs;
            }
        }

        public int CountTimedDebuffs() => Debuffs != null ? Debuffs.CountTimedDebuffs() : 0;

        public int ClearTimedDebuffs() => Debuffs != null ? Debuffs.ClearTimedDebuffs() : 0;

        public void HealHeroPercent(float percent)
        {
            if (_heroHealth == null || _heroHealth.IsAlive == false)
                return;
            _heroHealth.Heal(Mathf.RoundToInt(_heroHealth.Max * percent));
        }

        public Vector3 HeroPosition => _hero != null ? _hero.position : Vector3.zero;

        public int DamageMonstersInRing(float innerRadius, float outerRadius, int amount, float knockbackStrength)
        {
            Vector3 origin = HeroPosition;
            _buffer.Clear();
            foreach (CharacterRegistry.Entry e in CharacterRegistry.Monsters)
            {
                if (Valid(e) == false)
                    continue;
                if (SkillGeometry.InRing(e.Transform.position, origin, innerRadius, outerRadius) == false)
                    continue;
                _buffer.Add(e);
            }
            return ApplyAll(origin, amount, knockbackStrength);
        }

        public int DamageMonstersInCone(Vector3 direction, float length, float halfAngleDeg, int amount, float knockbackStrength)
        {
            Vector3 origin = HeroPosition;
            _buffer.Clear();
            foreach (CharacterRegistry.Entry e in CharacterRegistry.Monsters)
            {
                if (Valid(e) == false)
                    continue;
                if (SkillGeometry.InCone(e.Transform.position, origin, direction, length, halfAngleDeg) == false)
                    continue;
                _buffer.Add(e);
            }
            return ApplyAll(origin, amount, knockbackStrength);
        }

        public bool IsHeroLeaping => _heroAi != null && _heroAi.IsLeaping;

        //# 레지스트리 항목 래퍼 — 같은 항목이면 같은 대상(표식 키). 풀에서 다시 나온 몬스터는 새 항목이라 다른 대상.
        private sealed class RegistryTarget : ISkillTarget
        {
            public readonly CharacterRegistry.Entry Entry;

            public RegistryTarget(CharacterRegistry.Entry entry)
            {
                Entry = entry;
            }

            public Transform Transform => Entry.Transform;
            public Vector3 Position => Transform.position;
            public IHealth Health => Entry.Health;
            public bool IsAlive => Alive(Entry) && CharacterRegistry.Monsters.Contains(Entry);
            public override bool Equals(object obj) => obj is RegistryTarget other && other.Entry == Entry;
            public override int GetHashCode() => Entry.GetHashCode();
        }

        public void CollectTargets(List<ISkillTarget> targets, bool requireEngaging)
        {
            targets.Clear();
            foreach (CharacterRegistry.Entry entry in CharacterRegistry.Monsters)
            {
                if (Alive(entry) && (requireEngaging == false || entry.IsEngaging))
                {
                    targets.Add(new RegistryTarget(entry));
                }
            }
        }

        public void Damage(ISkillTarget target, int amount)
        {
            if (target is not RegistryTarget registry || registry.IsAlive == false)
                return;
            float scale = _heroAttacker != null ? _heroAttacker.PowerScale : 1f;
            Apply(registry.Entry, HeroPosition, Mathf.RoundToInt(amount * scale), 0f);
        }

        public void Push(ISkillTarget target, Vector3 offset)
        {
            if (target == null || target.IsAlive == false)
                return;
            MoveTarget(target, ResolveMoveDestination(target, target.Position + offset));
        }

        public Vector3 ResolveMoveDestination(ISkillTarget target, Vector3 destination)
        {
            //# 받는 넉백 배율(망령 각성·런 유물)은 밀침·당김·던지기에 모두 적용.
            if (target.Health is Health health)
            {
                destination = Vector3.LerpUnclamped(target.Position, destination, health.KnockbackTakenMul);
            }
            return _moveClamp != null ? _moveClamp.ClampPushed(destination) : destination;
        }

        public void MoveTarget(ISkillTarget target, Vector3 position)
        {
            if (target == null || target.IsAlive == false)
                return;
            target.Transform.position = position;
        }

        public void Stun(ISkillTarget target, float seconds)
        {
            if (target == null || target.IsAlive == false)
                return;
            if (_stunCache.TryGetValue(target.Transform, out AutoCombatAI ai) == false)
            {
                ai = target.Transform.GetComponent<AutoCombatAI>();
                _stunCache[target.Transform] = ai;
            }
            ai?.Stun(seconds);
        }

        public float ThreatScore(ISkillTarget target)
            => target is RegistryTarget registry ? SkirmishBehavior.ThreatScore(registry.Entry.Attacker, registry.Health) : 0f;

        public bool IsHeroActive
        {
            get
            {
                if (_heroHealth != null && _heroHealth.IsAlive == false)
                    return false;
                return _heroAttacker == null || _heroAttacker.Enabled;
            }
        }

        public void TeleportHero(Vector3 destination)
        {
            if (_heroAi != null)
            {
                _heroAi.Teleport(destination);
            }
            else if (_hero != null)
            {
                _hero.position = destination;
            }
        }

        public void GrantHeroInvulnerability(float seconds)
        {
            _heroHealth?.GrantInvulnerability(seconds);
        }

        public void MultiplyHeroDamageTaken(float mul)
        {
            if (_heroHealth != null)
            {
                _heroHealth.DamageTakenScale *= mul;
            }
        }

        public void SetDirectionalGuard(Vector3 direction, float damageMultiplier)
        {
            _heroHealth?.SetDirectionalGuard(direction, damageMultiplier);
        }

        public int ConsumeDirectionalGuardHits() => _heroHealth != null ? _heroHealth.ConsumeDirectionalGuardHits() : 0;

        public void ClearDirectionalGuard()
        {
            _heroHealth?.ClearDirectionalGuard();
        }

        public void ApplyMonsterSlowZone(Vector3 center, float radius, float speedMul)
        {
            //# 파괴/비활성(풀 반환) 몬스터는 추적에서 제거 — 풀 OnEnable 이 스케일을 리셋한다.
            _slowed.RemoveAll(mover => mover == null || mover.isActiveAndEnabled == false);

            foreach (CharacterRegistry.Entry e in CharacterRegistry.Monsters)
            {
                if (Alive(e) == false)
                    continue;
                if (_moverCache.TryGetValue(e.Transform, out SimpleMover mover) == false)
                {
                    mover = e.Transform.GetComponent<SimpleMover>();
                    _moverCache[e.Transform] = mover;
                }
                if (mover == null)
                    continue;

                if (SkillGeometry.InSphere(e.Transform.position, center, radius))
                {
                    mover.SkillSpeedScale = speedMul;
                    if (_slowed.Contains(mover) == false)
                    {
                        _slowed.Add(mover);
                    }
                }
                else if (_slowed.Remove(mover))
                {
                    mover.SkillSpeedScale = 1f;
                }
            }
        }

        public void ClearMonsterSlowZone()
        {
            foreach (SimpleMover mover in _slowed)
            {
                if (mover != null)
                {
                    mover.SkillSpeedScale = 1f;
                }
            }
            _slowed.Clear();
        }

        public Vector3 ClampToArena(Vector3 position)
        {
            return _heroAi != null ? _heroAi.ClampToArena(position) : position;
        }

        public void BeginLeap(Vector3 destination, float duration)
        {
            if (_heroAi != null)
            {
                _heroAi.BeginLeap(destination, duration);
            }
            else if (_hero != null)
            {
                _hero.position = destination;
            }
        }

        public Vector3 MonsterCentroid(float radius)
        {
            if (CharacterRegistry.TryGetThreatCentroidMonster(HeroPosition, radius, out Vector3 c, out int n) && n > 0)
                return c;
            return HeroPosition;
        }

        //# 스냅샷 버퍼를 순회하며 데미지/넉백 적용. 이 루프에서 몬스터가 죽어 Monsters 가 수정돼도
        //# 순회 대상은 _buffer 라 안전. 반환값 = 실제 데미지를 적용한 수.
        private int ApplyAll(Vector3 origin, int amount, float knockbackStrength)
        {
            //# 적용 시점 live read — 부착된 디버프(HeroAttackDown/Weaken)가 자동 반영. null 이면 배율 1.
            //# 근접(MeleeAttacker)과 동일한 RoundToInt 라운딩. 넉백은 무변경.
            float scale = _heroAttacker != null ? _heroAttacker.PowerScale : 1f;
            int scaledAmount = Mathf.RoundToInt(amount * scale);
            int hit = 0;
            foreach (CharacterRegistry.Entry e in _buffer)
            {
                //# 수집~적용 사이 다른 효과로 죽었을 수 있으므로 재확인.
                if (Valid(e) == false)
                    continue;
                Apply(e, origin, scaledAmount, knockbackStrength);
                ++hit;
            }
            return hit;
        }

        private static bool Valid(CharacterRegistry.Entry e)
            => Alive(e) && e.IsEngaging;

        private static bool Alive(CharacterRegistry.Entry e)
            => e != null && e.Transform != null && e.Health != null && e.Health.IsAlive;

        private void Apply(CharacterRegistry.Entry e, Vector3 origin, int amount, float knockback)
        {
            //# 데미지색 스탬프 — TakeDamage 가 OnChanged 를 동기 발행하기 전에 찍어야 DamageFeedback 이 팝업/임팩트를 띄운다(스킬=영웅 흰색, 근접과 일관).
            //# Valid(e) 가 Transform 비null 보장. GetComponent 는 스킬 발동(쿨다운 게이트) 시점·대상가변이라 캐싱 불가 → 1회성 허용(MeleeAttacker 와 동일).
            e.Transform.GetComponent<LairCharacter>()?.Get<IDamageColorSink>()?.StampDamageColor(Color.white);
            e.Health.TakeDamage(amount);
            //# 망령 각성 — 받는 넉백 세기 배율 (monster-growth-currencies §3.2). 넉백 스킬이 모두 이 지점을 거친다.
            if (e.Health is Health health)
            {
                knockback *= health.KnockbackTakenMul;
            }
            if (knockback > 0f)
            {
                Vector3 away = e.Transform.position - origin;
                away.y = 0f;
                if (away.sqrMagnitude > 0.0001f)
                {
                    Vector3 pushed = e.Transform.position + away.normalized * knockback;
                    e.Transform.position = _moveClamp != null ? _moveClamp.ClampPushed(pushed) : pushed;
                }
            }
        }
    }
}

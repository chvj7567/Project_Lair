using System;
using System.Collections.Generic;
using ChvjUnityInfra;
using Lair.Data;
using UnityEngine;

namespace Lair.Character
{
    //# 근접 공격. 인스펙터 또는 Configure 로 스탯 설정.
    //# now 는 외부 주입 (Time.time 직접 참조 금지) — 테스트 가능성 확보.
    public class MeleeAttacker : MonoBehaviour, IAttacker, IEffectiveCooldown, IPendingStrikeCancel
    {
        [SerializeField] private float _range = 1.5f;
        [SerializeField] private float _cooldown = 1.0f;
        [SerializeField] private int _power = 50;

        //# 영웅 한정 흐름 역전 스위치 (§B.2). 영웅 프리팹만 true. SerializeField 라 OnEnable 리셋 불요.
        [SerializeField] private bool _deferStrike;

        //# 영웅 스킬(연막 탄) 사거리 보정 — 기본 1(무변화). 스케일·하한은 스킬 컨텍스트가 몬스터별로 설정하고 풀 재사용 시 OnEnable 이 리셋한다.
        public float RangeScale { get; private set; } = 1f;
        public float RangeFloor { get; private set; }

        public float Range => Mathf.Approximately(RangeScale, 1f) ? _range : RangeScaleMath.Compute(_range, RangeScale, RangeFloor);
        public float Cooldown => _cooldown;

        //# 버프(CooldownScale)가 반영된 실효 쿨다운 — 위협 점수(DPS)가 실제 공격 간격을 따르게 한다.
        public float EffectiveCooldown => AttackCooldownAt(Time.time);
        public int Power => _power;
        public bool DeferStrike => _deferStrike;

        //# IAttacker.Enabled — MonoBehaviour 의 enabled 와 매핑.
        //# false 면 AutoCombatAI.Update 가 교전을 보류(TryBeginAttack/TryAttack 미호출) + TryApplyStrike 도 헛스윙.
        public bool Enabled
        {
            get => enabled;
            set => enabled = value;
        }

        //# B3 — 오버레이 배율. 글로벌 버프(광폭화)/디버프(무력화·약화)가 곱셈 합성. 기본 1.0.
        public float CooldownScale { get; set; } = 1f;
        public float PowerScale { get; set; } = 1f;

        //# B3 — 공격 적중 시 발행. 역병귀 PlagueToxinOnHit · 특성(저주 누적)이 구독.
        public event Action<IHealth> OnHit;

        //# 대상별 실제 감소 HP 통지 — 범위 베기의 각 대상 포함 (도깨비불 특성 "가시 껍질" 반사 입력, monster-growth-currencies §3.4).
        public event Action<IHealth, int> OnDamageDealt;

        //# 데미지 숫자 대표색. AttackJuice 가 OnEnable 에 몸체색(영웅은 흰색) 주입. 기본 백색.
        public Color DamageColor { get; set; } = Color.white;

        //# 범위 베기(광전사) — ConfigureCleave 로 주입된 영웅만 strike 가 범위 판정. null 이면 단일 판정(기사·궁수·암살자·몬스터 불변).
        private CleaveSettings? _cleave;
        private ICleaveTargetSource _cleaveSource;
        private readonly List<IHealth> _cleaveTargets = new List<IHealth>();

        private float _lastAttackTime = float.NegativeInfinity;
        private Func<IHealth, float, float, float> _basicDamageModifier;
        private Func<float, float> _basicCooldownMultiplier;
        private Action<float> _recordBasicHit;

        //# 영웅 흐름 역전 — TryBeginAttack 가 캐싱한 strike 대상. TryApplyStrike 가 소비.
        private IHealth _pendingTarget;
        private Vector3 _pendingSelfPos;
        private Vector3 _pendingTargetPos;

        //# CHMPool 재사용 시 쿨다운 기록 + 오버레이 배율 리셋.
        private void OnEnable()
        {
            _lastAttackTime = float.NegativeInfinity;
            CooldownScale = 1f;
            PowerScale = 1f;
            RangeScale = 1f;
            RangeFloor = 0f;
            _pendingTarget = null;
            _basicDamageModifier = null;
            _basicCooldownMultiplier = null;
            _recordBasicHit = null;
        }

        internal void ConfigureBasicDamage(Func<IHealth, float, float, float> modifier)
        {
            _basicDamageModifier = modifier;
        }

        internal void ConfigureBasicHitStreak(Func<float, float> cooldownMultiplier, Action<float> recordHit)
        {
            _basicCooldownMultiplier = cooldownMultiplier;
            _recordBasicHit = recordHit;
        }

        private float AttackCooldownAt(float now)
        {
            return _cooldown * CooldownScale * (_basicCooldownMultiplier?.Invoke(now) ?? 1f);
        }

        //# 보류 중인 strike 취소 — 헛스윙 처리(쿨다운은 이미 개시 시점에 기록됨).
        public void CancelPendingStrike()
        {
            _pendingTarget = null;
        }

        //# 사거리 보정 설정/해제 — scale 1 이면 해제.
        public void SetRangeScale(float scale, float floor)
        {
            RangeScale = scale;
            RangeFloor = floor;
        }

        //# BattleController 가 HeroArchetype_Cleave row 가 있는 영웅에만 호출. 풀 재사용 시 스폰마다 다시 주입한다.
        public void ConfigureCleave(CleaveSettings settings, ICleaveTargetSource source)
        {
            _cleave = settings;
            _cleaveSource = source;
        }

        //# 테스트 또는 런타임 동적 설정.
        public void Configure(float range, float cooldown, int power)
        {
            _range = range;
            _cooldown = cooldown;
            _power = power;
        }

        //# 몬스터(DeferStrike=false) 즉시 경로 — 현행 100% 보존. 검사+데미지+OnHit 일체.
        public bool TryAttack(IHealth target, Vector3 selfPos, Vector3 targetPos, float now)
        {
            if (target == null || target.IsAlive == false) return false;
            float dist = Vector3.Distance(selfPos, targetPos);
            if (dist > Range) return false;
            if (now - _lastAttackTime < AttackCooldownAt(now))
                return false;

            _lastAttackTime = now;
            if (ApplyDamage(target, dist) > 0)
            {
                _recordBasicHit?.Invoke(now);
            }
            return true;
        }

        //# 영웅 흐름 역전 — 개시 판정 (§2.4·§2.4-a). 사거리·쿨다운[CooldownScale 개시시점]·타겟 유효 검사.
        //# 통과 시 쿨다운 기록 + 타겟 캐싱. 데미지 적용 안 함.
        public bool TryBeginAttack(IHealth target, Vector3 selfPos, Vector3 targetPos, float now)
        {
            if (target == null || target.IsAlive == false) return false;
            float dist = Vector3.Distance(selfPos, targetPos);
            if (dist > Range) return false;
            if (now - _lastAttackTime < _cooldown * CooldownScale) return false;

            _lastAttackTime = now;
            _pendingTarget = target;
            _pendingSelfPos = selfPos;
            _pendingTargetPos = targetPos;
            return true;
        }

        //# 영웅 흐름 역전 — strike 프레임 (§2.4·§2.4-a·§2.5). 캐싱 타겟 사거리·생존 재검사 후 데미지[PowerScale strike시점].
        //# 재검사 실패(이탈/사망)면 헛스윙 — 데미지 없이 false. 쿨다운은 이미 개시 시점 기록되어 다음 공격 정상.
        public bool TryApplyStrike(float now)
        {
            IHealth target = _pendingTarget;
            _pendingTarget = null;
            //# disabled(TimeStop 등) 중엔 개시 후 캐싱된 strike 도 헛스윙 — 공격 도중 정지 시 1타 누수 차단.
            if (enabled == false) return false;
            if (target == null || target.IsAlive == false) return false;
            float dist = Vector3.Distance(_pendingSelfPos, _pendingTargetPos);
            if (dist > Range) return false;

            if (_cleave.HasValue && _cleaveSource != null)
            {
                ApplyCleave(target, _cleave.Value);
            }
            else
            {
                ApplyDamage(target, dist);
            }
            return true;
        }

        //# 범위 베기 — 영웅 중심 반경 안 가까운 순 최대 N마리, 첫 대상 100% · 나머지 SecondaryMul. 대상이 없으면(목표가 레지스트리 밖) 단일 판정.
        //# OnHit 은 베기 1회당 1번(첫 대상) — 피격 연출·애니 구독자가 대상 수만큼 중복 발화하지 않게.
        private void ApplyCleave(IHealth primary, CleaveSettings cleave)
        {
            Vector3 center = transform.position;
            if (_cleaveSource.CollectNearest(center, cleave.Radius, cleave.MaxTargets, _cleaveTargets) == 0)
            {
                ApplyDamage(primary, Vector3.Distance(center, _pendingTargetPos));
                return;
            }

            HeroSkillFx.SpawnAt(EVisual.BerserkerSlashFx, center, 1f);
            for (int i = 0; i < _cleaveTargets.Count; ++i)
            {
                DealDamage(_cleaveTargets[i], cleave.DamageMulOf(i), 0f);
            }
            OnHit?.Invoke(_cleaveTargets[0]);
            CHMSound.Instance?.Play(EAudio.Hit);
        }

        //# 데미지 색 스탬프 + TakeDamage[PowerScale] + OnHit. 즉시/strike 공통.
        //# PowerScale 은 호출 시점에 읽힘 — strike 경로면 strike 순간 배율(§2.4-a).
        private int ApplyDamage(IHealth target, float distance)
        {
            int damage = DealDamage(target, 1f, distance);
            OnHit?.Invoke(target);
            //# 데미지 임팩트 SFX — 영웅·몬스터 근접 공격 공통 경로. 5분 자동전투 동안 빈번(후속 throttle 검토 여지).
            CHMSound.Instance?.Play(EAudio.Hit);
            return damage;
        }

        //# 데미지 색 스탬프 + TakeDamage[PowerScale x mul 단일 반올림]. 단일/범위 공통.
        private int DealDamage(IHealth target, float mul, float distance)
        {
            //# 데미지 숫자 색 스탬프 — TakeDamage 가 OnChanged 를 동기 발행하기 전에 찍어야 한다.
            if (target is Component tc && tc != null)
                tc.GetComponent<LairCharacter>()?.Get<IDamageColorSink>()?.StampDamageColor(DamageColor);

            int before = target.Current;
            float damage = _power * PowerScale * mul;
            damage = _basicDamageModifier?.Invoke(target, distance, damage) ?? damage;
            if (target is Health health && health.HasDirectionalGuard)
            {
                health.TakeDamageFrom(Mathf.RoundToInt(damage), transform.position);
            }
            else
            {
                target.TakeDamage(Mathf.RoundToInt(damage));
            }
            //# 실제로 깎인 HP (받는 피해 배율·회피·무적 반영).
            int dealt = Mathf.Max(0, before - target.Current);
            OnDamageDealt?.Invoke(target, dealt);
            return dealt;
        }
    }
}

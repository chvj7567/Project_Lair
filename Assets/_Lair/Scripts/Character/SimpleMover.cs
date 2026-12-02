using System;
using Lair.Battle;
using UnityEngine;

namespace Lair.Character
{
    //# Vector3.MoveTowards 기반 단순 추적. Rigidbody 있으면 MovePosition 사용, 없으면 transform.position 폴백.
    //# _clampZone 비-null 이면 next 좌표를 BattleZone.ClampInside 로 클램프 — 영웅 한정 (몬스터는 null).
    public class SimpleMover : MonoBehaviour, IMover, IMoveClamp, IPursuitMover
    {
        [SerializeField] private float _speed = 3f;
        //# 몬스터 캡슐 콜라이더 깊은 겹침 시 PhysX depenetration 폭발 방지 — 분리 속도 상한.
        //# 0 금지(영구 정체). 프리팹 미편집 — Dynamic Rigidbody 만 Awake 에서 적용.
        [SerializeField] private float _maxDepenetrationVelocity = 1f;
        //# 런타임 주입 — BindClampZone 으로 설정. 인스펙터 와이어링은 풀 Pop 시 reference broken 이라 사용 안 함.
        [SerializeField] private BattleZone _clampZone;
        private bool _moving;
        private Vector3 _target;
        private Rigidbody _rigidbody;
        private Func<float, float, float> _pursuitSpeedMultiplier;
        private bool _pursuing;
        private float _pursuitRange;

        public float Speed
        {
            get => _speed;
            set => _speed = value;
        }

        //# 카드 리뉴얼 v0.6 [B2] — 일시 속도 배율 오버레이. MonsterBuffService 가 매 tick 재설정.
        //# 기본 1.0. SwarmSpeed buff 활성 중 1.3 곱연산 → FixedUpdate 의 effectiveSpeed 계산에 반영.
        public float SpeedScale { get; set; } = 1f;

        //# 스테이지 규칙(사냥꾼의 덫) 속도 배율 — MonsterBuffService 가 SpeedScale 을 매 tick 1 로 리셋하므로 별도 채널로 곱한다. 기본 1.0.
        public float RuleSpeedScale { get; set; } = 1f;

        //# 영웅 스킬(연막 탄) 속도 배율 — 규칙 채널(RuleSpeedScale)과 분리해 서로 덮어쓰지 않는다. 기본 1.0.
        public float SkillSpeedScale { get; set; } = 1f;

        //# B3 — MoveTo 후 Stop 전까지 true. 출혈 카드가 영웅 이동 판정에 사용.
        public bool IsMoving => _moving;

        private void Awake()
        {
            _rigidbody = GetComponent<Rigidbody>();
            //# 몬스터(Dynamic)는 MovePosition + 분리 속도 캡 적용. 영웅(Kinematic)도 MovePosition 으로 이동하나
            //# depenetration 캡은 kinematic body 라 무력(동작 무해).
            if (_rigidbody != null)
            {
                _rigidbody.maxDepenetrationVelocity = _maxDepenetrationVelocity;
            }
        }

        //# [B2] 풀 재사용 시 SpeedScale 잔존 방지.
        //# 풀 재사용 시 _moving 잔존 방지(Rule 03 §4) — 직전 배틀에서 이동 중 Push 되면
        //# 재사용처가 Mover 를 곧바로 비활성화할 때(마을 쇼케이스 등) walk 애니가 고착된다.
        private void OnEnable()
        {
            SpeedScale = 1f;
            RuleSpeedScale = 1f;
            SkillSpeedScale = 1f;
            _moving = false;
            _pursuing = false;
            _pursuitSpeedMultiplier = null;
        }

        internal void ConfigurePursuitSpeed(Func<float, float, float> multiplier)
        {
            _pursuitSpeedMultiplier = multiplier;
        }

        void IPursuitMover.MoveToPursuit(Vector3 target, float attackRange)
        {
            MoveTo(target);
            _pursuing = true;
            _pursuitRange = attackRange;
        }

        public void MoveTo(Vector3 target)
        {
            _target = target;
            _moving = true;
            _pursuing = false;
        }

        public void Stop()
        {
            _moving = false;
        }

        //# IMoveClamp — 영웅 한정 zone 클램프. zone 미할당이면 입력 그대로.
        public Vector3 ClampPosition(Vector3 position)
        {
            return _clampZone != null ? _clampZone.ClampInside(position) : position;
        }

        public Vector3 ClampPushed(Vector3 position)
        {
            return _clampZone != null ? _clampZone.ClampSpawn(position) : position;
        }

        //# 런타임 주입 — BattleController.SpawnHero 가 Pop 직후 호출. null 도 허용 (몬스터 또는 폴백 해제).
        public void BindClampZone(BattleZone zone)
        {
            _clampZone = zone;
        }

        private void FixedUpdate()
        {
            if (_moving == false)
                return;

            //# [B2] effectiveSpeed = base × SpeedScale. SwarmSpeed buff 활성 시 1.3 배수.
            float effectiveSpeed = _speed * SpeedScale * RuleSpeedScale * SkillSpeedScale;
            if (_pursuing && _pursuitSpeedMultiplier != null)
            {
                effectiveSpeed *= _pursuitSpeedMultiplier(Vector3.Distance(transform.position, _target), _pursuitRange);
            }
            Vector3 next = Vector3.MoveTowards(transform.position, _target, effectiveSpeed * Time.fixedDeltaTime);
            //# Y 평면 고정 — 캐릭터가 카메라 각도로 떠오르지 않도록
            next.y = 0f;

            //# 영웅 한정 zone-clamp — _clampZone 미할당이면 무동작.
            if (_clampZone != null)
                next = _clampZone.ClampInside(next);

            if (_rigidbody != null)
            {
                _rigidbody.MovePosition(next);
            }
            else
            {
                transform.position = next;
            }
        }
    }
}

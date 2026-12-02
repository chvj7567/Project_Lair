using UnityEngine;
using Lair.Data;

namespace Lair.Character
{
    //# 자동전투 행동 — 인터페이스 5개 조합으로만 동작.
    //# 영웅/몬스터 공통. ITargetProvider 구현체로 진영이 결정됨.
    //# AI 결정(MoveTo/Stop)을 같은 프레임의 애니 Tick(Driver)보다 먼저 — IsMoving 1프레임 지연 슬라이드 제거.
    [DefaultExecutionOrder(-10)]
    [RequireComponent(typeof(LairCharacter))]
    [RequireComponent(typeof(SimpleMover))]
    [RequireComponent(typeof(Health))]
    [RequireComponent(typeof(MeleeAttacker))]
    [RequireComponent(typeof(SimpleRotator))]
    public class AutoCombatAI : MonoBehaviour
    {
        private IMover _mover;
        private IHealth _health;
        private IAttacker _attacker;
        private ITargetProvider _targetProvider;
        private IRotator _rotator;
        //# 영웅 이동 영역 클램프(BattleZone) — 도약이 SimpleMover 와 같은 경계를 지키게 한다. 몬스터는 SimpleMover 의 zone 이 null 이라 통과.
        private IMoveClamp _moveClamp;

        //# 영웅 공격 게이트 (hero-animation-timing-sync §3.2). 영웅 프리팹만 부착 → 몬스터는 null(보류 미적용).
        private IAttackGate _attackGate;

        //# 스폰 게이트 (§1.2). 영웅 한정 — spawn 모션 재생 중 교전/이동 보류.
        //# 3D 라이브 실측상 OnSpawnAnimEnd 는 발화하지 않고 이 값이 실제 교전 개시 시각을 정한다(hero-2d-conversion §5.3.1).
        //# 몬스터(DeferStrike=false)는 무시. 풀 재사용 대비 OnEnable 리셋.
        [SerializeField] private float _spawnGateFallback = 1.8f;
        private bool _spawnGateOpen;
        private float _enabledTime;

        //# B3 — 공포 카드. true 면 주변 위협 무리의 반대 방향으로 도주, 공격 안 함.
        public bool FleeMode { get; set; }

        //# 도주 시 위협 centroid 를 모으는 반경. 포위 상황에서 진동(갇힘) 방지.
        [SerializeField] private float _fleeThreatRadius = 4f;

        //# A-2 도주 방향 시간감쇠 rate. 1-exp(-rate·dt) 로 프레임 독립 수렴. τ=1/rate (기획서 §2.2: 5.0=τ0.2s).
        [SerializeField] private float _fleeTurnSmoothing = 5f;
        //# 감쇠된 도주 단위방향(지속). FaceDirection/MoveTo 에 사용. OnEnable·FleeMode 진입 시 리셋/스냅.
        private Vector3 _fleeDirSmoothed;
        //# 이전 프레임 FleeMode — false→true 전이에서 _fleeDirSmoothed 를 raw 로 스냅(stale lerp 방지).
        private bool _wasFleeing;

        //# B 영웅 중앙 끌림 — 영웅 프리팹만 true(몬스터 기본 false → 동작 불변). 명시 플래그로 영웅 식별.
        [SerializeField] private bool _centerPullEnabled;
        //# 사이클 주기(s) / 그 중 중앙이동 창 길이(s) / 중앙거리 deadzone(units). 기획서 §3.1·§3.2.
        [SerializeField] private float _centerPullInterval = 3f;
        [SerializeField] private float _centerPullDuration = 1f;
        [SerializeField] private float _centerPullDeadzone = 3f;
        //# [0,interval) 사이클 위상 타이머. [0,duration) 구간이 중앙이동 창. OnEnable 리셋.
        private float _centerPullTimer;

        //# 교전 히스테리시스 — 사거리 경계 Move/Stop 매 프레임 토글(동기 stop-go) 방지.
        //# dist<=Range 면 교전 진입, 교전 중엔 dist>Range+버퍼 여야 해제 (6종·영웅 공통 절대값).
        [SerializeField] private float _engageBuffer = 0.5f;
        private bool _engaged;

        //# 영웅 한정 타겟 고정 — 영웅 프리팹만 true(몬스터 기본 false → 매 프레임 최근접 유지, 동작 불변).
        [SerializeField] private bool _targetHysteresisEnabled;
        //# 새 후보가 현재 타겟보다 이 거리(units) 이상 가까울 때만 교체. 등거리 깜빡임 흡수 밴드(기획서 §3).
        [SerializeField] private float _retargetMargin = 1.5f;
        //# 현재 고정된 타겟 + HP 참조. OnEnable 리셋. 사망/소멸/멀어짐 시 교체.
        private Transform _currentTarget;
        private IHealth _currentTargetHealth;

        //# 카이팅(궁수, chapter-system §5.3) — Kiter 영웅만 ConfigureKite 로 생성. null 이면 기사/몬스터 경로(코드 동작 불변).
        private KiteBehavior _kite;
        private INearestThreatProvider _threatProbe;

        //# 회피 도약 이동 소유권(§5.3 #7) — 도약 중엔 AI 가 이동 명령을 내리지 않고 이 보간이 위치를 쥔다.
        private float _leapRemain;
        private float _leapDuration;
        private Vector3 _leapStart;
        private Vector3 _leapDestination;

        public bool IsLeaping => _leapRemain > 0f;

        //# 습격-이탈(암살자, chapter-3-hero §3.3) — Skirmisher 영웅만 ConfigureSkirmish 로 생성. null 이면 기사/궁수/몬스터 경로(코드 동작 불변).
        private SkirmishBehavior _skirmish;
        private ISkirmishThreatProvider _skirmishProbe;
        private IInvulnerable _invulnerable;
        private readonly System.Collections.Generic.List<SkirmishCandidate> _skirmishCandidates = new System.Collections.Generic.List<SkirmishCandidate>();
        private Transform _skirmishTarget;

        //# 군집 돌진(광전사, chapter-4 §3.3) — Charger 영웅만 ConfigureCharge 로 생성. null 이면 기사/궁수/암살자/몬스터 경로(코드 동작 불변).
        private ChargeBehavior _charge;
        private IClusterTargetProvider _clusterProbe;
        private readonly System.Collections.Generic.List<ClusterCandidate> _chargeCandidates = new System.Collections.Generic.List<ClusterCandidate>();
        private Transform _chargeTarget;
        private IHealth _chargeHealth;

        //# 응징 표적(성기사, chapter-5 §3.3) - Guardian 영웅만 ConfigureGuard 로 생성. null 이면 다른 영웅/몬스터 경로(코드 동작 불변).
        private GuardBehavior _guard;
        private IDebuffSourceEvents _guardSource;

        //# 기절(심판의 망치) - 남은 시간 동안 이동·공격 모두 정지. 어떤 AI 에도 적용 가능한 공통 게이트, OnEnable 리셋.
        private float _stunRemain;

        public bool IsStunned => _stunRemain > 0f;

        //# seconds 만큼 기절 - 이미 기절 중이면 더 긴 쪽을 유지(중첩 연장 없음).
        public void Stun(float seconds)
        {
            _stunRemain = Mathf.Max(_stunRemain, seconds);
        }

        //# 이번 프레임 해석된 교전 표적 - 심판의 망치 같은 스킬이 "현재 표적"을 물을 때 사용. OnEnable 리셋.
        private Transform _lastTarget;
        private IHealth _lastTargetHealth;

        //# BattleController 가 aiType == Guardian 영웅에 HeroArchetype_Guard 설정 + 디버프 가해 통지원(HeroAuraRunner)을 주입.
        //# 풀 재사용이라 스폰마다 호출 - 이전 구독을 먼저 해제한다. AI 가 비활성화돼도 구독은 유지(OnDestroy 에서 해제).
        public void ConfigureGuard(GuardSettings settings, IDebuffSourceEvents source)
        {
            if (_guardSource != null)
            {
                _guardSource.OnDebuffedBy -= HandleDebuffedBy;
            }
            _guard = new GuardBehavior(settings);
            _guardSource = source;
            if (_guardSource != null)
            {
                _guardSource.OnDebuffedBy += HandleDebuffedBy;
            }
        }

        private void HandleDebuffedBy(Transform source, IHealth sourceHealth)
        {
            _guard?.NotifyDebuffedBy(source, sourceHealth, Time.time);
        }

        private void OnDestroy()
        {
            if (_guardSource != null)
            {
                _guardSource.OnDebuffedBy -= HandleDebuffedBy;
            }
        }

        //# 현재 교전 표적이 살아있으면 true - 스킬이 표적 위치를 조회한다.
        public bool TryGetCurrentTarget(out Transform target)
        {
            target = null;
            if (_lastTarget == null || _lastTargetHealth == null || _lastTargetHealth.IsAlive == false || _lastTarget.gameObject.activeInHierarchy == false)
                return false;
            target = _lastTarget;
            return true;
        }

        //# BattleController 가 aiType == Charger 영웅에 HeroArchetype_Charge 설정을 주입. 풀 재사용 시 OnEnable 이 상태만 리셋.
        public void ConfigureCharge(ChargeSettings settings)
        {
            _charge = new ChargeBehavior(settings);
        }

        //# 스킬(사슬 갈고리)이 군집을 키운 직후 목표 교체를 seconds 동안 막는다 — Charger 가 아니면 무동작.
        public void SuspendRetarget(float seconds)
        {
            _charge?.SuspendRetarget(Time.time, seconds);
        }

        //# 슬립 아레나 소프트 반경 — 미구성(기사/궁수)이면 0(제한 없음).
        public float SkirmishArenaSoftRadius => _skirmish != null ? _skirmish.Settings.ArenaSoftRadius : 0f;

        //# BattleController 가 aiType == Skirmisher 영웅에 HeroArchetype_Skirmish 설정을 주입. 풀 재사용 시 OnEnable 이 상태만 리셋.
        public void ConfigureSkirmish(SkirmishSettings settings)
        {
            _skirmish = new SkirmishBehavior(settings);
        }

        //# 스킬(연막 탄)이 시전 직후 슬립을 쿨다운 무시로 1회 요청 — Skirmisher 가 아니면 무동작.
        public void RequestSlip()
        {
            _skirmish?.RequestForcedSlip();
        }

        //# 순간이동(그림자 습격) — 진행 중 도약을 끊고 destination(이동 경계 안으로 보정)으로 즉시 이동.
        public void Teleport(Vector3 destination)
        {
            Vector3 position = _moveClamp != null ? _moveClamp.ClampPosition(destination) : destination;
            position.y = transform.position.y;
            _leapRemain = 0f;
            //# 공격 모션 중 순간이동하면 낡은 위치 기준 strike 가 남지 않게 취소하고 공격 락도 푼다.
            (_attacker as IPendingStrikeCancel)?.CancelPendingStrike();
            _attackGate?.EndAttack();
            transform.position = position;
            _mover?.Stop();
        }

        //# 카이팅 아레나 소프트 반경 — 회피 도약 목적지 클램프용. 카이팅 미구성(기사)이면 0(제한 없음).
        public float KiteArenaSoftRadius => _kite != null ? _kite.Settings.ArenaSoftRadius : 0f;

        //# BattleController 가 aiType == Kiter 영웅에 HeroArchetype_Kite 설정을 주입. 풀 재사용 시 OnEnable 이 상태만 리셋.
        public void ConfigureKite(KiteSettings settings)
        {
            _kite = new KiteBehavior(settings);
        }

        //# 도약 목적지 보정 — 카이팅 아레나 소프트 반경 안으로, 그리고 BattleZone 이동 경계 안으로(SimpleMover 와 같은 경계).
        public Vector3 ClampToArena(Vector3 position)
        {
            float softRadius = _skirmish != null ? SkirmishArenaSoftRadius : _charge != null ? _charge.Settings.ArenaSoftRadius : KiteArenaSoftRadius;
            Vector3 clamped = KiteBehavior.ClampToRadius(position, softRadius);
            return _moveClamp != null ? _moveClamp.ClampPosition(clamped) : clamped;
        }

        //# 회피 도약 시작 — duration 동안 현재 위치에서 destination 으로 선형 이동, 그동안 AI 이동 명령 중단.
        public void BeginLeap(Vector3 destination, float duration)
        {
            _leapStart = transform.position;
            _leapDestination = destination;
            _leapDuration = Mathf.Max(0.01f, duration);
            _leapRemain = _leapDuration;
            _mover?.Stop();
        }

        private void Awake()
        {
            LairCharacter character = GetComponent<LairCharacter>();
            _mover = character.Get<IMover>();
            _health = character.Get<IHealth>();
            _attacker = character.Get<IAttacker>();
            _targetProvider = character.Get<ITargetProvider>();
            _rotator = character.Get<IRotator>();
            _attackGate = character.Get<IAttackGate>();   //# null=몬스터(보류 로직 미적용)
            _threatProbe = character.Get<INearestThreatProvider>();   //# null=기사·몬스터(카이팅 미사용)
            _moveClamp = character.Get<IMoveClamp>();
            _skirmishProbe = character.Get<ISkirmishThreatProvider>();   //# null=기사·궁수·몬스터
            _clusterProbe = character.Get<IClusterTargetProvider>();   //# null=기사·궁수·암살자·몬스터
            _invulnerable = character.Get<IInvulnerable>();
        }

        //# 풀 재사용 시 도주 상태 잔존 방지 + 초기 방향 스냅.
        //# Vector3.zero 가 ring 중심 → 스폰 직후 몬스터는 영웅(중심)을 바라보고 출발.
        private void OnEnable()
        {
            FleeMode = false;
            _engaged = false;   //# 풀 재사용 + enabled=true 전환 시 교전 상태 잔존 방지
            //# A-3 풀 재사용 시 도주 감쇠 상태 잔존 방지 — 다음 진입에서 raw 로 재스냅.
            _fleeDirSmoothed = Vector3.zero;
            _wasFleeing = false;
            //# B 풀 재사용 시 중앙 끌림 사이클 위상 잔존 방지.
            _centerPullTimer = 0f;
            //# 풀 재사용 시 이전 고정 타겟 잔존 방지(영웅 한정 히스테리시스).
            _currentTarget = null;
            _currentTargetHealth = null;
            //# 카이팅 상태·도약 잔존 방지(Kiter 한정, 기사는 _kite null).
            _kite?.Reset();
            //# 습격 상태·표적 잔존 방지(Skirmisher 한정).
            _skirmish?.Reset();
            _skirmishTarget = null;
            //# 군집 돌진 상태·목표 잔존 방지(Charger 한정).
            _charge?.Reset();
            _chargeTarget = null;
            _chargeHealth = null;
            //# 응징 표적·현재 표적 잔존 방지(Guardian 한정 / 공통 조회용).
            _guard?.Reset();
            _stunRemain = 0f;
            _lastTarget = null;
            _lastTargetHealth = null;
            _leapRemain = 0f;
            //# 스폰 게이트 — 영웅(DeferStrike)만 닫고 시작. 몬스터는 게이트 검사 자체를 건너뛰므로 무관.
            _spawnGateOpen = false;
            _enabledTime = Time.time;
            _rotator?.SnapToDirection(Vector3.zero - transform.position);
        }

        //# OnSpawnAnimEnd relay(§B4) 가 호출 — 영웅 spawn 게이트 open. 몬스터는 호출되지 않음.
        public void OpenSpawnGate() => _spawnGateOpen = true;

        //# 영웅 spawn 게이트가 열렸는가 — 닫힘이면 교전/이동 보류. fallback 초과 시 강제 open(이벤트 유실 안전망).
        //# 몬스터(DeferStrike=false)는 항상 true 취급(게이트 무시).
        private bool IsSpawnGatePassed()
        {
            if (_attacker == null || _attacker.DeferStrike == false) return true;
            if (_spawnGateOpen) return true;
            if (Time.time - _enabledTime >= _spawnGateFallback)
            {
                _spawnGateOpen = true;
                return true;
            }
            return false;
        }

        private void Update()
        {
            //# Dead — 마지막 yaw 유지 (회전 명령 없음).
            if (_health == null || _health.IsAlive == false)
            {
                _mover?.Stop();
                return;
            }
            if (_targetProvider == null) return;

            //# 기절 - 도약/교전/이동 전부 보류(Enabled 게이트와 같은 완전 정지).
            if (_stunRemain > 0f)
            {
                _stunRemain -= Time.deltaTime;
                _mover.Stop();
                return;
            }

            //# A-3 비도주 프레임마다 스냅 플래그 해제 — 아래 가드(TimeStop/게이트/no-target)에 막혀도
            //# 다음 FleeMode 재진입이 stale 방향 lerp 대신 raw 스냅하도록 보장.
            if (FleeMode == false)
            {
                _wasFleeing = false;
            }

            //# IAttacker.Enabled=false (TimeStop 등) — 완전 정지: 교전/이동/회전 모두 보류.
            //# AutoCombatAI 는 공격 시도(TryBeginAttack/TryAttack)의 단일 진입점 — 여기서 막아야 공격이 실제로 멈춘다.
            if (_attacker != null && _attacker.Enabled == false)
            {
                _mover.Stop();
                return;
            }

            //# 회피 도약 중 — 이동 소유권은 도약 보간(§5.3 #7). TimeStop(위 Enabled 게이트) 중엔 도달하지 못해 도약도 멈춘다.
            //# 기사/몬스터는 _leapRemain 이 항상 0 이라 통과.
            if (_leapRemain > 0f)
            {
                TickLeap();
                return;
            }

            //# 영웅 스폰 게이트 — spawn 모션 재생 중엔 교전/이동/도주 모두 보류(§1.2). 몬스터는 즉시 통과.
            if (IsSpawnGatePassed() == false)
            {
                _mover.Stop();
                return;
            }

            //# 영웅 공격 중(IsAttacking) — windup~recovery 동안 다음 공격 보류 + 이동 정지(§3.2). 몬스터는 게이트 null.
            if (_attackGate != null && _attackGate.IsAttacking)
            {
                _mover.Stop();
                return;
            }

            //# Idle (타겟 없음) — 마지막 yaw 유지.
            if (_targetProvider.TryFindNearest(transform.position, out Transform candidate, out IHealth candidateH) == false)
            {
                _currentTarget = null;
                _currentTargetHealth = null;
                _lastTarget = null;
                _lastTargetHealth = null;
                _mover.Stop();
                return;
            }

            //# 영웅(히스테리시스 ON): 현재 타겟 고정 후 margin 초과 시만 교체. 몬스터(OFF): 매 프레임 최근접(불변).
            Transform t;
            IHealth th;
            //# Guardian 응징 잠금이 일반 고정 타깃보다 우선 - 잠금 표적을 고정 타깃으로 승격해 만료 후엔 일반 규칙(최근접 + margin)으로 이어진다.
            if (_guard != null && _guard.TryGetLockedTarget(Time.time, out Transform lockedTarget, out IHealth lockedHealth))
            {
                t = lockedTarget;
                th = lockedHealth;
                _currentTarget = lockedTarget;
                _currentTargetHealth = lockedHealth;
            }
            else if (_targetHysteresisEnabled)
            {
                t = ResolveStickyTarget(candidate, candidateH, out th);
            }
            else
            {
                t = candidate;
                th = candidateH;
            }
            _lastTarget = t;
            _lastTargetHealth = th;

            //# B3 공포 (Fleeing) — 주변 위협 centroid 의 반대 방향으로 도주, 공격 X.
            //# A-1 centroid 는 Engaging 무관(반경 내 전체)로 집계해 교전 토글 진동원 제거.
            //# A-2 raw 단위방향을 _fleeDirSmoothed 로 시간감쇠 → 프레임당 뒤집힘을 8%만 반영(기획서 §2.2).
            if (FleeMode)
            {
                Vector3 fleeDir = transform.position - t.position;
                if (_targetProvider.TryGetFleeCentroid(
                        transform.position, _fleeThreatRadius, out Vector3 centroid, out int count)
                    && count > 0)
                {
                    Vector3 fromCentroid = transform.position - centroid;
                    //# centroid 가 자기 위치와 거의 일치(대칭 포위)면 0벡터 → 최근접 fallback 유지.
                    if (fromCentroid.sqrMagnitude > 0.0001f)
                    {
                        fleeDir = fromCentroid;
                    }
                }
                //# 단위방향만 감쇠(magnitude 가 turn rate 에 새지 않게). 0벡터면 직전 smoothed 유지.
                Vector3 rawDir = fleeDir.sqrMagnitude > 0.0001f ? fleeDir.normalized : _fleeDirSmoothed;
                //# A-3 FleeMode 진입 순간(false→true) raw 로 스냅 — 이전 stale 값에서 lerp 시작 방지.
                if (_wasFleeing == false)
                {
                    _fleeDirSmoothed = rawDir;
                }
                else
                {
                    float k = 1f - Mathf.Exp(-_fleeTurnSmoothing * Time.deltaTime);
                    _fleeDirSmoothed += (rawDir - _fleeDirSmoothed) * k;
                }
                _wasFleeing = true;

                Vector3 dir = _fleeDirSmoothed.sqrMagnitude > 0.0001f ? _fleeDirSmoothed.normalized : rawDir;
                Vector3 away = transform.position + dir * 5f;
                //# 도주 — 방향이 이미 _fleeDirSmoothed 로 평활화됨 + A-3 재진입 스냅 계약 → 즉시 스냅 유지(현행).
                _rotator?.FaceDirection(dir);
                _mover.MoveTo(away);
                return;
            }

            //# B 영웅 중앙 끌림 — 사망/TimeStop/스폰·공격 게이트 통과 + 비도주 상태에서만.
            //# 3초 주기 중 첫 1초 창은 중앙(원점 XZ)으로 이동 우선·공격 보류. deadzone 안이면 창 미발동(이동만 생략).
            //# 광전사(Charger)·성기사(Guardian)는 중앙 끌림을 쓰지 않는다 — 프리팹 플래그와 무관하게 코드로 끈다.
            if (_centerPullEnabled && _charge == null && _guard == null)
            {
                _centerPullTimer += Time.deltaTime;
                if (_centerPullTimer >= _centerPullInterval)
                {
                    _centerPullTimer -= _centerPullInterval;
                }

                //# 중앙까지 XZ 거리 — 원점은 y=0 이고 런타임 위치도 y=0(SimpleMover)이라 일치하나 명시적으로 평면 계산.
                Vector3 toCenter = Vector3.zero - transform.position;
                toCenter.y = 0f;
                bool inWindow = _centerPullTimer < _centerPullDuration;
                if (inWindow && toCenter.magnitude > _centerPullDeadzone)
                {
                    //# 중앙끌림 — 비전투 재정렬. Smooth 로 180° 홱 돌기 제거(영웅).
                    _rotator?.FaceDirection(toCenter, FacingMode.Smooth);
                    //# MoveTo(원점) — MoveTowards 가 중앙에서 감속·정지(과주행 없음, 기획서 §3.2).
                    _mover.MoveTo(Vector3.zero);
                    return;
                }
            }

            //# 카이팅(Kiter 영웅 한정) — 공포(FleeMode)·중앙 끌림(프리팹 플래그 off) 뒤, 일반 교전/이동 앞(§5.3 #1). 기사는 _kite null 이라 아래 경로 그대로.
            if (_kite != null)
            {
                UpdateKite(t, th);
                return;
            }

            //# 습격-이탈(Skirmisher 영웅 한정) — 같은 자리(교전/이동 앞). 기사·궁수는 _skirmish null 이라 아래 경로 그대로.
            if (_skirmish != null)
            {
                UpdateSkirmish(t, th);
                return;
            }

            //# 군집 돌진(Charger 영웅 한정) — 같은 자리. 기사·궁수·암살자는 _charge null 이라 아래 경로 그대로.
            if (_charge != null)
            {
                UpdateCharge(t, th);
                return;
            }

            float dist = Vector3.Distance(transform.position, t.position);
            float range = _attacker.Range;

            //# 히스테리시스 — 미교전: 사거리 닿으면 진입 / 교전: 버퍼 밖으로 벗어나야 해제.
            if (_engaged)
            {
                if (dist > range + _engageBuffer)
                {
                    _engaged = false;
                }
            }
            else
            {
                if (dist <= range)
                {
                    _engaged = true;
                }
            }

            if (_engaged)
            {
                //# Attacking — 정지 + 타겟 향해 회전. 교전은 AttackAligned — 영웅만 즉시 스냅(공격 정렬), 몬스터는 보간.
                _rotator?.FaceDirection(t.position - transform.position, FacingMode.AttackAligned);
                _mover.Stop();

                //# DeferStrike 분기 (§B.2) — 몬스터: 즉시 데미지(현행). 영웅: 개시 판정 → 게이트가 strike 까지 데미지 지연.
                if (_attacker.DeferStrike == false)
                {
                    _attacker.TryAttack(th, transform.position, t.position, Time.time);
                }
                else if (_attacker.TryBeginAttack(th, transform.position, t.position, Time.time))
                {
                    //# 개시 성공 — 게이트가 IsAttacking=true + 공격 애니 트리거 개시 신호 발행(§2.7 ②).
                    _attackGate?.BeginAttack();
                }
            }
            else
            {
                //# Moving — 이동 목표(=타겟) 방향. 즉시 스냅(AttackAligned 위임) — 히스테리시스가 등거리 깜빡임 흡수(기획서 §2).
                _rotator?.FaceDirection(t.position - transform.position);
                if (_mover is IPursuitMover pursuitMover)
                {
                    pursuitMover.MoveToPursuit(t.position, range);
                }
                else
                {
                    _mover.MoveTo(t.position);
                }
            }
        }

        //# 도약 보간 — Time.deltaTime 기반(일시정지 중 정지). 끝나면 소유권 반환.
        private void TickLeap()
        {
            _leapRemain -= Time.deltaTime;
            float progress = 1f - Mathf.Clamp01(_leapRemain / _leapDuration);
            Vector3 position = Vector3.Lerp(_leapStart, _leapDestination, progress);
            position.y = transform.position.y;
            //# 직접 대입이 SimpleMover 의 BattleZone 클램프를 우회하지 않도록 같은 경계를 통과시킨다.
            if (_moveClamp != null)
            {
                position = _moveClamp.ClampPosition(position);
            }
            transform.position = position;
            _mover?.Stop();
        }

        //# 카이팅 한 프레임 — 월드 입력을 수집해 KiteBehavior 에 넘기고 상태별 이동·사격을 수행(로직은 KiteBehavior).
        private void UpdateKite(Transform target, IHealth targetHealth)
        {
            Vector3 position = transform.position;
            KiteInput input = new KiteInput
            {
                Position = position,
                TargetDist = Vector3.Distance(position, target.position),
                Range = _attacker.Range,
                EngageBuffer = _engageBuffer,
            };

            Transform nearest = null;
            IHealth nearestHealth = null;
            if (_threatProbe != null && _threatProbe.TryFindNearestThreat(position, out nearest, out nearestHealth))
            {
                input.HasThreat = true;
                input.NearestThreatPos = nearest.position;
                input.NearestThreatDist = Vector3.Distance(position, nearest.position);
            }
            if (_targetProvider.TryGetFleeCentroid(position, _kite.Settings.ThreatRadius, out Vector3 centroid, out int count) && count > 0)
            {
                input.HasCentroid = true;
                input.ThreatCentroid = centroid;
            }

            _kite.Update(Time.time, input);

            switch (_kite.State)
            {
                case EKiteState.Approach:
                    _engaged = false;
                    _rotator?.FaceDirection(target.position - position);
                    _mover.MoveTo(target.position);
                    break;

                case EKiteState.Engage:
                    _engaged = true;
                    _rotator?.FaceDirection(target.position - position, FacingMode.AttackAligned);
                    _mover.Stop();
                    TryKiteAttack(targetHealth, target, position);
                    break;

                case EKiteState.Retreat:
                    //# 뒷걸음 — 시선은 가장 가까운 몬스터, 이동은 위협 반대. 사격 억제.
                    if (nearest != null)
                    {
                        _rotator?.FaceDirection(nearest.position - position);
                    }
                    _mover.MoveTo(position + _kite.RetreatDirection * 5f);
                    break;

                default:
                    //# 갇힘 — 후퇴 중단, 가장 가까운 몬스터에게 사격 허용.
                    _mover.Stop();
                    if (nearest != null)
                    {
                        _rotator?.FaceDirection(nearest.position - position, FacingMode.AttackAligned);
                        TryKiteAttack(nearestHealth, nearest, position);
                    }
                    break;
            }
        }

        //# 습격-이탈 한 프레임 — 표적 점수 선정 + 월드 입력 수집 후 SkirmishBehavior 에 넘기고 상태별 이동·공격을 수행(로직은 SkirmishBehavior).
        private void UpdateSkirmish(Transform nearest, IHealth nearestHealth)
        {
            Vector3 position = transform.position;
            Transform target = nearest;
            IHealth targetHealth = nearestHealth;
            if (_skirmishProbe != null && _skirmishProbe.TryGetThreatCandidates(position, _skirmish.Settings.HuntRadius, _skirmishCandidates))
            {
                int index = SkirmishBehavior.SelectTarget(_skirmishCandidates, position, _skirmishTarget, _skirmish.Settings.RetargetScoreMul);
                if (index >= 0)
                {
                    target = _skirmishCandidates[index].Transform;
                    targetHealth = _skirmishCandidates[index].Health;
                }
            }

            SkirmishInput input = new SkirmishInput
            {
                Position = position,
                HasTarget = target != null,
                TargetChanged = target != _skirmishTarget,
                TargetDist = target != null ? Vector3.Distance(position, target.position) : 0f,
                Range = _attacker.Range,
                EngageBuffer = _engageBuffer,
            };
            _skirmishTarget = target;

            if (_targetProvider.TryGetFleeCentroid(position, _skirmish.Settings.CrowdRadius, out Vector3 crowdCentroid, out int crowdCount))
            {
                input.CrowdCount = crowdCount;
            }
            if (_targetProvider.TryGetFleeCentroid(position, SkirmishBehavior.CentroidRadius, out Vector3 centroid, out int count) && count > 0)
            {
                input.HasCentroid = true;
                input.Centroid = centroid;
            }

            if (_skirmish.Update(Time.time, input))
            {
                BeginSlip(input);
                return;
            }

            if (target == null)
            {
                _mover.Stop();
                return;
            }

            switch (_skirmish.State)
            {
                case ESkirmishState.Engage:
                    _engaged = true;
                    _rotator?.FaceDirection(target.position - position, FacingMode.AttackAligned);
                    _mover.Stop();
                    TryKiteAttack(targetHealth, target, position);
                    break;

                default:
                    _engaged = false;
                    _rotator?.FaceDirection(target.position - position);
                    _mover.MoveTo(target.position);
                    break;
            }
        }

        //# 군집 돌진 한 프레임 — 목표(군집 점수) 선정 후 ChargeBehavior 에 넘기고 상태별 이동·공격을 수행(로직은 ChargeBehavior).
        //# 군집 조회 불가(프로브 없음)이면 최근접 몬스터를 목표로 폴백한다.
        private void UpdateCharge(Transform nearest, IHealth nearestHealth)
        {
            Vector3 position = transform.position;
            bool invalid = _chargeTarget == null || _chargeHealth == null || _chargeHealth.IsAlive == false
                || _chargeTarget.gameObject.activeInHierarchy == false;
            Transform previous = _chargeTarget;

            if (_clusterProbe == null)
            {
                _chargeTarget = nearest;
                _chargeHealth = nearestHealth;
            }
            else if (_charge.ShouldReevaluate(Time.time, invalid))
            {
                int index = -1;
                if (_clusterProbe.TryGetClusterCandidates(position, _charge.Settings.HuntRadius, _chargeCandidates))
                {
                    index = _charge.SelectTarget(_chargeCandidates, position, invalid ? null : _chargeTarget);
                }
                _chargeTarget = index >= 0 ? _chargeCandidates[index].Transform : null;
                _chargeHealth = index >= 0 ? _chargeCandidates[index].Health : null;
            }

            ChargeInput input = new ChargeInput
            {
                HasTarget = _chargeTarget != null && _chargeHealth != null && _chargeHealth.IsAlive,
                TargetChanged = _chargeTarget != previous,
                TargetDist = _chargeTarget != null ? Vector3.Distance(position, _chargeTarget.position) : 0f,
                Range = _attacker.Range,
                EngageBuffer = _engageBuffer,
            };
            _charge.Update(Time.time, input);

            switch (_charge.State)
            {
                case EChargeState.Engage:
                    _engaged = true;
                    _rotator?.FaceDirection(_chargeTarget.position - position, FacingMode.AttackAligned);
                    _mover.Stop();
                    TryKiteAttack(_chargeHealth, _chargeTarget, position);
                    break;

                case EChargeState.Move:
                    _engaged = false;
                    _rotator?.FaceDirection(_chargeTarget.position - position);
                    _mover.MoveTo(ChargeBehavior.ComputeMoveDestination(_chargeTarget.position, ClampToArena(_chargeTarget.position), _attacker.Range));
                    break;

                default:
                    _engaged = false;
                    _mover.Stop();
                    break;
            }
        }

        //# 슬립 시작 — 군중 반대 방향으로 slipDuration 도약 + slipInvuln 무적 + 잔상 FX. 이동 소유권은 도약 보간(TimeStop 중엔 Update 게이트가 막는다).
        private void BeginSlip(SkirmishInput input)
        {
            SkirmishSettings settings = _skirmish.Settings;
            Vector3 origin = transform.position;
            Vector3 destination = SkirmishBehavior.ComputeSlipDestination(origin, input.HasCentroid, input.Centroid, settings.SlipDistance, ClampToArena);
            Vector3 away = destination - origin;
            away.y = 0f;
            if (away.sqrMagnitude > 0.0001f)
            {
                _rotator?.FaceDirection(away);
            }
            _invulnerable?.GrantInvulnerability(settings.SlipInvulnSec);
            HeroSkillFx.SpawnAtRequired(EVisual.HeroSlipFx, origin, 1f, Quaternion.identity);
            BeginLeap(destination, settings.SlipDurationSec);
        }

        //# 영웅 흐름 역전(DeferStrike) 개시 판정 — 기존 경로와 같은 호출. 사거리·쿨다운은 TryBeginAttack 이 검사.
        private void TryKiteAttack(IHealth health, Transform target, Vector3 position)
        {
            if (_attacker.DeferStrike == false)
            {
                _attacker.TryAttack(health, position, target.position, Time.time);
            }
            else if (_attacker.TryBeginAttack(health, position, target.position, Time.time))
            {
                _attackGate?.BeginAttack();
            }
        }

        //# 현재 타겟을 유지하되 (1)사망/소멸 또는 (2)새 후보가 margin 이상 가까울 때만 교체.
        //# 등거리 후보 깜빡임을 흡수해 영웅이 휙휙 도는 현상을 막는다(영웅 한정).
        private Transform ResolveStickyTarget(Transform candidate, IHealth candidateH, out IHealth resolvedHealth)
        {
            bool currentInvalid =
                _currentTarget == null ||
                _currentTargetHealth == null ||
                _currentTargetHealth.IsAlive == false ||
                _currentTarget.gameObject.activeInHierarchy == false;

            if (currentInvalid)
            {
                _currentTarget = candidate;
                _currentTargetHealth = candidateH;
            }
            else if (candidate != _currentTarget)
            {
                float curDist = Vector3.Distance(transform.position, _currentTarget.position);
                float candDist = Vector3.Distance(transform.position, candidate.position);
                if (curDist - candDist > _retargetMargin)
                {
                    _currentTarget = candidate;
                    _currentTargetHealth = candidateH;
                }
            }

            resolvedHealth = _currentTargetHealth;
            return _currentTarget;
        }
    }
}

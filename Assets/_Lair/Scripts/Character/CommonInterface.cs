using System;
using UnityEngine;

namespace Lair.Character
{
    //# Rule 10 — Character 도메인의 공용 인터페이스 단일 파일.
    //# 카테고리별 분리는 유지, 파일만 하나.

    //# ===== 이동 =====

    //# 위치 이동 추상. 구현체 교체로 Vector3 추적 → NavMesh 전환 가능.
    public interface IMover
    {
        float Speed { get; set; }
        bool IsMoving { get; }   //# B3 — 출혈 카드가 영웅 이동 여부 판정
        void MoveTo(Vector3 target);
        void Stop();
    }

    internal interface IPursuitMover
    {
        void MoveToPursuit(Vector3 target, float attackRange);
    }

    //# ===== HP / 데미지 =====

    //# 캐릭터 HP 추상. Health 구현체와 테스트용 FakeHealth 모두 만족.
    public interface IHealth
    {
        int Max { get; }
        int Current { get; }
        float Ratio { get; }
        bool IsAlive { get; }

        event Action<int, int> OnChanged;   //# (current, max)
        event Action OnDied;

        void TakeDamage(int amount);
        void Heal(int amount);   //# B3 — 피의 갈증 카드. Max 초과 불가
        void SetMax(int max, bool resetCurrent = true);
    }

    //# 일시 무적 부여 — 암살자 슬립·그림자 습격이 영웅 Health 에 건다. IHealth 에 더하지 않아 기존 구현체·테스트 더블 무영향.
    public interface IInvulnerable
    {
        bool IsInvulnerable { get; }
        void GrantInvulnerability(float seconds);
    }

    //# 데미지 숫자 색 스탬프 수신구. 데미지 출처가 TakeDamage 직전 호출.
    //# OnChanged 가 TakeDamage 내부에서 동기 발행되므로 직전 스탬프값이 핸들러에서 읽힌다.
    public interface IDamageColorSink
    {
        void StampDamageColor(Color color);
    }

    //# ===== 공격 =====

    //# 사거리·쿨다운·데미지 적용을 한 곳에서 담당. now 인자로 시간 의존성 주입 (테스트 가능).
    public interface IAttacker
    {
        float Range { get; }
        float Cooldown { get; }
        int Power { get; }

        //# 침묵/일시정지 효과용 토글. false 면 AutoCombatAI.Update 가 교전/공격 개시를 보류하고
        //# MeleeAttacker.TryApplyStrike 도 헛스윙 처리 → 공격 시도·strike 데미지 모두 차단.
        bool Enabled { get; set; }

        //# B3 — 데미지 배율 오버레이. 무력화/약화 카드가 IAttacker 타입으로 조작.
        float PowerScale { get; set; }

        //# 영웅 한정 흐름 역전 스위치 (hero-animation-timing-sync §B.2).
        //# true=공격 개시/strike 2분할(영웅), false=즉시 데미지(몬스터 6종 — 현행).
        bool DeferStrike { get; }

        //# B3 — 공격 적중 시 target 으로 발행. 역병귀 PlagueToxinOnHit · 특성(저주 누적)이 구독.
        event Action<IHealth> OnHit;

        //# 거리·쿨다운 만족 시 target.TakeDamage 호출 후 true. 몬스터(DeferStrike=false) 즉시 경로.
        bool TryAttack(IHealth target, Vector3 selfPos, Vector3 targetPos, float now);

        //# 영웅 흐름 역전 — 개시 판정만 (사거리·쿨다운[CooldownScale]·타겟 유효 검사 + 쿨다운 기록 + 타겟 캐싱).
        //# 데미지 적용 안 함. true=공격 애니 트리거해도 됨 (§2.4).
        bool TryBeginAttack(IHealth target, Vector3 selfPos, Vector3 targetPos, float now);

        //# 영웅 흐름 역전 — strike 프레임. 캐싱 타겟 사거리·생존 재검사 후 데미지[PowerScale strike시점] + OnHit (§2.4).
        bool TryApplyStrike(float now);
    }

    //# ===== 공격 게이트 (영웅 한정) =====

    //# 영웅 공격 모션 재생 중 상태(IsAttacking) 소유 + 개시 신호 중계 (hero-animation-timing-sync §3.2·§2.7).
    //# 루트에 부착(영웅 프리팹만). 몬스터는 미부착 → AutoCombatAI 가 null 로 잡아 보류 로직 미적용.
    //# 게임플레이 판정은 안 함 — AutoCombatAI/MeleeAttacker 가 통과시킨 개시 결과만 받아 애니 신호 발행.
    public interface IAttackGate
    {
        bool IsAttacking { get; }

        //# 개시 시점 호출 — IsAttacking=true + 공격 애니 트리거 개시 신호 발행(§2.7 ②).
        void BeginAttack();

        //# 클립 종료(OnAttackEnd) relay 호출 — IsAttacking=false.
        void EndAttack();

        //# 개시 신호 — Driver(View)가 구독해 TriggerAttack 출력. 게임플레이 판정 미포함.
        event Action OnAttackBegin;
    }

    //# ===== 타겟 검색 =====

    //# AutoCombatAI 에 적 검색 전략을 주입. Hero/Monster 의 유일한 차이점.
    public interface ITargetProvider
    {
        bool TryFindNearest(Vector3 from, out Transform target, out IHealth health);

        //# B3 공포 도주 안정화 — from 반경 내 살아있는 적들의 무게중심과 개수 조회.
        //# count>0 이면 (pos - centroid) 로 무리 바깥 도주. 최근접 1마리 진동 방지.
        bool TryGetThreatCentroid(Vector3 from, float radius, out Vector3 centroid, out int count);

        //# 도주 떨림 안정화(A-1) — Engaging 토글 무관, 반경 내 적 전체 centroid. 교전 들락거림 진동원 제거.
        //# TryGetThreatCentroid(스킬·타겟팅용 engaging 필터)와 분리. 도주 분기에서만 사용.
        bool TryGetFleeCentroid(Vector3 from, float radius, out Vector3 centroid, out int count);
    }

    //# 이동 가능 영역 클램프 — 영웅 SimpleMover 가 BattleZone 경계를 안다. 도약처럼 transform 을 직접 옮기는 경로가 같은 경계를 지키게 한다.
    public interface IMoveClamp
    {
        Vector3 ClampPosition(Vector3 position);
        //# 밀려난 몬스터 좌표 보정 — 영웅이 닿을 수 있는 범위(BattleZone 스폰 경계) 안으로.
        Vector3 ClampPushed(Vector3 position);
    }

    //# 카이팅(궁수) 전용 — 교전 토글 무관, 살아있는 가장 가까운 몬스터 조회. 영웅 타깃 제공자만 구현(기사·몬스터는 미사용).
    //# ITargetProvider 에 메서드를 더하지 않으려 분리(기존 구현체·테스트 더블 무영향).
    public interface INearestThreatProvider
    {
        bool TryFindNearestThreat(Vector3 from, out Transform target, out IHealth health);
    }

    //# 실효 쿨다운 노출 — 버프(프렌지 등 CooldownScale)가 반영된 공격 간격. IAttacker 에 더하지 않아 기존 구현체·테스트 더블 무영향(구현하지 않으면 IAttacker.Cooldown 사용).
    public interface IEffectiveCooldown
    {
        float EffectiveCooldown { get; }
    }

    //# 개시된 strike(공격 모션 중 캐싱된 타격)를 취소 — 순간이동처럼 위치가 갑자기 바뀌는 이동이 낡은 위치 기준으로 판정하지 않게 한다.
    public interface IPendingStrikeCancel
    {
        void CancelPendingStrike();
    }

    //# 습격-이탈(암살자) 전용 — 반경 안 살아있는 교전(Engaging) 몬스터만 위협 점수 후보로 조회(행군 중 몬스터 제외). 영웅 타깃 제공자만 구현.
    public interface ISkirmishThreatProvider
    {
        //# 후보를 candidates 에 채운다(호출 전 비움). 반경 안에 없으면 false.
        bool TryGetThreatCandidates(Vector3 from, float radius, System.Collections.Generic.List<SkirmishCandidate> candidates);
    }

    //# 군집 돌진(광전사) 전용 — 반경 안 살아있는 교전 몬스터를 목표 후보로 조회. 영웅 타깃 제공자만 구현.
    public interface IClusterTargetProvider
    {
        //# 후보를 candidates 에 채운다(호출 전 비움). 반경 안에 없으면 false.
        bool TryGetClusterCandidates(Vector3 from, float radius, System.Collections.Generic.List<ClusterCandidate> candidates);
    }

    //# 영웅에게 Debuff 축 디버프가 부착될 때 가해 몬스터를 통지 (성기사 응징 표적). 가해자가 없는 부착(카드)은 발행하지 않는다.
    public interface IDebuffSourceEvents
    {
        event System.Action<Transform, IHealth> OnDebuffedBy;
    }

    //# 영웅 시한 디버프(Slow·Poison·Fear·Bleed·Weaken 슬롯) 조회/일괄 해제 - 정화의 빛이 사용. 영구 디버프는 대상 아님.
    public interface IHeroDebuffControl
    {
        int CountTimedDebuffs();
        int ClearTimedDebuffs();
    }

    //# 범위 베기(광전사) 전용 — center 반경 안 살아있는 교전 몬스터를 가까운 순으로 최대 maxTargets 마리 조회. MeleeAttacker 가 월드(레지스트리)를 모르게 주입한다.
    public interface ICleaveTargetSource
    {
        //# results 를 비우고 채운다(가까운 순). 채운 수 반환.
        int CollectNearest(Vector3 center, float radius, int maxTargets, System.Collections.Generic.List<IHealth> results);
    }

    //# ===== 회전 =====

    //# Y축(yaw) 회전 추상. AutoCombatAI 가 상태별로 FaceDirection 호출.
    //# 풀 재사용 시 SnapToDirection 으로 초기 방향 즉시 적용.
    public interface IRotator
    {
        //# deg/s. 인스펙터 또는 밸런스 데이터(BalanceConfig.json)로 설정.
        float TurnSpeedDegPerSec { get; set; }

        //# 목표 방향 설정 — 매 Update 호출 가능. magnitude < 0.001f 면 no-op.
        //# Y 성분 무시 (XZ 평면 yaw 만 계산). 인자 없는 버전은 AttackAligned 로 위임(기존 동작 보존).
        void FaceDirection(Vector3 worldDir);

        //# 회전 의도 모드 지정. Smooth=항상 보간 / AttackAligned=_snapInstant 일 때만 즉시 스냅.
        void FaceDirection(Vector3 worldDir, Lair.Data.FacingMode mode);

        //# 즉시 스냅 — OnEnable / 초기 스폰 시 사용. magnitude < 0.001f 면 no-op.
        void SnapToDirection(Vector3 worldDir);
    }

    //# ===== 애니메이션 채널 =====

    //# 애니메이션 구동의 Unity 의존을 격리하는 sink. 실제 구현은 Animator 래퍼,
    //# 테스트는 Fake 로 대체 → CharacterAnimationController 를 EditMode 에서 검증 가능.
    public interface IAnimatorSink
    {
        void SetSpeed(float speed);
        //# variant 0=slash01 / 1=slash02 / 2=stab (Knight.controller AttackVariant 파라미터).
        void TriggerAttack(int variant);
        void TriggerHit();
        void SetDead(bool dead);
        void TriggerSpawn();
    }

    //# ===== FX 시트 재생 =====

    //# 도트 시트 FX 루트 파사드(SpriteSheetFx)의 외부 진입점. 소비자는 궤도 블레이드(SetLoopPhase)뿐이나 Rule 02 §10 에 따라 미리 정의.
    public interface ISpriteSheetFx
    {
        int CurrentFrame { get; }
        bool IsFinished { get; }
        event Action Finished;
        //# 0~1(순환) 위상으로 프레임을 직접 지정. 범위 밖·음수 입력은 frac 로 접는다.
        void SetLoopPhase(float normalized);
    }

    //# ===== 몬스터 강화 전신 시트 =====

    //# 전투 범위의 티어 시트 조회 — (기준 몬스터, 티어 1~3) → 세트. 없거나 로드 실패면 null(풋내기로 폴백).
    public interface IMonsterTierSheetProvider
    {
        MonsterTierSheetSet Find(Lair.Data.EMonster baseSpecies, int tier);
    }

    //# ===== 몬스터 등급 연출 =====

    //# 등급 몬스터(2~5등급 Variant)의 연출 진입점 — 크기·후광·오라·기둥·후광·맥동을 사양 하나로 적용. 1등급 프리팹에는 구현체가 없다.
    public interface IMonsterGradeVisual
    {
        //# 이번 스폰에 적용된 몸 크기 배율(미설정·1등급 = 1). HP바 높이 합성에 쓴다.
        float SizeMul { get; }
        void Configure(Lair.Data.GradeFxSpec spec, float displayScale = 1f);
    }

    //# ===== 마을·로딩 쇼케이스 =====

    //# 몬스터 루트 파사드의 쇼케이스 진입점(village-monster-showcase §3) — 전투 프리팹을 순수 비주얼로 만든다.
    //# SetShowcaseMode(false) 한 번으로 풀 Pop 직후와 같은 상태로 복구돼야 한다(풀 Push 전 호출).
    public interface IMonsterShowcase
    {
        void SetShowcaseMode(bool on);
        //# Animator Speed 직접 기록(CharacterAnimationDriver 가 꺼져 있다) — Idle ↔ Move.
        void SetMoving(bool moving);
        //# 몸(Visual2D)을 루트 기준 월드 오프셋만큼 띄운다(비행 흔들림). 이펙트는 발 위치 유지.
        void SetVisualOffset(Vector3 worldOffset);
        //# Idle 애니메이션을 seconds 만큼 진행한 위상으로 맞춘다(로딩 몬스터 6마리의 시작 위상 분산).
        void SetIdlePhase(float seconds);
        //# 모든 SpriteRenderer 의 정렬을 (레이어, 몸 order 기준)으로 옮긴다. 이펙트의 상대 order 는 유지.
        void SetSorting(int sortingLayerId, int bodyOrder);
        //# 현재 표시 높이(월드) — 등급·티어 적용 후 fit 계산용.
        float DisplayHeightWorld { get; }
    }
}

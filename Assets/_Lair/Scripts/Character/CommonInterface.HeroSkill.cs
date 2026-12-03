using System.Collections.Generic;
using UnityEngine;

namespace Lair.Character
{
    //# Rule 02 §9 — Character 도메인 공용 인터페이스의 hero-skill 분할 파일.

    //# 영웅 스킬의 대상 몬스터 1체. 풀에서 다시 나온 몬스터는 다른 대상으로 취급된다(표식 승계 방지).
    public interface ISkillTarget
    {
        Transform Transform { get; }
        Vector3 Position { get; }
        bool IsAlive { get; }
        IHealth Health { get; }
    }

    //# 영웅 중심 판정만 쓰는 기본 seam. 피해는 영웅 스킬 피해 배율 적용 전 값을 받는다.
    public interface IHeroSkillContext
    {
        Vector3 HeroPosition { get; }

        //# 영웅 중심 XZ 링 [inner, outer] 안의 교전 몬스터 전원에 데미지(+넉백). 피격 수 반환. inner=0 이면 원.
        int DamageMonstersInRing(float innerRadius, float outerRadius, int amount, float knockbackStrength);

        //# 영웅에서 direction 기준 ±halfAngleDeg·반경 length 부채꼴 안 교전 몬스터 전원에 데미지(+넉백). 피격 수 반환.
        int DamageMonstersInCone(Vector3 direction, float length, float halfAngleDeg, int amount, float knockbackStrength);

        //# 영웅 중심 radius 내 교전 몬스터 무게중심. 없으면 HeroPosition.
        Vector3 MonsterCentroid(float radius);
    }

    //# 영웅 스킬 30종이 쓰는 월드 기능 (hero-skill-sets.md). 실구현 HeroSkillContext, 테스트는 더블.
    public interface ICombatSkillContext : IHeroSkillContext
    {
        //# 같은 영웅의 스킬끼리 공유하는 상태(표식·지대·방패 중첩).
        HeroSkillBoard Board { get; }
        Transform HeroTransform { get; }

        //# 살아 있고 시간 정지·침묵이 아닐 때. false 면 시전과 진행을 보류한다.
        bool IsHeroActive { get; }
        bool IsHeroLeaping { get; }

        //# 살아 있는 몬스터를 targets 에 채운다(먼저 비운다). requireEngaging 이면 교전 중인 몬스터만.
        void CollectTargets(List<ISkillTarget> targets, bool requireEngaging);
        void Damage(ISkillTarget target, int amount);

        //# 스킬 밀침 — 받는 넉백 배율과 전장 경계를 적용.
        void Push(ISkillTarget target, Vector3 offset);

        //# 당김·던지기의 실제 도착점(받는 넉백 배율·전장 경계 적용)과 위치 대입.
        Vector3 ResolveMoveDestination(ISkillTarget target, Vector3 destination);
        void MoveTarget(ISkillTarget target, Vector3 position);
        void Stun(ISkillTarget target, float seconds);

        //# 위협 점수 = DPS / 현재 HP.
        float ThreatScore(ISkillTarget target);

        Vector3 ClampToArena(Vector3 position);

        //# duration 동안 destination 으로 이동하며 AI 이동·공격을 잠근다. 제자리 대기는 destination = HeroPosition.
        void BeginLeap(Vector3 destination, float duration);
        void TeleportHero(Vector3 destination);
        void GrantHeroInvulnerability(float seconds);

        //# 영웅 받는 피해 배율 곱연산 누적. 해제는 역수(1/mul).
        void MultiplyHeroDamageTaken(float mul);

        //# 정면 방패 — direction 쪽에서 맞는 피해 x damageMultiplier. Consume 은 지난 호출 뒤의 정면 피격 횟수.
        void SetDirectionalGuard(Vector3 direction, float damageMultiplier);
        int ConsumeDirectionalGuardHits();
        void ClearDirectionalGuard();

        //# 영웅 시한 디버프 개수 / 전부 해제(해제 수 반환) / 최대 HP 비율 회복.
        int CountTimedDebuffs();
        int ClearTimedDebuffs();
        void HealHeroPercent(float percent);

        //# center 반경 radius 안 몬스터 이동속도 x speedMul, 벗어나면 원복. 매 프레임 호출. 동시 1개.
        void ApplyMonsterSlowZone(Vector3 center, float radius, float speedMul);
        void ClearMonsterSlowZone();
    }

    //# 활성화된 스킬 1개의 가변 상태. HeroSkillData.CreateRuntime() 이 생성.
    public interface IHeroSkillRuntime
    {
        //# 내부 타이머를 dt 만큼 진행하고, 준비되면 ctx 로 효과 적용.
        void Tick(IHeroSkillContext ctx, float dt);

        //# 영웅 사망·전투 종료·스킬 해제 — 남긴 표식·지대·비주얼·버프를 모두 걷는다.
        void OnDeactivate();
    }
}

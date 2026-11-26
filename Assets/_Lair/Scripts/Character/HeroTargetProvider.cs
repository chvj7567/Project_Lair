using UnityEngine;

namespace Lair.Character
{
    //# 영웅용 — Monsters 레지스트리에서 최근접 살아있는 적 검색.
    //# OnEnable 시 자기 자신을 Heroes 레지스트리에 등록.
    [RequireComponent(typeof(LairCharacter))]
    public class HeroTargetProvider : MonoBehaviour, ITargetProvider, INearestThreatProvider, ISkirmishThreatProvider, IClusterTargetProvider
    {
        private IHealth _selfHealth;
        //# Camera.main 은 내부적으로 tag 검색 — Awake 1회 캐싱(Rule 02 §5).
        private Camera _camera;

        private void Awake()
        {
            _selfHealth = GetComponent<LairCharacter>().Get<IHealth>();
            _camera = Camera.main;
        }

        private void OnEnable()
        {
            if (_selfHealth != null)
                CharacterRegistry.RegisterHero(transform, _selfHealth);
        }

        private void OnDisable()
        {
            CharacterRegistry.UnregisterHero(transform);
        }

        //# 영웅의 위치에 따라 자기 기준 전장 중앙 쪽 사분면의 적을 우선 타겟(없으면 전체 최근접 폴백).
        //# 위치 판정을 월드 방향 벡터로 변환해 레지스트리에 전달(레지스트리는 카메라 비의존).
        public bool TryFindNearest(Vector3 from, out Transform target, out IHealth health)
        {
            ComputePreferredDirections(out Vector3 preferDirH, out Vector3 preferDirV);
            return CharacterRegistry.TryFindNearestMonster(from, preferDirH, preferDirV, out target, out health);
        }

        //# 영웅 본인 위치로 선호 월드 방향 산출. 카메라 null 이면 zero(=전체 최근접 폴백).
        //# 카메라 right/up 을 XZ 평면에 투영해 yaw 변화에도 안전(현재 씬은 yaw=0, pitch-down).
        private void ComputePreferredDirections(out Vector3 preferDirH, out Vector3 preferDirV)
        {
            preferDirH = Vector3.zero;
            preferDirV = Vector3.zero;
            if (_camera == null)
                return;

            Vector3 vp = _camera.WorldToViewportPoint(transform.position);
            Vector3 camRight = Vector3.ProjectOnPlane(_camera.transform.right, Vector3.up).normalized;
            Vector3 camUp = Vector3.ProjectOnPlane(_camera.transform.up, Vector3.up).normalized;

            //# 전장 왼쪽 → 자기 기준 오른쪽(camRight) 우선, 오른쪽 → 왼쪽(-camRight).
            //# 기준선은 viewport 가 아니라 월드 원점(인셋 없는 화면 중앙) — 카메라 인셋·화면비에 흔들리지 않게. 세로는 인셋 영향이 없어 viewport 유지.
            preferDirH = Vector3.Dot(transform.position, camRight) < 0f ? camRight : -camRight;
            //# 화면 위쪽(≥0.5) → 자기 기준 아래쪽(-camUp) 우선, 아래쪽(<0.5) → 위쪽(camUp).
            preferDirV = vp.y >= 0.5f ? -camUp : camUp;
        }

        public bool TryGetThreatCentroid(Vector3 from, float radius, out Vector3 centroid, out int count)
            => CharacterRegistry.TryGetThreatCentroidMonster(from, radius, out centroid, out count);

        //# 카이팅(궁수) — 교전 토글 무관 최근접 위협. 기사 경로는 호출하지 않는다.
        public bool TryFindNearestThreat(Vector3 from, out Transform target, out IHealth health)
            => CharacterRegistry.TryFindNearestMonsterAny(from, out target, out health);

        //# 습격(암살자) — 반경 안 교전 몬스터를 위협 점수 후보로. 기사·궁수 경로는 호출하지 않는다.
        public bool TryGetThreatCandidates(Vector3 from, float radius, System.Collections.Generic.List<SkirmishCandidate> candidates)
            => CharacterRegistry.TryGetThreatCandidates(from, radius, candidates);

        //# 군집 돌진(광전사) — 반경 안 교전 몬스터를 목표 후보로. 기사·궁수·암살자 경로는 호출하지 않는다.
        public bool TryGetClusterCandidates(Vector3 from, float radius, System.Collections.Generic.List<ClusterCandidate> candidates)
            => CharacterRegistry.TryGetClusterCandidates(from, radius, candidates);

        //# 도주 안정화(A-1) — Engaging 무관 변형. 교전 토글 진동원 제거.
        public bool TryGetFleeCentroid(Vector3 from, float radius, out Vector3 centroid, out int count)
            => CharacterRegistry.TryGetFleeCentroidMonster(from, radius, out centroid, out count);
    }
}

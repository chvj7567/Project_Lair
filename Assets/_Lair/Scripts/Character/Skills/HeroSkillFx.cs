using ChvjUnityInfra;
using Lair.Data;
using UnityEngine;

namespace Lair.Character
{
    //# 영웅 스킬 비주얼 스폰 헬퍼. CHMResource/CHMPool 미가용(EditMode/부트 전)이면 무동작.
    //# 자동 반환은 프리팹의 ReturnToPoolAfter 가 담당(빌더가 부착). 궤도형은 미부착 → OnDeactivate 가 회수.
    public static class HeroSkillFx
    {
        //# 부채꼴(평면) FX 의 바닥 위 고정 높이 — Floor(y=0)·MapBackground(y=0.01) 위로 띄워 occlusion/z-fight 회피.
        //# PoisonAura(0.05) 선례보다 약간 높여 확실히 맵 위, 캐릭터(캡슐)보다는 아래 → 캐릭터>범위>맵.
        private const float ConeFloorLiftY = 0.1f;

        //# 스킬 시전 SFX — 순수 C# 런타임이 인프라(CHMSound)에 직접 의존하지 않게 헬퍼로 위임.
        //# CHMSound 미가용(EditMode/부트 전)이면 무동작 — 비주얼 헬퍼와 동일한 null 가드.
        public static void PlaySound(EAudio key)
        {
            CHMSound.Instance?.Play(key);
        }

        //# 디스크/노바 — center 에 균일 스케일 비주얼 1개.
        public static void SpawnAt(EVisual key, Vector3 center, float scale)
        {
            if (CHMResource.Instance == null || CHMPool.Instance == null)
                return;
            CHMResource.Instance.Load<GameObject>(key, prefab =>
            {
                if (prefab == null)
                    return;
                CHPoolable p = CHMPool.Instance.Pop(prefab, null);
                if (p == null)
                    return;
                p.transform.position = center;
                p.transform.localScale = Vector3.one * scale;
            });
        }

        //# 필수 FX — SpawnAt 과 같되 에셋이 없으면 LogError(키별 1회). 궁수 스킬/화살 FX 용(기획서 E-11: 조용히 건너뛰지 않는다).
        public static void SpawnAtRequired(EVisual key, Vector3 center, float scale, Quaternion rotation)
        {
            SpawnAtRequired(key, center, Vector3.one * scale, rotation);
        }

        //# 비균일 스케일 버전 — 직선 FX 가 길이 축(로컬 Z)만 늘고 폭은 고정되게 한다(프리팹 규격: 로컬 +Z 길이 1 단위, 폭은 월드 단위 고정).
        public static void SpawnAtRequired(EVisual key, Vector3 center, Vector3 scale, Quaternion rotation)
        {
            if (CHMResource.Instance == null || CHMPool.Instance == null)
                return;
            CHMResource.Instance.Load<GameObject>(key, prefab =>
            {
                if (prefab == null)
                {
                    LogMissing(key);
                    return;
                }
                CHPoolable p = CHMPool.Instance.Pop(prefab, null);
                if (p == null)
                    return;
                p.transform.position = center;
                p.transform.rotation = rotation;
                p.transform.localScale = scale;
            });
        }

        //# 직선 FX — origin 에서 dir 방향으로 length 만큼 배치(관통 사격·화살). 루트 스케일 = (1, 1, length): 길이 축만 늘고 폭은 프리팹 고정.
        public static void SpawnLineRequired(EVisual key, Vector3 origin, Vector3 dir, float length)
        {
            Vector3 d = dir;
            d.y = 0f;
            if (d.sqrMagnitude < 0.0001f)
                d = Vector3.forward;
            SpawnAtRequired(key, new Vector3(origin.x, ConeFloorLiftY, origin.z), new Vector3(1f, 1f, length), Quaternion.LookRotation(d.normalized, Vector3.up));
        }

        private static readonly System.Collections.Generic.HashSet<EVisual> MissingLogged = new System.Collections.Generic.HashSet<EVisual>();

        internal static void LogMissing(EVisual key)
        {
            if (MissingLogged.Add(key))
            {
                Debug.LogError($"[HeroSkillFx] FX 에셋 없음: {key} — Addressables 등록 필요(Art/FX)");
            }
        }

        //# 돌진 — origin(영웅)에 부채꼴 mesh 를 dir 로 회전해 배치. mesh 는 빌더가 단위 반경(1)·고정 반각으로 생성 → length 로 균일 스케일.
        //# 부채꼴 mesh 는 로컬 +Z 가 중심축이라 dir(XZ) 로 LookRotation 정렬, XZ 평면에 눕힘.
        public static void SpawnCone(EVisual key, Vector3 origin, Vector3 dir, float length)
        {
            if (CHMResource.Instance == null || CHMPool.Instance == null)
                return;
            CHMResource.Instance.Load<GameObject>(key, prefab =>
            {
                if (prefab == null)
                    return;
                CHPoolable p = CHMPool.Instance.Pop(prefab, null);
                if (p == null)
                    return;
                Vector3 d = dir;
                d.y = 0f;
                if (d.sqrMagnitude < 0.0001f)
                    d = Vector3.forward;
                //# 바닥 AoE 라 높이는 영웅 y 가 아닌 바닥 기준 고정 — 영웅 y 가 바뀌어도 평면 유지.
                p.transform.position = new Vector3(origin.x, ConeFloorLiftY, origin.z);
                p.transform.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
                p.transform.localScale = Vector3.one * length;
            });
        }

        //# Transform 자식으로 부착해 스폰(공포 스컬용, worldPositionStays=false). 핸들 반환(없으면 null).
        //# 부모 비활성화 콜백에서는 Push 불가 — OnDeactivate 에서 회수하는 루프 FX 는 SpawnFollowing 사용.
        public static CHPoolable SpawnAttached(EVisual key, Transform parent, Vector3 localOffset, float scale)
        {
            if (CHMResource.Instance == null || CHMPool.Instance == null)
                return null;
            if (parent == null)
                return null;
            GameObject prefab = CHMPool.Instance.GetOriginal(key.ToString());
            if (prefab == null)
                return null;
            CHPoolable p = CHMPool.Instance.Pop(prefab, parent);
            if (p == null)
                return null;
            p.transform.localPosition = localOffset;
            p.transform.localScale = Vector3.one * scale;
            return p;
        }

        //# 영웅 추적 궤도 비주얼 1개 Pop (회전 블레이드용). 핸들 반환(없으면 null).
        //# 동기 경로 — 사전 워밍된 풀의 원본 prefab 을 GetOriginal 로 즉시 조회(콜백 지연 없음 → 매 프레임 재요청 누수 방지).
        public static CHPoolable SpawnTracked(EVisual key)
        {
            if (CHMPool.Instance == null)
                return null;
            GameObject prefab = CHMPool.Instance.GetOriginal(key.ToString());
            if (prefab == null)
                return null;
            return CHMPool.Instance.Pop(prefab, null);
        }

        //# 루프 FX(성역·피의 광란) — 영웅에 부모로 붙이면 영웅 비활성화 중 풀 반환(SetParent)이 실패하므로 따로 두고 Follow 로 따라간다.
        public static CHPoolable SpawnFollowing(EVisual key, Transform target)
        {
            if (target == null)
                return null;
            CHPoolable p = SpawnTracked(key);
            Follow(p, target);
            return p;
        }

        public static void Follow(CHPoolable fx, Transform target)
        {
            if (fx == null || target == null)
                return;
            fx.transform.SetPositionAndRotation(target.position, target.rotation);
            //# FX 는 부모가 없어 localScale 이 곧 표시 크기 — x-5 스테이지에서 커진 영웅 크기를 따른다.
            fx.transform.localScale = target.lossyScale;
        }
    }
}

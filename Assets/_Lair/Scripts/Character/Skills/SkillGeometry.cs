using UnityEngine;

namespace Lair.Character
{
    //# 영웅 스킬 데미지 영역 멤버십 — XZ 평면 순수 기하. Unity 월드 비의존(테스트 가능).
    public static class SkillGeometry
    {
        //# p 가 center 기준 XZ 링 밴드 [inner, outer] 안인가. inner=0 이면 디스크.
        public static bool InRing(Vector3 p, Vector3 center, float inner, float outer)
        {
            float dx = p.x - center.x;
            float dz = p.z - center.z;
            float sq = dx * dx + dz * dz;
            return sq >= inner * inner && sq <= outer * outer;
        }

        //# p 가 origin 에서 dir(정규화 가정) 기준 radial 부채꼴 안인가 (XZ).
        //# radial 판정 — 반경거리 <= length AND dir 과의 각도 <= halfAngleDeg. (InLine 의 축투영 미러 금지 — 비주얼 팬 mesh 와 정합.)
        public static bool InCone(Vector3 p, Vector3 origin, Vector3 dir, float length, float halfAngleDeg)
        {
            Vector3 d = dir;
            d.y = 0f;
            if (d.sqrMagnitude < 0.0001f)
                return false;
            d.Normalize();

            Vector3 rel = p - origin;
            rel.y = 0f;
            float distSq = rel.sqrMagnitude;
            if (distSq > length * length)
                return false;
            if (distSq < 0.0001f)
                return true;   //# 원점과 동일 위치 — 부채꼴 꼭짓점, 각도 무관 포함.

            float cos = Vector3.Dot(rel.normalized, d);
            float cosHalf = Mathf.Cos(halfAngleDeg * Mathf.Deg2Rad);
            return cos >= cosHalf;
        }

        //# p 가 origin 에서 dir(정규화 가정) 방향 직사각(길이 length, 반폭 halfWidth) 안인가 (XZ). 관통 사격용 — 축 투영 0~length, 수직 거리 <= halfWidth.
        public static bool InLine(Vector3 p, Vector3 origin, Vector3 dir, float length, float halfWidth)
        {
            Vector3 d = dir;
            d.y = 0f;
            if (d.sqrMagnitude < 0.0001f)
                return false;
            d.Normalize();

            Vector3 rel = p - origin;
            rel.y = 0f;
            float along = Vector3.Dot(rel, d);
            if (along < 0f || along > length)
                return false;
            Vector3 perpendicular = rel - d * along;
            return perpendicular.sqrMagnitude <= halfWidth * halfWidth;
        }

        //# p 가 center 기준 XZ 거리 radius 안인가. 블레이드 구·몬스터 모두 y≈0 수평 공전.
        public static bool InSphere(Vector3 p, Vector3 center, float radius)
        {
            float dx = p.x - center.x;
            float dz = p.z - center.z;
            return dx * dx + dz * dz <= radius * radius;
        }

        public static bool InCapsule(Vector3 p, Vector3 start, Vector3 end, float radius)
        {
            Vector3 axis = end - start;
            axis.y = 0f;
            float lengthSquared = axis.sqrMagnitude;
            float along = lengthSquared > 0f ? Mathf.Clamp01(Vector3.Dot(p - start, axis) / lengthSquared) : 0f;
            return InSphere(p, start + axis * along, radius);
        }

        //# search 안(호출자가 거른 targets)에서 clusterRadius 안에 가장 많이 모인 무리의 무게중심. 동률이면 origin 에 가까운 쪽.
        public static bool TryDensePoint(System.Collections.Generic.IReadOnlyList<ISkillTarget> targets, Vector3 origin, float clusterRadius, ISkillTarget exclude, out Vector3 point)
        {
            point = origin;
            int bestCount = 0;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < targets.Count; ++i)
            {
                if (targets[i].Equals(exclude))
                    continue;
                Vector3 candidate = targets[i].Position;
                int count = 0;
                Vector3 sum = Vector3.zero;
                for (int j = 0; j < targets.Count; ++j)
                {
                    if (targets[j].Equals(exclude) == false && InSphere(targets[j].Position, candidate, clusterRadius))
                    {
                        ++count;
                        sum += targets[j].Position;
                    }
                }
                float distance = (candidate - origin).sqrMagnitude;
                if (count > bestCount || (count == bestCount && distance < bestDistance))
                {
                    bestCount = count;
                    bestDistance = distance;
                    point = sum / count;
                }
            }
            return bestCount > 0;
        }

        //# 후퇴 방향 = 위협의 반대(XZ). 위협이 영웅 위치와 거의 같으면(대칭 포위) 원점 쪽으로.
        public static Vector3 LeapDirection(Vector3 heroPosition, Vector3 threatCentroid)
        {
            Vector3 away = heroPosition - threatCentroid;
            away.y = 0f;
            if (away.sqrMagnitude < 0.0001f)
            {
                away = new Vector3(-heroPosition.x, 0f, -heroPosition.z);
            }
            if (away.sqrMagnitude < 0.0001f)
            {
                away = Vector3.back;
            }
            return away.normalized;
        }

        //# 클램프 뒤 실이동이 leapDistance 의 이 비율 미만이면(가장자리에서 바깥으로 도약) 원점 쪽 방향을 섞어 재계산한다.
        public const float MinLeapFraction = 0.5f;

        //# 후퇴 목적지 — 위협 반대 방향 + 클램프, 실이동이 부족하면 원점 방향을 섞어 더 멀리 가는 쪽.
        public static Vector3 LeapDestination(Vector3 origin, Vector3 threatCentroid, float leapDistance, System.Func<Vector3, Vector3> clamp)
        {
            Vector3 dir = LeapDirection(origin, threatCentroid);
            Vector3 destination = clamp(origin + dir * leapDistance);
            if (PlanarDistance(destination, origin) >= leapDistance * MinLeapFraction)
                return destination;

            Vector3 toOrigin = new Vector3(-origin.x, 0f, -origin.z);
            if (toOrigin.sqrMagnitude < 0.0001f)
                return destination;
            toOrigin.Normalize();
            Vector3 blended = dir + toOrigin;
            Vector3 dir2 = blended.sqrMagnitude > 0.0001f ? blended.normalized : toOrigin;
            Vector3 destination2 = clamp(origin + dir2 * leapDistance);
            return PlanarDistance(destination2, origin) > PlanarDistance(destination, origin) ? destination2 : destination;
        }

        public static float PlanarDistance(Vector3 a, Vector3 b)
        {
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
        }

        //# 대상 곁 도착점 — 대상에서 출발지 쪽으로 offset. offset 이 음수면 대상 너머(등 뒤).
        public static Vector3 Arrival(Vector3 origin, Vector3 target, float offset)
        {
            return target + LeapDirection(origin, target) * offset;
        }
    }
}

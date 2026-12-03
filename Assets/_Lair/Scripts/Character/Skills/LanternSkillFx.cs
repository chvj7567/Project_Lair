using System.Collections.Generic;
using ChvjUnityInfra;
using Lair.Data;
using UnityEngine;

namespace Lair.Character
{
    internal static class LanternSkillFx
    {
        public static CHPoolable NewLight(Vector3 position, float scale)
        {
            CHPoolable light = HeroSkillFx.SpawnTracked(EVisual.HeroSanctuaryFx);
            if (light == null)
                return null;
            light.transform.SetPositionAndRotation(position, Quaternion.identity);
            light.transform.localScale = Vector3.one * scale;
            return light;
        }

        public static void Release(CHPoolable light)
        {
            if (light != null)
            {
                CHMPool.Instance?.Push(light);
            }
        }

        public static void ShowPath(List<CHPoolable> lights, Vector3 start, Vector3 end, float halfWidth)
        {
            int segments = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(start, end) / (halfWidth * 1.5f)));
            for (int i = 0; i <= segments; i++)
            {
                lights.Add(NewLight(OnGround(Vector3.Lerp(start, end, i / (float)segments)), halfWidth * 2f));
            }
        }

        public static void ReleasePath(List<CHPoolable> lights)
        {
            foreach (CHPoolable light in lights)
            {
                Release(light);
            }
            lights.Clear();
        }

        public static void Burn(Vector3 position, float radius)
        {
            HeroSkillFx.SpawnAtRequired(EVisual.HeroCrushingLeapFx, OnGround(position), radius * 2f, Quaternion.identity);
        }

        public static void BurnPath(Vector3 start, Vector3 end, float halfWidth)
        {
            int segments = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(start, end) / (halfWidth * 2f)));
            for (int i = 0; i <= segments; i++)
            {
                Burn(Vector3.Lerp(start, end, i / (float)segments), halfWidth);
            }
        }

        private static Vector3 OnGround(Vector3 position) => new Vector3(position.x, 0.1f, position.z);
    }
}

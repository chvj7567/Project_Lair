using UnityEngine;

namespace Lair.Battle
{
    //# PC(Standalone) 빌드 시작 시 16:9 창모드(기본 1920x1080)로 맞춘다. 모바일·에디터는 불변. UI 기준 해상도(1280x720)는 그대로.
    public static class PcWindowResolution
    {
        public const int TargetWidth = 1920;
        public const int TargetHeight = 1080;
        //# 작업표시줄·제목줄 여유(px) — 모니터가 작으면 이만큼 뺀 높이에 16:9 로 맞춘다.
        private const int ScreenMargin = 120;

        //# 모니터(w×h) 안에 들어가는 16:9 창 크기. 목표보다 작은 모니터면 축소.
        public static Vector2Int ComputeWindowSize(int displayWidth, int displayHeight)
        {
            int height = Mathf.Min(TargetHeight, displayHeight - ScreenMargin);
            height = Mathf.Min(height, Mathf.RoundToInt((displayWidth - 40) * 9f / 16f));
            if (height <= 0)
                return new Vector2Int(TargetWidth, TargetHeight);
            return new Vector2Int(Mathf.RoundToInt(height * 16f / 9f), height);
        }

#if UNITY_STANDALONE && !UNITY_EDITOR
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Apply()
        {
            Resolution display = Screen.currentResolution;
            Vector2Int size = ComputeWindowSize(display.width, display.height);
            Screen.SetResolution(size.x, size.y, FullScreenMode.Windowed);
        }
#endif
    }
}

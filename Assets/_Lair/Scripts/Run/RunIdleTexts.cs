using System;
using System.Collections.Generic;

namespace Lair.RunMode
{
    //# Run 패널 대기 상태 표시값 — View 는 그대로 표시만 한다.
    public sealed class RunIdleInfo
    {
        public string SubtitleText;
        public string TargetText;
        public string ShardText;
        public string WaitText;
    }

    //# 대기 안내 문구 조립(순수 계산) — 다음 트리거·직전 획득·획득 수.
    public static class RunIdleTexts
    {
        //# 아직 발동 전인 첫 패시브 트리거 인덱스 — 없으면 -1.
        public static int NextPassiveIndex(int total, Func<int, bool> acquired)
        {
            for (int i = 0; i < total; ++i)
            {
                if (acquired(i) == false)
                    return i;
            }
            return -1;
        }

        //# passivePercent < 0 = 남은 패시브 없음, activeRemaining < 0 = 남은 액티브 없음, lastPick 비면 줄 생략.
        public static string BuildWait(Func<int, string> text, int passivePercent, float activeRemaining, int pickCount, string lastPick)
        {
            List<string> lines = new List<string>
            {
                passivePercent >= 0 ? string.Format(text(RunStrings.NextPassive), passivePercent) : text(RunStrings.NoMorePassive),
                activeRemaining >= 0f ? string.Format(text(RunStrings.NextActive), (int)Math.Ceiling(activeRemaining)) : text(RunStrings.NoMoreActive),
            };
            if (string.IsNullOrEmpty(lastPick) == false)
            {
                lines.Add(lastPick);
            }
            lines.Add(string.Format(text(RunStrings.PickCount), pickCount));
            return string.Join("\n", lines);
        }
    }
}

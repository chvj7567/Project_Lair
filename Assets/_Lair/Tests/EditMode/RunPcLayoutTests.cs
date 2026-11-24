using Lair.Battle;
using Lair.UI;
using NUnit.Framework;
using UnityEngine;

namespace Lair.Tests.EditMode
{
    public class RunPcLayoutTests
    {
        [Test]
        public void 패널_433은_1280의_33퍼센트_가림()
        {
            Assert.AreEqual(433f / 1280f, RunCardPanel.ComputeDockFraction(433f, 1280f), 1e-5f);
            Assert.AreEqual(433f / 1280f, RunCardPanel.ComputeDockFraction(433f, 0f), 1e-5f);
        }

        [Test]
        public void 카메라_인셋_원래_폭이_왼쪽_영역에_딱_맞는다()
        {
            float f = 433f / 1280f;
            BattleCamera.ComputeInsetView(7f, 16f / 9f, f, out float size, out float shift);
            float width = 2f * size * (16f / 9f);
            Assert.AreEqual(2f * 7f * (16f / 9f), width * (1f - f), 1e-3f);
            //# 원래 중심이 왼쪽 영역 중앙((1-f)/2)에 오도록 오른쪽으로 f/2 폭 이동.
            Assert.AreEqual(width * f * 0.5f, shift, 1e-3f);
            BattleCamera.ComputeInsetView(7f, 16f / 9f, 0f, out size, out shift);
            Assert.AreEqual(7f, size, 1e-5f);
            Assert.AreEqual(0f, shift, 1e-5f);
        }

        [Test]
        public void PC_창_크기는_16대9이고_작은_모니터면_축소()
        {
            Vector2Int big = PcWindowResolution.ComputeWindowSize(3840, 2160);
            Assert.AreEqual(new Vector2Int(1920, 1080), big);
            Vector2Int small = PcWindowResolution.ComputeWindowSize(1366, 768);
            Assert.LessOrEqual(small.y, 768 - 120);
            Assert.AreEqual(small.y * 16, small.x * 9, 16);
        }
    }
}

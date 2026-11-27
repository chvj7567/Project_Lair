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

        [TestCase(1280f, 486f)]
        [TestCase(960f, 364.8f)]
        public void 영혼_슬롯_실제_폭과_전장_인셋은_같은_비율을_사용한다(float canvasWidth, float panelWidth)
        {
            GameObject canvas = new GameObject("Canvas", typeof(RectTransform));
            try
            {
                RectTransform canvasRect = (RectTransform)canvas.transform;
                canvasRect.sizeDelta = new Vector2(canvasWidth, 720f);
                GameObject panel = new GameObject("RunCardPanel", typeof(RectTransform));
                RectTransform panelRect = (RectTransform)panel.transform;
                panelRect.SetParent(canvasRect, false);
                RunCardPanel view = panel.AddComponent<RunCardPanel>();
                float inset = -1f;

                view.InitUI(new RunCardPanelArg { OnDock = value => inset = value });

                Assert.AreEqual(panelWidth, panelRect.rect.width, 1e-3f);
                Assert.AreEqual(panelRect.rect.width / canvasRect.rect.width, inset, 1e-5f);
                Assert.AreEqual(new Vector2(1f, 0f), panelRect.anchorMin);
                Assert.AreEqual(new Vector2(1f, 1f), panelRect.anchorMax);
            }
            finally
            {
                Object.DestroyImmediate(canvas);
            }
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

        [Test]
        public void HUD_상단_그룹은_폭_안으로_축소_이동하고_하단_위젯은_중앙_축소된다()
        {
            //# 폭 847 인셋: 상단 -539~443(982) → 폭 안, 하단 1198 → 폭 안.
            HudInsetFitter.ComputeTopFit(-539f, 443f, 847f, out float scale, out float shift);
            Assert.Less(scale, 1f);
            Assert.GreaterOrEqual(-539f * scale + shift, -847f * 0.5f);
            Assert.LessOrEqual(443f * scale + shift, 847f * 0.5f);
            Assert.AreEqual(1f, HudInsetFitter.ComputeCenterScale(500f, 847f), 1e-5f);
            Assert.LessOrEqual(1198f * HudInsetFitter.ComputeCenterScale(1198f, 847f), 847f);
        }

        [Test]
        public void 대기_안내는_다음_패시브_액티브_직전_획득_획득_수를_줄로_조립한다()
        {
            bool[] acquired = { true, true, false };
            Assert.AreEqual(2, Lair.RunMode.RunIdleTexts.NextPassiveIndex(3, i => acquired[i]));
            Assert.AreEqual(-1, Lair.RunMode.RunIdleTexts.NextPassiveIndex(2, i => true));
            string text = Lair.RunMode.RunIdleTexts.BuildWait(id => "{0}", 70, 12.2f, 3, "last");
            Assert.AreEqual("70\n13\nlast\n3", text);
            Assert.AreEqual(3, Lair.RunMode.RunIdleTexts.BuildWait(id => id.ToString(), -1, -1f, 0, string.Empty).Split('\n').Length);
        }

        private static Lair.Data.RunConfig_NestRow Nest(int pick, int slot) => new Lair.Data.RunConfig_NestRow { pickIndex = pick, slot = slot };

        [Test]
        public void 스포너_표시_순서는_고른_순서_묶음이고_묶음_안은_행_순서다()
        {
            //# 실제 배치: 첫=3·2, 둘째=4·1, 셋째=5·6 → 표시 위치→스포너 인덱스.
            Lair.Data.RunConfig_NestRow[] map = { Nest(1, 1), Nest(0, 3), Nest(2, 5), Nest(0, 2), Nest(1, 4), Nest(2, 6) };
            CollectionAssert.AreEqual(new[] { 2, 1, 0, 3, 4, 5 }, Lair.RunMode.RunNestLayout.DisplayOrder(map));
            //# 같은 pickIndex 안에서는 행 순서(여기선 4 다음 1).
            Lair.Data.RunConfig_NestRow[] sorted = { Nest(0, 3), Nest(0, 2), Nest(1, 4), Nest(1, 1), Nest(2, 5), Nest(2, 6) };
            CollectionAssert.AreEqual(new[] { 2, 1, 3, 0, 4, 5 }, Lair.RunMode.RunNestLayout.DisplayOrder(sorted));
        }

        [Test]
        public void 표시_번호는_표시_순서에서_놓인_위치_더하기_1이다()
        {
            int[] order = { 2, 1, 3, 0, 4, 5 };
            int[] expected = { 4, 2, 1, 3, 5, 6 };
            for (int i = 0; i < 6; ++i)
            {
                Assert.AreEqual(expected[i], Lair.RunMode.RunNestLayout.DisplayNumber(i, order));
            }
            Assert.AreEqual(3, Lair.RunMode.RunNestLayout.DisplayNumber(2, null), "순서 없으면 인덱스+1");
            Assert.AreEqual(10, Lair.RunMode.RunNestLayout.DisplayNumber(9, order), "못 찾으면 인덱스+1");
        }

        [Test]
        public void 스포너_표시_순서는_잘못된_데이터면_null이다()
        {
            Assert.IsNull(Lair.RunMode.RunNestLayout.DisplayOrder(null));
            Assert.IsNull(Lair.RunMode.RunNestLayout.DisplayOrder(new Lair.Data.RunConfig_NestRow[0]));
            Assert.IsNull(Lair.RunMode.RunNestLayout.DisplayOrder(new[] { Nest(0, 1), Nest(0, 1) }), "둥지 중복");
            Assert.IsNull(Lair.RunMode.RunNestLayout.DisplayOrder(new[] { Nest(0, 1), Nest(0, 3) }), "범위 밖");
        }

        [Test]
        public void 효과_라벨은_파라미터_키별로_사람이_읽는_문구로_매핑된다()
        {
            Assert.AreEqual(Lair.RunMode.RunStrings.EffectCooldown, Lair.RunMode.RunCardPanelViewModel.LabelStringOf("cdMul", Lair.Data.ECardGradeScaleMode.Delta));
            Assert.AreEqual(Lair.RunMode.RunStrings.EffectDebuffDuration, Lair.RunMode.RunCardPanelViewModel.LabelStringOf("durationBonusPerPick", Lair.Data.ECardGradeScaleMode.Linear));
        }
    }
}

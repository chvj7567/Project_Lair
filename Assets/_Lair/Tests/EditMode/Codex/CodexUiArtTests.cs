using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Lair.Tests.EditMode
{
    //# 도감 GPT 아트 세트(monster-codex-ui-art §2·§3) - 유지 14장 임포트 설정과 구 스프라이트 참조 제거 확인.
    public class CodexUiArtTests
    {
        private const string ArtDir = "Assets/_Lair/Art/Sprites/CodexUI/";
        private const string UiDir = "Assets/_Lair/Art/UI/";

        //# (이름, 좌, 하, 우, 상 보더)
        private static readonly object[][] Cases =
        {
            new object[] { "CodexCellBgLocked", 36f, 36f, 36f, 36f },
            new object[] { "CodexCellFrameG1", 36f, 36f, 36f, 36f },
            new object[] { "CodexCellFrameG2", 36f, 36f, 36f, 36f },
            new object[] { "CodexCellFrameG3", 36f, 36f, 36f, 36f },
            new object[] { "CodexCellFrameG4", 36f, 36f, 36f, 36f },
            new object[] { "CodexCellFrameG5", 36f, 36f, 36f, 36f },
            new object[] { "CodexCellFrameLocked", 36f, 36f, 36f, 36f },
            new object[] { "CodexCellFramePulse", 36f, 36f, 36f, 36f },
            new object[] { "CodexTierHeader", 24f, 24f, 24f, 24f },
            new object[] { "CodexCross", 0f, 0f, 0f, 0f },
            new object[] { "CodexPreviewBg", 0f, 0f, 0f, 0f },
            new object[] { "CodexGlow", 0f, 0f, 0f, 0f },
            new object[] { "CodexUnlockRing", 0f, 0f, 0f, 0f },
            new object[] { "CodexSpark", 0f, 0f, 0f, 0f },
        };

        [Test]
        public void 도감_아트_14장이_모두_표에_있다()
        {
            Assert.AreEqual(14, Cases.Length);
        }

        [TestCaseSource(nameof(Cases))]
        public void 도감_스프라이트_임포트_설정이_표와_일치한다(string name, float left, float bottom, float right, float top)
        {
            TextureImporter importer = AssetImporter.GetAtPath(ArtDir + name + ".png") as TextureImporter;
            Assert.IsNotNull(importer, name);
            Assert.AreEqual(TextureImporterType.Sprite, importer.textureType, name);
            Assert.AreEqual(300f, importer.spritePixelsPerUnit, 0.001f, name + " PPU");
            Assert.AreEqual(FilterMode.Bilinear, importer.filterMode, name + " 필터");
            Assert.IsFalse(importer.mipmapEnabled, name + " 밉맵");
            Assert.IsTrue(importer.alphaIsTransparency, name + " alphaIsTransparency");
            Assert.AreEqual(new Vector4(left, bottom, right, top), importer.spriteBorder, name + " 보더(L,B,R,T)");
        }

        [TestCase("CodexPopup")]
        [TestCase("CodexMonsterCell")]
        public void 도감_프리팹은_구_Px_Codex_스프라이트를_참조하지_않는다(string prefab)
        {
            foreach (string dependency in AssetDatabase.GetDependencies(UiDir + prefab + ".prefab", true))
            {
                StringAssert.DoesNotContain("Px_CodexCellFrame", dependency);
                StringAssert.DoesNotContain("Px_CodexGlow", dependency);
                StringAssert.DoesNotContain("Px_CodexSpark", dependency);
            }
        }
    }
}

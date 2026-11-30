using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Lair.Tests.EditMode
{
    //# 옻칠 UI 세트 Lacquer* 36장 - 목록·임포트 설정·9-slice 보더·모서리 투명 확인 (기획서 run-2b-ui-and-art §9.3·§9.4(6)).
    public class LacquerUiArtTests
    {
        private const string ArtDir = "Assets/_Lair/Art/Sprites/LacquerUI/";

        private static readonly string[] NineSlice =
        {
            "PanelFrame", "TitlePlaque", "Panel", "PanelSunk", "ArenaFrame", "Cell", "Selected", "RelicCell", "Tag", "IconFrame",
            "BtnBlood", "BtnGold", "Btn", "BtnOff", "BtnSoul", "Ribbon", "Divider", "TabOn", "TabOff",
            "Chip", "ChipOn", "ChipBand", "NewBadge", "ProgressTrack", "ProgressFill", "ScrollTrack", "ScrollThumb",
        };

        private static readonly string[] Simple =
        {
            "CloseBtn", "Lantern", "BadgeRed", "BadgeSoul", "Star", "NewDot", "Check", "Cross", "Lock",
        };

        private static string[] All()
        {
            string[] all = new string[NineSlice.Length + Simple.Length];
            NineSlice.CopyTo(all, 0);
            Simple.CopyTo(all, NineSlice.Length);
            return all;
        }

        private static string AssetPath(string n) { return ArtDir + "Lacquer" + n + ".png"; }

        private static string FilePath(string n)
        {
            return Path.Combine(Directory.GetParent(Application.dataPath).FullName, AssetPath(n));
        }

        private static TextureImporter Importer(string n)
        {
            return AssetImporter.GetAtPath(AssetPath(n)) as TextureImporter;
        }

        private static Texture2D Load(string n)
        {
            Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            tex.LoadImage(File.ReadAllBytes(FilePath(n)));
            return tex;
        }

        [Test]
        public void 설치_목록은_정확히_36개이고_폴더_PNG와_일치한다()
        {
            Assert.AreEqual(36, All().Length);
            string[] files = Directory.GetFiles(Path.GetDirectoryName(FilePath("Btn")), "*.png");
            string[] expected = new string[36];
            string[] all = All();
            for (int i = 0; i < all.Length; i++)
            {
                expected[i] = "Lacquer" + all[i] + ".png";
                Assert.IsTrue(File.Exists(FilePath(all[i])), "없음: " + expected[i]);
            }
            Assert.AreEqual(36, files.Length, "폴더 PNG 수가 기대 목록과 다름");
        }

        [Test]
        public void 임포트_설정이_스프라이트_Single_PPU300_Bilinear_밉맵끔_알파투명이다()
        {
            foreach (string n in All())
            {
                TextureImporter imp = Importer(n);
                Assert.IsNotNull(imp, n);
                Assert.AreEqual(TextureImporterType.Sprite, imp.textureType, n);
                Assert.AreEqual(SpriteImportMode.Single, imp.spriteImportMode, n);
                Assert.AreEqual(300f, imp.spritePixelsPerUnit, n);
                Assert.AreEqual(FilterMode.Bilinear, imp.filterMode, n);
                Assert.IsFalse(imp.mipmapEnabled, n);
                Assert.IsTrue(imp.alphaIsTransparency, n);
            }
        }

        [Test]
        public void 크기가_4096_이하이다()
        {
            foreach (string n in All())
            {
                Texture2D tex = Load(n);
                Assert.LessOrEqual(tex.width, 4096, n);
                Assert.LessOrEqual(tex.height, 4096, n);
                Object.DestroyImmediate(tex);
            }
        }

        [Test]
        public void 늘림_스프라이트는_보더가_있고_합이_크기보다_작다()
        {
            foreach (string n in NineSlice)
            {
                Vector4 b = Importer(n).spriteBorder;
                Texture2D tex = Load(n);
                Assert.IsTrue(b != Vector4.zero, n + " 보더 0");
                Assert.Less(b.x + b.z, tex.width, n + " 좌우 합");
                Assert.Less(b.y + b.w, tex.height, n + " 상하 합");
                Object.DestroyImmediate(tex);
            }
        }

        [Test]
        public void 단순_스프라이트는_보더가_0이다()
        {
            foreach (string n in Simple)
            {
                Assert.AreEqual(Vector4.zero, Importer(n).spriteBorder, n);
            }
        }

        [Test]
        public void 네_모서리_픽셀이_투명하다()
        {
            foreach (string n in All())
            {
                //# IconFrame·CloseBtn 은 모서리가 각진 사각형이라 모서리 불투명이 정상.
                if (n == "IconFrame" || n == "CloseBtn")
                    continue;

                Texture2D tex = Load(n);
                int w = tex.width - 1;
                int h = tex.height - 1;
                Assert.AreEqual(0f, tex.GetPixel(0, 0).a, n + " 좌하");
                Assert.AreEqual(0f, tex.GetPixel(w, 0).a, n + " 우하");
                Assert.AreEqual(0f, tex.GetPixel(0, h).a, n + " 좌상");
                Assert.AreEqual(0f, tex.GetPixel(w, h).a, n + " 우상");
                Object.DestroyImmediate(tex);
            }
        }
    }
}

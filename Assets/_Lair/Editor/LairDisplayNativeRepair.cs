using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore;
using UnityEngine.TextCore.LowLevel;

namespace Lair.EditorTools
{
    internal static class LairDisplayNativeRepair
    {
        private const string FontPath = "Assets/_Lair/Data/Fonts/LairDisplay SDF.asset";
        private const string NativePath = "Assets/_Lair/Data/Fonts/LairDisplayNative.asset";
        private const string BodyPath = "Assets/_Lair/Data/Fonts/NotoSansKR SDF.asset";

        [MenuItem("Lair/UI/Inspect Display Font")]
        public static void Inspect()
        {
            foreach (string path in new[] { FontPath, BodyPath })
            {
                TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
                if (font == null)
                {
                    Debug.LogError($"[Lair font] Missing asset at {path}");
                    continue;
                }

                UnityEngine.Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(path);
                string subNames = string.Join(", ", subAssets.Select(asset => asset.GetType().Name + " " + asset.name));
                Debug.Log($"[Lair font] {path}: {font.faceInfo.familyName}, {font.characterTable.Count} characters; " +
                          $"atlas array {font.atlasTextures?.Length}; material {font.material?.name}; sub-assets {subNames}");
            }
        }

        [MenuItem("Lair/UI/Serialize Display Font")]
        public static void Repair()
        {
            if (AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(NativePath) != null)
                throw new InvalidOperationException("Native staging asset already exists");

            TMP_FontAsset body = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BodyPath);
            TMP_FontAsset display = ScriptableObject.CreateInstance<TMP_FontAsset>();
            display.name = "LairDisplay SDF";
            display.faceInfo = new FaceInfo
            {
                familyName = "Noto Serif KR",
                styleName = "SemiBold",
                pointSize = 64,
                scale = 1,
                lineHeight = 91.968f,
                ascentLine = 73.664f,
                capLine = 46.656f,
                meanLine = 32.896f,
                descentLine = -18.304f,
                superscriptOffset = 73.664f,
                superscriptSize = 0.5f,
                subscriptOffset = -18.304f,
                subscriptSize = 0.5f,
                underlineOffset = -4.8f,
                underlineThickness = 3.2f,
                strikethroughOffset = 19.712f,
                strikethroughThickness = 3.2f,
                tabWidth = 16f,
            };

            Texture2D atlas = new Texture2D(1024, 1024, TextureFormat.Alpha8, false, true)
            {
                name = "LairDisplay SDF Atlas",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            atlas.LoadRawTextureData(File.ReadAllBytes("Temp/LairDisplayNativeAtlas.bin"));
            atlas.Apply(false, false);
            display.atlasTextures = new[] { atlas };

            Material material = new Material(body.material) { name = "LairDisplay SDF Material" };
            material.SetTexture(ShaderUtilities.ID_MainTex, atlas);
            material.SetFloat(ShaderUtilities.ID_TextureWidth, 1024);
            material.SetFloat(ShaderUtilities.ID_TextureHeight, 1024);
            material.SetFloat(ShaderUtilities.ID_GradientScale, 9);
            display.material = material;
            display.atlasPopulationMode = AtlasPopulationMode.Static;
            display.fallbackFontAssetTable = new List<TMP_FontAsset> { body };

            string[] sections = File.ReadAllText("Temp/LairDisplayNativeData.txt").Split(new[] { "\n\n" }, StringSplitOptions.None);
            Dictionary<uint, Glyph> glyphs = new Dictionary<uint, Glyph>();
            foreach (string row in sections[0].Split('\n'))
            {
                string[] values = row.Split(',');
                uint index = uint.Parse(values[0], CultureInfo.InvariantCulture);
                GlyphMetrics metrics = new GlyphMetrics(Parse(values[1]), Parse(values[2]), Parse(values[3]), Parse(values[4]), Parse(values[5]));
                GlyphRect rect = new GlyphRect(int.Parse(values[6]), int.Parse(values[7]), int.Parse(values[8]), int.Parse(values[9]));
                Glyph glyph = new Glyph(index, metrics, rect, 1, 0);
                glyphs.Add(index, glyph);
                display.glyphTable.Add(glyph);
            }

            foreach (string row in sections[1].Split('\n'))
            {
                string[] values = row.Split(',');
                uint codePoint = uint.Parse(values[0], CultureInfo.InvariantCulture);
                uint index = uint.Parse(values[1], CultureInfo.InvariantCulture);
                display.characterTable.Add(new TMP_Character(codePoint, display, glyphs[index]));
            }

            SerializedObject serialized = new SerializedObject(display);
            serialized.FindProperty("m_Version").stringValue = "1.1.0";
            serialized.FindProperty("m_AtlasWidth").intValue = 1024;
            serialized.FindProperty("m_AtlasHeight").intValue = 1024;
            serialized.FindProperty("m_AtlasPadding").intValue = 8;
            serialized.FindProperty("m_AtlasRenderMode").intValue = (int)GlyphRenderMode.SDFAA;
            SerializedProperty unitsPerEm = serialized.FindProperty("m_FaceInfo.m_UnitsPerEM");
            if (unitsPerEm != null)
            {
                unitsPerEm.intValue = 1000;
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
            display.ReadFontAssetDefinition();

            AssetDatabase.CreateAsset(display, NativePath);
            AssetDatabase.AddObjectToAsset(atlas, display);
            AssetDatabase.AddObjectToAsset(material, display);
            EditorUtility.SetDirty(display);
            AssetDatabase.SaveAssetIfDirty(display);
            AssetDatabase.ImportAsset(NativePath, ImportAssetOptions.ForceSynchronousImport);

            TMP_FontAsset reloaded = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(NativePath);
            Debug.Log($"[Lair font] Serialized {reloaded.characterTable.Count} glyphs, atlas {reloaded.atlasTexture.width}, material {reloaded.material.name}.");
        }

        private static float Parse(string value) => float.Parse(value, CultureInfo.InvariantCulture);
    }
}

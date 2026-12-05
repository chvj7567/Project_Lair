using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Lair.Battle;
using Lair.Character;
using Lair.Data;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Lair.Tests.EditMode
{
    //# 챕터 6~10 동방 영웅 5명의 에셋 무결성 (chapters-6-10 §12.1 T11) - 시트·스펙·초상·클립·컨트롤러·프리팹·Addressable·HeroStageVariantConfig.
    //# 서방 5직업은 HeroSheetGateTests·Chapter3ArtIntegrityTests 가 맡고, 여기는 동방만 검증한다(동방 시트는 1단계 한 장을 5스테이지가 공유).
    public class EasternHeroAssetTests : ChapterStaticStateTestBase
    {
        private const string SheetDir = "Assets/_Lair/Art/Sprites/Heroes2D/";
        private const string IconDir = "Assets/_Lair/Art/Sprites/HeroIcons/";
        private const string AnimDir = "Assets/_Lair/Art/Animations/Heroes2D/";
        private const string ControllerDir = "Assets/_Lair/Art/Animations/";
        private const string PrefabDir = "Assets/_Lair/Art/Characters/";
        private const string VariantAssetPath = "Assets/_Lair/Data/HeroStageVariantConfig.asset";
        private const string AddressGroupPath = "Assets/AddressableAssetsData/AssetGroups/Resource.asset";

        private static readonly string[] EastHeroes = { "Byeolgun", "Singung", "Jagaek", "Jangsa", "Toemaseung" };
        private static readonly string[] WestPairs = { "Knight", "Archer", "Assassin", "Berserker", "Paladin" };
        private static readonly float[] ExpectedPpu = { 161f, 160f, 149f, 142.79f, 150.87f };
        private static readonly string[] ClipRows = { "idle", "walk", "run", "slash01", "slash02", "stab", "hit", "death", "spawn" };
        private static readonly string[] AttackRows = { "slash01", "slash02", "stab" };

        private static string ClipName(string hero, string row)
        {
            return hero + "_" + char.ToUpperInvariant(row[0]) + row.Substring(1);
        }

        private static int SpriteRow(string row)
        {
            switch (row)
            {
                case "idle": return 0;
                case "walk":
                case "run": return 1;
                case "hit": return 3;
                case "death": return 4;
                case "spawn": return 5;
                default: return 2;
            }
        }

        private static JObject Spec(string hero)
        {
            return JObject.Parse(File.ReadAllText(SheetDir + hero + "_SheetSpec.json"));
        }

        private static AnimationClip LoadClip(string hero, string row)
        {
            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(AnimDir + ClipName(hero, row) + ".anim");
            Assert.IsNotNull(clip, ClipName(hero, row));
            return clip;
        }

        private static void AssertNoBrokenReferences(GameObject root, string label)
        {
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            {
                Assert.AreEqual(0, GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(child.gameObject), $"{label}/{child.name} Missing Script");
            }
            foreach (Component component in root.GetComponentsInChildren<Component>(true))
            {
                Assert.IsNotNull(component, $"{label} null 컴포넌트");
                SerializedObject so = new SerializedObject(component);
                SerializedProperty property = so.GetIterator();
                while (property.NextVisible(true))
                {
                    if (property.propertyType == SerializedPropertyType.ObjectReference
                        && property.objectReferenceValue == null
                        && property.objectReferenceInstanceIDValue != 0)
                    {
                        Assert.Fail($"{label}/{component.GetType().Name}.{property.propertyPath} 가 삭제된 에셋을 가리킴");
                    }
                }
            }
        }

        private static HashSet<System.Type> ComponentTypes(GameObject root)
        {
            HashSet<System.Type> types = new HashSet<System.Type>();
            foreach (Component c in root.GetComponentsInChildren<Component>(true))
            {
                types.Add(c.GetType());
            }
            return types;
        }

        //# ===== HeroStageVariantConfig (6,1)~(10,5) =====

        [Test]
        public void 변형_정본은_50엔트리이고_동방_25엔트리가_챕터_6에서_10_순서로_채워져_있다()
        {
            HeroStageVariantConfig config = AssetDatabase.LoadAssetAtPath<HeroStageVariantConfig>(VariantAssetPath);
            Assert.IsNotNull(config);
            Assert.AreEqual(50, config.Stages.Count);

            for (int i = 25; i < 50; ++i)
            {
                Assert.AreEqual(i / 5 + 1, config.Stages[i].ChapterId, $"엔트리 {i} ChapterId");
                Assert.AreEqual(i % 5 + 1, config.Stages[i].StageIndex, $"엔트리 {i} StageIndex");
            }
        }

        [Test]
        public void 동방_25엔트리의_초상은_비어_있지_않고_챕터_영웅의_초상이며_GetStage_조회와_같다()
        {
            HeroStageVariantConfig config = AssetDatabase.LoadAssetAtPath<HeroStageVariantConfig>(VariantAssetPath);

            for (int chapter = 6; chapter <= 10; ++chapter)
            {
                string hero = EastHeroes[chapter - 6];
                for (int stage = 1; stage <= 5; ++stage)
                {
                    int linear = StageProgress.ToLinear(chapter, stage);
                    HeroStageVariant variant = config.GetStage(linear);
                    string label = $"{chapter}-{stage}";

                    Assert.AreEqual(chapter, variant.ChapterId, label);
                    Assert.AreEqual(stage, variant.StageIndex, label);
                    Assert.IsNotNull(variant.Portrait, label + " Portrait");
                    Assert.AreEqual(IconDir + hero + ".png", AssetDatabase.GetAssetPath(variant.Portrait), label + " 초상 소속 영웅");
                }
            }
        }

        [Test]
        public void 동방_초상은_영웅마다_서로_다르고_서방_초상과_겹치지_않는다()
        {
            HeroStageVariantConfig config = AssetDatabase.LoadAssetAtPath<HeroStageVariantConfig>(VariantAssetPath);
            HashSet<Sprite> east = new HashSet<Sprite>();
            HashSet<Sprite> west = new HashSet<Sprite>();

            for (int linear = 1; linear <= 25; ++linear)
            {
                west.Add(config.GetStage(linear).Portrait);
            }
            for (int linear = 26; linear <= 50; ++linear)
            {
                east.Add(config.GetStage(linear).Portrait);
            }

            Assert.AreEqual(5, east.Count, "동방 초상은 영웅 5명 = 5종");
            foreach (Sprite portrait in east)
            {
                Assert.IsFalse(west.Contains(portrait), "서방 초상과 겹침: " + portrait.name);
            }
        }

        [TestCaseSource(nameof(EastHeroes))]
        public void 초상_PNG는_192x192다(string hero)
        {
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(IconDir + hero + ".png");
            Assert.IsNotNull(importer, hero);
            importer.GetSourceTextureWidthAndHeight(out int w, out int h);

            Assert.AreEqual(192, w, hero);
            Assert.AreEqual(192, h, hero);
        }

        //# ===== SheetSpec · 시트 =====

        [TestCaseSource(nameof(EastHeroes))]
        public void 시트_PNG는_1152x1152이고_발광_마스크가_없다(string hero)
        {
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(SheetDir + hero + "_Sheet.png");
            Assert.IsNotNull(importer, hero);
            importer.GetSourceTextureWidthAndHeight(out int w, out int h);

            Assert.AreEqual(1152, w, hero);
            Assert.AreEqual(1152, h, hero);
            Assert.IsFalse(File.Exists(SheetDir + hero + "_Sheet_Emission.png"), hero + " 발광 마스크 잔존");
        }

        [Test]
        public void SheetSpec_5개는_파싱되고_클래스명_셀_스테이지_수_PPU가_기획서_값이다()
        {
            for (int i = 0; i < 5; ++i)
            {
                string hero = EastHeroes[i];
                JObject spec = Spec(hero);
                JArray stages = (JArray)spec["stages"];

                Assert.AreEqual(hero, (string)spec["class"], hero);
                Assert.AreEqual(192, (int)spec["cell"], hero);
                Assert.AreEqual(5, stages.Count, hero);
                for (int stage = 0; stage < 5; ++stage)
                {
                    Assert.AreEqual(hero + "_Sheet", (string)stages[stage]["sheet"], $"{hero} stage {stage + 1} 시트(1단계 시트 공유)");
                    Assert.AreEqual(ExpectedPpu[i], (float)stages[stage]["ppu"], 0.005f, $"{hero} stage {stage + 1} ppu");
                }
            }
        }

        [TestCaseSource(nameof(EastHeroes))]
        public void 시트_임포터_PPU는_스펙과_같고_36스프라이트_192셀_이름규칙_피벗이_맞다(string hero)
        {
            JObject spec = Spec(hero);
            string sheet = hero + "_Sheet";
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(SheetDir + sheet + ".png");
            Assert.AreEqual(SpriteImportMode.Multiple, importer.spriteImportMode, sheet);
            Assert.AreEqual((float)spec["stages"][0]["ppu"], importer.spritePixelsPerUnit, 1e-3f, sheet + " PPU");

            HashSet<int> indices = new HashSet<int>();
            Regex pattern = new Regex("^" + sheet + "_(\\d+)$");
            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(SheetDir + sheet + ".png"))
            {
                Sprite sprite = asset as Sprite;
                if (sprite == null)
                    continue;
                Match match = pattern.Match(sprite.name);
                Assert.IsTrue(match.Success, $"{sheet} 스프라이트 이름 규칙 위반: {sprite.name}");
                Assert.IsTrue(indices.Add(int.Parse(match.Groups[1].Value)), $"{sprite.name} 중복");
                Assert.AreEqual(192f, sprite.rect.width, sprite.name);
                Assert.AreEqual(192f, sprite.rect.height, sprite.name);
                Assert.AreEqual(0.5f, sprite.pivot.x / sprite.rect.width, 0.001f, sprite.name + " pivot.x");
                Assert.AreEqual(0.0833f, sprite.pivot.y / sprite.rect.height, 0.001f, sprite.name + " pivot.y");
            }
            Assert.AreEqual(36, indices.Count, sheet);
            for (int i = 0; i < 36; ++i)
            {
                Assert.IsTrue(indices.Contains(i), $"{sheet}_{i} 없음");
            }
        }

        //# 서방 X_H9 와 같은 관계식 - heightWorld == hPx / ppu. 장사·퇴마승은 스펙 값이 서로 어긋나 실패할 수 있다(보고 참조).
        [TestCaseSource(nameof(EastHeroes))]
        public void 시트_월드_높이는_hPx_나누기_PPU와_같다(string hero)
        {
            JObject spec = Spec(hero);
            float heightWorld = (float)spec["heightWorld"];
            JArray stages = (JArray)spec["stages"];

            for (int stage = 0; stage < stages.Count; ++stage)
            {
                Assert.AreEqual(heightWorld, (float)stages[stage]["hPx"] / (float)stages[stage]["ppu"], 0.01f, $"{hero} stage {stage + 1} 월드 높이");
            }
        }

        //# ===== 클립 =====

        [TestCaseSource(nameof(EastHeroes))]
        public void 클립_9개가_존재하고_키프레임은_자기_시트의_6칸이다(string hero)
        {
            JObject clips = (JObject)Spec(hero)["clips"];

            foreach (string row in ClipRows)
            {
                AnimationClip clip = LoadClip(hero, row);
                string label = ClipName(hero, row);
                EditorCurveBinding[] bindings = AnimationUtility.GetObjectReferenceCurveBindings(clip);
                Assert.AreEqual(1, bindings.Length, label);
                ObjectReferenceKeyframe[] keys = AnimationUtility.GetObjectReferenceCurve(clip, bindings[0]);
                JArray keyTimes = (JArray)clips[row]["keyTimes"];

                Assert.AreEqual(6, keys.Length, label);
                for (int i = 0; i < 6; ++i)
                {
                    Assert.AreEqual(SheetDir + hero + "_Sheet.png", AssetDatabase.GetAssetPath(keys[i].value), $"{label}[{i}]");
                    Assert.AreEqual($"{hero}_Sheet_{SpriteRow(row) * 6 + i}", keys[i].value.name, $"{label}[{i}]");
                    Assert.AreEqual((float)keyTimes[i], keys[i].time, 0.0006f, $"{label}[{i}] 시각");
                }
                Assert.AreEqual((float)clips[row]["length"], clip.length, 1e-3f, label + " 길이");
                Assert.AreEqual((bool)clips[row]["loop"], AnimationUtility.GetAnimationClipSettings(clip).loopTime, label + " 루프");
            }
        }

        [TestCaseSource(nameof(EastHeroes))]
        public void 공격_클립은_OnAttackStrike_1개를_스펙_시각에_갖고_비공격_클립은_이벤트가_없다(string hero)
        {
            JObject clips = (JObject)Spec(hero)["clips"];

            foreach (string row in ClipRows)
            {
                AnimationEvent[] events = LoadClip(hero, row).events;
                string label = ClipName(hero, row);

                if (System.Array.IndexOf(AttackRows, row) < 0)
                {
                    Assert.AreEqual(0, events.Length, label);
                    continue;
                }
                int strikes = 0;
                foreach (AnimationEvent e in events)
                {
                    if (e.functionName != "OnAttackStrike")
                        continue;
                    ++strikes;
                    Assert.AreEqual((float)clips[row]["strikeClipLocalSec"], e.time, 0.0006f, label + " strike 시각");
                }
                Assert.AreEqual(1, strikes, label + " OnAttackStrike 개수");
            }
        }

        //# ===== 컨트롤러 =====

        [TestCaseSource(nameof(EastHeroes))]
        public void 컨트롤러는_파라미터_6종이고_모든_상태에_모션이_있으며_9개_클립을_참조한다(string hero)
        {
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerDir + hero + "_2D.controller");
            Assert.IsNotNull(controller, hero);

            Dictionary<string, AnimatorControllerParameterType> parameters = new Dictionary<string, AnimatorControllerParameterType>();
            foreach (AnimatorControllerParameter p in controller.parameters)
            {
                parameters[p.name] = p.type;
            }
            Assert.AreEqual(6, parameters.Count, hero + " 파라미터 수");
            Assert.AreEqual(AnimatorControllerParameterType.Float, parameters["Speed"]);
            Assert.AreEqual(AnimatorControllerParameterType.Trigger, parameters["Attack"]);
            Assert.AreEqual(AnimatorControllerParameterType.Int, parameters["AttackVariant"]);
            Assert.AreEqual(AnimatorControllerParameterType.Trigger, parameters["Hit"]);
            Assert.AreEqual(AnimatorControllerParameterType.Bool, parameters["Dead"]);
            Assert.AreEqual(AnimatorControllerParameterType.Trigger, parameters["Spawn"]);

            foreach (AnimatorControllerLayer layer in controller.layers)
            {
                foreach (ChildAnimatorState child in layer.stateMachine.states)
                {
                    Assert.IsNotNull(child.state.motion, $"{hero} 상태 {child.state.name} 모션 없음");
                }
            }
            HashSet<string> referenced = new HashSet<string>();
            foreach (AnimationClip clip in controller.animationClips)
            {
                referenced.Add(clip.name);
            }
            foreach (string row in ClipRows)
            {
                Assert.IsTrue(referenced.Contains(ClipName(hero, row)), $"{ClipName(hero, row)} 가 컨트롤러에서 참조되지 않음");
            }
        }

        [Test]
        public void 컨트롤러_파라미터는_서방_짝_컨트롤러와_이름과_타입이_같다()
        {
            for (int i = 0; i < 5; ++i)
            {
                AnimatorController east = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerDir + EastHeroes[i] + "_2D.controller");
                AnimatorController west = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerDir + WestPairs[i] + "_2D.controller");
                Assert.IsNotNull(east, EastHeroes[i]);
                Assert.IsNotNull(west, WestPairs[i]);

                HashSet<string> eastParams = new HashSet<string>();
                HashSet<string> westParams = new HashSet<string>();
                foreach (AnimatorControllerParameter p in east.parameters)
                {
                    eastParams.Add(p.name + ":" + p.type);
                }
                foreach (AnimatorControllerParameter p in west.parameters)
                {
                    westParams.Add(p.name + ":" + p.type);
                }
                Assert.IsTrue(eastParams.SetEquals(westParams), EastHeroes[i] + " vs " + WestPairs[i]);
            }
        }

        //# ===== 프리팹 · Addressable =====

        [TestCaseSource(nameof(EastHeroes))]
        public void 프리팹은_로드되고_끊어진_참조와_Missing_Script가_없다(string hero)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + hero + ".prefab");
            Assert.IsNotNull(prefab, hero);

            AssertNoBrokenReferences(prefab, hero + ".prefab");
        }

        [Test]
        public void 프리팹은_서방_짝_프리팹의_변형이고_컴포넌트_타입_구성과_aiType이_서방_짝과_같다()
        {
            ChapterDatabase db = WorldMapTestSupport.FullDb();

            for (int i = 0; i < 5; ++i)
            {
                GameObject east = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + EastHeroes[i] + ".prefab");
                GameObject west = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + WestPairs[i] + ".prefab");
                Assert.IsNotNull(east, EastHeroes[i]);
                Assert.IsNotNull(west, WestPairs[i]);

                Assert.AreSame(west, PrefabUtility.GetCorrespondingObjectFromSource(east), $"{EastHeroes[i]} 의 원본 프리팹은 {WestPairs[i]}");
                Assert.IsTrue(ComponentTypes(east).SetEquals(ComponentTypes(west)), $"{EastHeroes[i]} 컴포넌트 타입 집합");
                Assert.AreEqual(db.GetHero(WestPairs[i]).aiType, db.GetHero(EastHeroes[i]).aiType, $"{EastHeroes[i]} aiType");
            }
        }

        [TestCaseSource(nameof(EastHeroes))]
        public void 프리팹은_영웅_전투_컴포넌트를_갖고_공격_락은_서방_짝과_같다(string hero)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + hero + ".prefab");

            Assert.IsNotNull(prefab.GetComponent<LairCharacter>(), hero);
            Assert.IsNotNull(prefab.GetComponent<AutoCombatAI>(), hero);
            Assert.IsNotNull(prefab.GetComponent<Health>(), hero);
            Assert.IsNotNull(prefab.GetComponent<SimpleMover>(), hero);
            Assert.IsNotNull(prefab.GetComponent<HeroTargetProvider>(), hero);
            Assert.IsNotNull(prefab.GetComponent<HeroSkillRunner>(), hero);
            Assert.IsNotNull(prefab.GetComponent<HeroAttackGate>(), hero);
            MeleeAttacker attacker = prefab.GetComponent<MeleeAttacker>();
            Assert.IsNotNull(attacker, hero);
            Assert.IsTrue(attacker.DeferStrike, hero + " 영웅은 개시/strike 2분할");
        }

        [TestCaseSource(nameof(EastHeroes))]
        public void 프리팹의_애니메이터는_자기_컨트롤러를_쓴다(string hero)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + hero + ".prefab");
            Animator animator = prefab.GetComponentInChildren<Animator>(true);
            RuntimeAnimatorController controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerDir + hero + "_2D.controller");

            Assert.IsNotNull(animator, hero);
            Assert.AreSame(controller, animator.runtimeAnimatorController, hero);
        }

        [TestCaseSource(nameof(EastHeroes))]
        public void 프리팹_오버레이_4단계는_각_36칸이고_모두_자기_시트_스프라이트다(string hero)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + hero + ".prefab");
            MonsterTierOverlay overlay = prefab.GetComponentInChildren<MonsterTierOverlay>(true);
            Assert.IsNotNull(overlay, hero + " MonsterTierOverlay");
            SerializedObject so = new SerializedObject(overlay);

            for (int tier = 1; tier <= 4; ++tier)
            {
                string field = $"_tier{tier}Frames";
                SerializedProperty frames = so.FindProperty(field);
                Assert.AreEqual(36, frames.arraySize, $"{hero}.{field}");
                for (int i = 0; i < frames.arraySize; ++i)
                {
                    Object sprite = frames.GetArrayElementAtIndex(i).objectReferenceValue;
                    Assert.IsNotNull(sprite, $"{hero}.{field}[{i}] null");
                    Assert.AreEqual(SheetDir + hero + "_Sheet.png", AssetDatabase.GetAssetPath(sprite), $"{hero}.{field}[{i}] 소속 시트");
                }
            }
        }

        [TestCaseSource(nameof(EastHeroes))]
        public void 프리팹은_Addressable_Resource_그룹에_EHero_값명_주소로_등록돼_있다(string hero)
        {
            Assert.IsTrue(System.Enum.IsDefined(typeof(EHero), hero), "EHero 값명 " + hero);

            string guid = AssetDatabase.AssetPathToGUID(PrefabDir + hero + ".prefab");
            string groups = File.ReadAllText(AddressGroupPath).Replace("\r\n", "\n");
            string entry = "  - m_GUID: " + guid + "\n    m_Address: " + hero + "\n    m_ReadOnly: 0\n    m_SerializedLabels:\n    - Resource\n";

            StringAssert.Contains(entry, groups, hero);
            Assert.AreEqual(1, Regex.Matches(groups, "m_Address: " + hero + "\n").Count, hero + " 주소 중복");
        }
    }
}

using Lair.Tests.EditMode;
using System.Collections.Generic;
using ChvjUnityInfra;
using Lair.Battle;
using Lair.Data;
using Lair.Stage;
using Lair.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Lair.Tests.Battle
{
    //# 배틀 씬 실제 스포너 배치 — 기획서 scene-2d-conversion §3.2 · §3.4 · §3.5 · G2 · G5.
    //# 순수 식이 아니라 Battle.unity 에 직렬화된 실제 위치를 도트로 환산해 검증한다.
    public class BattleSceneLayoutTests
    {
        //# 16:9 원래 시야(도트)와 좌우 카메라 흔들림 여유. 모든 모드가 카메라 인셋으로 이 시야를 오른쪽 패널·열의 왼쪽에 맞춘다.
        private const float FieldLeft = 16.67f;
        private const float FieldRight = 1211.33f;
        private const float FieldTop = 111.2f;
        private const float FieldBottom = 613.3f;
        private const float HorizontalShakeMargin = 14.4f;
        private static readonly EMonster[] SpawnerOrder = { EMonster.Wisp, EMonster.Reaper, EMonster.Hex, EMonster.Wraith, EMonster.Plague, EMonster.Phantom };

        private static readonly Dictionary<EMonster, Vector2> ExpectedDot = new Dictionary<EMonster, Vector2>
        {
            { EMonster.Wisp, new Vector2(1163.12f, 366.38f) },
            { EMonster.Reaper, new Vector2(825.07f, 156.78f) },
            { EMonster.Hex, new Vector2(402.93f, 156.78f) },
            { EMonster.Wraith, new Vector2(64.88f, 366.38f) },
            { EMonster.Plague, new Vector2(402.93f, 575.97f) },
            { EMonster.Phantom, new Vector2(825.07f, 575.97f) },
        };

        private static readonly Dictionary<EMonster, float> ExpectedDelay = new Dictionary<EMonster, float>
        {
            { EMonster.Wisp, 8.560f },
            { EMonster.Reaper, 8.534f },
            { EMonster.Hex, 9.143f },
            { EMonster.Wraith, 10.700f },
            { EMonster.Plague, 9.847f },
            { EMonster.Phantom, 5.334f },
        };

        private Scene _scene;
        private List<Spawner> _spawners;

        [OneTimeSetUp]
        public void OpenScene()
        {
            _scene = DotSceneTestUtil.Open(DotSceneTestUtil.BattleScene);
            _spawners = DotSceneTestUtil.FindAll<Spawner>(_scene);
        }

        [OneTimeTearDown]
        public void CloseScene()
        {
            DotSceneTestUtil.Close(_scene);
        }

        private static EMonster TypeOf(Spawner s)
        {
            SerializedObject so = new SerializedObject(s);
            return (EMonster)so.FindProperty("_outputType").enumValueIndex;
        }

        [Test]
        public void 스포너는_정확히_6개이고_종이_모두_다르다()
        {
            Assert.AreEqual(6, _spawners.Count);
            HashSet<EMonster> types = new HashSet<EMonster>();
            foreach (Spawner s in _spawners)
            {
                types.Add(TypeOf(s));
            }
            Assert.AreEqual(6, types.Count);
        }

        [Test]
        public void 스포너_6개가_투기장_테두리_근처에_배치된다()
        {
            foreach (Spawner s in _spawners)
            {
                EMonster type = TypeOf(s);
                Vector2 dot = DotStageMapping.BattleGroundToDot(s.transform.position);
                Assert.AreEqual(ExpectedDot[type].x, dot.x, 0.05f, type + " dx");
                Assert.AreEqual(ExpectedDot[type].y, dot.y, 0.05f, type + " dy");
            }
        }

        [Test]
        public void 스포너_6개는_모두_지면_Y_0에_있다()
        {
            foreach (Spawner s in _spawners)
            {
                Assert.AreEqual(0f, s.transform.position.y, 1e-4f, TypeOf(s).ToString());
            }
        }

        [Test]
        public void 제단_외곽_상자가_HUD_영역과_겹치지_않는다()
        {
            foreach (Spawner s in _spawners)
            {
                Vector2 d = DotStageMapping.BattleGroundToDot(s.transform.position);
                string n = TypeOf(s).ToString();
                Assert.GreaterOrEqual(d.x - 22f - HorizontalShakeMargin, FieldLeft, n + " left");
                Assert.LessOrEqual(d.x + 22f + HorizontalShakeMargin, FieldRight, n + " right");
                Assert.GreaterOrEqual(d.y - 29f, FieldTop, n + " top");
                Assert.LessOrEqual(d.y + 9f, FieldBottom, n + " bottom");
            }
        }

        [Test]
        public void 제단_앵커는_투기장_타원_안이다()
        {
            foreach (Spawner s in _spawners)
            {
                Vector2 d = DotStageMapping.BattleGroundToDot(s.transform.position);
                float nx = (d.x - 614f) / 624f;
                float ny = (d.y - 366f) / 258f;
                Assert.AreEqual(0.88f * 0.88f, nx * nx + ny * ny, 0.004f, TypeOf(s).ToString());
            }
        }

        [Test]
        public void 제단의_외곽_상자는_투기장_테두리_안쪽이다()
        {
            foreach (Spawner s in _spawners)
            {
                Vector2 d = DotStageMapping.BattleGroundToDot(s.transform.position);
                float edgeX = Mathf.Abs(d.x - 614f) + 22f;
                float half = 258f * Mathf.Sqrt(1f - Mathf.Pow(edgeX / 624f, 2f));
                Assert.Greater(d.y - 29f, 366f - half, TypeOf(s) + " top edge");
                Assert.Less(d.y + 9f, 366f + half, TypeOf(s) + " bottom edge");
            }
        }

        [Test]
        public void 모든_제단은_영웅_진입점에서_46도트_이상_떨어진다()
        {
            BattleZone zone = DotSceneTestUtil.Find<BattleZone>(_scene);
            Transform entry = zone.transform.Find("HeroEntryPoint");
            Vector2 entryDot = DotStageMapping.BattleGroundToDot(entry.position);
            foreach (Spawner s in _spawners)
            {
                Vector2 d = DotStageMapping.BattleGroundToDot(s.transform.position);
                Assert.GreaterOrEqual(Vector2.Distance(entryDot, d), 46f, TypeOf(s).ToString());
            }
        }

        [Test]
        public void 제단_6개의_이웃한_화면_간격은_비슷하다()
        {
            float shortest = float.PositiveInfinity;
            float longest = 0f;
            for (int i = 0; i < SpawnerOrder.Length; ++i)
            {
                EMonster firstType = SpawnerOrder[i];
                EMonster secondType = SpawnerOrder[(i + 1) % SpawnerOrder.Length];
                Vector2 first = DotStageMapping.BattleGroundToDot(_spawners.Find(s => TypeOf(s) == firstType).transform.position);
                Vector2 second = DotStageMapping.BattleGroundToDot(_spawners.Find(s => TypeOf(s) == secondType).transform.position);
                float distance = Vector2.Distance(first, second);
                shortest = Mathf.Min(shortest, distance);
                longest = Mathf.Max(longest, distance);
            }
            Assert.LessOrEqual(longest, shortest * 1.08f);
        }

        [Test]
        public void 영웅_진입점_도트는_투기장_중앙이다()
        {
            BattleZone zone = DotSceneTestUtil.Find<BattleZone>(_scene);
            Vector2 entryDot = DotStageMapping.BattleGroundToDot(zone.transform.Find("HeroEntryPoint").position);
            Assert.AreEqual(614f, entryDot.x, 0.05f);
            Assert.AreEqual(366.38f, entryDot.y, 0.05f);
        }

        [Test]
        public void BattleZone_중심은_월드_0_0_마이너스2다()
        {
            BattleZone zone = DotSceneTestUtil.Find<BattleZone>(_scene);
            Assert.AreEqual(0f, zone.transform.position.x, 1e-4f);
            Assert.AreEqual(0f, zone.transform.position.y, 1e-4f);
            Assert.AreEqual(-2f, zone.transform.position.z, 1e-4f);
        }

        [Test]
        public void 스포너_링은_같은_순서를_유지하고_에디터_재배치와_일치한다()
        {
            CircularSpawnerArranger arranger = DotSceneTestUtil.Find<CircularSpawnerArranger>(_scene);
            SerializedObject so = new SerializedObject(arranger);
            Assert.AreEqual(0f, so.FindProperty("_startAngleDeg").floatValue, 1e-4f);
            SerializedProperty monsters = so.FindProperty("_monsters");
            Assert.AreEqual(SpawnerOrder.Length, monsters.arraySize);
            Vector3[] expected = CircularSpawnerArranger.ComputeEllipsePositions(
                arranger.transform.position, arranger.Radius, arranger.RadiusZ, SpawnerOrder.Length, arranger.StartAngleDeg,
                DotStageMapping.BattleGroundDepthScale);
            for (int i = 0; i < SpawnerOrder.Length; i++)
            {
                EMonster type = SpawnerOrder[i];
                Assert.AreEqual((int)type, monsters.GetArrayElementAtIndex(i).enumValueIndex, "monster " + i);
                Spawner s = _spawners.Find(x => TypeOf(x) == type);
                Assert.IsNotNull(s, type.ToString());
                Assert.AreEqual(expected[i].x, s.transform.position.x, 0.002f, "x " + type);
                Assert.AreEqual(expected[i].z, s.transform.position.z, 0.002f, "z " + type);
            }
        }

        [Test]
        public void 스포너마다_제단_컴포넌트가_정확히_1개씩_있다()
        {
            foreach (Spawner s in _spawners)
            {
                SpawnerAltar2D[] altars = s.GetComponentsInChildren<SpawnerAltar2D>(true);
                Assert.AreEqual(1, altars.Length, TypeOf(s).ToString());
            }
        }

        [Test]
        public void 제단은_ISpawnerAltar로_루트_계약을_노출한다()
        {
            foreach (Spawner s in _spawners)
            {
                ISpawnerAltar altar = s.GetComponentInChildren<ISpawnerAltar>(true);
                Assert.IsNotNull(altar, TypeOf(s).ToString());
            }
        }

        [Test]
        public void 오른쪽_둥지는_HUD_오른쪽_열만큼_인셋한_뒤_열을_침범하지_않는다()
        {
            GameObject canvas = new GameObject("test", typeof(RectTransform));
            try
            {
                RectTransform area = (RectTransform)canvas.transform;
                area.sizeDelta = new Vector2(1280f, 720f);
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Lair/Art/UI/BattleHud.prefab");
                BattleHud hud = ((GameObject)PrefabUtility.InstantiatePrefab(prefab, area)).GetComponent<BattleHud>();

                float fraction = hud.RightColumnFraction(area);

                //# 열 폭 165 + 오른쪽 여백 13.
                Assert.AreEqual(178f / 1280f, fraction, 0.002f);
                Camera camera = DotSceneTestUtil.MainCamera(_scene);
                const float Aspect = 16f / 9f;
                BattleCamera.ComputeInsetView(camera.orthographicSize, Aspect, fraction, out float size, out float shift);
                foreach (Spawner s in _spawners)
                {
                    float edge = s.transform.position.x + (22f + HorizontalShakeMargin) / DotStageMapping.Ppu;
                    float screen = (edge - camera.transform.position.x - shift + size * Aspect) / (2f * size * Aspect);
                    Assert.LessOrEqual(screen, 1f - fraction, TypeOf(s).ToString());
                }
            }
            finally
            {
                Object.DestroyImmediate(canvas);
            }
        }

        [Test]
        public void 부모_없이_만든_HUD도_부모를_붙이고_InitUI하면_오른쪽_열_비율을_통지한다()
        {
            GameObject canvas = new GameObject("test", typeof(RectTransform), typeof(Canvas));
            GameObject hudObject = new GameObject("test", typeof(RectTransform));
            try
            {
                canvas.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
                ((RectTransform)canvas.transform).sizeDelta = new Vector2(1280f, 720f);
                //# CHMUI 순서 — 부모 없이 생성 → SetParent → 스트레치 → InitUI.
                BattleHud hud = hudObject.AddComponent<BattleHud>();
                RectTransform panel = (RectTransform)new GameObject("test", typeof(RectTransform), typeof(BuildPanel)).transform;
                panel.SetParent(hudObject.transform, false);
                panel.anchorMin = panel.anchorMax = panel.pivot = Vector2.one;
                panel.anchoredPosition = new Vector2(-13f, -100f);
                panel.sizeDelta = new Vector2(165f, 200f);
                SerializedObject so = new SerializedObject(hud);
                so.FindProperty("_buildPanel").objectReferenceValue = panel.GetComponent<BuildPanel>();
                so.ApplyModifiedPropertiesWithoutUndo();

                RectTransform rect = (RectTransform)hudObject.transform;
                rect.SetParent(canvas.transform, false);
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                float received = -1f;
                hud.InitUI(new BattleHudArg
                {
                    ViewModel = new BattleViewModel(new BattleStateModel()),
                    OnRightColumnChanged = f => received = f,
                });
                typeof(BattleHud).GetMethod("Update", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                    .Invoke(hud, null);

                Assert.AreEqual(178f / 1280f, received, 0.002f);
            }
            finally
            {
                Object.DestroyImmediate(hudObject);
                Object.DestroyImmediate(canvas);
            }
        }

        [Test]
        public void 몬스터가_설_수_있는_스폰_좌표는_교전_구역_안이고_영웅_최소_사거리로_닿는다()
        {
            BattleZone zone = DotSceneTestUtil.Find<BattleZone>(_scene);
            BoxCollider trigger = zone.GetComponent<BoxCollider>();
            TextAsset json = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/_Lair/Data/Json/HeroArchetype.json");
            float minRange = float.PositiveInfinity;
            foreach (HeroArchetypeRow row in JsonArrayUtility.FromJsonArray<HeroArchetypeRow>(json.text))
            {
                minRange = Mathf.Min(minRange, row.range);
            }

            //# 둥지 산개(반경 2.5)와, 영웅이 클램프 모서리에 있을 때의 소환 산개.
            List<Vector3> origins = new List<Vector3> { zone.ClampInside(new Vector3(999f, 0f, 999f)), zone.ClampInside(new Vector3(-999f, 0f, -999f)) };
            foreach (Spawner s in _spawners)
            {
                Assert.Less(Vector3.Distance(s.transform.position, zone.ClampSpawn(s.transform.position)), 1e-4f, TypeOf(s) + " 둥지가 밀리면 안 됨");
                origins.Add(s.transform.position);
            }

            foreach (Vector3 origin in origins)
            {
                for (int i = 0; i < 16; ++i)
                {
                    Vector3 spawn = zone.ClampSpawn(CircularSpawnerArranger.PositionOnCircle(origin, 2.5f, i * 22.5f));
                    Assert.Less(Vector3.Distance(spawn, zone.ClampInside(spawn)), minRange, "사거리 " + spawn);
                    //# 중심이 상자 안이면 콜라이더 반경·등급 크기와 무관하게 교전 판정이 켜진다.
                    Vector3 local = zone.transform.InverseTransformPoint(spawn) - trigger.center;
                    Assert.LessOrEqual(Mathf.Abs(local.x), trigger.size.x * 0.5f, "교전 x " + spawn);
                    Assert.LessOrEqual(Mathf.Abs(local.z), trigger.size.z * 0.5f, "교전 z " + spawn);
                }
            }
        }

        [Test]
        public void 씬_값으로_계산한_첫_스폰_지연이_새_위치에_맞는다()
        {
            BalanceConfig cfg = WorldMapTestSupport.ShippedBalance();
            BattleZone zone = DotSceneTestUtil.Find<BattleZone>(_scene);
            Vector3 center = zone.transform.position;
            foreach (Spawner s in _spawners)
            {
                EMonster type = TypeOf(s);
                BalanceConfig.CharacterStat stat = cfg.GetMonster(type);
                Vector3 d = s.transform.position - center;
                float distance = new Vector2(d.x, d.z).magnitude;
                float delay = SpawnTravelCompensation.FirstSpawnDelay(
                    SpawnTravelCompensation.LegacyRadius, distance, stat.Range, stat.MoveSpeed, SpawnTravelCompensation.DelayScale);
                Assert.AreEqual(ExpectedDelay[type], delay, 0.01f, type.ToString());
            }
        }
    }
}

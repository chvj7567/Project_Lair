using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using ChvjUnityInfra;
using Lair.Character;
using Lair.Data;
using Lair.RunMode;
using Lair.UI;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Lair.Tests.EditMode
{
    //# RunCardSelectionPopup 프리팹 구조·VM 바인딩·CardView.BindRun 과 기존 모드 불변(RB10~RB12 의 에디터 검증분). 좌표 고정값은 단언하지 않는다.
    public class RunCardPopupPrefabTests
    {
        private const string UiDir = "Assets/_Lair/Art/UI/";
        private const string RunPath = UiDir + "RunCardSelectionPopup.prefab";
        private const string BasePath = UiDir + "CardSelectionPopup.prefab";

        private readonly List<GameObject> _spawned = new List<GameObject>();
        private RunDatabase _db;

        [OneTimeSetUp]
        public void 출하_런_데이터를_한_번_로드한다()
        {
            _db = RunTestKit.ShippedDb();
        }

        [TearDown]
        public void 정리한다()
        {
            for (int i = _spawned.Count - 1; i >= 0; --i)
            {
                if (_spawned[i] != null)
                {
                    Object.DestroyImmediate(_spawned[i]);
                }
            }
            _spawned.Clear();
        }

        private static GameObject Asset(string path)
        {
            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.IsNotNull(asset, path);
            return asset;
        }

        private RunCardSelectionPopup NewPopup()
        {
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(Asset(RunPath));
            _spawned.Add(instance);
            RunCardSelectionPopup popup = instance.GetComponent<RunCardSelectionPopup>();
            Assert.IsNotNull(popup);
            return popup;
        }

        private static T Field<T>(object target, string name) => (T)PopupWiringAsserts.GetPrivateField(target, name);

        private static void Click(Component button) => button.GetComponent<Button>().onClick.Invoke();

        private static string TextOf(Component text) => text.GetComponent<TMP_Text>().text;

        [Test]
        public void RB11_런_팝업은_카드_선택_팝업의_Variant이고_컴포넌트가_서로_섞이지_않는다()
        {
            GameObject run = Asset(RunPath);
            GameObject original = Asset(BasePath);

            Assert.AreEqual(PrefabAssetType.Variant, PrefabUtility.GetPrefabAssetType(run));
            Assert.AreEqual(BasePath, AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromSource(run)));
            Assert.IsNotNull(run.GetComponent<RunCardSelectionPopup>());
            Assert.IsNull(run.GetComponent<CardSelectionPopup>());
            Assert.IsNotNull(original.GetComponent<CardSelectionPopup>());
            Assert.IsNull(original.GetComponent<RunCardSelectionPopup>());
            Assert.IsFalse(run.GetComponent<RunCardSelectionPopup>().CanCloseByEsc);
            Assert.AreEqual(0, run.GetComponentsInChildren<Component>(true).Count(c => c == null), "Missing Script");
        }

        [Test]
        public void 런_팝업이_EUI_값명으로_Addressables에_등록돼_있다()
        {
            string groups = string.Join("\n", Directory.GetFiles("Assets/AddressableAssetsData/AssetGroups", "*.asset")
                .Select(p => File.ReadAllText(p).Replace("\r\n", "\n")));

            StringAssert.Contains("m_Address: " + EUI.RunCardSelectionPopup + "\n", groups);
        }

        [Test]
        public void 직렬화_슬롯이_모두_연결돼_있고_서로_다른_객체다()
        {
            RunCardSelectionPopup popup = NewPopup();

            foreach (string name in new[] { "_subtitleText", "_shardText", "_guideText", "_reelText", "_reelFrame", "_spinButton", "_rerollButton" })
            {
                PopupWiringAsserts.AssertWired(popup, name, "RunCardSelectionPopup");
            }
            foreach (KeyValuePair<string, int> array in new Dictionary<string, int>
            {
                { "_slots", 3 }, { "_iconViews", 3 }, { "_rouletteSlots", 3 }, { "_targetMarkers", 3 }, { "_raceIcons", 6 }, { "_symbolIcons", 3 }, { "_cardIcons", 27 },
            })
            {
                Object[] items = Field<Object[]>(popup, array.Key);
                Assert.AreEqual(array.Value, items.Length, array.Key);
                Assert.IsTrue(items.All(i => i != null), array.Key + " 빈 칸");
                Assert.AreEqual(array.Value, items.Distinct().Count(), array.Key + " 중복");
            }
            foreach (CardView slot in Field<CardView[]>(popup, "_slots"))
            {
                foreach (string name in new[] { "_nameText", "_descText", "_pickButton", "_countBadge", "_kindLabel", "_axisIconRoot", "_axisIconImage" })
                {
                    PopupWiringAsserts.AssertWired(slot, name, slot.name);
                }
                Assert.IsTrue(slot.gameObject.activeSelf, slot.name);
            }
            foreach (RunCardIconView icon in Field<RunCardIconView[]>(popup, "_iconViews"))
            {
                foreach (string name in new[] { "_tileFill", "_tileSplit", "_tileFrame", "_art", "_symbol", "_face0Root", "_face0Image", "_face1Root", "_face1Image" })
                {
                    PopupWiringAsserts.AssertWired(icon, name, icon.name);
                }
            }
            foreach (RunRouletteSlotView roulette in Field<RunRouletteSlotView[]>(popup, "_rouletteSlots"))
            {
                foreach (string name in new[] { "_button", "_group", "_selectFill", "_frame", "_idleMark", "_targetMark", "_actionLabel", "_gradeLabel", "_resultCaption", "_blockedLabel" })
                {
                    PopupWiringAsserts.AssertWired(roulette, name, roulette.name);
                }
            }
        }

        private static Rect WorldRect(Component component)
        {
            Vector3[] corners = new Vector3[4];
            ((RectTransform)component.transform).GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        [Test]
        public void 입력_위젯은_1280x720_안에_있고_룰렛_칸은_자기_줄_안에서_다른_요소와_겹치지_않는다()
        {
            GameObject host = new GameObject("host", typeof(RectTransform));
            _spawned.Add(host);
            ((RectTransform)host.transform).sizeDelta = new Vector2(1280f, 720f);
            RunCardSelectionPopup popup = NewPopup();
            popup.transform.SetParent(host.transform, false);
            Canvas.ForceUpdateCanvases();
            foreach (LayoutGroup layout in popup.GetComponentsInChildren<LayoutGroup>(true))
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)layout.transform);
            }

            CardView[] slots = Field<CardView[]>(popup, "_slots");
            RunRouletteSlotView[] roulettes = Field<RunRouletteSlotView[]>(popup, "_rouletteSlots");
            RunCardIconView[] icons = Field<RunCardIconView[]>(popup, "_iconViews");
            List<Component> buttons = new List<Component>
            {
                Field<CHButton>(popup, "_spinButton"),
                Field<CHButton>(popup, "_rerollButton"),
            };
            buttons.AddRange(slots.Select(s => (Component)Field<CHButton>(s, "_pickButton")));

            Rect screen = WorldRect(host.transform);
            List<Component> inside = new List<Component>(buttons)
            {
                Field<CHText>(popup, "_shardText"), Field<CHText>(popup, "_guideText"), Field<CHText>(popup, "_reelText"),
            };
            foreach (Component widget in inside)
            {
                Rect r = WorldRect(widget);
                Assert.Greater(r.width * r.height, 0f, widget.name);
                Assert.IsTrue(r.xMin >= screen.xMin - 0.5f && r.xMax <= screen.xMax + 0.5f && r.yMin >= screen.yMin - 0.5f && r.yMax <= screen.yMax + 0.5f,
                    widget.name + " " + r + " 화면 " + screen);
            }
            for (int i = 0; i < buttons.Count; ++i)
            {
                for (int j = i + 1; j < buttons.Count; ++j)
                {
                    Assert.IsFalse(WorldRect(buttons[i]).Overlaps(WorldRect(buttons[j])), buttons[i].name + " x " + buttons[j].name);
                }
            }
            for (int i = 0; i < 3; ++i)
            {
                Rect row = WorldRect(slots[i]);
                Rect roulette = WorldRect(roulettes[i]);
                Component pick = Field<CHButton>(slots[i], "_pickButton");
                Assert.AreSame(pick.transform, roulettes[i].transform.parent, "룰렛 칸의 부모는 PickButton " + i);
                Assert.Greater(roulette.width * roulette.height, 0f, "룰렛 칸 " + i);
                Assert.IsTrue(roulette.xMin >= row.xMin - 0.5f && roulette.xMax <= row.xMax + 0.5f && roulette.yMin >= row.yMin - 0.5f && roulette.yMax <= row.yMax + 0.5f,
                    "룰렛 칸 " + i + " " + roulette + " 줄 " + row);
                Transform pickVisual = pick.transform.Find("PickVisual");
                Assert.IsNotNull(pickVisual, "PickVisual " + i);
                List<Component> others = new List<Component>
                {
                    pickVisual, Field<CHText>(slots[i], "_nameText"), Field<CHText>(slots[i], "_descText"),
                    Field<CHText>(slots[i], "_kindLabel"), Field<CHText>(slots[i], "_countBadge"),
                };
                //# 얼굴 칩은 아이콘 사각형 밖으로 나가므로 자식까지 모두 본다.
                others.AddRange(icons[i].GetComponentsInChildren<RectTransform>(true));
                foreach (Component other in others)
                {
                    Assert.IsFalse(roulette.Overlaps(WorldRect(other)), "룰렛 칸 " + i + " x " + other.name);
                }
            }
        }

        [Test]
        public void 팝업은_VM을_표시하고_룰렛_칸은_획득_없이_대상만_지정한다()
        {
            RunSession session = RunSliceKit.SessionWhere(_db,
                offer => offer.Any(c => c.Card.Category == ERunCardCategory.Boost) && offer.Any(c => c.Card.Category != ERunCardCategory.Boost),
                RunSliceKit.PickBoostForEach);
            int picksBefore = session.Picks.Count;
            int acquired = 0;
            RunCardPopupViewModel vm = new RunCardPopupViewModel(session, _db, new FakeSoulRandom(), 0, "부제",
                WorldMapTestSupport.Text, race => race.ToString(), (choice, grade) => ++acquired);
            RunCardSelectionPopup popup = NewPopup();
            typeof(RunCardSelectionPopup).GetMethod("Awake", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(popup, null);

            popup.InitUI(new RunCardSelectionArg { ViewModel = vm });

            CardView[] slots = Field<CardView[]>(popup, "_slots");
            CHButton[] targets = Field<RunRouletteSlotView[]>(popup, "_rouletteSlots").Select(r => Field<CHButton>(r, "_button")).ToArray();
            Image[] markers = Field<Image[]>(popup, "_targetMarkers");
            int boost = -1;
            for (int i = 0; i < 3; ++i)
            {
                RunCardViewData data = vm.Card(i);
                bool isBoost = data.Category == ERunCardCategory.Boost;
                boost = isBoost ? i : boost;
                Assert.AreEqual(data.NameText, TextOf(Field<CHText>(slots[i], "_nameText")));
                Assert.AreEqual(data.DescriptionText, TextOf(Field<CHText>(slots[i], "_descText")));
                Assert.IsTrue(targets[i].gameObject.activeSelf, "룰렛 칸은 모든 줄에");
                Assert.AreEqual(isBoost, targets[i].Interactable, "누를 수 있는 것은 강화 줄만");
                Assert.IsFalse(markers[i].gameObject.activeSelf);
            }
            Assert.IsFalse(Field<CHButton>(popup, "_spinButton").Interactable);
            Assert.IsFalse(Field<CHButton>(popup, "_rerollButton").Interactable, "다시 뽑기권 0");

            Click(targets[boost]);

            Assert.IsTrue(vm.Card(boost).IsTarget);
            Assert.IsTrue(markers[boost].gameObject.activeSelf);
            Assert.IsTrue(Field<CHButton>(popup, "_spinButton").Interactable);
            Assert.AreEqual(0, acquired);
            Assert.AreEqual(picksBefore, session.Picks.Count);
        }

        [Test]
        public void 룰렛_칸을_눌러도_줄의_hover가_유지되고_등급_공개_때는_설명이_갱신된다()
        {
            RunSession session = RunSliceKit.Session(_db, 3);
            RunCardPopupViewModel vm = new RunCardPopupViewModel(session, _db, new FakeSoulRandom(99), 0, "부제",
                WorldMapTestSupport.Text, race => race.ToString(), (choice, grade) => { });
            RunCardSelectionPopup popup = NewPopup();
            popup.InitUI(new RunCardSelectionArg { ViewModel = vm });
            CardView slot = Field<CardView[]>(popup, "_slots")[0];
            //# EditMode 는 OnEnable 이 돌지 않아 포인터 구독을 직접 연결한다. 트윈 0 = 상태 즉시 반영.
            typeof(CardView).GetMethod("OnEnable", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(slot, null);
            typeof(CardView).GetField("_tweenSeconds", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(slot, 0f);
            RectTransform row = (RectTransform)slot.transform;
            float restX = row.anchoredPosition.x;
            Field<CardPointerRelay>(slot, "_pointerRelay").OnPointerEnter(null);
            float hoverX = row.anchoredPosition.x;
            Assert.Greater(hoverX, restX, "hover 밀림");

            Click(Field<CHButton>(Field<RunRouletteSlotView[]>(popup, "_rouletteSlots")[0], "_button"));

            Assert.IsTrue(vm.Card(0).IsTarget);
            Assert.AreEqual(hoverX, row.anchoredPosition.x, 0.01f, "칸 클릭 뒤에도 밀림 유지");
            Assert.IsTrue(Field<GameObject>(slot, "_hoverGuard").activeSelf);

            //# 꺼 두면 릴 코루틴을 시작하지 않는다. 설명이 바뀌는 공개 순간에는 다시 바인딩해야 한다.
            popup.enabled = false;
            string before = TextOf(Field<CHText>(slot, "_descText"));
            vm.Spin();
            vm.CompleteSpin();

            Assert.AreNotEqual(before, TextOf(Field<CHText>(slot, "_descText")));
            Assert.AreEqual(vm.Card(0).DescriptionText, TextOf(Field<CHText>(slot, "_descText")));
        }

        private static RunCardViewData Data(ERunCardCategory category, int stack, int maxStack, string name)
        {
            return new RunCardViewData
            {
                CardId = name, NameText = name, DescriptionText = name + " 설명", Category = category, CategoryText = "분류",
                CategoryColorHex = "#7fb08a", Stack = stack, MaxStack = maxStack,
            };
        }

        [Test]
        public void RB12_같은_줄을_다시_바인딩하면_새_리스너만_한_번_불린다()
        {
            CardView slot = Field<CardView[]>(NewPopup(), "_slots")[0];
            int oldClicks = 0;
            int newClicks = 0;

            slot.BindRun(Data(ERunCardCategory.Boost, 0, 3, "옛"), null, () => ++oldClicks);
            slot.BindRun(Data(ERunCardCategory.Evolve, 0, 1, "중간"), null, () => ++oldClicks);
            slot.BindRun(Data(ERunCardCategory.Boost, 1, 3, "새"), null, () => ++newClicks);
            Click(Field<CHButton>(slot, "_pickButton"));

            Assert.AreEqual(0, oldClicks);
            Assert.AreEqual(1, newClicks);
            Assert.AreEqual("새", TextOf(Field<CHText>(slot, "_nameText")));
            Assert.AreEqual("새 설명", TextOf(Field<CHText>(slot, "_descText")));
        }

        [TestCase(ERunCardCategory.Boost, 2, 3, "2/3")]
        [TestCase(ERunCardCategory.Boost, 0, 3, null)]
        [TestCase(ERunCardCategory.Evolve, 1, 1, null)]
        [TestCase(ERunCardCategory.Filler, 2, 0, null)]
        public void 중첩_배지는_보유한_강화_카드에만_보인다(ERunCardCategory category, int stack, int maxStack, string expected)
        {
            CardView slot = Field<CardView[]>(NewPopup(), "_slots")[0];
            slot.BindRun(Data(ERunCardCategory.Boost, 3, 3, "앞"), null, () => { });

            slot.BindRun(Data(category, stack, maxStack, "카드"), null, () => { });

            CHText badge = Field<CHText>(slot, "_countBadge");
            Assert.AreEqual(expected != null, badge.gameObject.activeSelf);
            if (expected != null)
            {
                Assert.AreEqual(expected, TextOf(badge));
            }
        }

        [Test]
        public void 아이콘이_없으면_아이콘_자리를_숨기고_다시_주면_보이며_잠금은_버튼에_반영된다()
        {
            RunCardSelectionPopup popup = NewPopup();
            CardView slot = Field<CardView[]>(popup, "_slots")[0];
            Sprite icon = Field<Sprite[]>(popup, "_raceIcons")[(int)ERace.Nox];
            GameObject root = Field<GameObject>(slot, "_axisIconRoot");

            slot.BindRun(Data(ERunCardCategory.Boost, 0, 3, "카드"), null, () => { });
            Assert.IsFalse(root.activeSelf);
            slot.BindRun(Data(ERunCardCategory.Boost, 0, 3, "카드"), icon, () => { });
            Assert.IsTrue(root.activeSelf);
            Assert.AreSame(icon, Field<Image>(slot, "_axisIconImage").sprite);

            slot.SetInteractable(false);
            Assert.IsFalse(Field<CHButton>(slot, "_pickButton").Interactable);
            slot.SetInteractable(true);
            Assert.IsTrue(Field<CHButton>(slot, "_pickButton").Interactable);
        }

        [Test]
        public void 발사_연출_카드의_몬스터는_전_등급_프리팹에_꺼진_상태로_있고_영웅은_켜진_그대로다()
        {
            FormationDatabase formation = FormationTestKit.ShippedDb();
            List<ERace> shooters = _db.Cards.Cards.Where(c => c.ShotFx.HasValue).SelectMany(c => c.Races).Distinct().ToList();
            Assert.IsNotEmpty(shooters);

            foreach (EMonster monster in shooters.SelectMany(r => formation.MonstersOf(r)))
            {
                RangedHitFx shot = Asset("Assets/_Lair/Art/Characters/" + monster + ".prefab").GetComponent<RangedHitFx>();
                Assert.IsNotNull(shot, monster.ToString());
                Assert.IsFalse(shot.enabled, monster + " 은 런 카드 전에는 연출이 없어야 함");
            }
            foreach (EHero hero in new[] { EHero.Archer, EHero.Assassin })
            {
                Assert.IsTrue(Asset("Assets/_Lair/Art/Characters/" + hero + ".prefab").GetComponent<RangedHitFx>().enabled, hero.ToString());
            }
        }
    }
}

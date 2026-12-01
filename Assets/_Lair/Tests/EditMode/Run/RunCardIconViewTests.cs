using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ChvjUnityInfra;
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
    //# 런 카드 선택창의 아이콘 배선·합성 표시·룰렛 칸 표시와 리뷰 보정값 (run-card-icons §4·§6, IC2·IC5·IC6).
    public class RunCardIconViewTests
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
            foreach (GameObject go in _spawned)
            {
                if (go != null)
                {
                    Object.DestroyImmediate(go);
                }
            }
            _spawned.Clear();
        }

        private RunCardSelectionPopup NewPopup()
        {
            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(RunPath);
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            _spawned.Add(instance);
            return instance.GetComponent<RunCardSelectionPopup>();
        }

        private static T Field<T>(object target, string name) => (T)PopupWiringAsserts.GetPrivateField(target, name);

        private static string TextOf(Component text) => text.GetComponent<TMP_Text>().text;

        private static bool Active(Component component) => component.gameObject.activeSelf;

        private static Color Hex(string hex)
        {
            Assert.IsTrue(ColorUtility.TryParseHtmlString(hex, out Color color), hex);
            return color;
        }

        private static void AssertColor(Color expected, Color actual, string context)
        {
            Assert.AreEqual(expected.r, actual.r, 0.005f, context + " r " + actual);
            Assert.AreEqual(expected.g, actual.g, 0.005f, context + " g " + actual);
            Assert.AreEqual(expected.b, actual.b, 0.005f, context + " b " + actual);
            Assert.AreEqual(expected.a, actual.a, 0.005f, context + " a " + actual);
        }

        private static Transform Child(Component root, string name)
        {
            Transform[] found = root.GetComponentsInChildren<Transform>(true).Where(t => t.name == name).ToArray();
            Assert.AreEqual(1, found.Length, root.name + " 안의 " + name);
            return found[0];
        }

        private static Image ChildImage(Component root, string name) => Child(root, name).GetComponent<Image>();

        [Test]
        public void IC2_카드_아이콘_27칸은_Enum_순서의_설치_스프라이트다()
        {
            Sprite[] icons = Field<Sprite[]>(NewPopup(), "_cardIcons");

            Assert.AreEqual(27, icons.Length);
            for (int i = 0; i < icons.Length; ++i)
            {
                string name = ((ERunCardIcon)i).ToString();
                Assert.IsNotNull(icons[i], name);
                Assert.AreEqual(name, icons[i].name, "칸 " + i);
                Assert.AreEqual("Assets/_Lair/Art/Sprites/RunCardIconUI/" + name + ".png", AssetDatabase.GetAssetPath(icons[i]));
            }
        }

        [Test]
        public void IC2_얼굴과_기호_배열은_ERace_기호_순서다()
        {
            RunCardSelectionPopup popup = NewPopup();

            CollectionAssert.AreEqual(new[] { "Wisp", "Wraith", "Reaper", "Hex", "Plague", "Phantom" },
                Field<Sprite[]>(popup, "_raceIcons").Select(s => s.name).ToArray());
            CollectionAssert.AreEqual(new[] { "Icon_Shield", "DiffIcon_Swords", "ResultSoulCoin" },
                Field<Sprite[]>(popup, "_symbolIcons").Select(s => s.name).ToArray());
        }

        [Test]
        public void IC5_같은_아이콘_뷰를_조합_채움_단일로_다시_바인딩해도_남는_층이_없다()
        {
            RunCardSelectionPopup popup = NewPopup();
            RunCardIconView view = Field<RunCardIconView[]>(popup, "_iconViews")[0];
            MethodInfo showIcon = typeof(RunCardSelectionPopup).GetMethod("ShowIcon", BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(showIcon);
            List<RunCardViewData> all = RunCardIconDataTests.AllViewData(_db)
                .GroupBy(d => d.CardId + d.Race).Select(g => g.First()).ToList();
            RunCardViewData combo = all.First(d => d.Category == ERunCardCategory.Combo);
            RunCardViewData filler = all.First(d => d.Category == ERunCardCategory.Filler);
            RunCardViewData single = all.First(d => d.Category == ERunCardCategory.Boost);
            //# 층이 늘고 주는 모든 전환을 앞에 두고, 이어서 18장 전부.
            List<RunCardViewData> sequence = new List<RunCardViewData> { combo, filler, single, filler, combo, single, combo };
            sequence.AddRange(all);

            foreach (RunCardViewData data in sequence)
            {
                showIcon.Invoke(popup, new object[] { 0, data });

                AssertIconLayers(popup, view, data);
            }
        }

        private static void AssertIconLayers(RunCardSelectionPopup popup, RunCardIconView view, RunCardViewData data)
        {
            string context = data.CardId + " " + data.Race;
            bool symbol = data.Category == ERunCardCategory.Filler;
            bool combo = data.Category == ERunCardCategory.Combo;
            Image fill = Field<Image>(view, "_tileFill");
            Image split = Field<Image>(view, "_tileSplit");
            Image frame = Field<Image>(view, "_tileFrame");
            Image art = Field<Image>(view, "_art");
            Image mark = Field<Image>(view, "_symbol");
            GameObject face0 = Field<GameObject>(view, "_face0Root");
            GameObject face1 = Field<GameObject>(view, "_face1Root");

            Assert.AreEqual(symbol == false, Active(fill), context + " 바탕");
            Assert.AreEqual(combo, Active(split), context + " 대각");
            Assert.AreEqual(symbol == false, Active(frame), context + " 테두리");
            Assert.AreEqual(symbol == false, Active(art), context + " 그림");
            Assert.AreEqual(symbol, Active(mark), context + " 기호");
            Assert.AreEqual(symbol == false, face0.activeSelf, context + " 얼굴0");
            Assert.AreEqual(combo, face1.activeSelf, context + " 얼굴1");
            if (symbol)
            {
                Assert.AreSame(Field<Sprite[]>(popup, "_symbolIcons")[(int)data.IconSymbol.Value], mark.sprite, context);
                return;
            }

            Sprite[] raceIcons = Field<Sprite[]>(popup, "_raceIcons");
            AssertColor(Hex(data.BgColorHex), fill.color, context + " 바탕색");
            AssertColor(Hex(data.CategoryColorHex), frame.color, context + " 분류색");
            Assert.AreEqual(data.Icon.ToString(), art.sprite.name, context);
            AssertColor(Color.white, art.color, context + " 원화 색");
            Assert.AreSame(raceIcons[(int)data.FaceRaces[0]], Field<Image>(view, "_face0Image").sprite, context);
            if (combo)
            {
                AssertColor(Hex(data.BgColor2Hex), split.color, context + " 둘째 색");
                Assert.AreSame(raceIcons[(int)data.FaceRaces[1]], Field<Image>(view, "_face1Image").sprite, context);
            }
        }

        [Test]
        public void IC5_룰렛_칸은_상태마다_표대로_보이고_클릭을_막는_설정은_변하지_않는다()
        {
            RunSession session = RunCardIconDataTests.TwoBoostOneOtherSession(_db);
            RunCardPopupViewModel vm = new RunCardPopupViewModel(session, _db, new FakeSoulRandom(99, 0), 0, "부제",
                WorldMapTestSupport.Text, race => race.ToString(), (choice, grade) => { });
            RunCardSelectionPopup popup = NewPopup();
            popup.InitUI(new RunCardSelectionArg { ViewModel = vm });
            //# 꺼 두면 릴 코루틴 없이 회전 중 상태를 직접 넘길 수 있다.
            popup.enabled = false;
            int[] boosts = Enumerable.Range(0, 3).Where(i => vm.Card(i).Category == ERunCardCategory.Boost).ToArray();
            int a = boosts[0];

            AssertRouletteRows(popup, vm, "지정 전");

            vm.SelectTarget(a);
            AssertRouletteRows(popup, vm, "지정");
            vm.SelectTarget(boosts[1]);
            AssertRouletteRows(popup, vm, "대상 변경");
            vm.SelectTarget(a);

            vm.Spin();
            AssertRouletteRows(popup, vm, "1회전 중");
            vm.CompleteSpin();
            AssertRouletteRows(popup, vm, "1회 공개");
            vm.Spin();
            AssertRouletteRows(popup, vm, "2회전 중");
            vm.CompleteSpin();
            AssertRouletteRows(popup, vm, "2회 공개");
        }

        private static void AssertRouletteRows(RunCardSelectionPopup popup, RunCardPopupViewModel vm, string step)
        {
            RunRouletteSlotView[] roulettes = Field<RunRouletteSlotView[]>(popup, "_rouletteSlots");
            Image[] markers = Field<Image[]>(popup, "_targetMarkers");
            for (int i = 0; i < 3; ++i)
            {
                RunCardViewData data = vm.Card(i);
                RunRouletteSlotView view = roulettes[i];
                ERunRouletteState state = data.Roulette;
                string context = step + " 줄 " + i + " " + state;
                bool targeted = state == ERunRouletteState.Targeted;
                bool revealed = state == ERunRouletteState.Revealed;
                bool blocked = state == ERunRouletteState.Blocked;
                bool unpicked = state == ERunRouletteState.Idle || state == ERunRouletteState.Locked;

                Assert.AreEqual(targeted, Field<GameObject>(view, "_selectFill").activeSelf, context + " 채움");
                Assert.AreEqual(unpicked, Field<GameObject>(view, "_idleMark").activeSelf, context + " 빈 고리");
                Assert.AreEqual(targeted, Field<GameObject>(view, "_targetMark").activeSelf, context + " 찬 고리");
                Assert.AreEqual(revealed, Field<GameObject>(view, "_resultCaption").activeSelf, context + " 결과 설명");
                CHText action = Field<CHText>(view, "_actionLabel");
                CHText grade = Field<CHText>(view, "_gradeLabel");
                CHText blockedLabel = Field<CHText>(view, "_blockedLabel");
                Assert.AreEqual(targeted || unpicked, Active(action), context + " 동작 글");
                Assert.AreEqual(revealed, Active(grade), context + " 등급 글");
                Assert.AreEqual(blocked, Active(blockedLabel), context + " 제한 글");
                CHText shown = revealed ? grade : blocked ? blockedLabel : action;
                Assert.AreEqual(data.TargetButtonText, TextOf(shown), context);

                Color frame = blocked ? Hex("#6B5A82") : revealed ? Hex(data.TargetColorHex) : targeted ? Hex("#FFF0A8") : Hex("#B58F4E");
                AssertColor(frame, Field<Image>(view, "_frame").color, context + " 칸 틀");
                if (revealed)
                {
                    AssertColor(Hex(data.TargetColorHex), grade.GetComponent<TMP_Text>().color, context + " 등급 글 색");
                }
                float alpha = blocked ? 0.75f : state == ERunRouletteState.Locked ? 0.4f : 1f;
                CanvasGroup group = Field<CanvasGroup>(view, "_group");
                Assert.AreEqual(alpha, group.alpha, 0.001f, context + " 투명도");
                Assert.AreEqual(data.CanTarget, Field<CHButton>(view, "_button").Interactable, context + " 누름");

                //# 아래 셋이 바뀌면 칸 클릭이 PickButton 으로 내려가 카드가 획득된다.
                Assert.IsTrue(view.gameObject.activeSelf, context);
                Assert.IsTrue(view.GetComponent<Button>().enabled, context + " Button.enabled");
                Assert.IsTrue(group.blocksRaycasts, context + " blocksRaycasts");

                Assert.AreEqual(data.IsTarget, Active(markers[i]), context + " 줄 금색 틀");
                if (data.IsTarget)
                {
                    AssertColor(data.TargetColorHex != null ? Hex(data.TargetColorHex) : new Color(1f, 0.97f, 0.75f), markers[i].color, context + " 줄 틀 색");
                }
                Assert.IsFalse(Field<GameObject>(Field<CardView[]>(popup, "_slots")[i], "_axisIconRoot").activeSelf, context + " 옛 축 아이콘");
            }
        }

        [Test]
        public void IC5_다시_뽑으면_줄_틀이_꺼지고_아이콘과_룰렛_칸이_새_제시를_따른다()
        {
            RunSession session = RunCardIconDataTests.TwoBoostOneOtherSession(_db);
            session.AddRerolls(5);
            RunCardPopupViewModel vm = new RunCardPopupViewModel(session, _db, new FakeSoulRandom(), 0, "부제",
                WorldMapTestSupport.Text, race => race.ToString(), (choice, grade) => { });
            RunCardSelectionPopup popup = NewPopup();
            popup.InitUI(new RunCardSelectionArg { ViewModel = vm });
            RunCardIconView[] icons = Field<RunCardIconView[]>(popup, "_iconViews");
            vm.SelectTarget(Enumerable.Range(0, 3).First(i => vm.Card(i).Category == ERunCardCategory.Boost));

            for (int reroll = 0; reroll < 5; ++reroll)
            {
                vm.Reroll();

                AssertRouletteRows(popup, vm, "다시 뽑기 " + reroll);
                for (int i = 0; i < 3; ++i)
                {
                    AssertIconLayers(popup, icons[i], vm.Card(i));
                    Assert.AreEqual(vm.Card(i).NameText, TextOf(Field<CHText>(Field<CardView[]>(popup, "_slots")[i], "_nameText")));
                }
            }
        }

        [Test]
        public void IC6_아이콘은_어두움_덮개_바로_앞에_보이고_클릭을_받지_않는다()
        {
            RunCardSelectionPopup popup = NewPopup();
            popup.InitUI(new RunCardSelectionArg
            {
                ViewModel = new RunCardPopupViewModel(RunSliceKit.Session(_db, 3), _db, new FakeSoulRandom(), 0, "부제",
                    WorldMapTestSupport.Text, race => race.ToString(), (choice, grade) => { }),
            });
            CardView[] slots = Field<CardView[]>(popup, "_slots");
            RunCardIconView[] icons = Field<RunCardIconView[]>(popup, "_iconViews");

            for (int i = 0; i < 3; ++i)
            {
                Assert.AreSame(slots[i].transform, icons[i].transform.parent, "줄 " + i);
                Image dim = ChildImage(slots[i], "DecoDimOverlay");
                Assert.AreSame(slots[i].transform, dim.transform.parent);
                Assert.Less(icons[i].transform.GetSiblingIndex(), dim.transform.GetSiblingIndex(), "줄과 함께 어두워지는 순서");
                //# 둘 사이에는 런에서 꺼지는 장식만 있을 수 있다.
                for (int k = icons[i].transform.GetSiblingIndex() + 1; k < dim.transform.GetSiblingIndex(); ++k)
                {
                    Assert.IsFalse(slots[i].transform.GetChild(k).gameObject.activeSelf, slots[i].transform.GetChild(k).name);
                }
                Assert.IsFalse(dim.raycastTarget);
                Image[] images = icons[i].GetComponentsInChildren<Image>(true);
                Assert.IsNotEmpty(images);
                CollectionAssert.IsEmpty(icons[i].GetComponentsInChildren<Graphic>(true).Where(g => g.raycastTarget).Select(g => g.name).ToArray());
            }
        }

        [Test]
        public void IC6_룰렛_칸은_PickButton의_마지막_자식이고_루트만_클릭을_받는다()
        {
            RunCardSelectionPopup popup = NewPopup();
            CardView[] slots = Field<CardView[]>(popup, "_slots");
            RunRouletteSlotView[] roulettes = Field<RunRouletteSlotView[]>(popup, "_rouletteSlots");

            for (int i = 0; i < 3; ++i)
            {
                Transform pick = Field<CHButton>(slots[i], "_pickButton").transform;
                Transform slot = roulettes[i].transform;
                Assert.AreSame(pick, slot.parent, "줄 " + i);
                Assert.AreEqual(pick.childCount - 1, slot.GetSiblingIndex(), "마지막 자식");
                CollectionAssert.AreEqual(new[] { slot.GetComponent<Graphic>().name },
                    slot.GetComponentsInChildren<Graphic>(true).Where(g => g.raycastTarget).Select(g => g.name).ToArray());
                Button button = slot.GetComponent<Button>();
                Assert.AreEqual(Selectable.Transition.None, button.transition);
                Assert.IsTrue(button.enabled);
                Assert.AreSame(button, Field<CHButton>(roulettes[i], "_button").GetComponent<Button>());
                CanvasGroup group = Field<CanvasGroup>(roulettes[i], "_group");
                Assert.AreSame(slot.gameObject, group.gameObject);
                Assert.IsTrue(group.blocksRaycasts);
            }
        }

        [Test]
        public void IC6_타일_대각_분할과_틀과_얼굴_칩의_설정값이_유지된다()
        {
            RunCardSelectionPopup popup = NewPopup();
            Sprite knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");

            foreach (RunCardIconView icon in Field<RunCardIconView[]>(popup, "_iconViews"))
            {
                Image split = Field<Image>(icon, "_tileSplit");
                Assert.AreEqual(Image.Type.Filled, split.type);
                Assert.AreEqual(Image.FillMethod.Radial90, split.fillMethod);
                Assert.AreEqual((int)Image.Origin90.BottomLeft, split.fillOrigin);
                Assert.AreEqual(0.5f, split.fillAmount, 0.001f);
                //# 기획 §4.2 는 "켬"으로 시작해 캡처에서 반대면 뒤집도록 했고, 구현 확정값은 끔이다.
                Assert.IsFalse(split.fillClockwise);

                Image frame = Field<Image>(icon, "_tileFrame");
                Assert.AreEqual("CardSelectArtFrame", frame.sprite.name);
                Assert.AreEqual(Image.Type.Sliced, frame.type);
                Assert.IsFalse(frame.fillCenter);
                Assert.AreEqual(2f, frame.pixelsPerUnitMultiplier, 0.001f);

                foreach (string face in new[] { "_face0Root", "_face1Root" })
                {
                    Transform root = Field<GameObject>(icon, face).transform;
                    Image back = ChildImage(root, "Back");
                    Image portrait = ChildImage(root, "Portrait");
                    Image ring = ChildImage(root, "Ring");
                    Assert.AreSame(knob, back.sprite, "내장 Knob 참조");
                    AssertColor(Hex("#E9DFD0"), back.color, "얼굴 바탕");
                    Assert.IsTrue(portrait.preserveAspect);
                    Assert.AreEqual("CardSelectAxisRing", ring.sprite.name);
                    AssertColor(Hex("#F3C08B"), ring.color, "얼굴 링");
                    Assert.Less(back.transform.GetSiblingIndex(), portrait.transform.GetSiblingIndex());
                    Assert.Less(portrait.transform.GetSiblingIndex(), ring.transform.GetSiblingIndex());
                }
            }
            foreach (RunRouletteSlotView roulette in Field<RunRouletteSlotView[]>(popup, "_rouletteSlots"))
            {
                Assert.AreEqual("LacquerPanelSunk", roulette.GetComponent<Image>().sprite.name);
                Image frame = Field<Image>(roulette, "_frame");
                Assert.AreEqual("CardSelectFrame", frame.sprite.name);
                Assert.AreEqual(Image.Type.Sliced, frame.type);
                Assert.IsFalse(frame.fillCenter);
                Assert.AreEqual(3f, frame.pixelsPerUnitMultiplier, 0.001f);
                AssertColor(Hex("#5A4326"), Field<GameObject>(roulette, "_selectFill").GetComponent<Image>().color, "선택 채움");
            }
        }

        [Test]
        public void IC6_프리팹_기본_글자와_안내_글_자동_크기가_새_문구를_따른다()
        {
            RunCardSelectionPopup popup = NewPopup();

            foreach (RunRouletteSlotView roulette in Field<RunRouletteSlotView[]>(popup, "_rouletteSlots"))
            {
                Assert.AreEqual(WorldMapTestSupport.Text(RunStrings.TargetButton), TextOf(Field<CHText>(roulette, "_actionLabel")));
                Assert.AreEqual(WorldMapTestSupport.Text(RunStrings.RouletteBlocked), TextOf(Field<CHText>(roulette, "_blockedLabel")));
                CHText caption = Field<GameObject>(roulette, "_resultCaption").GetComponent<CHText>();
                Assert.IsNotNull(caption);
                Assert.AreEqual(WorldMapTestSupport.Text(RunStrings.RouletteResult), TextOf(caption));
                Assert.AreEqual(RunStrings.RouletteResult, Field<int>(caption, "_stringID"));
            }
            TMP_Text guide = Field<CHText>(popup, "_guideText").GetComponent<TMP_Text>();
            Assert.AreEqual(WorldMapTestSupport.Text(RunStrings.PickTarget), guide.text);
            Assert.IsTrue(guide.enableAutoSizing);
            Assert.AreEqual(11f, guide.fontSizeMin, 0.001f);
            Assert.AreEqual(12f, guide.fontSizeMax, 0.001f);
        }

        [Test]
        public void 리뷰_보정_런_팝업의_보유_배지는_어두운_바탕이고_줄_틀은_얇다()
        {
            RunCardSelectionPopup popup = NewPopup();
            Image[] markers = Field<Image[]>(popup, "_targetMarkers");
            CardView[] slots = Field<CardView[]>(popup, "_slots");

            for (int i = 0; i < 3; ++i)
            {
                AssertColor(new Color(0.043137256f, 0.05882353f, 0.09411765f, 1f), ChildImage(slots[i], "CountBadgeBg").color, "배지 바탕 " + i);
                Assert.IsFalse(Child(slots[i], "DecoCountGlow").gameObject.activeSelf, "배지 광택 " + i);
                Assert.AreEqual(2f, ChildImage(slots[i], "DecoFrameGold").pixelsPerUnitMultiplier, 0.001f, "줄 금색 틀 " + i);
                //# 대상 줄 틀은 LacquerSelected(PPU 300) 로 교체되어 배수 1.25.
                Assert.AreEqual(1.25f, markers[i].pixelsPerUnitMultiplier, 0.001f, "대상 줄 틀 " + i);
                Assert.IsTrue(markers[i].transform.IsChildOf(slots[i].transform));
                Assert.IsFalse(markers[i].raycastTarget);
            }
        }

        [Test]
        public void 리뷰_보정_챕터_카드_선택창은_원래_배지와_틀을_유지하고_런_전용_요소가_없다()
        {
            GameObject chapter = AssetDatabase.LoadAssetAtPath<GameObject>(BasePath);
            CardView[] cards = chapter.GetComponentsInChildren<CardView>(true);

            Assert.AreEqual(3, cards.Length);
            foreach (CardView card in cards)
            {
                AssertColor(new Color(0.96862745f, 0.7764706f, 0.2901961f, 1f), ChildImage(card, "CountBadgeBg").color, card.name + " 배지 바탕");
                Assert.IsTrue(Child(card, "DecoCountGlow").gameObject.activeSelf, card.name + " 배지 광택");
                Assert.AreEqual(1f, ChildImage(card, "DecoFrameGold").pixelsPerUnitMultiplier, 0.001f, card.name + " 금색 틀");
            }
            Assert.AreEqual(0, chapter.GetComponentsInChildren<RunCardIconView>(true).Length);
            Assert.AreEqual(0, chapter.GetComponentsInChildren<RunRouletteSlotView>(true).Length);
            CollectionAssert.IsEmpty(chapter.GetComponentsInChildren<Transform>(true)
                .Where(t => t.name == "RunCardIcon" || t.name == "TargetMarker" || t.name.StartsWith("TargetButton"))
                .Select(t => t.name).ToArray());
        }
    }
}

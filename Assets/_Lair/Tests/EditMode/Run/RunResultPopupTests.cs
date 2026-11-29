using System;
using System.Collections.Generic;
using System.Linq;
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
    //# 런 결과창의 4상태 행 데이터, 프리팹 인스턴스에 InitUI 한 실제 표시, 풀 재사용 복원 (run-roguelike-build §6.7, RB20).
    public class RunResultPopupTests : DifficultyStaticStateTestBase
    {
        private const string PrefabPath = "Assets/_Lair/Art/UI/ResultPopup.prefab";

        private readonly List<GameObject> _spawned = new List<GameObject>();
        private IFontProvider _prevFont;
        private Action _prevClickSound;

        [SetUp]
        public void 문구_공급자를_세우고_버튼_효과음을_끈다()
        {
            _prevFont = CHText.FontProvider;
            _prevClickSound = CHButton.ClickSoundHook;
            CHText.FontProvider = null;
            CHButton.ClickSoundHook = null;
            CHText.StringProvider = new DifficultyTestSupport.RealStrings();
        }

        [TearDown]
        public void 정리한다()
        {
            foreach (GameObject spawned in _spawned)
            {
                if (spawned != null)
                {
                    UnityEngine.Object.DestroyImmediate(spawned);
                }
            }
            _spawned.Clear();
            CHText.FontProvider = _prevFont;
            CHButton.ClickSoundHook = _prevClickSound;
        }

        private static void Noop()
        {
        }

        private static RunResultData Data(int cards = 2, int secrets = 1, bool cleared = false, string stage = "1-3")
        {
            return new RunResultData
            {
                IsRunCleared = cleared,
                StageText = stage,
                CardHeaderText = $"획득한 카드 {cards}장",
                CardCells = Enumerable.Range(0, cards).Select(i => "카드" + i).ToList(),
                SecretCells = Enumerable.Range(0, secrets).Select(i => "능력" + i).ToList(),
            };
        }

        //# 보상·신기록·난이도·유물 줄이 켜질 값을 일부러 채운다 — 런 변형이 모두 끄는지 보려고.
        private static ResultPopupArg RunArg(BattleResult result, RunResultData run, Action onShop = null)
        {
            return new ResultPopupArg
            {
                IsRun = true,
                Result = result,
                Run = run,
                OnRunShop = onShop,
                ClearTime = 101.4f,
                HeroHpRatio = 0.18f,
                HasMeta = true,
                SoulsGained = 10,
                XpGained = 5,
                IsNewBest = true,
                Difficulty = 2,
                DifficultyUnlocked = 2,
                ShowNextChance = true,
                NextWinChancePercent = 30,
            };
        }

        private static ResultPopupArg ChapterArg()
        {
            return new ResultPopupArg { Result = BattleResult.Win, ClearTime = 83.4f, Difficulty = 1 };
        }

        private static void AssertRunCommon(ResultRowsData rows)
        {
            Assert.IsTrue(rows.ShowRunSection);
            Assert.IsTrue(rows.ShowDifficultyRow);
            Assert.AreEqual("도달 스테이지", rows.DifficultyLabelText);
            Assert.AreEqual(RunStrings.ResultStage, rows.DifficultyLabelStringId);
            Assert.AreEqual("1-3", rows.DifficultyText);
            Assert.AreEqual(0, rows.DifficultyIndex);
            Assert.IsTrue(rows.HideRetry);
            Assert.IsFalse(rows.ShowNewBadge);
            Assert.IsFalse(rows.ShowUnlockBanner);
            Assert.IsFalse(rows.ShowRelicBand);
            Assert.IsFalse(rows.ShowRelicMissRow);
            Assert.IsFalse(rows.ShowSoulsRow);
            Assert.IsFalse(rows.ShowXpRow);
            Assert.IsNull(rows.RewardChips);
        }

        //# ---------- 행 데이터: 4상태 ----------

        [Test]
        public void RB20_승리_다음_있음은_승리_부제와_상점_버튼만이다()
        {
            ResultRowsData rows = ResultPopup.BuildRows(RunArg(BattleResult.Win, Data(), Noop));

            AssertRunCommon(rows);
            Assert.IsNull(rows.TitleText);
            Assert.AreEqual("런 · 영웅을 처치했다", rows.SubText);
            Assert.IsTrue(rows.ShowClearRow);
            Assert.IsFalse(rows.ShowHeroHpRow);
            Assert.IsTrue(rows.HideVillage);
            Assert.IsFalse(rows.CenterVillage);
        }

        [Test]
        public void RB20_패배는_런_종료_부제와_영웅_HP_줄과_가운데_마을_버튼이다()
        {
            ResultRowsData rows = ResultPopup.BuildRows(RunArg(BattleResult.Lose, Data()));

            AssertRunCommon(rows);
            Assert.IsNull(rows.TitleText);
            Assert.AreEqual("런 종료 · 영웅이 던전을 돌파했다", rows.SubText);
            Assert.IsFalse(rows.ShowClearRow);
            Assert.IsTrue(rows.ShowHeroHpRow);
            Assert.AreEqual("18%", rows.HeroHpText);
            Assert.IsFalse(rows.HideVillage);
            Assert.IsTrue(rows.CenterVillage);
        }

        [Test]
        public void RB20_런_클리어는_제목과_돌파_부제와_가운데_마을_버튼이다()
        {
            ResultRowsData rows = ResultPopup.BuildRows(RunArg(BattleResult.Win, Data(cleared: true)));

            AssertRunCommon(rows);
            Assert.AreEqual("런 클리어", rows.TitleText);
            Assert.AreEqual("1-3까지 모두 돌파했다", rows.SubText);
            Assert.IsTrue(rows.ShowClearRow);
            Assert.IsFalse(rows.HideVillage);
            Assert.IsTrue(rows.CenterVillage);
        }

        [Test]
        public void RB20_상점_진입점이_없는_승리는_클리어가_아닌_상점_불가_상태다()
        {
            ResultRowsData rows = ResultPopup.BuildRows(RunArg(BattleResult.Win, Data()));

            AssertRunCommon(rows);
            Assert.IsNull(rows.TitleText);
            Assert.AreEqual("상점을 열 수 없어 런이 끝났다", rows.SubText);
            Assert.IsTrue(rows.ShowClearRow);
            Assert.IsFalse(rows.HideVillage);
            Assert.IsTrue(rows.CenterVillage);
        }

        [TestCase(BattleResult.Win, false, true)]
        [TestCase(BattleResult.Win, false, false)]
        [TestCase(BattleResult.Win, true, false)]
        [TestCase(BattleResult.Lose, false, false)]
        public void 문구_공급자가_없는_기본_문구는_Strings_Ko와_같다(BattleResult result, bool cleared, bool shop)
        {
            ResultPopupArg arg = RunArg(result, Data(cleared: cleared), shop ? Noop : (Action)null);
            ResultRowsData real = ResultPopup.BuildRows(arg);
            CHText.StringProvider = null;

            ResultRowsData fallback = ResultPopup.BuildRows(arg);

            Assert.AreEqual(real.TitleText, fallback.TitleText);
            Assert.AreEqual(real.SubText, fallback.SubText);
            Assert.AreEqual(real.DifficultyLabelText, fallback.DifficultyLabelText);
        }

        [Test]
        public void 런_결과_데이터가_없으면_런_구역과_도달_스테이지_줄이_없다()
        {
            ResultRowsData rows = ResultPopup.BuildRows(RunArg(BattleResult.Win, null));

            Assert.IsFalse(rows.ShowRunSection);
            Assert.IsFalse(rows.ShowDifficultyRow);
            Assert.IsNull(rows.TitleText);
            Assert.IsTrue(rows.HideRetry);
        }

        //# ---------- 챕터·탑·데일리 데이터 불변 ----------

        //# 탑·데일리의 난이도 줄 라벨은 단언하지 않는다(범위 밖 기존 문제).
        [TestCase(false, false, BattleResult.Win)]
        [TestCase(false, false, BattleResult.Lose)]
        [TestCase(true, false, BattleResult.Win)]
        [TestCase(true, false, BattleResult.Lose)]
        [TestCase(false, true, BattleResult.Win)]
        [TestCase(false, true, BattleResult.Lose)]
        public void RB20_런이_아닌_결과는_런_전용_값이_모두_기본값이다(bool tower, bool daily, BattleResult result)
        {
            ResultPopupArg arg = ChapterArg();
            arg.Result = result;
            arg.IsTower = tower;
            arg.TowerFloor = tower ? 3 : 0;
            arg.IsDaily = daily;
            arg.DailyDayIndex = daily ? 20000 : 0;
            arg.DailyAttemptsLeft = daily ? 1 : 0;
            arg.Run = Data();

            ResultRowsData rows = ResultPopup.BuildRows(arg);

            Assert.IsNull(rows.TitleText);
            Assert.IsFalse(rows.ShowRunSection);
            Assert.IsNull(rows.RunCardHeaderText);
            Assert.IsNull(rows.RunCardCells);
            Assert.IsNull(rows.RunSecretCells);
            Assert.IsFalse(rows.HideVillage);
            Assert.IsFalse(rows.CenterVillage);
            Assert.IsFalse(rows.HideRetry);
        }

        [Test]
        public void 챕터_결과의_난이도_줄_라벨_ID는_난이도다()
        {
            ResultRowsData rows = ResultPopup.BuildRows(ChapterArg());

            Assert.AreEqual(1334, rows.DifficultyLabelStringId);
            Assert.AreEqual("난이도", rows.DifficultyLabelText);
        }

        //# ---------- 프리팹 인스턴스 표시 ----------

        private ResultPopup NewPopup()
        {
            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.IsNotNull(asset, PrefabPath);
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            _spawned.Add(instance);
            return instance.GetComponent<ResultPopup>();
        }

        private static T Field<T>(ResultPopup popup, string name) => (T)PopupWiringAsserts.GetPrivateField(popup, name);

        private static string TextOf(ResultPopup popup, string field) => Field<CHText>(popup, field).GetComponent<TMP_Text>().text;

        private static bool Shown(ResultPopup popup, string buttonField) => Field<CHButton>(popup, buttonField).gameObject.activeSelf;

        private static Vector2 VillagePosition(ResultPopup popup) => ((RectTransform)Field<CHButton>(popup, "_villageButton").transform).anchoredPosition;

        private static void AssertCells(ResultPopup popup, string field, IReadOnlyList<string> expected)
        {
            CHText[] cells = Field<CHText[]>(popup, field);
            for (int i = 0; i < cells.Length; ++i)
            {
                Assert.AreEqual(i < expected.Count, cells[i].gameObject.activeSelf, $"{field}[{i}] 활성");
                if (i < expected.Count)
                {
                    Assert.AreEqual(expected[i], cells[i].GetComponent<TMP_Text>().text, $"{field}[{i}]");
                }
            }
        }

        [Test]
        public void RB20_런_결과의_라벨은_도달_스테이지이고_값은_선형_번호_표기다()
        {
            ResultPopup popup = NewPopup();

            popup.InitUI(RunArg(BattleResult.Win, Data(stage: "1-2"), Noop));

            Assert.IsTrue(Field<GameObject>(popup, "_rowDifficulty").activeSelf);
            Assert.AreEqual("도달 스테이지", TextOf(popup, "_difficultyLabelText"));
            Assert.AreEqual("1-2", TextOf(popup, "_difficultyText"));
        }

        [TestCase(BattleResult.Win, false, true, "승리", "런 · 영웅을 처치했다")]
        [TestCase(BattleResult.Lose, false, false, "패배", "런 종료 · 영웅이 던전을 돌파했다")]
        [TestCase(BattleResult.Win, true, false, "런 클리어", "1-3까지 모두 돌파했다")]
        [TestCase(BattleResult.Win, false, false, "승리", "상점을 열 수 없어 런이 끝났다")]
        public void RB20_네_상태의_제목_부제가_보이고_버튼은_정확히_1개이며_가운데다(BattleResult result, bool cleared, bool shop, string title, string sub)
        {
            ResultPopup popup = NewPopup();

            popup.InitUI(RunArg(result, Data(cleared: cleared), shop ? Noop : (Action)null));

            Assert.AreEqual(title, TextOf(popup, "_resultText"));
            Assert.AreEqual(sub, TextOf(popup, "_subText"));
            Assert.IsFalse(Shown(popup, "_retryButton"), "다시 도전");
            Assert.AreEqual(shop, Shown(popup, "_shopButton"), "상점으로");
            Assert.AreEqual(shop == false, Shown(popup, "_villageButton"), "마을로");
            string visible = shop ? "_shopButton" : "_villageButton";
            Assert.AreEqual(0f, ((RectTransform)Field<CHButton>(popup, visible).transform).anchoredPosition.x, 0.01f, visible + " x");
            Assert.IsFalse(Field<GameObject>(popup, "_unlockBanner").activeSelf);
            Assert.IsFalse(Field<GameObject>(popup, "_rowSouls").activeSelf);
            Assert.IsFalse(Field<GameObject>(popup, "_rowXp").activeSelf);
        }

        [Test]
        public void 메타_없는_런_결과는_보상_글상자를_숨긴다()
        {
            ResultPopup popup = NewPopup();
            ResultPopupArg arg = RunArg(BattleResult.Win, Data(), Noop);
            arg.HasMeta = false;

            popup.InitUI(arg);

            Assert.IsFalse(Field<CHText>(popup, "_rewardText").gameObject.activeSelf);
        }

        [Test]
        public void 상점_버튼은_상점_진입점을_부른다()
        {
            ResultPopup popup = NewPopup();
            int calls = 0;
            popup.InitUI(RunArg(BattleResult.Win, Data(), () => ++calls));

            Field<CHButton>(popup, "_shopButton").GetComponent<Button>().onClick.Invoke();

            Assert.AreEqual(1, calls);
        }

        [Test]
        public void RB20_카드와_숨은_능력_칸은_앞에서부터_채우고_나머지는_끈다()
        {
            ResultPopup popup = NewPopup();
            RunResultData data = Data(5, 2);

            popup.InitUI(RunArg(BattleResult.Lose, data));

            Assert.IsTrue(Field<GameObject>(popup, "_runSection").activeSelf);
            Assert.AreEqual("획득한 카드 5장", TextOf(popup, "_runCardHeaderText"));
            Assert.IsTrue(Field<GameObject>(popup, "_runCardBox").activeSelf);
            AssertCells(popup, "_runCardCells", data.CardCells);
            Assert.IsTrue(Field<GameObject>(popup, "_runSecretSection").activeSelf);
            AssertCells(popup, "_runSecretCells", data.SecretCells);
        }

        [Test]
        public void 칸이_가득_차도_12칸과_6칸에_순서대로_들어간다()
        {
            ResultPopup popup = NewPopup();
            RunResultData data = Data(12, 6);

            popup.InitUI(RunArg(BattleResult.Lose, data));

            AssertCells(popup, "_runCardCells", data.CardCells);
            AssertCells(popup, "_runSecretCells", data.SecretCells);
        }

        [Test]
        public void RB20_카드_0장이면_머리글만_남고_상자를_끄며_숨은_능력_0개면_구역을_끈다()
        {
            ResultPopup popup = NewPopup();

            popup.InitUI(RunArg(BattleResult.Lose, Data(0, 0)));

            Assert.IsTrue(Field<GameObject>(popup, "_runSection").activeSelf);
            Assert.IsTrue(Field<CHText>(popup, "_runCardHeaderText").gameObject.activeSelf);
            Assert.AreEqual("획득한 카드 0장", TextOf(popup, "_runCardHeaderText"));
            Assert.IsFalse(Field<GameObject>(popup, "_runCardBox").activeSelf);
            Assert.IsFalse(Field<GameObject>(popup, "_runSecretSection").activeSelf);
        }

        [Test]
        public void 적은_결과를_다시_열면_이전_칸이_남지_않고_빈_결과_뒤에는_다시_켜진다()
        {
            ResultPopup popup = NewPopup();
            popup.InitUI(RunArg(BattleResult.Lose, Data(12, 6)));

            RunResultData few = Data(1, 1);
            popup.InitUI(RunArg(BattleResult.Lose, few));
            AssertCells(popup, "_runCardCells", few.CardCells);
            AssertCells(popup, "_runSecretCells", few.SecretCells);

            popup.InitUI(RunArg(BattleResult.Lose, Data(0, 0)));
            popup.InitUI(RunArg(BattleResult.Lose, few));
            Assert.IsTrue(Field<GameObject>(popup, "_runCardBox").activeSelf);
            Assert.IsTrue(Field<GameObject>(popup, "_runSecretSection").activeSelf);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void RB20_런_결과_뒤의_챕터_결과는_라벨_버튼_위치_런_구역이_복원된다(bool afterShopState)
        {
            ResultPopup popup = NewPopup();
            Vector2 rest = VillagePosition(popup);
            Assert.AreNotEqual(0f, rest.x, "전제 - 챕터의 마을 버튼은 가운데가 아니다");
            Action shop = afterShopState ? Noop : (Action)null;
            popup.InitUI(RunArg(BattleResult.Win, Data(cleared: afterShopState == false), shop));

            popup.InitUI(ChapterArg());

            Assert.AreEqual("난이도", TextOf(popup, "_difficultyLabelText"));
            Assert.AreEqual("Normal", TextOf(popup, "_difficultyText"));
            Assert.AreEqual("승리", TextOf(popup, "_resultText"));
            Assert.AreEqual("영웅을 처치했다", TextOf(popup, "_subText"));
            Assert.IsFalse(Field<GameObject>(popup, "_runSection").activeSelf);
            Assert.IsTrue(Shown(popup, "_retryButton"));
            Assert.IsTrue(Shown(popup, "_villageButton"));
            Assert.IsFalse(Shown(popup, "_shopButton"));
            Assert.AreEqual(rest, VillagePosition(popup));
        }

        [Test]
        public void 챕터와_런을_번갈아_열어도_마을_버튼_원위치와_라벨이_유지된다()
        {
            ResultPopup popup = NewPopup();
            Vector2 rest = VillagePosition(popup);

            for (int i = 0; i < 2; ++i)
            {
                popup.InitUI(ChapterArg());
                Assert.AreEqual(rest, VillagePosition(popup));
                Assert.AreEqual("난이도", TextOf(popup, "_difficultyLabelText"));

                popup.InitUI(RunArg(BattleResult.Lose, Data()));
                Assert.AreEqual(0f, VillagePosition(popup).x, 0.01f);
                Assert.AreEqual(rest.y, VillagePosition(popup).y, 0.01f);
                Assert.AreEqual("도달 스테이지", TextOf(popup, "_difficultyLabelText"));
            }
        }

        [TestCase(true, false)]
        [TestCase(false, true)]
        public void 런_결과_뒤의_탑_데일리_결과는_런_구역이_꺼지고_버튼이_복원된다(bool tower, bool daily)
        {
            ResultPopup popup = NewPopup();
            Vector2 rest = VillagePosition(popup);
            popup.InitUI(RunArg(BattleResult.Lose, Data()));
            ResultPopupArg arg = ChapterArg();
            arg.IsTower = tower;
            arg.TowerFloor = tower ? 3 : 0;
            arg.IsDaily = daily;
            arg.DailyDayIndex = daily ? 20000 : 0;
            arg.DailyAttemptsLeft = daily ? 1 : 0;

            popup.InitUI(arg);

            Assert.IsFalse(Field<GameObject>(popup, "_runSection").activeSelf);
            Assert.IsTrue(Shown(popup, "_retryButton"));
            Assert.IsTrue(Shown(popup, "_villageButton"));
            Assert.IsFalse(Shown(popup, "_shopButton"));
            Assert.AreEqual(rest, VillagePosition(popup));
        }
    }
}

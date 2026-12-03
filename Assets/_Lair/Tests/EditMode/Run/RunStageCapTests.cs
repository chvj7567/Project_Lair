using System;
using System.Reflection;
using ChvjUnityInfra;
using Lair.Battle;
using Lair.Data;
using Lair.RunMode;
using Lair.UI;
using NUnit.Framework;
using UnityEngine;

namespace Lair.Tests.EditMode
{
    //# 런 스테이지 상한 (run-roguelike-build §6.1·§9.3, RB18) — HasNextStage 경계, RunConfig_StageCap 로드 검증, 상한 클리어의 엽전·진입점·클리어 판정.
    public class RunStageCapTests
    {
        private sealed class FakeShopPresenter : IRunShopPresenter
        {
            public void Open(IRunShop shop, IRunSession session, Action onNextBattle)
            {
            }
        }

        private ChapterDatabase _chapters;
        private RunDatabase _shipped;
        private RunDatabase _prevRunDb;
        private IRunShopPresenter _prevPresenter;
        private IStringProvider _prevStrings;
        private GameObject _host;

        [OneTimeSetUp]
        public void 출하_데이터를_한_번_로드한다()
        {
            _chapters = WorldMapTestSupport.FullDb();
            _shipped = RunShopKit.BuildRawShipped();
        }

        [SetUp]
        public void 정적_상태를_저장한다()
        {
            _prevRunDb = RunDatabase.Current;
            _prevPresenter = RunShopFlow.Presenter;
            _prevStrings = CHText.StringProvider;
        }

        [TearDown]
        public void 정적_상태를_원복한다()
        {
            RunDatabase.Current = _prevRunDb;
            RunShopFlow.Presenter = _prevPresenter;
            CHText.StringProvider = _prevStrings;
            if (_host != null)
            {
                UnityEngine.Object.DestroyImmediate(_host);
            }
        }

        private RunDatabase Build(RunTestData data, ChapterDatabase chapters)
        {
            return RunDatabase.Build(data.ToSet(), FormationTestKit.ShippedDb(), WorldMapTestSupport.ShippedCards(), null, chapters);
        }

        private RunDatabase WithCap(params int[] caps)
        {
            RunTestData data = RunTestData.Shipped();
            data.StageCap.Clear();
            foreach (int cap in caps)
            {
                data.StageCap.Add(new RunConfig_StageCapRow { lastStageLinear = cap });
            }
            return Build(data, _chapters);
        }

        private int LastDataStage()
        {
            int stage = 1;
            while (_chapters.GetStageByLinear(stage + 1) != null && _chapters.GetHeroOfLinear(stage + 1) != null)
            {
                ++stage;
            }
            return stage;
        }

        private void AssertCapFails(RunTestData data, string fragment)
        {
            ChapterDataException e = Assert.Throws<ChapterDataException>(() => Build(data, _chapters));
            StringAssert.Contains("RunConfig_StageCap", e.Message);
            StringAssert.Contains(fragment, e.Message);
        }

        //# ---------- HasNextStage ----------

        [Test]
        public void 출하_상한은_묘등지기가_등장하는_2_1이다()
        {
            Assert.AreEqual(6, _shipped.LastStageLinear);
            Assert.AreEqual("Archer", _chapters.GetHeroOfLinear(6)?.heroId);
        }

        [TestCase(3, true)]
        [TestCase(5, true)]
        [TestCase(6, false)]
        [TestCase(7, false)]
        public void RB18_상한_6의_이전_스테이지만_다음_스테이지가_있다(int stage, bool expected)
        {
            Assert.IsNotNull(_chapters.GetStageByLinear(stage + 1), "전제 - 다음 번호의 데이터는 있다");

            Assert.AreEqual(expected, RunShopFlow.HasNextStage(_chapters, _shipped, stage));
        }

        [Test]
        public void 상한이_빈_배열이면_데이터의_마지막까지_이어진다()
        {
            RunDatabase db = WithCap();
            int last = LastDataStage();

            Assert.IsNull(db.LastStageLinear);
            Assert.Greater(last, 3);
            Assert.IsTrue(RunShopFlow.HasNextStage(_chapters, db, 3));
            Assert.IsTrue(RunShopFlow.HasNextStage(_chapters, db, last - 1));
            Assert.IsFalse(RunShopFlow.HasNextStage(_chapters, db, last));
        }

        [Test]
        public void 상한_배열이_null이어도_상한_없음이다()
        {
            RunDataSet set = RunTestData.Shipped().ToSet();
            set.StageCap = null;

            RunDatabase db = RunDatabase.Build(set, FormationTestKit.ShippedDb(), WorldMapTestSupport.ShippedCards(), null, _chapters);

            Assert.IsNull(db.LastStageLinear);
        }

        [Test]
        public void 상한이_데이터의_마지막_번호면_그_번호에서_끝난다()
        {
            int last = LastDataStage();
            RunDatabase db = WithCap(last);

            Assert.IsTrue(RunShopFlow.HasNextStage(_chapters, db, last - 1));
            Assert.IsFalse(RunShopFlow.HasNextStage(_chapters, db, last));
        }

        [Test]
        public void 챕터나_런_데이터가_없으면_다음_스테이지가_없다()
        {
            Assert.IsFalse(RunShopFlow.HasNextStage(null, _shipped, 1));
            Assert.IsFalse(RunShopFlow.HasNextStage(_chapters, null, 1));
            Assert.IsFalse(RunShopFlow.HasNextStage(null, null, 1));
        }

        //# ---------- 로드 검증 (§9.3) ----------

        [Test]
        public void 상한_행이_2개면_예외다()
        {
            RunTestData data = RunTestData.Shipped();
            data.StageCap.Add(new RunConfig_StageCapRow { lastStageLinear = 3 });

            AssertCapFails(data, "0~1행");
        }

        [TestCase(1, 0)]
        [TestCase(1, -1)]
        [TestCase(4, 3)]
        public void 상한이_시작_번호보다_작으면_예외다(int start, int cap)
        {
            RunTestData data = RunTestData.Shipped();
            data.Config.startStageLinear = start;
            data.StageCap[0].lastStageLinear = cap;

            AssertCapFails(data, "startStageLinear");
        }

        [Test]
        public void 상한이_시작_번호와_같으면_통과하고_첫_전투가_마지막이다()
        {
            RunTestData data = RunTestData.Shipped();
            data.Config.startStageLinear = 3;
            data.StageCap[0].lastStageLinear = 3;

            RunDatabase db = Build(data, _chapters);

            Assert.AreEqual(3, db.LastStageLinear);
            Assert.IsFalse(RunShopFlow.HasNextStage(_chapters, db, 3));
        }

        [Test]
        public void 상한이_없는_스테이지_번호면_예외다()
        {
            RunTestData next = RunTestData.Shipped();
            next.StageCap[0].lastStageLinear = LastDataStage() + 1;
            RunTestData far = RunTestData.Shipped();
            far.StageCap[0].lastStageLinear = 999;

            AssertCapFails(next, "데이터가 없음");
            AssertCapFails(far, "데이터가 없음");
        }

        [Test]
        public void 챕터_DB가_없으면_스테이지_존재_대조만_생략한다()
        {
            RunTestData data = RunTestData.Shipped();
            data.StageCap[0].lastStageLinear = 999;

            RunDatabase db = Build(data, null);

            Assert.AreEqual(999, db.LastStageLinear);
        }

        //# ---------- 전투 종료의 상점 진입·클리어 판정 (BattleController, RB18) ----------

        private static void Set(object target, string name, object value)
        {
            FieldInfo field = typeof(BattleController).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(field, "BattleController." + name);
            field.SetValue(target, value);
        }

        private static object Call(object target, string name, params object[] args)
        {
            MethodInfo method = typeof(BattleController).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(method, "BattleController." + name);
            return method.Invoke(target, args);
        }

        private BattleController Controller(RunSession session)
        {
            RunDatabase.Current = _shipped;
            CHText.StringProvider = new DifficultyTestSupport.RealStrings();
            _host = new GameObject("battle-controller-test");
            BattleController controller = _host.AddComponent<BattleController>();
            float seconds = _shipped.Config.battleSeconds;
            Set(controller, "_isRun", true);
            Set(controller, "_run", session);
            Set(controller, "_chapters", _chapters);
            Set(controller, "_model", new BattleStateModel { TotalSeconds = seconds });
            Set(controller, "_clock", new BattleClock(seconds));
            return controller;
        }

        private RunSession SessionAt(int stage)
        {
            RunSession session = RunSliceKit.Session(_shipped);
            while (session.StageLinear < stage)
            {
                session.AdvanceStage();
            }
            return session;
        }

        [Test]
        public void RB18_상한_스테이지_승리는_엽전_없이_상점_진입점이_null이고_런_클리어다()
        {
            RunShopFlow.Presenter = new FakeShopPresenter();
            RunSession session = SessionAt(6);
            session.AddCoins(77);
            BattleController controller = Controller(session);

            object entry = Call(controller, "PrepareRunShopEntry", BattleResult.Win);
            RunResultData result = (RunResultData)Call(controller, "BuildRunResult", BattleResult.Win);

            Assert.IsNull(entry);
            Assert.AreEqual(77, session.Coins);
            Assert.IsTrue(result.IsRunCleared);
            Assert.AreEqual("2-1", result.StageText);
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(5)]
        public void 상한_전_스테이지_승리는_엽전을_지급하고_진입점이_있으며_클리어가_아니다(int stage)
        {
            RunShopFlow.Presenter = new FakeShopPresenter();
            RunSession session = SessionAt(stage);
            BattleController controller = Controller(session);

            object entry = Call(controller, "PrepareRunShopEntry", BattleResult.Win);
            RunResultData result = (RunResultData)Call(controller, "BuildRunResult", BattleResult.Win);

            Assert.IsNotNull(entry);
            Assert.AreEqual(RunShopRules.ClearReward(_shipped.Shop.Shop, _shipped.Config.battleSeconds), session.Coins);
            Assert.Greater(session.Coins, 0);
            Assert.IsFalse(result.IsRunCleared);
        }

        [Test]
        public void RB18_표시기_미등록_승리는_진입점이_null이어도_클리어가_아니다()
        {
            RunShopFlow.Presenter = null;
            RunSession session = SessionAt(1);
            BattleController controller = Controller(session);

            object entry = Call(controller, "PrepareRunShopEntry", BattleResult.Win);
            RunResultData result = (RunResultData)Call(controller, "BuildRunResult", BattleResult.Win);

            Assert.IsNull(entry);
            Assert.AreEqual(0, session.Coins);
            Assert.IsFalse(result.IsRunCleared);
        }

        [TestCase(1)]
        [TestCase(6)]
        public void 패배는_상한_스테이지여도_클리어가_아니고_엽전이_없다(int stage)
        {
            RunShopFlow.Presenter = new FakeShopPresenter();
            RunSession session = SessionAt(stage);
            BattleController controller = Controller(session);

            object entry = Call(controller, "PrepareRunShopEntry", BattleResult.Lose);
            RunResultData result = (RunResultData)Call(controller, "BuildRunResult", BattleResult.Lose);

            Assert.IsNull(entry);
            Assert.AreEqual(0, session.Coins);
            Assert.IsFalse(result.IsRunCleared);
        }

        [Test]
        public void 런이_아니면_결과창_런_데이터가_null이다()
        {
            BattleController controller = Controller(SessionAt(3));
            Set(controller, "_isRun", false);

            Assert.IsNull(Call(controller, "BuildRunResult", BattleResult.Win));
        }
    }
}

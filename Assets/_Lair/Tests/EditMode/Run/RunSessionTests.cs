using System.Collections.Generic;
using Lair.Data;
using Lair.RunMode;
using NUnit.Framework;

namespace Lair.Tests.EditMode
{
    //# RunSession(메모리 전용 런 상태) — 생성·조각 차감·인계 계약(RS15). run-start-formation-soul-slot §5.1·§5.6.
    public class RunSessionTests
    {
        private RunDatabase _db;
        private RunSession _previousCurrent;

        [OneTimeSetUp]
        public void 출하_런_데이터를_한_번_로드한다()
        {
            _db = RunTestKit.ShippedDb();
        }

        [SetUp]
        public void 정적_Current를_저장한다()
        {
            _previousCurrent = RunSession.Current;
        }

        [TearDown]
        public void 정적_Current를_원복한다()
        {
            RunSession.Current = _previousCurrent;
        }

        [Test]
        public void Start는_정렬된_출전_종족_둥지_배정_시작값으로_세션을_만든다()
        {
            RunSession session = RunSession.Start(new[] { ERace.Miar, ERace.Ignis, ERace.Nox }, _db);

            Assert.IsNotNull(session);
            CollectionAssert.AreEqual(new[] { ERace.Ignis, ERace.Nox, ERace.Miar }, session.SelectedRaces);
            CollectionAssert.AreEqual(
                new[] { ERace.Ignis, ERace.Nox, ERace.Miar, ERace.Ignis, ERace.Nox, ERace.Miar }, session.NestRace);
            CollectionAssert.AreEqual(new[] { 0, 0, 0, 0, 0, 0 }, session.NestTiers, "RS4 둥지 티어 전부 0");
            Assert.AreEqual(3, session.SoulShards);
            Assert.AreEqual(1, session.StageLinear);
            Assert.AreEqual(0, session.PassivePicks.Count);
        }

        [Test]
        public void Start는_선택_순서와_무관하게_같은_세션을_만든다()
        {
            foreach (List<ERace> combo in RunTestKit.Combinations(RunTestKit.Order, 3))
            {
                RunSession baseline = RunSession.Start(combo, _db);
                foreach (List<ERace> perm in RunTestKit.Permutations(combo))
                {
                    RunSession session = RunSession.Start(perm, _db);

                    CollectionAssert.AreEqual(baseline.SelectedRaces, session.SelectedRaces);
                    CollectionAssert.AreEqual(baseline.NestRace, session.NestRace);
                }
            }
        }

        [Test]
        public void Start는_3종이_아니거나_중복_후보밖_db_null이면_null이다()
        {
            Assert.IsNull(RunSession.Start(new[] { ERace.Ignis, ERace.Nox }, _db), "2종");
            Assert.IsNull(RunSession.Start(new[] { ERace.Ignis, ERace.Nox, ERace.Miar, ERace.Lemur }, _db), "4종");
            Assert.IsNull(RunSession.Start(new[] { ERace.Ignis, ERace.Ignis, ERace.Nox }, _db), "중복");
            Assert.IsNull(RunSession.Start(new[] { ERace.Ignis, ERace.Nox, (ERace)6 }, _db), "후보 밖");
            Assert.IsNull(RunSession.Start(new[] { ERace.Ignis, ERace.Nox, ERace.Miar }, null), "db null");
        }

        [Test]
        public void Start는_조각과_시작_스테이지를_JSON_값에서_읽는다()
        {
            RunTestData data = RunTestData.Shipped();
            data.Slot.startShards = 5;
            data.Config.startStageLinear = 3;
            RunDatabase db = data.Build();

            RunSession session = RunSession.Start(new[] { ERace.Ignis, ERace.Nox, ERace.Miar }, db);

            Assert.AreEqual(5, session.SoulShards);
            Assert.AreEqual(3, session.StageLinear);
        }

        [Test]
        public void 생성자는_입력_목록을_복사해_이후_외부_변경의_영향을_받지_않는다()
        {
            List<ERace> selected = new List<ERace> { ERace.Ignis, ERace.Nox, ERace.Miar };
            ERace[] nests = { ERace.Ignis, ERace.Nox, ERace.Miar, ERace.Ignis, ERace.Nox, ERace.Miar };
            RunSession session = new RunSession(selected, nests, 3, 1);

            selected.Clear();
            nests[0] = ERace.Phantas;

            Assert.AreEqual(3, session.SelectedRaces.Count);
            Assert.AreEqual(ERace.Ignis, session.NestRace[0]);
        }

        [Test]
        public void TrySpendShards는_잔액_이내만_차감하고_부족_음수는_변경_없이_거절한다()
        {
            RunSession session = RunTestKit.SessionWith(3);

            Assert.IsFalse(session.TrySpendShards(4));
            Assert.AreEqual(3, session.SoulShards);
            Assert.IsFalse(session.TrySpendShards(-1), "음수로 조각을 늘릴 수 없다");
            Assert.AreEqual(3, session.SoulShards);
            Assert.IsTrue(session.TrySpendShards(0));
            Assert.AreEqual(3, session.SoulShards);
            Assert.IsTrue(session.TrySpendShards(1));
            Assert.IsTrue(session.TrySpendShards(2));
            Assert.AreEqual(0, session.SoulShards);
            Assert.IsFalse(session.TrySpendShards(1));
            Assert.AreEqual(0, session.SoulShards, "0 아래로 내려가지 않는다");
        }

        [Test]
        public void RecordPick은_획득_순서대로_카드와_등급을_쌓는다()
        {
            RunSession session = RunTestKit.SessionWith(3);

            session.RecordPick(ECardId.WispHpBoost, 3);
            session.RecordPick(ECardId.WispHpBoost, 7);
            session.RecordPick(ECardId.LingeringCurse, 4);

            Assert.AreEqual(3, session.PassivePicks.Count);
            Assert.AreEqual((ECardId.WispHpBoost, 3), session.PassivePicks[0]);
            Assert.AreEqual((ECardId.WispHpBoost, 7), session.PassivePicks[1], "같은 카드 중복 획득은 별개 기록");
            Assert.AreEqual((ECardId.LingeringCurse, 4), session.PassivePicks[2]);
        }

        [Test]
        public void RS15_AdvanceStage는_스테이지만_올리고_조각_패시브_둥지_티어를_보존한다()
        {
            RunSession session = RunSession.Start(new[] { ERace.Lemur, ERace.Hexia, ERace.Phantas }, _db);
            session.TrySpendShards(2);
            session.RecordPick(ECardId.HexRangeBoost, 5);
            ERace[] nestsBefore = new List<ERace>(session.NestRace).ToArray();
            ERace[] selectedBefore = new List<ERace>(session.SelectedRaces).ToArray();

            session.AdvanceStage();

            Assert.AreEqual(2, session.StageLinear);
            Assert.AreEqual(1, session.SoulShards);
            Assert.AreEqual(1, session.PassivePicks.Count);
            Assert.AreEqual((ECardId.HexRangeBoost, 5), session.PassivePicks[0]);
            CollectionAssert.AreEqual(nestsBefore, session.NestRace);
            CollectionAssert.AreEqual(selectedBefore, session.SelectedRaces);
            CollectionAssert.AreEqual(new[] { 0, 0, 0, 0, 0, 0 }, session.NestTiers);
        }

        [Test]
        public void AdvanceStage를_반복하면_스테이지가_계속_증가한다()
        {
            RunSession session = RunTestKit.SessionWith(3);

            session.AdvanceStage();
            session.AdvanceStage();

            Assert.AreEqual(3, session.StageLinear);
        }

        [Test]
        public void Current는_정적_보유라_설정한_세션을_그대로_돌려주고_null로_지울_수_있다()
        {
            RunSession session = RunTestKit.SessionWith(3);

            RunSession.Current = session;
            Assert.AreSame(session, RunSession.Current);
            RunSession.Current = null;
            Assert.IsNull(RunSession.Current);
        }
    }
}

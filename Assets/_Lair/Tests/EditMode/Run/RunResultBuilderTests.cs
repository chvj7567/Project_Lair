using System.Collections.Generic;
using System.Linq;
using Lair.Data;
using Lair.RunMode;
using NUnit.Framework;

namespace Lair.Tests.EditMode
{
    //# 런 결과창 문구 조립과 획득 기록의 Rolled (run-roguelike-build §6.7, RB20).
    public class RunResultBuilderTests
    {
        //# percent → 등급: 50=중급(4) · 80=상급(5) · 99=초월(7)
        private const int PercentGrade4 = 50;
        private const int PercentGrade5 = 80;
        private const int PercentGrade7 = 99;

        private static readonly string[] GradeNames = { "잔재", "최하급", "하급", "중급", "상급", "최상급", "초월" };

        private RunDatabase _db;

        [OneTimeSetUp]
        public void 출하_런_데이터를_한_번_로드한다()
        {
            _db = RunShopKit.BuildRawShipped();
        }

        private static string SpeciesName(ERace race) => "몬" + race;

        private RunResultData Build(RunSession session, bool cleared = false)
        {
            return RunResultBuilder.Build(_db, session, cleared, WorldMapTestSupport.Text, SpeciesName);
        }

        private RunSession Session() => RunSliceKit.Session(_db);

        private string Name(string cardId, ERace? race)
        {
            RunCard card = _db.Cards.GetCard(cardId);
            Assert.IsNotNull(card, cardId);
            string name = WorldMapTestSupport.Text(card.NameKey);
            return card.Target == ERunTarget.EachSpecies ? string.Format(name, SpeciesName(race.Value)) : name;
        }

        private string Graded(string name, int grade)
        {
            return $"{name} <color={_db.GradeRow(grade).colorHex}>[{GradeNames[grade - 1]}]</color>";
        }

        private void Record(RunSession session, (string Id, ERace? Race) card, int count)
        {
            for (int i = 0; i < count; ++i)
            {
                session.RecordPick(card.Id, card.Race, _db.Slot.neutralGrade);
            }
        }

        //# 서로 다른 칸이 되는 (카드, 대상) 목록.
        private List<(string Id, ERace? Race)> Keys(int count)
        {
            List<(string Id, ERace? Race)> keys = _db.Cards.Cards
                .SelectMany(card => card.Target == ERunTarget.EachSpecies
                    ? RunSliceKit.Races.Select(race => (Id: card.Id, Race: (ERace?)race))
                    : new[] { (Id: card.Id, Race: card.Races.Count == 1 ? card.Races[0] : (ERace?)null) })
                .Take(count)
                .ToList();
            Assert.AreEqual(count, keys.Count, "전제 - 출하 카드 후보 수");
            return keys;
        }

        //# ---------- 기본 ----------

        [TestCase(1, "1-1")]
        [TestCase(3, "1-3")]
        [TestCase(6, "2-1")]
        public void 도달_스테이지는_챕터_번호_형식이다(int linear, string expected)
        {
            RunSession session = Session();
            while (session.StageLinear < linear)
            {
                session.AdvanceStage();
            }

            Assert.AreEqual(expected, Build(session).StageText);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void 클리어_여부는_받은_값을_그대로_담는다(bool cleared)
        {
            Assert.AreEqual(cleared, Build(Session(), cleared).IsRunCleared);
        }

        [Test]
        public void RB20_카드_0장이면_머리글은_0장이고_칸과_숨은_능력이_비어_있다()
        {
            RunResultData data = Build(Session());

            Assert.AreEqual("획득한 카드 0장", data.CardHeaderText);
            CollectionAssert.IsEmpty(data.CardCells);
            CollectionAssert.IsEmpty(data.SecretCells);
        }

        [Test]
        public void 몬스터_대상_카드의_이름에는_대상_몬스터_이름이_들어간다()
        {
            RunSession session = Session();
            session.RecordPick("Boost_Hp", ERace.Nox, 4);

            string cell = Build(session).CardCells.Single();

            StringAssert.Contains(SpeciesName(ERace.Nox), cell);
            StringAssert.DoesNotContain("{0}", cell);
            Assert.AreEqual(Name("Boost_Hp", ERace.Nox), cell);
        }

        [Test]
        public void 데이터에_없는_카드는_ID를_그대로_보여_준다()
        {
            RunSession session = Session();
            session.RecordPick("Missing_Card", null, 4);

            CollectionAssert.AreEqual(new[] { "Missing_Card" }, Build(session).CardCells);
        }

        //# ---------- 합치기 ----------

        [Test]
        public void RB20_같은_카드_대상_등급_없음은_한_칸에_x장수로_합치고_1장이면_붙이지_않는다()
        {
            RunSession session = Session();
            Record(session, ("Boost_Hp", ERace.Lemur), 3);
            Record(session, ("Boost_Power", ERace.Lemur), 1);

            RunResultData data = Build(session);

            CollectionAssert.AreEqual(new[] { Name("Boost_Hp", ERace.Lemur) + " x3", Name("Boost_Power", ERace.Lemur) }, data.CardCells);
            Assert.AreEqual("획득한 카드 4장", data.CardHeaderText, "합치기 전 총 장수");
        }

        [Test]
        public void 대상_몬스터가_다르면_칸을_나눈다()
        {
            RunSession session = Session();
            session.RecordPick("Boost_Hp", ERace.Lemur, 4);
            session.RecordPick("Boost_Hp", ERace.Nox, 4);

            CollectionAssert.AreEqual(new[] { Name("Boost_Hp", ERace.Lemur), Name("Boost_Hp", ERace.Nox) }, Build(session).CardCells);
        }

        [Test]
        public void 칸_순서는_칸이_처음_생긴_획득_순이다()
        {
            RunSession session = Session();
            session.RecordPick("Boost_Power", ERace.Nox, 4);
            session.RecordPick("Boost_Hp", ERace.Lemur, 4);
            session.RecordPick("Boost_Power", ERace.Nox, 4);

            CollectionAssert.AreEqual(new[] { Name("Boost_Power", ERace.Nox) + " x2", Name("Boost_Hp", ERace.Lemur) }, Build(session).CardCells);
        }

        [Test]
        public void 룰렛이_없는_획득은_효과_등급이_달라도_한_칸이고_대괄호가_없다()
        {
            RunSession session = Session();
            session.RecordPick("Boost_Hp", ERace.Lemur, 4);
            session.RecordPick("Boost_Hp", ERace.Lemur, 7);

            string cell = Build(session).CardCells.Single();

            Assert.AreEqual(Name("Boost_Hp", ERace.Lemur) + " x2", cell);
            StringAssert.DoesNotContain("[", cell);
        }

        [Test]
        public void RB20_같은_카드라도_등급_없음_중급_상급은_각각_다른_칸이고_같은_등급끼리_합친다()
        {
            RunSession session = Session();
            session.RecordPick("Boost_Hp", ERace.Lemur, 4);
            session.RecordPick("Boost_Hp", ERace.Lemur, 4, true);
            session.RecordPick("Boost_Hp", ERace.Lemur, 5, true);
            session.RecordPick("Boost_Hp", ERace.Lemur, 4, true);

            RunResultData data = Build(session);

            string name = Name("Boost_Hp", ERace.Lemur);
            CollectionAssert.AreEqual(new[] { name, Graded(name, 4) + " x2", Graded(name, 5) }, data.CardCells);
            Assert.AreEqual("획득한 카드 4장", data.CardHeaderText);
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        [TestCase(7)]
        public void RB20_룰렛_획득은_등급_이름과_색을_대괄호에만_입힌다(int grade)
        {
            RunSession session = Session();
            session.RecordPick("Boost_Power", ERace.Hexia, grade, true);

            string cell = Build(session).CardCells.Single();

            StringAssert.IsMatch("^#[0-9a-fA-F]{6}$", _db.GradeRow(grade).colorHex);
            Assert.AreEqual(Graded(Name("Boost_Power", ERace.Hexia), grade), cell);
        }

        //# ---------- 12칸 상한 ----------

        [Test]
        public void RB20_합친_항목이_정확히_12개면_모두_보여_주고_외_칸이_없다()
        {
            RunSession session = Session();
            List<(string Id, ERace? Race)> keys = Keys(RunResultBuilder.CardCellCount);
            keys.ForEach(key => Record(session, key, 2));

            RunResultData data = Build(session);

            Assert.AreEqual(12, RunResultBuilder.CardCellCount);
            Assert.AreEqual(12, data.CardCells.Count);
            CollectionAssert.AreEqual(keys.Select(k => Name(k.Id, k.Race) + " x2").ToArray(), data.CardCells);
            Assert.AreEqual("획득한 카드 24장", data.CardHeaderText);
        }

        [Test]
        public void RB20_13개면_앞_11개와_남은_항목_장수의_합을_외_N장으로_보여_준다()
        {
            RunSession session = Session();
            List<(string Id, ERace? Race)> keys = Keys(13);
            keys.ForEach(key => Record(session, key, 1));
            Record(session, keys[0], 1);
            Record(session, keys[11], 1);
            Record(session, keys[12], 2);

            RunResultData data = Build(session);

            Assert.AreEqual(12, data.CardCells.Count);
            Assert.AreEqual(Name(keys[0].Id, keys[0].Race) + " x2", data.CardCells[0]);
            CollectionAssert.AreEqual(keys.Skip(1).Take(10).Select(k => Name(k.Id, k.Race)).ToArray(), data.CardCells.Skip(1).Take(10).ToArray());
            Assert.AreEqual("외 5장", data.CardCells[11], "12번째 2장 + 13번째 3장");
            Assert.AreEqual("획득한 카드 17장", data.CardHeaderText);
        }

        [Test]
        public void 항목이_아주_많아도_12칸이고_외_장수는_숨은_장수의_합이다()
        {
            RunSession session = Session();
            List<(string Id, ERace? Race)> keys = Keys(20);
            keys.ForEach(key => Record(session, key, 3));

            RunResultData data = Build(session);

            Assert.AreEqual(12, data.CardCells.Count);
            Assert.AreEqual("외 27장", data.CardCells[11]);
        }

        //# ---------- 숨은 능력 ----------

        [Test]
        public void RB20_숨은_능력은_깨어난_순서로_몬스터_이름_형식이다()
        {
            RunSession session = Session();
            session.MarkAwakened("Secret_Hex");
            session.MarkAwakened("Secret_Wraith");
            session.MarkAwakened("Secret_Reaper");

            List<string> cells = Build(session).SecretCells;

            CollectionAssert.AreEqual(new[]
            {
                SpeciesName(ERace.Hexia) + ": 빈손의 저주",
                SpeciesName(ERace.Lemur) + ": " + WorldMapTestSupport.Text(_db.Cards.GetSecret("Secret_Wraith").NameKey),
                SpeciesName(ERace.Nox) + ": 잊힌 낫",
            }, cells);
        }

        [Test]
        public void 데이터에_없는_숨은_능력_기록은_건너뛴다()
        {
            RunSession session = Session();
            session.MarkAwakened("Secret_Missing");
            session.MarkAwakened("Secret_Reaper");

            CollectionAssert.AreEqual(new[] { SpeciesName(ERace.Nox) + ": 잊힌 낫" }, Build(session).SecretCells);
        }

        [Test]
        public void 조립은_세션을_바꾸지_않고_다시_만들어도_같다()
        {
            RunSession session = Session();
            session.RecordPick("Boost_Hp", ERace.Lemur, 5, true);
            session.MarkAwakened("Secret_Hex");

            RunResultData first = Build(session);
            RunResultData second = Build(session);

            CollectionAssert.AreEqual(first.CardCells, second.CardCells);
            CollectionAssert.AreEqual(first.SecretCells, second.SecretCells);
            Assert.AreEqual(1, session.Picks.Count);
            Assert.AreEqual(1, session.AwakenedSecrets.Count);
        }

        //# ---------- RunPick.Rolled ----------

        private SoulSlotService Slot(RunSession session, params int[] percents)
        {
            SoulChoice[] choices =
            {
                new SoulChoice("Boost_Hp", ERace.Lemur, true),
                new SoulChoice("Boost_Power", ERace.Nox, true),
                new SoulChoice("Evolve_ReaperThrow", ERace.Nox, false),
            };
            return new SoulSlotService(session, _db, new FakeSoulRandom(percents), choices);
        }

        private static void Spin(SoulSlotService slot)
        {
            Assert.IsTrue(slot.TrySpin());
            slot.CompleteSpin();
        }

        [TestCase(PercentGrade4, 4)]
        [TestCase(PercentGrade5, 5)]
        [TestCase(PercentGrade7, 7)]
        public void RB20_룰렛을_돌린_대상_카드를_획득하면_Rolled이고_결과창에_그_등급이_붙는다(int percent, int grade)
        {
            RunSession session = RunTestKit.SessionWith(3);
            SoulSlotService slot = Slot(session, percent);
            slot.TryTarget(0);
            Spin(slot);

            Assert.IsTrue(slot.TryCommit(0, out int committed));

            Assert.AreEqual(grade, committed);
            Assert.IsTrue(session.Picks[0].Rolled);
            Assert.AreEqual(grade, session.Picks[0].Grade);
            Assert.AreEqual(Graded(Name("Boost_Hp", ERace.Lemur), grade), Build(session).CardCells.Single());
        }

        [Test]
        public void 재회전_후_획득은_Rolled이고_마지막_등급이다()
        {
            RunSession session = RunTestKit.SessionWith(3);
            SoulSlotService slot = Slot(session, PercentGrade7, PercentGrade4);
            slot.TryTarget(0);
            Spin(slot);
            Spin(slot);

            slot.TryCommit(0, out _);

            Assert.IsTrue(session.Picks[0].Rolled);
            Assert.AreEqual(4, session.Picks[0].Grade);
        }

        [TestCase(1)]
        [TestCase(2)]
        public void RB20_룰렛을_돌린_뒤_다른_카드를_획득하면_Rolled가_아니다(int other)
        {
            RunSession session = RunTestKit.SessionWith(3);
            SoulSlotService slot = Slot(session, PercentGrade7);
            slot.TryTarget(0);
            Spin(slot);

            slot.TryCommit(other, out int grade);

            Assert.AreEqual(_db.Slot.neutralGrade, grade);
            Assert.IsFalse(session.Picks[0].Rolled);
            StringAssert.DoesNotContain("[", Build(session).CardCells.Single());
        }

        [TestCase(true)]
        [TestCase(false)]
        public void RB20_돌리지_않은_획득은_대상_지정_여부와_무관하게_Rolled가_아니다(bool target)
        {
            RunSession session = RunTestKit.SessionWith(3);
            SoulSlotService slot = Slot(session);
            if (target)
            {
                Assert.IsTrue(slot.TryTarget(0));
            }

            slot.TryCommit(0, out _);

            Assert.IsFalse(session.Picks[0].Rolled);
            Assert.AreEqual(_db.Slot.neutralGrade, session.Picks[0].Grade);
        }

        [Test]
        public void RB20_상점에서_산_강화_카드는_Rolled가_아니라_등급_표시가_없다()
        {
            RunShop shop = RunShopKit.FindShopWith(_db, ERunShopKind.BoostCard, null, 1000, out RunSession session);

            Assert.IsTrue(shop.TryBuy(RunShopKit.IndexOf(shop, ERunShopKind.BoostCard), 0));

            Assert.IsFalse(session.Picks[0].Rolled);
            Assert.AreEqual(_db.Slot.neutralGrade, session.Picks[0].Grade);
            StringAssert.DoesNotContain("[", Build(session).CardCells.Single());
        }

        [Test]
        public void Rolled는_보유_카드_수와_획득_수에_영향을_주지_않는다()
        {
            RunSession session = Session();

            session.RecordPick("Boost_Hp", ERace.Lemur, 4, true);
            session.RecordPick("Boost_Hp", ERace.Lemur, 4);

            Assert.AreEqual(2, session.CardCountOf(ERace.Lemur));
            Assert.AreEqual(2, session.PickCountOf("Boost_Hp", ERace.Lemur));
        }
    }
}

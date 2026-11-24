using System.Collections.Generic;
using Lair.Data;
using Lair.RunMode;
using Lair.Village;
using NUnit.Framework;

namespace Lair.Tests.EditMode
{
    //# RS1(선택 상한·교체, 실제 6종 후보)·RS3(미리보기 = 전투 편성)·RS4 — RunStartViewModel 은 View 없이 테스트한다(Rule 02 §6).
    //# 7번째 ERace 가 없어 RunDatabase 가 6종까지만 만들어진다 — 7종 후보 배정 로직은 RunNestLayoutTests 가 가짜 후보로 검증.
    public class RunStartViewModelTests
    {
        private RunDatabase _db;
        private FormationDatabase _formation;
        private RunStartViewModel _vm;
        private List<string> _toasts;
        private int _changed;

        [OneTimeSetUp]
        public void 출하_데이터를_한_번_로드한다()
        {
            _db = RunTestKit.ShippedDb();
            _formation = FormationTestKit.ShippedDb();
        }

        [SetUp]
        public void 새_뷰모델을_만든다()
        {
            _vm = new RunStartViewModel(_db, _formation, WorldMapTestSupport.Text);
            _toasts = new List<string>();
            _changed = 0;
            _vm.ToastRequested += t => _toasts.Add(t);
            _vm.Changed += () => ++_changed;
        }

        [Test]
        public void 초기_상태는_선택_0_시작_불가_미리보기_6둥지_모두_빈_둥지다()
        {
            Assert.AreEqual(3, _vm.PickCount);
            Assert.AreEqual(0, _vm.SelectedCount);
            Assert.IsFalse(_vm.CanStart);
            Assert.IsNull(_vm.TryBuildSession());
            for (int i = 0; i < 6; ++i)
            {
                RunNestData nest = _vm.GetNest(i);
                Assert.IsTrue(nest.IsEmpty, "둥지 " + (i + 1));
                Assert.AreEqual(i + 1, nest.Number);
                Assert.AreEqual(_vm.EmptyNestText, nest.NameText);
            }
            StringAssert.Contains("3", _vm.NeedMoreText);
            StringAssert.Contains("0", _vm.CounterText);
            Assert.IsNotEmpty(_vm.TitleText);
            Assert.IsNotEmpty(_vm.StartButtonText);
            Assert.IsNotEmpty(_vm.GuideText);
        }

        [Test]
        public void RS1_4번째_선택은_거부되고_토스트가_뜨며_해제_후_교체할_수_있다()
        {
            _vm.Toggle(ERace.Ignis);
            _vm.Toggle(ERace.Nox);
            _vm.Toggle(ERace.Miar);
            int changedBefore = _changed;

            _vm.Toggle(ERace.Phantas);

            Assert.AreEqual(3, _vm.SelectedCount);
            Assert.IsFalse(_vm.IsSelected(ERace.Phantas));
            Assert.AreEqual(1, _toasts.Count);
            StringAssert.Contains("3", _toasts[0]);
            Assert.AreEqual(changedBefore, _changed, "거부된 입력은 Changed 를 내지 않는다");
            Assert.IsTrue(_vm.CanStart);

            _vm.Toggle(ERace.Nox);
            Assert.AreEqual(2, _vm.SelectedCount);
            Assert.IsFalse(_vm.CanStart, "해제하면 시작 불가");
            _vm.Toggle(ERace.Phantas);
            Assert.IsTrue(_vm.IsSelected(ERace.Phantas));
            Assert.IsTrue(_vm.CanStart);
            Assert.AreEqual(1, _toasts.Count, "교체 성공에는 토스트 없음");
        }

        [Test]
        public void RS1_해제는_상한에서도_항상_가능하고_같은_종족_재선택은_토글이다()
        {
            _vm.Toggle(ERace.Ignis);
            _vm.Toggle(ERace.Ignis);

            Assert.AreEqual(0, _vm.SelectedCount);
            Assert.AreEqual(0, _toasts.Count);
        }

        [Test]
        public void RS1_시작은_정확히_3종일_때만_가능하고_세션이_만들어진다()
        {
            _vm.Toggle(ERace.Hexia);
            Assert.IsNull(_vm.TryBuildSession());
            _vm.Toggle(ERace.Lemur);
            Assert.IsNull(_vm.TryBuildSession());
            _vm.Toggle(ERace.Phantas);

            RunSession session = _vm.TryBuildSession();

            Assert.IsNotNull(session);
            CollectionAssert.AreEqual(new[] { ERace.Lemur, ERace.Hexia, ERace.Phantas }, session.SelectedRaces);
            Assert.IsEmpty(_vm.NeedMoreText);
        }

        [Test]
        public void 후보_밖_종족은_무시된다()
        {
            _vm.Toggle((ERace)6);
            _vm.Toggle((ERace)99);

            Assert.AreEqual(0, _vm.SelectedCount);
            Assert.AreEqual(0, _toasts.Count);
            Assert.AreEqual(0, _changed);
        }

        [Test]
        public void 후보_목록은_Race_Run_order_순이고_후보_수만큼_카드가_만들어진다()
        {
            _vm.Toggle(ERace.Miar);

            List<RunRaceCardData> cards = _vm.BuildRaces();

            Assert.AreEqual(_db.Races.Count, cards.Count);
            Assert.AreEqual(_vm.Candidates.Count, cards.Count);
            for (int i = 0; i < cards.Count; ++i)
            {
                Assert.AreEqual(_db.Races[i], cards[i].Race);
                Assert.AreEqual(cards[i].Race == ERace.Miar, cards[i].Selected);
                Assert.AreEqual(cards[i].Selected, string.IsNullOrEmpty(cards[i].SelectedText) == false);
                Assert.IsTrue(MonsterGrades.IsBase(cards[i].Monster), "풋내기 몬스터");
                Assert.IsNotEmpty(cards[i].MonsterName);
                Assert.IsNotEmpty(cards[i].RaceName);
            }
            Assert.AreEqual("도깨비불", cards[0].MonsterName);
            Assert.AreEqual(EMonster.Wisp, cards[0].Monster);
        }

        [Test]
        public void 미리보기는_선택이_바뀔_때마다_같은_배정_함수로_갱신된다()
        {
            _vm.Toggle(ERace.Nox);
            Assert.AreEqual(EMonster.Reaper, _vm.GetNest(0).Monster);
            Assert.AreEqual(EMonster.Reaper, _vm.GetNest(3).Monster);
            Assert.IsTrue(_vm.GetNest(1).IsEmpty);

            _vm.Toggle(ERace.Ignis);
            Assert.AreEqual(EMonster.Wisp, _vm.GetNest(0).Monster, "종을 더 고르면 앞 종의 둥지 번호가 바뀐다");
            Assert.AreEqual(EMonster.Reaper, _vm.GetNest(1).Monster);
            Assert.AreEqual("도깨비불", _vm.GetNest(0).NameText);
        }

        [Test]
        public void 미리보기_범위_밖_인덱스는_빈_둥지로_안전하게_돌려준다()
        {
            Assert.IsTrue(_vm.GetNest(-1).IsEmpty);
            Assert.IsTrue(_vm.GetNest(6).IsEmpty);
            Assert.IsTrue(_vm.GetNest(99).IsEmpty);
        }

        [Test]
        public void RS3_20조합_x_6선택순서에서_미리보기_6칸이_세션_전투_편성과_일치한다()
        {
            foreach (List<ERace> combo in RunTestKit.Combinations(RunTestKit.Order, 3))
            {
                foreach (List<ERace> perm in RunTestKit.Permutations(combo))
                {
                    RunStartViewModel vm = new RunStartViewModel(_db, _formation, WorldMapTestSupport.Text);
                    foreach (ERace race in perm)
                    {
                        vm.Toggle(race);
                    }
                    RunSession session = vm.TryBuildSession();
                    Assert.IsNotNull(session, string.Join(",", perm));

                    EMonster?[] battle = RunNestLayout.ToFormation(session.NestRace, _formation);

                    Assert.AreEqual(6, battle.Length);
                    for (int i = 0; i < 6; ++i)
                    {
                        RunNestData preview = vm.GetNest(i);
                        Assert.IsFalse(preview.IsEmpty);
                        Assert.IsTrue(battle[i].HasValue);
                        Assert.AreEqual(battle[i].Value, preview.Monster, $"{string.Join(",", perm)} 둥지 {i + 1}");
                        Assert.AreEqual(1, MonsterGrades.GradeOf(battle[i].Value), "RS4 풋내기");
                    }
                    CollectionAssert.AreEqual(new[] { 0, 0, 0, 0, 0, 0 }, session.NestTiers, "RS4 티어 0");
                }
            }
        }

        [Test]
        public void 같은_종족_둥지는_정확히_2개씩이고_다른_종_몬스터가_섞이지_않는다()
        {
            _vm.Toggle(ERace.Phantas);
            _vm.Toggle(ERace.Lemur);
            _vm.Toggle(ERace.Hexia);

            Dictionary<EMonster, int> counts = new Dictionary<EMonster, int>();
            for (int i = 0; i < 6; ++i)
            {
                EMonster monster = _vm.GetNest(i).Monster;
                counts[monster] = counts.TryGetValue(monster, out int c) ? c + 1 : 1;
            }

            Assert.AreEqual(3, counts.Count);
            Assert.AreEqual(2, counts[EMonster.Wraith]);
            Assert.AreEqual(2, counts[EMonster.Hex]);
            Assert.AreEqual(2, counts[EMonster.Phantom]);
        }
    }
}

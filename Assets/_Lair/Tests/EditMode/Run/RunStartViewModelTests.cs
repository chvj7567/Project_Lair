using System.Collections.Generic;
using System.Linq;
using Lair.Battle;
using Lair.Data;
using Lair.RunMode;
using Lair.Village;
using NUnit.Framework;

namespace Lair.Tests.EditMode
{
    //# RS1(선택 상한·교체, 실제 6종 후보)·RS3(미리보기 = 전투 편성)·RS3b(해제·재선택 순서)·RS4·RS21(영웅 정보) — View 없이 VM 만 테스트한다(Rule 02 §6).
    //# 7번째 ERace 가 없어 RunDatabase 가 6종까지만 만들어진다 — 7종 후보 배정 로직은 RunNestLayoutTests 가 가짜 후보로 검증.
    public class RunStartViewModelTests
    {
        private RunDatabase _db;
        private FormationDatabase _formation;
        private ChapterDatabase _chapters;
        private HeroSkillDatabase _heroSkills;
        private RunStartViewModel _vm;
        private int _changed;

        [OneTimeSetUp]
        public void 출하_데이터를_한_번_로드한다()
        {
            _db = RunTestKit.SixRaceDb();
            _formation = FormationTestKit.ShippedDb();
            _chapters = WorldMapTestSupport.FullDb();
            _heroSkills = WorldMapTestSupport.ShippedHeroSkills();
        }

        [SetUp]
        public void 새_뷰모델을_만든다()
        {
            _vm = new RunStartViewModel(_db, _formation, WorldMapTestSupport.Text, _chapters, _heroSkills);
            _changed = 0;
            _vm.Changed += () => ++_changed;
        }

        private void Pick(params ERace[] races)
        {
            foreach (ERace race in races)
            {
                _vm.Toggle(race);
            }
        }

        [Test]
        public void 초기_상태는_선택_0_시작_불가_미리보기_6둥지_모두_빈_둥지다()
        {
            Assert.AreEqual(3, _vm.PickCount);
            Assert.AreEqual(0, _vm.SelectedCount);
            Assert.AreEqual(0, _vm.Picks.Count);
            Assert.IsFalse(_vm.CanStart);
            Assert.IsNull(_vm.TryBuildSession());
            for (int i = 0; i < 6; ++i)
            {
                RunNestData nest = _vm.GetNest(i);
                Assert.IsTrue(nest.IsEmpty, "둥지 " + (i + 1));
                Assert.AreEqual(i == 1 || i == 2, nest.IsNext, "다음 자리는 위쪽 그룹(슬롯 2·3) 둥지 " + (i + 1));
                Assert.AreEqual(-1, nest.PickIndex);
                Assert.IsEmpty(nest.HoverText);
            }
            StringAssert.Contains("3", _vm.NeedMoreText);
            StringAssert.Contains("0", _vm.CounterText);
            Assert.IsNotEmpty(_vm.TitleText);
            Assert.IsNotEmpty(_vm.StartButtonText);
            Assert.AreEqual(WorldMapTestSupport.Text(RunStrings.Guide), _vm.GuideText, "안내 문구는 인자 없는 고정 문구");
        }

        [Test]
        public void RS1_4번째_선택은_거부되고_토스트가_뜨며_해제_후_교체할_수_있다()
        {
            Pick(ERace.Ignis, ERace.Nox, ERace.Miar);
            int changedBefore = _changed;

            _vm.Toggle(ERace.Phantas);

            Assert.AreEqual(3, _vm.SelectedCount);
            Assert.IsFalse(_vm.IsSelected(ERace.Phantas));
            Assert.IsNotEmpty(_vm.AlertText);
            StringAssert.Contains("3", _vm.AlertText);
            Assert.AreEqual(changedBefore + 1, _changed, "거부된 입력은 알림 표시를 위해 Changed 를 한 번 낸다");
            Assert.IsTrue(_vm.CanStart);

            _vm.Toggle(ERace.Nox);
            Assert.AreEqual(2, _vm.SelectedCount);
            Assert.IsFalse(_vm.CanStart, "해제하면 시작 불가");
            _vm.Toggle(ERace.Phantas);
            Assert.IsTrue(_vm.IsSelected(ERace.Phantas));
            Assert.IsTrue(_vm.CanStart);
            Assert.IsEmpty(_vm.AlertText, "다음 입력에 알림이 지워진다");
        }

        [Test]
        public void RS1_같은_종족을_다시_누르면_해제된다()
        {
            Pick(ERace.Ignis, ERace.Ignis);

            Assert.AreEqual(0, _vm.SelectedCount);
            Assert.IsEmpty(_vm.AlertText);
        }

        [Test]
        public void RS1_시작은_정확히_3종일_때만_가능하고_세션은_고른_순서를_보존한다()
        {
            _vm.Toggle(ERace.Hexia);
            Assert.IsNull(_vm.TryBuildSession());
            _vm.Toggle(ERace.Lemur);
            Assert.IsNull(_vm.TryBuildSession());
            _vm.Toggle(ERace.Phantas);

            RunSession session = _vm.TryBuildSession();

            Assert.IsNotNull(session);
            CollectionAssert.AreEqual(new[] { ERace.Hexia, ERace.Lemur, ERace.Phantas }, session.SelectedRaces, "정렬하지 않고 고른 순서 그대로");
            Assert.IsEmpty(_vm.NeedMoreText);
        }

        [Test]
        public void 후보_밖_종족은_무시된다()
        {
            _vm.Toggle((ERace)6);
            _vm.Toggle((ERace)99);

            Assert.AreEqual(0, _vm.SelectedCount);
            Assert.IsEmpty(_vm.AlertText);
            Assert.AreEqual(0, _changed);
        }

        [Test]
        public void RS3b_추가는_맨_뒤_해제는_뒤_순서를_당기고_재선택은_맨_뒤다()
        {
            Pick(ERace.Ignis, ERace.Nox, ERace.Miar);
            CollectionAssert.AreEqual(new[] { ERace.Ignis, ERace.Nox, ERace.Miar }, _vm.Picks);

            _vm.Toggle(ERace.Ignis);
            CollectionAssert.AreEqual(new[] { ERace.Nox, ERace.Miar }, _vm.Picks, "A 해제 -> [B, C]");
            Assert.AreEqual(EMonster.Reaper, _vm.GetNest(2).Monster, "B 가 위 둥지 3·2 로 이동");
            Assert.AreEqual(EMonster.Reaper, _vm.GetNest(1).Monster);
            Assert.AreEqual(EMonster.Plague, _vm.GetNest(3).Monster, "C 는 가운데 4·1");
            Assert.IsTrue(_vm.GetNest(4).IsEmpty);

            _vm.Toggle(ERace.Ignis);
            CollectionAssert.AreEqual(new[] { ERace.Nox, ERace.Miar, ERace.Ignis }, _vm.Picks, "다시 A -> [B, C, A]");
            Assert.AreEqual(EMonster.Wisp, _vm.GetNest(4).Monster, "A 는 아래 5·6");
            Assert.AreEqual(EMonster.Wisp, _vm.GetNest(5).Monster);
        }

        [Test]
        public void RS3b_가운데_해제는_셋째만_당기고_4번째_선택_거부_후_목록은_그대로다()
        {
            Pick(ERace.Ignis, ERace.Nox, ERace.Miar);

            _vm.Toggle(ERace.Nox);
            CollectionAssert.AreEqual(new[] { ERace.Ignis, ERace.Miar }, _vm.Picks);
            _vm.Toggle(ERace.Phantas);
            CollectionAssert.AreEqual(new[] { ERace.Ignis, ERace.Miar, ERace.Phantas }, _vm.Picks);

            List<ERace> before = _vm.Picks.ToList();
            _vm.Toggle(ERace.Lemur);

            CollectionAssert.AreEqual(before, _vm.Picks, "거부 후 리스트 불변");
            Assert.IsNotEmpty(_vm.AlertText);
        }

        [Test]
        public void RS3b_번호_배지_값은_리스트_인덱스_더하기_1이고_선택됨_문구에_위치가_붙는다()
        {
            Pick(ERace.Phantas, ERace.Ignis, ERace.Nox);

            List<RunRaceCardData> cards = _vm.BuildRaces();

            RunRaceCardData first = cards.Single(c => c.Race == ERace.Phantas);
            RunRaceCardData second = cards.Single(c => c.Race == ERace.Ignis);
            RunRaceCardData third = cards.Single(c => c.Race == ERace.Nox);
            Assert.AreEqual(0, first.PickIndex);
            Assert.AreEqual("1", first.OrderBadgeText);
            Assert.AreEqual("2", second.OrderBadgeText);
            Assert.AreEqual("3", third.OrderBadgeText);
            StringAssert.Contains(WorldMapTestSupport.Text(RunStrings.Selected), first.SelectedText);
            StringAssert.Contains(WorldMapTestSupport.Text(RunStrings.PosTop), first.SelectedText);
            StringAssert.Contains(WorldMapTestSupport.Text(RunStrings.PosTop + 1), second.SelectedText);
            StringAssert.Contains(WorldMapTestSupport.Text(RunStrings.PosBottom), third.SelectedText);
            RunRaceCardData idle = cards.First(c => c.Selected == false);
            Assert.AreEqual(-1, idle.PickIndex);
            Assert.IsEmpty(idle.OrderBadgeText);
            Assert.IsEmpty(idle.SelectedText);

            _vm.Toggle(ERace.Phantas);
            Assert.AreEqual("1", _vm.BuildRaces().Single(c => c.Race == ERace.Ignis).OrderBadgeText, "해제하면 뒤 번호가 당겨진다");
        }

        [Test]
        public void 후보_목록은_Race_Run_order_순이고_후보_수만큼_카드가_만들어진다()
        {
            Pick(ERace.Miar);

            List<RunRaceCardData> cards = _vm.BuildRaces();

            Assert.AreEqual(_db.Races.Count, cards.Count);
            Assert.AreEqual(_vm.Candidates.Count, cards.Count);
            for (int i = 0; i < cards.Count; ++i)
            {
                Assert.AreEqual(_db.Races[i], cards[i].Race, "목록 표시는 order 순");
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
        public void 미리보기는_고른_순서대로_채워지고_앞서_고른_종의_둥지는_움직이지_않는다()
        {
            Pick(ERace.Nox);
            Assert.AreEqual(EMonster.Reaper, _vm.GetNest(2).Monster);
            Assert.AreEqual(EMonster.Reaper, _vm.GetNest(1).Monster);
            Assert.IsTrue(_vm.GetNest(0).IsEmpty);
            Assert.IsTrue(_vm.GetNest(3).IsEmpty);
            Assert.AreEqual(0, _vm.GetNest(2).PickIndex);
            StringAssert.Contains("사신", _vm.GetNest(2).HoverText);

            Pick(ERace.Ignis);
            Assert.AreEqual(EMonster.Reaper, _vm.GetNest(2).Monster, "첫 종은 그대로 3·2");
            Assert.AreEqual(EMonster.Reaper, _vm.GetNest(1).Monster);
            Assert.AreEqual(EMonster.Wisp, _vm.GetNest(3).Monster, "둘째는 4·1");
            Assert.AreEqual(EMonster.Wisp, _vm.GetNest(0).Monster);
            Assert.AreEqual(1, _vm.GetNest(3).PickIndex);
            StringAssert.Contains("도깨비불", _vm.GetNest(3).HoverText);
        }

        [Test]
        public void 미리보기_범위_밖_인덱스는_빈_둥지로_안전하게_돌려준다()
        {
            Assert.IsTrue(_vm.GetNest(-1).IsEmpty);
            Assert.IsTrue(_vm.GetNest(6).IsEmpty);
            Assert.IsTrue(_vm.GetNest(99).IsEmpty);
        }

        [Test]
        public void 줄_띠는_pickCount개이고_고른_만큼만_보이며_라벨에_순서와_위치가_들어간다()
        {
            List<RunNestBandData> none = _vm.BuildBands();
            Assert.AreEqual(3, none.Count);
            Assert.IsTrue(none.All(b => b.Visible == false));
            Assert.IsTrue(none.All(b => string.IsNullOrEmpty(b.LabelText)));

            Pick(ERace.Ignis, ERace.Nox);
            List<RunNestBandData> two = _vm.BuildBands();

            Assert.IsTrue(two[0].Visible);
            Assert.IsTrue(two[1].Visible);
            Assert.IsFalse(two[2].Visible);
            Assert.AreEqual(2, two[1].PickIndex + 1);
            StringAssert.Contains(WorldMapTestSupport.Text(RunStrings.PosTop), two[0].LabelText);
            StringAssert.Contains(WorldMapTestSupport.Text(RunStrings.PosTop + 1), two[1].LabelText);
        }

        [Test]
        public void RS3_120_순서열에서_미리보기_6칸이_세션_전투_편성과_일치한다()
        {
            foreach (List<ERace> picks in RunTestKit.KPermutations(RunTestKit.Order, 3))
            {
                RunStartViewModel vm = new RunStartViewModel(_db, _formation, WorldMapTestSupport.Text);
                foreach (ERace race in picks)
                {
                    vm.Toggle(race);
                }
                RunSession session = vm.TryBuildSession();
                Assert.IsNotNull(session, string.Join(",", picks));

                EMonster?[] battle = RunNestLayout.ToFormation(session.NestRace, _formation);
                EMonster?[] expected = RunNestLayout.ToFormation(RunTestKit.ExpectedNests(picks), _formation);

                Assert.AreEqual(6, battle.Length);
                for (int i = 0; i < 6; ++i)
                {
                    RunNestData preview = vm.GetNest(i);
                    Assert.IsFalse(preview.IsEmpty);
                    Assert.IsTrue(battle[i].HasValue);
                    Assert.AreEqual(battle[i].Value, preview.Monster, $"{string.Join(",", picks)} 둥지 {i + 1}");
                    Assert.AreEqual(expected[i].Value, battle[i].Value, "기획 규칙 기대값");
                    Assert.AreEqual(1, MonsterGrades.GradeOf(battle[i].Value), "RS4 풋내기");
                }
                CollectionAssert.AreEqual(new[] { 0, 0, 0, 0, 0, 0 }, session.NestTiers, "RS4 티어 0");
            }
        }

        [Test]
        public void 같은_종족_둥지는_정확히_2개씩이고_다른_종_몬스터가_섞이지_않는다()
        {
            Pick(ERace.Phantas, ERace.Lemur, ERace.Hexia);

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

        [Test]
        public void RS21_영웅_정보는_기사_스킬_3개_체력_퍼센트_설명_힌트를_돌려준다()
        {
            RunHeroInfo info = _vm.BuildHero();

            Assert.IsNotNull(info);
            Assert.AreEqual(1, info.StageLinear);
            Assert.AreEqual(string.Format(WorldMapTestSupport.Text(WorldMapViewModel.StrHeroName), WorldMapTestSupport.Text(1021)), info.NameText);
            Assert.IsTrue(info.HasHint);
            Assert.AreEqual(WorldMapTestSupport.Text(RunStrings.StrongLabel), info.StrongLabel);
            Assert.AreEqual(WorldMapTestSupport.Text(RunStrings.WeakLabel), info.WeakLabel);
            Assert.AreEqual(WorldMapTestSupport.Text(1966), info.StrongText);
            Assert.AreEqual(WorldMapTestSupport.Text(1967), info.WeakText);

            Assert.AreEqual(3, info.Skills.Count);
            string[] percents = { "85", "65", "45" };
            int[] descKeys = { 1968, 1969, 1970 };
            EHeroSkill[] skills = { EHeroSkill.DashStrike, EHeroSkill.AoeNova, EHeroSkill.OrbitingBlade };
            for (int i = 0; i < 3; ++i)
            {
                Assert.AreEqual(_heroSkills.GetSkill(skills[i]).DisplayName, info.Skills[i].NameText);
                Assert.AreEqual(string.Format(WorldMapTestSupport.Text(RunStrings.SkillCondition), percents[i]), info.Skills[i].ConditionText);
                Assert.AreEqual(WorldMapTestSupport.Text(descKeys[i]), info.Skills[i].DescText);
            }
        }

        [Test]
        public void RS21_영웅은_선택에_따라_바뀌지_않는다()
        {
            RunHeroInfo before = _vm.BuildHero();

            Pick(ERace.Ignis, ERace.Nox, ERace.Miar);
            RunHeroInfo after = _vm.BuildHero();

            Assert.AreEqual(before.NameText, after.NameText);
            Assert.AreEqual(before.Skills.Count, after.Skills.Count);
        }

        [Test]
        public void RS21_영웅은_하드코딩이_아니라_startStageLinear에서_도출된다()
        {
            RunTestData data = RunTestData.Shipped();
            data.Config.startStageLinear = StageProgress.ToLinear(2, 1);
            //# 출하 상한(1-3)보다 뒤에서 시작하므로 상한 없이 조립한다.
            data.StageCap.Clear();
            RunDatabase db = data.Build();
            RunStartViewModel vm = new RunStartViewModel(db, _formation, WorldMapTestSupport.Text, _chapters, _heroSkills);

            RunHeroInfo info = vm.BuildHero();

            Assert.AreEqual(StageProgress.ToLinear(2, 1), info.StageLinear);
            Assert.AreEqual(string.Format(WorldMapTestSupport.Text(WorldMapViewModel.StrHeroName), WorldMapTestSupport.Text(1022)), info.NameText, "챕터 2 영웅 궁수");
            Assert.IsFalse(info.HasHint, "궁수는 힌트 행이 없어 힌트 영역만 숨김");
            Assert.AreEqual(_heroSkills.GetPhases("Archer").Count, info.Skills.Count);
            Assert.IsTrue(info.Skills.All(s => string.IsNullOrEmpty(s.DescText)), "설명 행이 없는 스킬은 설명줄만 비운다");
            Assert.IsTrue(info.Skills.All(s => string.IsNullOrEmpty(s.NameText) == false));
        }

        [Test]
        public void RS21_힌트와_스킬_설명_행이_모두_없으면_영웅_이름과_스킬_이름만_남는다()
        {
            RunTestData data = RunTestData.Shipped();
            data.Hints.Clear();
            data.SkillDescs.Clear();
            RunDatabase db = data.Build();
            RunStartViewModel vm = new RunStartViewModel(db, _formation, WorldMapTestSupport.Text, _chapters, _heroSkills);

            RunHeroInfo info = vm.BuildHero();

            Assert.IsNotNull(info);
            Assert.IsFalse(info.HasHint);
            Assert.AreEqual(3, info.Skills.Count);
            Assert.IsTrue(info.Skills.All(s => string.IsNullOrEmpty(s.DescText)));
            Assert.IsTrue(info.Skills.All(s => string.IsNullOrEmpty(s.ConditionText) == false));
        }

        [Test]
        public void RS21_영웅_데이터가_없으면_BuildHero는_null이고_스킬_DB가_없으면_스킬_목록만_빈다()
        {
            RunStartViewModel noChapters = new RunStartViewModel(_db, _formation, WorldMapTestSupport.Text);
            Assert.IsNull(noChapters.BuildHero(), "패널 전체 숨김");

            RunStartViewModel noSkills = new RunStartViewModel(_db, _formation, WorldMapTestSupport.Text, _chapters, null);
            RunHeroInfo info = noSkills.BuildHero();
            Assert.IsNotNull(info);
            Assert.AreEqual(0, info.Skills.Count);
            Assert.IsTrue(info.HasHint);
        }

        //# ---------- 2B C안: 위치 이름·전장 미리보기·설명 줄 (run-2b-ui-and-art §2~§3) ----------

        private static string Plain(string rich)
        {
            return System.Text.RegularExpressions.Regex.Replace(rich, "<[^>]+>", string.Empty);
        }

        [Test]
        public void 위치_그룹은_고른_순서대로_위쪽_양옆_아래쪽이고_다음_자리_태그가_붙는다()
        {
            Pick(ERace.Nox, ERace.Ignis);

            List<RunPositionTagData> tags = _vm.BuildPositionTags();

            Assert.AreEqual(3, tags.Count);
            Assert.AreEqual("위쪽 · 사신", Plain(tags[0].Text), "먼저 고른 몬스터가 위쪽");
            Assert.AreEqual("양옆 · 도깨비불", Plain(tags[1].Text));
            Assert.AreEqual("다음 자리 · 아래쪽", tags[2].Text);
            Assert.IsFalse(tags[0].IsNext);
            Assert.IsFalse(tags[1].IsNext);
            Assert.IsTrue(tags[2].IsNext);
            Assert.AreEqual("양옆", _vm.BuildRaces().Single(c => c.Race == ERace.Ignis).PositionText);
        }

        [Test]
        public void 위치_표가_기획서_2_1과_같다_슬롯_3_2는_위쪽_4_1은_양옆_5_6은_아래쪽()
        {
            int[] expectedPick = { 0, 0, 1, 1, 2, 2 };
            int[] expectedSlot = { 3, 2, 4, 1, 5, 6 };
            for (int i = 0; i < 6; ++i)
            {
                Assert.AreEqual(expectedPick[i], _db.NestMap[i].pickIndex, "행 " + i);
                Assert.AreEqual(expectedSlot[i], _db.NestMap[i].slot, "행 " + i);
            }
        }

        [Test]
        public void 호버한_미선택_종족은_다음_자리에_반투명_미리보기로_서고_해제하면_사라진다()
        {
            Pick(ERace.Nox);

            _vm.SetHover(ERace.Ignis);
            RunNestData left = _vm.GetNest(3);
            RunNestData right = _vm.GetNest(0);

            Assert.AreEqual(ERunNestFill.Ghost, left.Fill, "슬롯 4(왼쪽)");
            Assert.AreEqual(ERunNestFill.Ghost, right.Fill, "슬롯 1(오른쪽)");
            Assert.IsTrue(left.IsNext);
            Assert.AreEqual(EMonster.Wisp, left.Monster);
            Assert.AreEqual(SpeciesVisual.SpeciesGlowColor(EMonster.Wisp), left.RingColor, "고리 색은 SpeciesVisual");
            Assert.AreEqual(ERunNestFill.Empty, _vm.GetNest(4).Fill, "아래쪽 그룹은 아직 아니다");
            Assert.IsFalse(_vm.GetNest(4).IsNext);
            Assert.AreEqual(ERunNestFill.Filled, _vm.GetNest(2).Fill);
            Assert.IsEmpty(left.HoverText, "미리보기에는 해제 제목 없음");

            _vm.ClearHover(ERace.Ignis);
            Assert.AreEqual(ERunNestFill.Empty, _vm.GetNest(3).Fill);
            Assert.IsTrue(_vm.GetNest(3).IsNext, "다음 자리 표시는 남는다");
        }

        [Test]
        public void 이미_고른_종족의_호버는_미리보기를_만들지_않고_3종을_골랐으면_다음_자리도_없다()
        {
            Pick(ERace.Nox);
            _vm.SetHover(ERace.Nox);
            Assert.AreEqual(ERunNestFill.Empty, _vm.GetNest(3).Fill, "이미 고른 종족은 반투명으로 또 서지 않는다");

            Pick(ERace.Ignis, ERace.Miar);
            _vm.SetHover(ERace.Lemur);
            for (int i = 0; i < 6; ++i)
            {
                Assert.AreEqual(ERunNestFill.Filled, _vm.GetNest(i).Fill);
                Assert.IsFalse(_vm.GetNest(i).IsNext);
            }
            Assert.IsFalse(_vm.BuildPositionTags().Any(t => t.IsNext));
        }

        [Test]
        public void 호버는_값이_바뀔_때만_Changed를_내고_다른_카드로_넘어간_뒤의_이전_카드_exit는_무시한다()
        {
            _vm.SetHover(ERace.Ignis);
            Assert.AreEqual(1, _changed);
            _vm.SetHover(ERace.Ignis);
            Assert.AreEqual(1, _changed, "같은 값은 알리지 않는다");

            _vm.SetHover(ERace.Nox);
            _vm.ClearHover(ERace.Ignis);
            StringAssert.Contains("사신", _vm.DescLineText, "Nox 호버가 유지된다");
        }

        [Test]
        public void 설명_줄은_호버_카드_다음에_마지막_선택_카드_없으면_안내_문구다()
        {
            Assert.AreEqual(_vm.GuideText, _vm.DescLineText);

            Pick(ERace.Nox, ERace.Ignis);
            StringAssert.StartsWith("<b><color=#", _vm.DescLineText);
            Assert.IsTrue(Plain(_vm.DescLineText).StartsWith("도깨비불 · "));

            _vm.SetHover(ERace.Hexia);
            Assert.IsTrue(Plain(_vm.DescLineText).StartsWith("저주술사 · "), "호버가 우선");

            _vm.ClearHover(ERace.Hexia);
            Assert.IsTrue(Plain(_vm.DescLineText).StartsWith("도깨비불 · "));
        }

        [Test]
        public void 시작_버튼_문구는_3종_미만이면_N종_더_골라_주세요_3종이면_런_시작이다()
        {
            Assert.AreEqual("3종 더 골라 주세요", _vm.StartButtonLabel);
            Pick(ERace.Nox);
            Assert.AreEqual("2종 더 골라 주세요", _vm.StartButtonLabel);
            Pick(ERace.Ignis, ERace.Miar);
            Assert.AreEqual(_vm.StartButtonText, _vm.StartButtonLabel);
        }

        [Test]
        public void 전장의_고른_몬스터를_누르면_그_종족이_해제되고_빈_자리는_무시한다()
        {
            Pick(ERace.Nox, ERace.Ignis);
            int before = _changed;

            _vm.UnpickNest(4);
            Assert.AreEqual(before, _changed, "빈 자리 입력은 무시");

            _vm.UnpickNest(2);
            CollectionAssert.AreEqual(new[] { ERace.Ignis }, _vm.Picks);
        }

        [Test]
        public void 영웅_부제와_안내_문구가_고정_문구로_나온다()
        {
            Assert.AreEqual(WorldMapTestSupport.Text(RunStrings.StartNote), _vm.NoteText);
            Assert.AreEqual(WorldMapTestSupport.Text(RunStrings.HeroSubtitle), _vm.BuildHero().SubtitleText);
        }
    }
}

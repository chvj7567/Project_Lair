using System.Collections.Generic;
using System.IO;
using Lair.Battle;
using Lair.Data;
using Lair.Meta;
using Lair.Net;
using Lair.UI;
using Lair.Village;
using NUnit.Framework;
using UnityEngine;

namespace Lair.Tests.EditMode
{
    //# 챕터 6~10(동방) 월드맵 2페이지·진행 게이트·마이그레이션·데일리 격리 (chapters-6-10 §12.1 T12~T15·T17·T18). 출격은 서방 5챕터까지만 열려 있다.
    public class EasternWorldMapPageTests : ChapterStaticStateTestBase
    {
        private static WorldMapViewModel Vm(int cleared, int selected, System.Action<int> onConfirm = null)
        {
            return new WorldMapViewModel(WorldMapTestSupport.ShippedDb(), new MetaProfile { ClearedStage = cleared, SelectedStage = selected }, WorldMapTestSupport.Text, onConfirm);
        }

        //# ===== T17 월드맵 페이지 =====

        [Test]
        public void 페이지_수는_2이고_챕터_6부터_두번째_페이지다()
        {
            Assert.AreEqual(2, Vm(25, 1).PageCount);
            Assert.AreEqual(5, WorldMapViewModel.ChapterSlotCount);
            Assert.AreEqual(0, WorldMapViewModel.PageOfChapter(1));
            Assert.AreEqual(0, WorldMapViewModel.PageOfChapter(5));
            Assert.AreEqual(1, WorldMapViewModel.PageOfChapter(6));
            Assert.AreEqual(1, WorldMapViewModel.PageOfChapter(10));
            Assert.AreEqual(0, WorldMapViewModel.PageOfChapter(0));
            Assert.AreEqual(0, WorldMapViewModel.PageOfChapter(-3));
        }

        [Test]
        public void 첫_페이지_탭은_챕터_1에서_5이고_동방_선택이_불가능해_시작은_항상_0페이지다()
        {
            WorldMapViewModel vm = Vm(25, 25);

            Assert.AreEqual(0, vm.Page);
            Assert.AreEqual(5, vm.Tabs.Count);
            for (int slot = 0; slot < 5; ++slot)
            {
                Assert.AreEqual(slot + 1, vm.Tabs[slot].ChapterId);
                Assert.IsFalse(vm.Tabs[slot].IsPlaceholder);
            }
        }

        [Test]
        public void 클리어_25_프로필의_선택_스테이지가_26이어도_5_5로_보정되어_0페이지다()
        {
            WorldMapViewModel vm = Vm(25, 26);

            Assert.AreEqual(25, vm.SelectedLinear);
            Assert.AreEqual(5, vm.SelectedChapter);
            Assert.AreEqual(0, vm.Page);
        }

        [Test]
        public void SelectPage_1은_탭만_6에서_10으로_바꾸고_선택_챕터와_노드는_그대로이며_OnChanged를_낸다()
        {
            WorldMapViewModel vm = Vm(25, 23);
            int changed = 0;
            vm.OnChanged += () => ++changed;
            int chapterBefore = vm.SelectedChapter;
            int linearBefore = vm.SelectedLinear;
            int nodesBefore = vm.Nodes.Count;

            Assert.IsTrue(vm.SelectPage(1));

            Assert.AreEqual(1, changed);
            Assert.AreEqual(1, vm.Page);
            Assert.AreEqual(chapterBefore, vm.SelectedChapter);
            Assert.AreEqual(linearBefore, vm.SelectedLinear);
            Assert.AreEqual(nodesBefore, vm.Nodes.Count);
            for (int slot = 0; slot < 5; ++slot)
            {
                Assert.AreEqual(slot + 6, vm.Tabs[slot].ChapterId);
            }
        }

        [Test]
        public void 동방_탭은_자리표시가_아니고_잠겨_있으며_준비_중_표기와_챕터_이름_라벨을_가진다()
        {
            WorldMapViewModel vm = Vm(25, 25);
            vm.SelectPage(1);
            ChapterDatabase db = WorldMapTestSupport.ShippedDb();

            for (int slot = 0; slot < 5; ++slot)
            {
                WorldMapTabData tab = vm.Tabs[slot];
                int chapter = slot + 6;

                Assert.IsFalse(tab.IsPlaceholder, $"챕터 {chapter}");
                Assert.IsTrue(tab.IsLocked, $"챕터 {chapter}");
                Assert.IsFalse(tab.IsSelected, $"챕터 {chapter}");
                Assert.AreEqual(WorldMapTestSupport.Text(WorldMapViewModel.StrNotReady), tab.LockTagText, $"챕터 {chapter}");
                Assert.AreEqual(string.Format(WorldMapTestSupport.Text(WorldMapViewModel.StrChapterTitle), chapter, WorldMapTestSupport.Text(db.GetChapter(chapter).nameKey)), tab.Label, $"챕터 {chapter}");
                Assert.AreEqual(0, tab.ClearedCount, $"챕터 {chapter}");
            }
        }

        [Test]
        public void SelectPage는_범위_밖과_현재_페이지에_false이고_이벤트를_내지_않는다()
        {
            WorldMapViewModel vm = Vm(25, 1);
            int changed = 0;
            vm.OnChanged += () => ++changed;

            Assert.IsFalse(vm.SelectPage(0), "현재 페이지");
            Assert.IsFalse(vm.SelectPage(-1));
            Assert.IsFalse(vm.SelectPage(2));
            Assert.IsFalse(vm.SelectPage(int.MaxValue));
            Assert.AreEqual(0, changed);
            Assert.AreEqual(0, vm.Page);
        }

        [Test]
        public void 페이지를_1로_갔다_0으로_돌아오면_서방_탭이_복원된다()
        {
            WorldMapViewModel vm = Vm(25, 25);

            vm.SelectPage(1);
            Assert.IsTrue(vm.SelectPage(0));

            for (int slot = 0; slot < 5; ++slot)
            {
                Assert.AreEqual(slot + 1, vm.Tabs[slot].ChapterId);
            }
            Assert.IsTrue(vm.Tabs[4].IsSelected, "선택 챕터 5 탭이 다시 선택 표시");
        }

        [Test]
        public void 동방_챕터_탭을_눌러도_이동하지_않고_준비_중_안내만_나온다()
        {
            WorldMapViewModel vm = Vm(25, 25);
            List<string> notices = new List<string>();
            vm.OnNotice += notices.Add;
            vm.SelectPage(1);

            foreach (int chapter in new[] { 6, 7, 8, 9, 10 })
            {
                Assert.IsFalse(vm.SelectChapter(chapter), $"챕터 {chapter}");
            }

            Assert.AreEqual(5, notices.Count);
            Assert.AreEqual(WorldMapTestSupport.Text(WorldMapViewModel.StrNotReadyHint), notices[0]);
            Assert.AreEqual(5, vm.SelectedChapter);
            Assert.AreEqual(25, vm.SelectedLinear);
            Assert.AreEqual(1, vm.Page, "탭 페이지는 SelectPage 로만 바뀐다");
        }

        [Test]
        public void 존재하지_않는_챕터_11은_조용히_false다()
        {
            WorldMapViewModel vm = Vm(25, 25);
            List<string> notices = new List<string>();
            vm.OnNotice += notices.Add;

            Assert.IsFalse(vm.SelectChapter(11));
            Assert.IsFalse(vm.SelectChapter(0));
            Assert.IsEmpty(notices);
        }

        //# ===== T13·T14 진행·게이트 =====

        [TestCase(6, 25, true)]
        [TestCase(6, 24, false)]
        [TestCase(7, 29, false)]
        [TestCase(7, 30, true)]
        [TestCase(10, 45, true)]
        [TestCase(10, 44, false)]
        public void 동방_챕터는_직전_챕터_보스를_깨야_열린다(int chapter, int cleared, bool expected)
        {
            WorldMapTestSupport.ShippedDb();

            Assert.AreEqual(expected, StageProgress.IsChapterUnlocked(chapter, cleared));
        }

        [Test]
        public void 진행_상한은_50이지만_출격_상한은_25이고_동방_스테이지는_출격할_수_없다()
        {
            WorldMapTestSupport.ShippedDb();

            Assert.AreEqual(50, StageProgress.MaxStage);
            Assert.AreEqual(5, ChapterGate.PlayableChapterCount);
            Assert.AreEqual(25, ChapterGate.PlayableStageCount);
            Assert.IsTrue(ChapterGate.IsStagePlayable(25));
            for (int linear = 26; linear <= 50; ++linear)
            {
                Assert.IsFalse(ChapterGate.IsStagePlayable(linear), $"linear {linear}");
            }
            for (int chapter = 6; chapter <= 10; ++chapter)
            {
                Assert.IsFalse(ChapterGate.IsChapterPlayable(chapter), $"chapter {chapter}");
            }
        }

        //# ===== T12 마이그레이션 =====

        [Test]
        public void 현재_버전_프로필의_클리어_25는_그대로이고_스테이지_기록_50은_남고_51은_제거된다()
        {
            ChapterDatabase db = WorldMapTestSupport.ShippedDb();
            MetaProfile p = new MetaProfile { Version = 15, ClearedStage = 25, SelectedStage = 25 };
            foreach (int stage in new[] { 1, 25, 26, 50, 51 })
            {
                p.StageRecords.Add(new StageRecordEntry { Stage = stage, Runs = 1 });
            }

            MetaProfileMigration.Apply(p, db);

            Assert.AreEqual(25, p.ClearedStage);
            Assert.AreEqual(25, p.SelectedStage);
            List<int> kept = new List<int>();
            foreach (StageRecordEntry entry in p.StageRecords)
            {
                kept.Add(entry.Stage);
            }
            CollectionAssert.AreEqual(new[] { 1, 25, 26, 50 }, kept);
        }

        [Test]
        public void 현재_버전_프로필의_클리어_40은_보존되고_99는_50으로_잘린다()
        {
            ChapterDatabase db = WorldMapTestSupport.ShippedDb();
            MetaProfile mid = new MetaProfile { Version = 15, ClearedStage = 40, SelectedStage = 25 };
            MetaProfile over = new MetaProfile { Version = 15, ClearedStage = 99, SelectedStage = 25 };

            MetaProfileMigration.Apply(mid, db);
            MetaProfileMigration.Apply(over, db);

            Assert.AreEqual(40, mid.ClearedStage);
            Assert.AreEqual(50, over.ClearedStage);
        }

        //# ===== T15 데일리 격리 =====

        [Test]
        public void 데일리는_서방_5챕터만_쓰고_동방_영웅과_동방_규칙_프리셋이_뽑히지_않는다()
        {
            DailyConfigRow config = JsonUtility.FromJson<DailyConfigRow>(File.ReadAllText(WorldMapTestSupport.JsonDir + "DailyConfig.json"));
            DailyDatabase daily = DailyDatabase.Build(config, WorldMapTestSupport.ShippedDb(), RelicDataSet.Shipped().Build(), 2);
            HashSet<string> west = new HashSet<string> { "Knight", "Archer", "Assassin", "Berserker", "Paladin" };

            Assert.AreEqual(5, daily.HeroIds.Count);
            foreach (string heroId in daily.HeroIds)
            {
                Assert.IsTrue(west.Contains(heroId), heroId);
            }
            foreach (DailyRulePreset preset in daily.AlwaysPool)
            {
                Assert.LessOrEqual(preset.ChapterId, ChapterGate.DailyChapterLimit, "상시 " + preset.Key);
            }
            foreach (DailyRulePreset preset in daily.PhasePool)
            {
                Assert.LessOrEqual(preset.ChapterId, ChapterGate.DailyChapterLimit, "페이즈 " + preset.Key);
            }
            for (int day = 0; day < 400; ++day)
            {
                DailyChallenge challenge = daily.Generate(day);
                Assert.IsTrue(west.Contains(challenge.HeroId), $"day {day} {challenge.HeroId}");
                Assert.LessOrEqual(challenge.HeroChapterId, ChapterGate.DailyChapterLimit, $"day {day}");
                Assert.AreEqual(daily.HeroOfDay(day), challenge.HeroId, $"day {day}");
            }
        }

        //# ===== T18 랭킹·기록 =====

        [Test]
        public void 기록_행_수는_50이고_랭킹_유효_스테이지는_1에서_50이다()
        {
            WorldMapTestSupport.ShippedDb();

            Assert.AreEqual(50, RecordsPopup.VisibleStageCount);
            Assert.AreEqual(50, StageLeaderboard.MaxStage);
            Assert.IsTrue(StageLeaderboard.IsValidStage(1));
            Assert.IsTrue(StageLeaderboard.IsValidStage(50));
            Assert.IsFalse(StageLeaderboard.IsValidStage(51));
            Assert.IsFalse(StageLeaderboard.IsValidStage(0));
        }
    }
}

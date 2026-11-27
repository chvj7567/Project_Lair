using Lair.Battle;
using Lair.Data;
using Lair.Meta;
using Lair.RunMode;
using NUnit.Framework;

namespace Lair.Tests.EditMode
{
    //# Run 전투 사양 해석 (RS16 의 순수 로직 부분·RS17) — 프로필을 읽지도 쓰지도 않고 기존 3모드 해석은 그대로다. 전투 씬 안의 스포너·메타 스킵은 PlayMode 소관.
    public class RunBattleSpecTests : ChapterStaticStateTestBase
    {
        [Test]
        public void Run_모드_사양은_런_스테이지의_영웅과_Easy_고정으로_해석된다()
        {
            ChapterDatabase chapters = WorldMapTestSupport.ShippedDb();
            RunSession run = RunTestKit.SessionWith(3);

            BattleSpec spec = BattleSpecResolver.ResolveRun(run, chapters, RunTestKit.ShippedDb().Config);

            Assert.IsNotNull(spec);
            Assert.IsTrue(spec.IsRun);
            Assert.IsFalse(spec.IsDaily);
            Assert.IsFalse(spec.IsTower);
            Assert.AreEqual(EBattleMode.Run, spec.Mode);
            Assert.AreEqual(1, spec.LinearStage);
            Assert.AreEqual(0, spec.EffectiveDifficulty);
            Assert.IsNotNull(spec.Hero);
            Assert.IsNotNull(spec.Stage);
            Assert.IsTrue(spec.CanComputeHeroStats);
        }

        [Test]
        public void 런_영웅_스탯은_스테이지_번호_공식을_한_번만_반올림한다()
        {
            ChapterDatabase chapters = WorldMapTestSupport.ShippedDb();
            RunConfigRow config = RunTestKit.ShippedDb().Config;

            HeroStats first = BattleSpecResolver.ResolveRun(RunTestKit.SessionWith(3), chapters, config).ComputeHeroStats(4000, 50);
            HeroStats last = HeroStatCalculator.ComputeRun(4000, 50, chapters.GetHero("Paladin"), config, 25, true);

            Assert.AreEqual(2200, first.Hp);
            Assert.AreEqual(35, first.Power);
            Assert.AreEqual(15576, last.Hp);
            Assert.AreEqual(71, last.Power);
        }

        [Test]
        public void Resolve_분기는_프로필의_선택_스테이지_난이도를_무시하고_바꾸지도_않는다()
        {
            ChapterDatabase chapters = WorldMapTestSupport.ShippedDb();
            MetaProfile profile = new MetaProfile { SelectedStage = 7, SelectedDifficulty = 2 };

            BattleSpec spec = BattleSpecResolver.Resolve(EBattleMode.Run, profile, chapters, null, null, RunTestKit.SessionWith(3));

            Assert.IsTrue(spec.IsRun);
            Assert.AreEqual(1, spec.LinearStage, "SelectedStage 7 이 아니라 런의 스테이지");
            Assert.AreEqual(0, spec.EffectiveDifficulty);
            Assert.AreEqual(7, profile.SelectedStage);
            Assert.AreEqual(2, profile.SelectedDifficulty);
        }

        [Test]
        public void 런_스테이지가_인계되면_다음_판_사양이_그_스테이지를_가리킨다()
        {
            ChapterDatabase chapters = WorldMapTestSupport.ShippedDb();
            RunSession run = RunTestKit.SessionWith(3);
            run.AdvanceStage();

            BattleSpec spec = BattleSpecResolver.ResolveRun(run, chapters);

            Assert.AreEqual(2, spec.LinearStage);
        }

        [Test]
        public void 세션이_없거나_챕터_데이터가_없으면_진입을_중단하는_null이다()
        {
            ChapterDatabase chapters = WorldMapTestSupport.ShippedDb();

            Assert.IsNull(BattleSpecResolver.ResolveRun(null, chapters));
            Assert.IsNull(BattleSpecResolver.ResolveRun(RunTestKit.SessionWith(3), null));
            Assert.IsNull(BattleSpecResolver.Resolve(EBattleMode.Run, new MetaProfile(), chapters, null, null, null));
        }

        [Test]
        public void RS17_Run_세션을_넘겨도_챕터_모드_해석은_변하지_않는다()
        {
            ChapterDatabase chapters = WorldMapTestSupport.ShippedDb();
            MetaProfile profile = new MetaProfile { SelectedStage = 3, SelectedDifficulty = 0 };

            BattleSpec withRun = BattleSpecResolver.Resolve(EBattleMode.Chapter, profile, chapters, null, null, RunTestKit.SessionWith(3));
            BattleSpec without = BattleSpecResolver.Resolve(EBattleMode.Chapter, profile, chapters, null);

            Assert.IsFalse(withRun.IsRun);
            Assert.AreEqual(EBattleMode.Chapter, withRun.Mode);
            Assert.AreEqual(3, withRun.LinearStage);
            Assert.AreEqual(without.LinearStage, withRun.LinearStage);
            Assert.AreEqual(without.EffectiveDifficulty, withRun.EffectiveDifficulty);
        }
    }
}

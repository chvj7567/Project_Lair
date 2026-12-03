using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Lair.Character;
using Lair.Data;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Lair.Tests.EditMode
{
    //# 영웅 스킬 30종 공통·연계·정리 (hero-skill-sets.md). 수치는 전부 출하 JSON 에서 읽는다.
    public abstract class HeroSkillBehaviorTestBase
    {
        protected const float Step = 0.05f;
        protected static readonly object External = new object();

        private static HeroSkillDatabase _db;
        protected FakeCombatSkillContext Ctx;
        private readonly List<GameObject> _spawned = new List<GameObject>();

        protected static HeroSkillDatabase Db => _db ?? (_db = WorldMapTestSupport.ShippedHeroSkills());

        [SetUp]
        public void 컨텍스트를_새로_만든다()
        {
            ArcherFxLogGuard.Suppress();
            Ctx = new FakeCombatSkillContext();
        }

        [TearDown]
        public void 생성물을_정리한다()
        {
            foreach (GameObject go in _spawned)
            {
                if (go != null)
                {
                    Object.DestroyImmediate(go);
                }
            }
            _spawned.Clear();
            ArcherFxLogGuard.Restore();
        }

        protected GameObject NewObject()
        {
            GameObject go = new GameObject("test");
            _spawned.Add(go);
            return go;
        }

        protected static IEnumerable<EHeroSkill> AllSkills() => (EHeroSkill[])Enum.GetValues(typeof(EHeroSkill));

        protected static float P(EHeroSkill id, string key) => Db.GetSkill(id).Params.Get(key);

        protected static int PInt(EHeroSkill id, string key) => Db.GetSkill(id).Params.GetInt(key);

        protected static IHeroSkillRuntime Make(EHeroSkill id) => HeroSkillData.Create(Db.GetSkill(id)).CreateRuntime();

        //# 첫 대기(= 쿨다운)를 한 번에 넘겨 시전시킨다.
        protected IHeroSkillRuntime Cast(EHeroSkill id)
        {
            IHeroSkillRuntime runtime = Make(id);
            runtime.Tick(Ctx, P(id, "cooldown"));
            return runtime;
        }

        protected void Advance(float seconds, params IHeroSkillRuntime[] runtimes)
        {
            for (float t = 0f; t < seconds - 0.0001f; t += Step)
            {
                Ctx.StepLeap(Step);
                foreach (IHeroSkillRuntime runtime in runtimes)
                {
                    runtime.Tick(Ctx, Step);
                }
            }
        }

        protected HeroSkillZone ExternalZone(float x, float radius)
        {
            HeroSkillZone zone = new HeroSkillZone { Owner = External, Start = new Vector3(x, 0f, 0f), End = new Vector3(x, 0f, 0f), Radius = radius, Remain = 100f };
            Ctx.Board.Zones.Add(zone);
            return zone;
        }

        //# 30종 모두의 시전 조건을 한 번에 만족하는 배치 — 몬스터 4체 + 스킬별 선행물.
        protected void ArrangeMet(EHeroSkill id)
        {
            Ctx.Add(0.3f, 0f);
            Ctx.Add(1f, 0f);
            Ctx.Add(1.2f, 0.3f);
            FakeSkillTarget far = Ctx.Add(1.8f, 0f);
            if (id == EHeroSkill.ThreadRide)
            {
                Ctx.Board.ThreadMarks.Set(far, 100f);
            }
            if (id == EHeroSkill.LanternIgnition || id == EHeroSkill.ChainReaction)
            {
                ExternalZone(1f, 1f);
            }
        }
    }

    //# ===== 30종 공통 =====
    public class HeroSkillCommonRuleTests : HeroSkillBehaviorTestBase
    {
        [TestCaseSource(nameof(AllSkills))]
        public void 첫_시전은_쿨다운만큼_기다린다(EHeroSkill id)
        {
            ArrangeMet(id);
            IHeroSkillRuntime runtime = Make(id);
            int zonesBefore = Ctx.Board.Zones.Count;

            runtime.Tick(Ctx, P(id, "cooldown") - 0.01f);

            Assert.AreEqual(0, Ctx.Actions + Ctx.Damages.Count);
            Assert.AreEqual(zonesBefore, Ctx.Board.Zones.Count);
        }

        [TestCaseSource(nameof(AllSkills))]
        public void 조건_미충족이면_쿨다운을_쓰지_않고_조건이_맞는_즉시_시전한다(EHeroSkill id)
        {
            IHeroSkillRuntime runtime = Cast(id);
            Assert.IsFalse(Ctx.HasEffect, "몬스터·선행물이 없으면 미시전");

            ArrangeMet(id);
            int zonesBefore = Ctx.Board.Zones.Count;
            runtime.Tick(Ctx, 0.001f);
            //# 모든 쿨다운(4초 이상)보다 짧게 — 쿨다운이 소비됐다면 이 안에 아무 일도 없다.
            Advance(2.5f, runtime);

            Assert.IsTrue(Ctx.Actions > 0 || Ctx.Damages.Count > 0 || Ctx.Board.Zones.Count != zonesBefore);
        }

        [TestCaseSource(nameof(AllSkills))]
        public void 영웅이_행동_불가면_시전하지_않는다(EHeroSkill id)
        {
            ArrangeMet(id);
            int zonesBefore = Ctx.Board.Zones.Count;
            Ctx.IsHeroActive = false;

            Advance(P(id, "cooldown") + 1f, Make(id));

            Assert.AreEqual(0, Ctx.Actions + Ctx.Damages.Count);
            Assert.AreEqual(zonesBefore, Ctx.Board.Zones.Count);
        }

        [TestCaseSource(nameof(AllSkills))]
        public void 착지_대기_중에는_시전하지_않고_풀리면_바로_시전한다(EHeroSkill id)
        {
            ArrangeMet(id);
            int zonesBefore = Ctx.Board.Zones.Count;
            Ctx.Board.LandingPending = true;
            IHeroSkillRuntime runtime = Cast(id);
            Assert.AreEqual(0, Ctx.Actions + Ctx.Damages.Count);
            Assert.AreEqual(zonesBefore, Ctx.Board.Zones.Count);

            Ctx.Board.LandingPending = false;
            runtime.Tick(Ctx, 0.001f);
            Advance(2.5f, runtime);

            Assert.IsTrue(Ctx.Actions > 0 || Ctx.Damages.Count > 0 || Ctx.Board.Zones.Count != zonesBefore);
        }

        [TestCase(EHeroSkill.BellSmash, "range")]
        [TestCase(EHeroSkill.EarRinging, "radius")]
        [TestCase(EHeroSkill.GreatToll, "radius")]
        [TestCase(EHeroSkill.LanternEmber, "targetSearchRadius")]
        [TestCase(EHeroSkill.LanternTrail, "triggerRadius")]
        [TestCase(EHeroSkill.NeedleThrow, "targetSearchRadius")]
        [TestCase(EHeroSkill.KnotPull, "targetSearchRadius")]
        [TestCase(EHeroSkill.CoffinSweep, "range")]
        [TestCase(EHeroSkill.CoffinDrop, "targetSearchRadius")]
        [TestCase(EHeroSkill.CoffinBulwark, "radius")]
        [TestCase(EHeroSkill.CorrosiveFlask, "targetSearchRadius")]
        [TestCase(EHeroSkill.CoagulantFlask, "targetSearchRadius")]
        [TestCase(EHeroSkill.ShieldCharge, "dashLength")]
        [TestCase(EHeroSkill.ShieldStance, "range")]
        [TestCase(EHeroSkill.Riposte, "range")]
        [TestCase(EHeroSkill.PiercingLine, "lineLength")]
        [TestCase(EHeroSkill.StepBackShot, "triggerRadius")]
        [TestCase(EHeroSkill.ThousandPace, "targetSearchRadius")]
        [TestCase(EHeroSkill.ShadowCut, "blinkRange")]
        [TestCase(EHeroSkill.KnifeScatter, "radius")]
        [TestCase(EHeroSkill.FinishingStrike, "blinkRange")]
        [TestCase(EHeroSkill.RopeHook, "range")]
        [TestCase(EHeroSkill.Throw, "grabRadius")]
        [TestCase(EHeroSkill.Whirlwind, "radius")]
        [TestCase(EHeroSkill.StaffWave, "radius")]
        [TestCase(EHeroSkill.SealTalisman, "targetSearchRadius")]
        [TestCase(EHeroSkill.GreatRite, "radius")]
        public void 사거리_밖_몬스터만_있으면_시전하지_않는다(EHeroSkill id, string rangeKey)
        {
            float outside = P(id, rangeKey) + 0.5f;
            for (int i = 0; i < 4; ++i)
            {
                Ctx.Add(outside + i * 0.1f, 0f);
            }

            Cast(id);

            Assert.IsFalse(Ctx.HasEffect);
        }

        [TestCase(EHeroSkill.EarRinging)]
        [TestCase(EHeroSkill.CoffinBulwark)]
        [TestCase(EHeroSkill.KnifeScatter)]
        [TestCase(EHeroSkill.Whirlwind)]
        public void 발동_마릿수에_한_마리_모자라면_미시전이고_채우면_시전한다(EHeroSkill id)
        {
            int need = PInt(id, "triggerMonsterCount");
            for (int i = 0; i < need - 1; ++i)
            {
                Ctx.Add(1f, i * 0.1f);
            }
            IHeroSkillRuntime runtime = Cast(id);
            Assert.IsFalse(Ctx.HasEffect);

            Ctx.Add(1f, 0.5f);
            runtime.Tick(Ctx, 0.001f);
            Advance(2.5f, runtime);

            Assert.IsTrue(Ctx.HasEffect);
        }

        [TestCase(EHeroSkill.BellSmash, "damage")]
        [TestCase(EHeroSkill.EarRinging, "damage")]
        [TestCase(EHeroSkill.GreatToll, "damage")]
        [TestCase(EHeroSkill.LanternEmber, "damage", "damagePerTick")]
        [TestCase(EHeroSkill.LanternTrail, "damagePerTick")]
        [TestCase(EHeroSkill.LanternIgnition, "damage")]
        [TestCase(EHeroSkill.NeedleThrow, "damage")]
        [TestCase(EHeroSkill.ThreadRide, "damage")]
        [TestCase(EHeroSkill.KnotPull, "damage")]
        [TestCase(EHeroSkill.CoffinSweep, "damage")]
        [TestCase(EHeroSkill.CoffinDrop, "damage")]
        [TestCase(EHeroSkill.CoffinBulwark, "damage")]
        [TestCase(EHeroSkill.CorrosiveFlask, "damagePerTick")]
        [TestCase(EHeroSkill.ChainReaction, "damage")]
        [TestCase(EHeroSkill.ShieldCharge, "damage")]
        [TestCase(EHeroSkill.Riposte, "damage")]
        [TestCase(EHeroSkill.PiercingLine, "damage")]
        [TestCase(EHeroSkill.StepBackShot, "damage")]
        [TestCase(EHeroSkill.ThousandPace, "damage")]
        [TestCase(EHeroSkill.ShadowCut, "damage")]
        [TestCase(EHeroSkill.KnifeScatter, "damage")]
        [TestCase(EHeroSkill.FinishingStrike, "damage")]
        [TestCase(EHeroSkill.RopeHook, "damage")]
        [TestCase(EHeroSkill.Throw, "damage")]
        [TestCase(EHeroSkill.Whirlwind, "damage")]
        [TestCase(EHeroSkill.StaffWave, "damage")]
        [TestCase(EHeroSkill.SealTalisman, "damage")]
        [TestCase(EHeroSkill.GreatRite, "damage")]
        public void 피해량은_출하_데이터_값이다(EHeroSkill id, params string[] keys)
        {
            ArrangeMet(id);

            Advance(2.5f, Cast(id));

            Assert.IsNotEmpty(Ctx.Damages);
            CollectionAssert.AreEquivalent(keys.Select(k => PInt(id, k)).Distinct(), Ctx.Damages.Select(d => d.amount).Distinct());
        }

        [Test]
        public void 시전_뒤에는_쿨다운이_다시_차야_또_시전한다()
        {
            Ctx.Add(1f, 0f);
            IHeroSkillRuntime runtime = Cast(EHeroSkill.BellSmash);
            Assert.AreEqual(1, Ctx.Damages.Count);

            runtime.Tick(Ctx, P(EHeroSkill.BellSmash, "cooldown") - 0.01f);
            Assert.AreEqual(1, Ctx.Damages.Count);
            runtime.Tick(Ctx, 0.02f);

            Assert.AreEqual(2, Ctx.Damages.Count);
        }
    }

    //# ===== 정리 =====
    public class HeroSkillCleanupTests : HeroSkillBehaviorTestBase
    {
        [TestCaseSource(nameof(AllSkills))]
        public void 시전_전_해제는_예외가_없다(EHeroSkill id)
        {
            Assert.DoesNotThrow(() => Make(id).OnDeactivate());
        }

        [TestCaseSource(nameof(AllSkills))]
        public void 시전_도중_해제하면_영웅과_보드에_남는_것이_없다(EHeroSkill id)
        {
            ArrangeMet(id);
            IHeroSkillRuntime runtime = Cast(id);
            Advance(0.3f, runtime);

            runtime.OnDeactivate();

            Assert.IsFalse(Ctx.Board.LandingPending, "착지 대기");
            Assert.AreEqual(1f, Ctx.DamageTakenProduct, 0.0001f, "받는 피해 배율");
            Assert.IsFalse(Ctx.GuardActive, "방패");
            Assert.IsFalse(Ctx.SlowActive, "감속 지대");
            Assert.AreEqual(0, Ctx.Board.GuardStacks, "방패 중첩");
            Assert.IsFalse(Ctx.Board.Zones.Any(z => z.Owner != External), "자기 지대");
            Assert.IsFalse(Ctx.Board.Zones.Any(z => z.Held), "폭발 예고 고정");
        }

        [TestCase(EHeroSkill.LanternTrail)]
        [TestCase(EHeroSkill.CoffinDrop)]
        [TestCase(EHeroSkill.Throw)]
        public void 낙하_후퇴_던지기는_착지_전까지_착지_대기이고_착지하면_푼다(EHeroSkill id)
        {
            ArrangeMet(id);
            IHeroSkillRuntime runtime = Cast(id);
            Assert.IsTrue(Ctx.Board.LandingPending);

            Advance(1f, runtime);

            Assert.IsFalse(Ctx.Board.LandingPending);
        }

        [TestCaseSource(nameof(AllSkills))]
        public void 착지_대기는_세_이동_스킬만_건다(EHeroSkill id)
        {
            ArrangeMet(id);

            Cast(id);

            bool moves = id == EHeroSkill.LanternTrail || id == EHeroSkill.CoffinDrop || id == EHeroSkill.Throw;
            Assert.AreEqual(moves, Ctx.Board.LandingPending);
        }

        [TestCase(EHeroSkill.LanternTrail)]
        [TestCase(EHeroSkill.CoffinDrop)]
        [TestCase(EHeroSkill.Throw)]
        public void 시전하지_않은_이동_스킬의_해제는_남의_착지_대기를_풀지_않는다(EHeroSkill id)
        {
            IHeroSkillRuntime runtime = Make(id);
            runtime.Tick(Ctx, 0.001f);
            Ctx.Board.LandingPending = true;

            runtime.OnDeactivate();

            Assert.IsTrue(Ctx.Board.LandingPending);
        }

        [TestCase(EHeroSkill.EarRinging)]
        [TestCase(EHeroSkill.NeedleThrow)]
        public void 표식을_건_스킬을_해제하면_표식이_사라진다(EHeroSkill id)
        {
            ArrangeMet(id);
            IHeroSkillRuntime runtime = Cast(id);
            SkillMarks marks = id == EHeroSkill.EarRinging ? Ctx.Board.EarMarks : Ctx.Board.ThreadMarks;
            Assert.IsTrue(Ctx.Monsters.Any(marks.Has));

            runtime.OnDeactivate();

            Assert.IsFalse(Ctx.Monsters.Any(marks.Has));
        }

        private class RecordingRuntime : IHeroSkillRuntime
        {
            public int Deactivated;
            public void Tick(IHeroSkillContext ctx, float dt) { }
            public void OnDeactivate() => ++Deactivated;
        }

        private class RecordingData : HeroSkillData
        {
            public readonly RecordingRuntime Runtime = new RecordingRuntime();
            public RecordingData() : base("test") { }
            public override IHeroSkillRuntime CreateRuntime() => Runtime;
        }

        private static void Invoke(object target, string method)
        {
            MethodInfo info = target.GetType().GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(info, method);
            info.Invoke(target, null);
        }

        [TestCase("Shutdown")]
        [TestCase("Death")]
        [TestCase("OnDisable")]
        public void 러너는_전투_종료_영웅_사망_비활성화에_활성_스킬을_한_번_해제한다(string how)
        {
            GameObject go = NewObject();
            Health health = go.AddComponent<Health>();
            health.SetMax(100, true);
            go.AddComponent<LairCharacter>();
            HeroSkillRunner runner = go.AddComponent<HeroSkillRunner>();
            TestReflection.SetField(runner, "_health", health);
            TestReflection.SetField(runner, "_ctx", Ctx);
            RecordingData data = new RecordingData();
            runner.Bind(new[] { new HeroSkillPhase(0.85f, data) });
            health.TakeDamage(20);
            Invoke(runner, "Update");

            if (how == "Shutdown")
            {
                runner.Shutdown();
            }
            else if (how == "Death")
            {
                health.TakeDamage(100);
                Invoke(runner, "Update");
                Invoke(runner, "Update");
            }
            else
            {
                Invoke(runner, "OnDisable");
            }

            Assert.AreEqual(1, data.Runtime.Deactivated);
        }

        [Test]
        public void 풀에서_다시_나온_몬스터에는_표식이_넘어가지_않는다()
        {
            List<CharacterRegistry.Entry> saved = new List<CharacterRegistry.Entry>(CharacterRegistry.Monsters);
            CharacterRegistry.Monsters.Clear();
            try
            {
                Transform body = NewObject().transform;
                Health health = body.gameObject.AddComponent<Health>();
                health.SetMax(100, true);
                CharacterRegistry.RegisterMonster(body, health);
                GameObject hero = NewObject();
                hero.AddComponent<LairCharacter>();
                HeroSkillContext real = new HeroSkillContext(hero.transform);
                List<ISkillTarget> targets = new List<ISkillTarget>();
                real.CollectTargets(targets, false);
                ISkillTarget first = targets[0];
                real.Board.ThreadMarks.Set(first, 10f);
                real.CollectTargets(targets, false);
                Assert.IsTrue(real.Board.ThreadMarks.Has(targets[0]), "같은 개체는 다시 모아도 표식 유지");

                CharacterRegistry.UnregisterMonster(body);
                CharacterRegistry.RegisterMonster(body, health);
                real.CollectTargets(targets, false);

                Assert.IsFalse(real.Board.ThreadMarks.Has(targets[0]));
                Assert.IsFalse(first.IsAlive);
                real.Board.ThreadMarks.Tick(0.1f);
                Assert.IsFalse(real.Board.ThreadMarks.TryGetLatest(out ISkillTarget _));
            }
            finally
            {
                CharacterRegistry.Monsters.Clear();
                CharacterRegistry.Monsters.AddRange(saved);
            }
        }
    }

    //# ===== 선행물과 보상 =====
    public class HeroSkillPayoffTests : HeroSkillBehaviorTestBase
    {
        //# --- 표식 ---

        [Test]
        public void 대종_울림은_표식_대상에게_배수_피해와_기절을_주고_표식을_소모한다()
        {
            FakeSkillTarget a = Ctx.Add(1f, 0f);
            Ctx.Add(0f, 1f);
            Cast(EHeroSkill.EarRinging);
            FakeSkillTarget unmarked = Ctx.Add(-1f, 0f);
            Ctx.Damages.Clear();

            IHeroSkillRuntime toll = Cast(EHeroSkill.GreatToll);
            Assert.IsEmpty(Ctx.Damages, "예고 중에는 피해 없음");
            Advance(P(EHeroSkill.GreatToll, "chargeSec") + Step, toll);

            int damage = PInt(EHeroSkill.GreatToll, "damage");
            int boosted = Mathf.RoundToInt(P(EHeroSkill.GreatToll, "damage") * P(EHeroSkill.GreatToll, "markedMul"));
            CollectionAssert.AreEqual(new[] { boosted }, Ctx.DamagesOn(a));
            CollectionAssert.AreEqual(new[] { damage }, Ctx.DamagesOn(unmarked));
            Assert.AreEqual(2, Ctx.Stuns.Count);
            Assert.IsFalse(Ctx.Stuns.Any(s => s.target == unmarked));
            Assert.AreEqual(P(EHeroSkill.GreatToll, "stunSec"), Ctx.Stuns[0].seconds);
            Assert.IsFalse(Ctx.Board.EarMarks.Has(a));
        }

        [Test]
        public void 귀울림_재적중은_표식_시간을_갱신하고_표식은_영웅이_멈춰도_만료된다()
        {
            FakeSkillTarget a = Ctx.Add(1f, 0f);
            Ctx.Add(0f, 1f);
            IHeroSkillRuntime ring = Make(EHeroSkill.EarRinging);
            ring.Tick(Ctx, P(EHeroSkill.EarRinging, "cooldown") - 0.01f);
            //# 곧 만료될 표식 위에 다시 맞힌다.
            Ctx.Board.EarMarks.Set(a, 0.1f);
            ring.Tick(Ctx, 0.02f);
            Ctx.IsHeroActive = false;
            float mark = P(EHeroSkill.EarRinging, "markSec");

            Advance(mark - 0.5f, ring);
            Assert.IsTrue(Ctx.Board.EarMarks.Has(a));
            Advance(1f, ring);

            Assert.IsFalse(Ctx.Board.EarMarks.Has(a));
        }

        //# --- 실 ---

        [Test]
        public void 바늘은_가장_먼_몬스터에_실을_걸고_실_타기는_곁으로_이동해도_실을_유지한다()
        {
            Ctx.Add(1f, 0f);
            FakeSkillTarget far = Ctx.Add(5f, 0f);
            Cast(EHeroSkill.NeedleThrow);
            Assert.IsTrue(Ctx.Board.ThreadMarks.Has(far));
            Ctx.Damages.Clear();

            Cast(EHeroSkill.ThreadRide);

            Assert.AreEqual(1, Ctx.Teleports);
            Assert.AreEqual(P(EHeroSkill.ThreadRide, "arriveOffset"), SkillGeometry.PlanarDistance(Ctx.HeroPosition, far.Position), 0.001f);
            Assert.AreEqual(P(EHeroSkill.ThreadRide, "invulnerableSec"), Ctx.Invulnerable);
            CollectionAssert.AreEqual(new[] { PInt(EHeroSkill.ThreadRide, "damage") }, Ctx.DamagesOn(far));
            Assert.IsTrue(Ctx.Board.ThreadMarks.Has(far));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void 실_대상이_죽었거나_실이_만료되면_실_타기는_없다(bool dies)
        {
            FakeSkillTarget far = Ctx.Add(5f, 0f);
            IHeroSkillRuntime needle = Cast(EHeroSkill.NeedleThrow);
            if (dies)
            {
                far.Hp.ForceSetCurrent(0);
            }
            else
            {
                Ctx.IsHeroActive = false;
                Advance(P(EHeroSkill.NeedleThrow, "threadSec") + 0.2f, needle);
                Ctx.IsHeroActive = true;
            }

            Cast(EHeroSkill.ThreadRide);

            Assert.AreEqual(0, Ctx.Teleports);
        }

        [Test]
        public void 매듭_당기기는_실_대상_우선_최대_수만_예고_후_무게중심으로_당겨_한_번_친다()
        {
            List<FakeSkillTarget> near = new List<FakeSkillTarget> { Ctx.Add(1f, 0f), Ctx.Add(2f, 0f), Ctx.Add(0f, 3f), Ctx.Add(0f, 4f) };
            FakeSkillTarget marked = Ctx.Add(-5f, 0f);
            Ctx.Board.ThreadMarks.Set(marked, 100f);
            int max = PInt(EHeroSkill.KnotPull, "maxTargets");

            IHeroSkillRuntime knot = Cast(EHeroSkill.KnotPull);
            Assert.IsEmpty(Ctx.Damages);
            Advance(P(EHeroSkill.KnotPull, "warningSec") + P(EHeroSkill.KnotPull, "pullDurationSec") + 0.2f, knot);

            Assert.AreEqual(max, Ctx.Damages.Count);
            Assert.AreEqual(max, Ctx.Damages.Select(d => d.target).Distinct().Count());
            Assert.AreEqual(1, Ctx.DamagesOn(marked).Count);
            Assert.IsEmpty(Ctx.DamagesOn(near[3]), "가장 먼 비표식은 제외");
            Assert.AreEqual(0f, SkillGeometry.PlanarDistance(marked.Position, near[0].Position), 0.001f);
        }

        //# --- 지대 ---

        [Test]
        public void 웅덩이는_수명_동안_정해진_횟수만_틱하고_영웅이_멈춰도_흐른다()
        {
            FakeSkillTarget a = Ctx.Add(1f, 0f);
            IHeroSkillRuntime flask = Cast(EHeroSkill.CorrosiveFlask);
            Ctx.IsHeroActive = false;
            float duration = P(EHeroSkill.CorrosiveFlask, "durationSec");
            int ticks = Mathf.FloorToInt(duration / P(EHeroSkill.CorrosiveFlask, "tickIntervalSec") + 0.001f);

            Advance(duration + 1f, flask);

            Assert.AreEqual(ticks, Ctx.DamagesOn(a).Count);
            Assert.IsEmpty(Ctx.Board.Zones);
        }

        [Test]
        public void 불씨는_시전_때_위치에_착탄해_벗어난_대상은_맞지_않는다()
        {
            FakeSkillTarget a = Ctx.Add(3f, 0f);
            IHeroSkillRuntime ember = Cast(EHeroSkill.LanternEmber);
            a.Position = new Vector3(-3f, 0f, 0f);

            Advance(P(EHeroSkill.LanternEmber, "travelSec") + Step, ember);

            Assert.IsEmpty(Ctx.Damages);
            Assert.AreEqual(new Vector3(3f, 0f, 0f), Ctx.Board.Zones.Single().Start);
        }

        [TestCase(EHeroSkill.LanternIgnition)]
        [TestCase(EHeroSkill.ChainReaction)]
        public void 지대_폭발은_넓어진_범위까지_몬스터당_한_번만_치고_지대를_모두_지운다(EHeroSkill id)
        {
            float widthMul = P(id, "widthMul");
            ExternalZone(0f, 1f);
            ExternalZone(0.2f, 1f);
            FakeSkillTarget overlap = Ctx.Add(0.1f, 0f);
            FakeSkillTarget widened = Ctx.Add(-(widthMul - 0.05f), 0f);
            FakeSkillTarget outside = Ctx.Add(-(widthMul + 0.3f), 0f);

            IHeroSkillRuntime blast = Cast(id);
            Assert.IsTrue(Ctx.Board.Zones.All(z => z.Held));
            Assert.IsEmpty(Ctx.Damages);
            Advance(P(id, "warningSec") + Step, blast);

            CollectionAssert.AreEqual(new[] { PInt(id, "damage") }, Ctx.DamagesOn(overlap));
            Assert.AreEqual(1, Ctx.DamagesOn(widened).Count);
            Assert.IsEmpty(Ctx.DamagesOn(outside));
            Assert.IsEmpty(Ctx.Board.Zones);
        }

        [Test]
        public void 폭발_예고에_잡힌_지대는_수명이_끝나도_남는다()
        {
            HeroSkillZone zone = ExternalZone(0f, 1f);
            zone.Held = true;

            Ctx.Board.TickZones(External, Ctx, 200f);
            Assert.AreEqual(1, Ctx.Board.Zones.Count);
            zone.Held = false;
            Ctx.Board.TickZones(External, Ctx, 0.1f);

            Assert.IsEmpty(Ctx.Board.Zones);
        }

        [Test]
        public void 응고_시약_감속은_수명이_끝나면_풀린다()
        {
            Ctx.Add(1f, 0f);
            IHeroSkillRuntime slow = Cast(EHeroSkill.CoagulantFlask);
            Ctx.IsHeroActive = false;

            Advance(Step, slow);
            Assert.IsTrue(Ctx.SlowActive);
            Assert.AreEqual(P(EHeroSkill.CoagulantFlask, "monsterSpeedMul"), Ctx.SlowMul);
            Assert.IsEmpty(Ctx.Damages);
            Advance(P(EHeroSkill.CoagulantFlask, "durationSec") + 0.2f, slow);

            Assert.IsFalse(Ctx.SlowActive);
        }

        [Test]
        public void 연쇄_반응이_감속_웅덩이를_터뜨리면_감속이_풀린다()
        {
            Ctx.Add(1f, 0f);
            IHeroSkillRuntime slow = Cast(EHeroSkill.CoagulantFlask);
            Advance(Step, slow);
            IHeroSkillRuntime blast = Cast(EHeroSkill.ChainReaction);

            Advance(P(EHeroSkill.ChainReaction, "warningSec") + 0.1f, blast, slow);

            Assert.IsFalse(Ctx.SlowActive);
        }

        //# --- 방패 중첩 ---

        [Test]
        public void 방패_세우기는_정면_피격을_최대치까지_쌓고_끝나도_중첩을_남긴다()
        {
            Ctx.Add(1f, 0f);
            IHeroSkillRuntime stance = Cast(EHeroSkill.ShieldStance);
            Assert.AreEqual(P(EHeroSkill.ShieldStance, "damageTakenMul"), Ctx.GuardMul);
            int max = PInt(EHeroSkill.ShieldStance, "maxStack");

            Ctx.PendingGuardHits = 3;
            Advance(Step, stance);
            Assert.AreEqual(3, Ctx.Board.GuardStacks);
            Ctx.PendingGuardHits = max + 5;
            Advance(P(EHeroSkill.ShieldStance, "durationSec"), stance);

            Assert.IsFalse(Ctx.GuardActive);
            Assert.AreEqual(max, Ctx.Board.GuardStacks);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(8)]
        public void 환도_되갚기는_중첩만큼_강해지고_중첩을_비운다(int stacks)
        {
            FakeSkillTarget a = Ctx.Add(1f, 0f);
            Ctx.Board.GuardStacks = stacks;

            Cast(EHeroSkill.Riposte);

            int expected = PInt(EHeroSkill.Riposte, "damage") + PInt(EHeroSkill.Riposte, "damagePerStack") * stacks;
            CollectionAssert.AreEqual(new[] { expected }, Ctx.DamagesOn(a));
            Assert.AreEqual(0, Ctx.Board.GuardStacks);
        }

        [Test]
        public void Health_정면_방패는_정면_피격만_줄이고_횟수를_세며_Consume이_비운다()
        {
            Health health = NewObject().AddComponent<Health>();
            health.SetMax(1000, true);
            health.SetDirectionalGuard(Vector3.right, 0.5f);

            health.TakeDamageFrom(100, new Vector3(1f, 0f, 0f));
            health.TakeDamageFrom(100, new Vector3(1f, 0f, 0f));
            health.TakeDamageFrom(100, new Vector3(-1f, 0f, 0f));

            Assert.AreEqual(800, health.Current);
            Assert.AreEqual(2, health.ConsumeDirectionalGuardHits());
            Assert.AreEqual(0, health.ConsumeDirectionalGuardHits());
        }

        [Test]
        public void 석관_방벽은_버티는_동안만_받는_피해를_줄이고_끝에_폭발한다()
        {
            int need = PInt(EHeroSkill.CoffinBulwark, "triggerMonsterCount");
            for (int i = 0; i < need; ++i)
            {
                Ctx.Add(1f, i * 0.1f);
            }
            IHeroSkillRuntime bulwark = Cast(EHeroSkill.CoffinBulwark);
            Assert.AreEqual(P(EHeroSkill.CoffinBulwark, "damageTakenMul"), Ctx.DamageTakenProduct, 0.0001f);
            Assert.IsEmpty(Ctx.Damages);

            Advance(P(EHeroSkill.CoffinBulwark, "durationSec") + Step, bulwark);

            Assert.AreEqual(1f, Ctx.DamageTakenProduct, 0.0001f);
            Assert.AreEqual(need, Ctx.Damages.Count);
        }

        //# --- 처치 연쇄 ---

        [Test]
        public void 숨통_끊기는_처치할_때만_간격을_두고_최대_타수까지_잇는다()
        {
            for (int i = 0; i < 5; ++i)
            {
                Ctx.Add(1f + i * 0.5f, 0f, 1);
            }
            IHeroSkillRuntime finisher = Cast(EHeroSkill.FinishingStrike);
            float interval = P(EHeroSkill.FinishingStrike, "chainIntervalSec");

            finisher.Tick(Ctx, interval - 0.01f);
            Assert.AreEqual(1, Ctx.Damages.Count);
            Advance(1.5f, finisher);

            Assert.AreEqual(PInt(EHeroSkill.FinishingStrike, "maxChain"), Ctx.Damages.Count);
        }

        [Test]
        public void 숨통_끊기는_처치하지_못하면_한_타로_끝난다()
        {
            Ctx.Add(2f, 0f);
            FakeSkillTarget weakest = Ctx.Add(1f, 0f, 90000);

            Advance(1.5f, Cast(EHeroSkill.FinishingStrike));

            Assert.AreEqual(1, Ctx.Damages.Count);
            Assert.AreSame(weakest, Ctx.Damages[0].target);
        }

        //# --- 천도재 ---

        [TestCase(0, true)]
        [TestCase(2, true)]
        [TestCase(2, false)]
        [TestCase(9, true)]
        public void 천도재는_지운_디버프_수_상한까지_회복과_피해가_늘어난다(int debuffs, bool monsterNear)
        {
            if (monsterNear)
            {
                Ctx.Add(1f, 0f);
            }
            Ctx.TimedDebuffs = debuffs;

            Advance(P(EHeroSkill.GreatRite, "warningSec") + Step, Cast(EHeroSkill.GreatRite));

            int count = Mathf.Min(debuffs, PInt(EHeroSkill.GreatRite, "maxCount"));
            Assert.AreEqual(0, Ctx.TimedDebuffs);
            CollectionAssert.AreEqual(count > 0 ? new[] { P(EHeroSkill.GreatRite, "healPercentPerDebuff") * count } : new float[0], Ctx.Heals);
            int expected = PInt(EHeroSkill.GreatRite, "damage") + PInt(EHeroSkill.GreatRite, "damagePerDebuff") * count;
            CollectionAssert.AreEqual(monsterNear ? new[] { expected } : new int[0], Ctx.Damages.Select(d => d.amount));
        }

        //# --- 당김·던지기 ---

        [Test]
        public void 밧줄_낚기는_먼_대상만_정해진_거리까지_당긴다()
        {
            FakeSkillTarget near = Ctx.Add(1f, 0f);
            FakeSkillTarget far = Ctx.Add(4f, 0f);

            Advance(P(EHeroSkill.RopeHook, "pullDurationSec") + 0.1f, Cast(EHeroSkill.RopeHook));

            Assert.AreEqual(1f, near.Position.x, 0.001f);
            Assert.AreEqual(P(EHeroSkill.RopeHook, "pullToDistance"), far.Position.x, 0.001f);
        }

        [Test]
        public void 메치기는_최대_HP가_가장_큰_대상을_다른_무리로_던져_각각_한_번_친다()
        {
            FakeSkillTarget heavy = Ctx.Add(1f, 0f, 200000);
            Ctx.Add(-1f, 0f);
            FakeSkillTarget a = Ctx.Add(0f, 5f);
            FakeSkillTarget b = Ctx.Add(0.4f, 5f);

            IHeroSkillRuntime toss = Cast(EHeroSkill.Throw);
            Assert.AreSame(heavy, Ctx.Stuns.Single().target);
            Assert.AreEqual(P(EHeroSkill.Throw, "throwDurationSec"), Ctx.Stuns[0].seconds);
            Assert.IsEmpty(Ctx.Damages);
            Advance(P(EHeroSkill.Throw, "throwDurationSec") + 0.1f, toss);

            Assert.AreEqual(5f, heavy.Position.z, 0.5f);
            Assert.AreEqual(0f, heavy.Position.y, 0.001f);
            Assert.AreEqual(3, Ctx.Damages.Count);
            CollectionAssert.AreEquivalent(new ISkillTarget[] { heavy, a, b }, Ctx.Damages.Select(d => d.target));
        }

        //# 던질 대상(Transform 보유)과 무리를 두고 던지기를 공중까지 진행한다.
        private FakeSkillTarget ThrowMidAir(out IHeroSkillRuntime toss)
        {
            FakeSkillTarget heavy = new FakeSkillTarget(new Vector3(1f, 0f, 0f), 200000, NewObject().transform);
            Ctx.Monsters.Add(heavy);
            Ctx.Add(0f, 5f);
            toss = Cast(EHeroSkill.Throw);
            Advance(P(EHeroSkill.Throw, "throwDurationSec") * 0.5f, toss);
            Assert.Greater(heavy.Position.y, 0f, "전제: 공중");
            return heavy;
        }

        [Test]
        public void 던진_대상은_영웅이_멈춰도_내려오고_착지_피해는_풀린_뒤다()
        {
            FakeSkillTarget heavy = ThrowMidAir(out IHeroSkillRuntime toss);
            Ctx.IsHeroActive = false;

            Advance(1f, toss);
            Assert.AreEqual(0f, heavy.Position.y, 0.001f);
            Assert.IsEmpty(Ctx.Damages);
            Assert.IsTrue(Ctx.Board.LandingPending);
            Ctx.IsHeroActive = true;
            Advance(Step, toss);

            Assert.IsNotEmpty(Ctx.Damages);
            Assert.IsFalse(Ctx.Board.LandingPending);
        }

        [Test]
        public void 던지는_중_해제하면_대상은_바닥에_놓이고_착지_대기가_풀린다()
        {
            FakeSkillTarget heavy = ThrowMidAir(out IHeroSkillRuntime toss);

            toss.OnDeactivate();

            Assert.AreEqual(0f, heavy.Position.y, 0.001f);
            Assert.IsFalse(Ctx.Board.LandingPending);
        }

        [Test]
        public void 던지는_중_죽은_대상도_바닥_높이로_내려온다()
        {
            FakeSkillTarget heavy = ThrowMidAir(out IHeroSkillRuntime toss);
            heavy.Hp.ForceSetCurrent(0);

            Advance(Step, toss);

            Assert.AreEqual(0f, heavy.Position.y, 0.001f);
        }

        [Test]
        public void 회오리_망치는_당긴_뒤_예고하고_원형_한_번을_친다()
        {
            List<FakeSkillTarget> ring = new List<FakeSkillTarget> { Ctx.Add(3.5f, 0f), Ctx.Add(-3.5f, 0f), Ctx.Add(0f, 3.5f) };
            IHeroSkillRuntime wind = Cast(EHeroSkill.Whirlwind);
            float pull = P(EHeroSkill.Whirlwind, "pullDurationSec");

            Advance(pull + Step, wind);
            Assert.AreEqual(P(EHeroSkill.Whirlwind, "pullToDistance"), ring[0].Position.x, 0.001f);
            Assert.IsEmpty(Ctx.Damages);
            Advance(P(EHeroSkill.Whirlwind, "warningSec") + 0.1f, wind);

            Assert.AreEqual(3, Ctx.Damages.Count);
        }

        //# --- 대상 선정 ---

        [Test]
        public void 봉인_부적은_위협_점수가_가장_높은_대상을_치고_기절시킨다()
        {
            Ctx.Add(1f, 0f).Threat = 1f;
            FakeSkillTarget dangerous = Ctx.Add(5f, 0f);
            dangerous.Threat = 9f;

            Cast(EHeroSkill.SealTalisman);

            Assert.AreSame(dangerous, Ctx.Damages.Single().target);
            Assert.AreSame(dangerous, Ctx.Stuns.Single().target);
            Assert.AreEqual(P(EHeroSkill.SealTalisman, "stunSec"), Ctx.Stuns[0].seconds);
        }

        [Test]
        public void 그림자_습격은_HP_최저_대상의_뒤로_이동한다()
        {
            Ctx.Add(1f, 0f);
            FakeSkillTarget weak = Ctx.Add(4f, 0f, 50000);

            Cast(EHeroSkill.ShadowCut);

            Assert.AreSame(weak, Ctx.Damages.Single().target);
            Assert.AreEqual(4f + P(EHeroSkill.ShadowCut, "arriveOffset"), Ctx.HeroPosition.x, 0.001f);
        }

        [Test]
        public void 천_보_일시는_시전_때_방향을_고정해_선_위만_친다()
        {
            FakeSkillTarget far = Ctx.Add(8f, 0f);
            FakeSkillTarget inLine = Ctx.Add(2f, 0f);
            IHeroSkillRuntime shot = Cast(EHeroSkill.ThousandPace);
            far.Position = new Vector3(0f, 0f, 8f);

            Advance(P(EHeroSkill.ThousandPace, "aimSec") + Step, shot);

            Assert.AreSame(inLine, Ctx.Damages.Single().target);
        }
    }
}

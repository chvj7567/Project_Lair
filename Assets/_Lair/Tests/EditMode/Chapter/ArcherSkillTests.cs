using System.Collections.Generic;
using Lair.Character;
using Lair.Tests.Helpers;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Lair.Tests.EditMode
{
    //# 궁수 스킬 3종 런타임·SO 데이터 자체 스모크 (chapter-system §5.4). 본격 스위트는 test-engineer.
    public class ArcherSkillTests
    {

        //# FX 프리팹은 (d2) 소관 — 에셋 부재 LogError(키별 1회 정적 캐시)가 실행 순서에 따라 새지 않도록 테스트 동안 격리한다.
        [SetUp]
        public void 궁수_FX_로그_캐시를_격리한다()
        {
            ArcherFxLogGuard.Suppress();
        }

        [TearDown]
        public void 궁수_FX_로그_캐시를_원복한다()
        {
            ArcherFxLogGuard.Restore();
        }

        //# 호출 기록용 궁수 컨텍스트 더블.
        private class FakeArcherCtx : IArcherSkillContext
        {
            public Vector3 HeroPosition { get; set; } = Vector3.zero;
            public Vector3 Centroid = new Vector3(4f, 0f, 0f);
            public bool HasDensePoint = true;
            public Vector3 DensePoint = new Vector3(3f, 0f, 1f);
            public int NearbyCount;
            public int LineHits;
            public Vector3 LastLineDir;
            public int VolleyTicks;
            public int RingHits;
            public bool Leaped;
            public Vector3 LeapDestination;
            public float LeapDuration;

            public int DamageMonstersInRing(float innerRadius, float outerRadius, int amount, float knockbackStrength) { RingHits++; return 0; }
            public int DamageMonstersInCone(Vector3 direction, float length, float halfAngleDeg, int amount, float knockbackStrength) { return 0; }
            public int DamageMonstersInSpheres(IReadOnlyList<Vector3> sphereCenters, float sphereRadius, int amount, float knockbackStrength) { VolleyTicks++; return 0; }
            public Vector3 MonsterCentroid(float radius) { return Centroid; }
            public int DamageMonstersInLine(Vector3 direction, float length, float halfWidth, int amount, float knockbackStrength) { LineHits++; LastLineDir = direction; return 0; }
            public bool TryFindMonsterDensePoint(float searchRadius, float clusterRadius, out Vector3 point) { point = DensePoint; return HasDensePoint; }
            public int CountMonstersInRadius(float radius) { return NearbyCount; }
            public Vector3 ClampToArena(Vector3 position) { return KiteBehavior.ClampToRadius(position, 7f); }
            public void BeginLeap(Vector3 destination, float duration) { Leaped = true; LeapDestination = destination; LeapDuration = duration; }
        }

        [Test]
        public void 관통_사격은_첫_쿨다운_뒤_무게중심_방향_직선으로_발동하고_몬스터가_없으면_보류한다()
        {
            PiercingShotSkillData data = HeroSkillTestKit.Make<PiercingShotSkillData>();
            IHeroSkillRuntime runtime = data.CreateRuntime();
            FakeArcherCtx ctx = new FakeArcherCtx();

            runtime.Tick(ctx, 1f);
            Assert.AreEqual(0, ctx.LineHits, "활성 직후 즉발 방지(쿨다운 4초)");

            ctx.Centroid = Vector3.zero;   //# 몬스터 없음 → 방향 없음
            runtime.Tick(ctx, 4f);
            Assert.AreEqual(0, ctx.LineHits, "몬스터 없으면 보류");

            ctx.Centroid = new Vector3(4f, 0f, 0f);
            runtime.Tick(ctx, 0.1f);
            Assert.AreEqual(1, ctx.LineHits);
            Assert.AreEqual(1f, ctx.LastLineDir.x, 0.001f);

            runtime.Tick(ctx, 1f);
            Assert.AreEqual(1, ctx.LineHits, "발동 후 쿨다운 4초");
        }

        [Test]
        public void 화살_소나기는_발동_즉시_첫_타격하고_이후_간격마다_총_3타를_친다()
        {
            ArrowVolleySkillData data = HeroSkillTestKit.Make<ArrowVolleySkillData>();
            IHeroSkillRuntime runtime = data.CreateRuntime();
            FakeArcherCtx ctx = new FakeArcherCtx();

            runtime.Tick(ctx, 8f);   //# 첫 쿨다운 8초 경과 → 발동 + 1타
            Assert.AreEqual(1, ctx.VolleyTicks);

            runtime.Tick(ctx, 0.5f);
            Assert.AreEqual(2, ctx.VolleyTicks);
            runtime.Tick(ctx, 0.5f);
            Assert.AreEqual(3, ctx.VolleyTicks);
            runtime.Tick(ctx, 0.5f);
            Assert.AreEqual(3, ctx.VolleyTicks, "3타 뒤엔 쿨다운(8초) 동안 추가 타격 없음");
        }

        [Test]
        public void 회피_도약은_몬스터가_3마리_이상일_때만_위협_반대로_도약하고_목적지는_아레나_안으로_클램프된다()
        {
            EvadeSkillData data = HeroSkillTestKit.Make<EvadeSkillData>();
            IHeroSkillRuntime runtime = data.CreateRuntime();
            FakeArcherCtx ctx = new FakeArcherCtx { HeroPosition = new Vector3(4f, 0f, 0f), Centroid = new Vector3(3f, 0f, 0f), NearbyCount = 2 };

            runtime.Tick(ctx, 10f);
            Assert.IsFalse(ctx.Leaped, "2마리는 트리거 미달");

            ctx.NearbyCount = 3;
            runtime.Tick(ctx, 0.25f);
            Assert.IsTrue(ctx.Leaped);
            Assert.AreEqual(1, ctx.RingHits, "출발 지점 폭발 1회");
            Assert.AreEqual(0.25f, ctx.LeapDuration, 0.0001f);
            //# 위협은 -X 쪽(4,0,0) → 도약은 +X, 5+4.5=9.5 → 소프트 반경 7 로 클램프(E-9).
            Assert.AreEqual(7f, ctx.LeapDestination.x, 0.001f);
        }

        [Test]
        public void 궁수_스킬은_궁수_컨텍스트가_아니면_발동하지_않는다()
        {
            PiercingShotSkillData data = HeroSkillTestKit.Make<PiercingShotSkillData>();
            IHeroSkillRuntime runtime = data.CreateRuntime();

            UnityEngine.TestTools.LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("IArcherSkillContext"));
            Assert.DoesNotThrow(() => runtime.Tick(new PlainCtx(), 10f));
        }

        private class PlainCtx : IHeroSkillContext
        {
            public Vector3 HeroPosition => Vector3.zero;
            public int DamageMonstersInRing(float innerRadius, float outerRadius, int amount, float knockbackStrength) { return 0; }
            public int DamageMonstersInCone(Vector3 direction, float length, float halfAngleDeg, int amount, float knockbackStrength) { return 0; }
            public int DamageMonstersInSpheres(IReadOnlyList<Vector3> sphereCenters, float sphereRadius, int amount, float knockbackStrength) { return 0; }
            public Vector3 MonsterCentroid(float radius) { return Vector3.zero; }
        }

        [Test]
        public void 실제_묘등지기_스킬_구간은_85_65_45_순서로_불씨_발자국_인도등을_가리킨다()
        {
            List<HeroSkillPhase> phases = WorldMapTestSupport.ShippedSkillPhases("Archer");

            Assert.AreEqual(3, phases.Count);
            Assert.AreEqual(0.85f, phases[0].HpFraction, 0.0001f);
            Assert.IsInstanceOf<LanternEmberSkillData>(phases[0].Skill);
            Assert.AreEqual(0.65f, phases[1].HpFraction, 0.0001f);
            Assert.IsInstanceOf<LanternTrailSkillData>(phases[1].Skill);
            Assert.AreEqual(0.45f, phases[2].HpFraction, 0.0001f);
            Assert.IsInstanceOf<GuidingLanternsSkillData>(phases[2].Skill);
        }

        [Test]
        public void 실제_스킬의_수치는_기획서_5_4_표와_같다()
        {
            PiercingShotSkillData pierce = WorldMapTestSupport.ShippedSkill<PiercingShotSkillData>();
            ArrowVolleySkillData volley = WorldMapTestSupport.ShippedSkill<ArrowVolleySkillData>();
            EvadeSkillData evade = WorldMapTestSupport.ShippedSkill<EvadeSkillData>();

            Assert.AreEqual(70, pierce.Damage);
            Assert.AreEqual(9f, pierce.LineLength, 0.0001f);
            Assert.AreEqual(0.6f, pierce.LineHalfWidth, 0.0001f);
            Assert.AreEqual("관통 사격", pierce.DisplayName);
            Assert.AreEqual(40, volley.DamagePerTick);
            Assert.AreEqual(3, volley.TickCount);
            Assert.AreEqual(2.8f, volley.Radius, 0.0001f);
            Assert.AreEqual("화살 소나기", volley.DisplayName);
            Assert.AreEqual(4.5f, evade.LeapDistance, 0.0001f);
            Assert.AreEqual(3, evade.TriggerMonsterCount);
            Assert.AreEqual("회피 도약", evade.DisplayName);
        }
    }

    public class LanternkeeperSkillTests : ChapterStaticStateTestBase
    {
        private readonly List<GameObject> _objects = new List<GameObject>();
        private readonly List<CharacterRegistry.Entry> _previousMonsters = new List<CharacterRegistry.Entry>();

        [SetUp]
        public void 테스트_전장을_격리한다()
        {
            _previousMonsters.AddRange(CharacterRegistry.Monsters);
            CharacterRegistry.Monsters.Clear();
            ArcherFxLogGuard.Suppress();
        }

        [TearDown]
        public void 테스트_전장을_정리한다()
        {
            CharacterRegistry.Monsters.Clear();
            CharacterRegistry.Monsters.AddRange(_previousMonsters);
            _previousMonsters.Clear();
            foreach (GameObject go in _objects)
            {
                Object.DestroyImmediate(go);
            }
            _objects.Clear();
            ArcherFxLogGuard.Restore();
        }

        [Test]
        public void 불씨는_원래_표적만_직격하고_고정된_착점의_살아있는_몬스터를_두번_태운다()
        {
            HeroSkillContext context = new HeroSkillContext(좌표(Vector3.zero));
            FakeHealth first = 몬스터(new Vector3(2f, 0f, 0f), out _);
            FakeHealth nearby = 몬스터(new Vector3(2.8f, 8f, 0f), out _);
            FakeHealth outside = 몬스터(new Vector3(3.2f, 0f, 0f), out _);
            IHeroSkillRuntime runtime = WorldMapTestSupport.ShippedSkill<LanternEmberSkillData>().CreateRuntime();

            runtime.Tick(context, 4f);
            runtime.Tick(context, 0.24f);
            Assert.AreEqual(100, first.Current, "비행 중에는 피해가 없다");
            runtime.Tick(context, 0.02f);
            Assert.AreEqual(55, first.Current);
            Assert.AreEqual(100, nearby.Current, "주변은 직격 대신 틱 피해만 받는다");
            runtime.Tick(context, 0.5f);
            runtime.Tick(context, 0.5f);
            runtime.Tick(context, 0.5f);

            Assert.AreEqual(35, first.Current);
            Assert.AreEqual(80, nearby.Current, "교전 지대 진입 전과 높이가 다른 몬스터도 XZ 범위에 맞는다");
            Assert.AreEqual(100, outside.Current);
        }

        [Test]
        public void 불씨_표적이_떠나도_땅_피해는_시전할_때_잡은_위치에_남는다()
        {
            HeroSkillContext context = new HeroSkillContext(좌표(Vector3.zero));
            FakeHealth first = 몬스터(new Vector3(2f, 0f, 0f), out Transform firstTransform);
            FakeHealth nearby = 몬스터(new Vector3(2.8f, 0f, 0f), out _);
            IHeroSkillRuntime runtime = WorldMapTestSupport.ShippedSkill<LanternEmberSkillData>().CreateRuntime();

            runtime.Tick(context, 4f);
            firstTransform.position = new Vector3(7f, 0f, 0f);
            runtime.Tick(context, 0.25f);
            runtime.Tick(context, 1f);

            Assert.AreEqual(100, first.Current);
            Assert.AreEqual(80, nearby.Current);
        }

        [Test]
        public void 발자국은_경계로_줄어든_실제_후퇴_경로에_도착_뒤_세번_피해를_준다()
        {
            TrailContext context = new TrailContext
            {
                ArenaRadius = 7f,
                HeroPosition = new Vector3(6f, 0f, 0f),
                Target = new Target(new Vector3(5f, 0f, 0f)),
            };
            IHeroSkillRuntime runtime = WorldMapTestSupport.ShippedSkill<LanternTrailSkillData>().CreateRuntime();

            runtime.Tick(context, 8f);
            Assert.AreEqual(1, context.Leaps.Count);
            Assert.AreEqual(new Vector3(7f, 0f, 0f), context.Leaps[0].Destination);
            Assert.AreEqual(0.25f, context.Leaps[0].Duration, 1e-5f);
            context.IsHeroLeaping = true;
            runtime.Tick(context, 0.25f);
            Assert.IsEmpty(context.Pulses);
            context.HeroPosition = new Vector3(6.8f, 0f, 0f);
            context.IsHeroLeaping = false;
            runtime.Tick(context, 0.01f);
            runtime.Tick(context, 0.49f);
            Assert.IsEmpty(context.Pulses);
            runtime.Tick(context, 0.02f);
            runtime.Tick(context, 1.01f);
            Assert.AreEqual(3, context.Pulses.Count);
            foreach ((Vector3 start, Vector3 end, float radius, int damage) in context.Pulses)
            {
                Assert.AreEqual(new Vector3(6f, 0f, 0f), start);
                Assert.AreEqual(new Vector3(6.8f, 0f, 0f), end);
                Assert.AreEqual(0.65f, radius, 1e-5f);
                Assert.AreEqual(20, damage);
            }
        }

        [Test]
        public void 인도등은_고정된_예고선_안과_선의_끝만_경고_뒤_한번_맞힌다()
        {
            Transform hero = 좌표(Vector3.zero);
            HeroSkillContext context = new HeroSkillContext(hero);
            FakeHealth first = 몬스터(Vector3.right, out Transform firstTransform);
            FakeHealth onLine = 몬스터(new Vector3(3f, 7f, 0.5f), out _);
            FakeHealth atEnd = 몬스터(new Vector3(7.1f, 0f, 0f), out _);
            FakeHealth side = 몬스터(new Vector3(3f, 0f, 0.7f), out _);
            IHeroSkillRuntime runtime = WorldMapTestSupport.ShippedSkill<GuidingLanternsSkillData>().CreateRuntime();

            runtime.Tick(context, 10f);
            hero.position = Vector3.left;
            firstTransform.position = Vector3.forward;
            runtime.Tick(context, 0.69f);
            Assert.AreEqual(100, onLine.Current);
            runtime.Tick(context, 0.02f);
            runtime.Tick(context, 1f);

            Assert.AreEqual(20, onLine.Current);
            Assert.AreEqual(20, atEnd.Current);
            Assert.AreEqual(100, side.Current);
            Assert.AreEqual(100, first.Current);
        }

        private Transform 좌표(Vector3 position)
        {
            GameObject go = new GameObject("LanternSkillTest");
            _objects.Add(go);
            go.transform.position = position;
            return go.transform;
        }

        private FakeHealth 몬스터(Vector3 position, out Transform transform)
        {
            transform = 좌표(position);
            FakeHealth health = new FakeHealth();
            CharacterRegistry.RegisterMonster(transform, health);
            return health;
        }

        private sealed class Target : ISkillTarget
        {
            public Target(Vector3 position)
            {
                Position = position;
            }

            public Transform Transform => null;
            public Vector3 Position { get; }
            public IHealth Health { get; } = new FakeHealth();
            public bool IsAlive => Health.IsAlive;
        }

        private sealed class TrailContext : RecordingArcherContext, ILanternkeeperSkillContext
        {
            public bool IsHeroActive => true;
            public bool IsHeroLeaping { get; set; }
            public Target Target { get; set; }
            public readonly List<(Vector3 start, Vector3 end, float radius, int damage)> Pulses = new();

            public bool TryFindNearestLanternTarget(float radius, out ISkillTarget target)
            {
                target = Target;
                return (HeroPosition - Target.Position).sqrMagnitude <= radius * radius;
            }

            public bool DamageMonster(IHealth target, int amount) => false;

            public int DamageMonstersInCapsule(Vector3 start, Vector3 end, float radius, int amount)
            {
                Pulses.Add((start, end, radius, amount));
                return 0;
            }
        }
    }
}

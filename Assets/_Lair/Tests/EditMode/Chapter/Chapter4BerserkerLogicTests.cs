using System.Collections.Generic;
using Lair.Character;
using Lair.Data;
using Lair.Tests.Helpers;
using NUnit.Framework;
using UnityEngine;

namespace Lair.Tests.EditMode
{
    //# 광전사(챕터 4) 순수 로직 검증 - 군집 점수·목표 선정, 돌진 상태기계, 범위 베기 타격, 스킬 3종 (chapter-4 §3.3·§4·§9.1).
    //# 월드 의존(공포 FleeMode 우선, 봉인 종족 제외, 전장 이탈)은 AutoCombatAI/레지스트리 영역이라 PlayMode(G8)에서 확인한다.
    public class Chapter4BerserkerLogicTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();

        [SetUp]
        public void FX_로그를_격리한다()
        {
            ArcherFxLogGuard.Suppress();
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

        //# ===== 설정 변환 =====

        //# 기획서 §2.1 Berserker 값.
        private static ChargeSettings Shipped()
        {
            return new ChargeSettings(10f, 2.2f, 2, 1f, 0.4f, 7f);
        }

        [Test]
        public void ChargeSettings_From은_row의_6개_필드를_그대로_옮긴다()
        {
            HeroArchetype_ChargeRow row = new HeroArchetype_ChargeRow
            {
                heroId = "Berserker", huntRadius = 1f, clusterRadius = 2f, retargetCountMargin = 3, retargetIntervalSec = 4f, minDwellSec = 5f, arenaSoftRadius = 6f,
            };

            ChargeSettings s = ChargeSettings.From(row);

            Assert.AreEqual(1f, s.HuntRadius);
            Assert.AreEqual(2f, s.ClusterRadius);
            Assert.AreEqual(3, s.RetargetCountMargin);
            Assert.AreEqual(4f, s.RetargetIntervalSec);
            Assert.AreEqual(5f, s.MinDwellSec);
            Assert.AreEqual(6f, s.ArenaSoftRadius);
        }

        [Test]
        public void 실제_JSON의_돌진_베기_설정이_설정_구조체로_변환된다()
        {
            ChapterDatabase db = WorldMapTestSupport.FullDb();

            ChargeSettings charge = ChargeSettings.From(db.GetCharge("Berserker"));
            CleaveSettings cleave = CleaveSettings.From(db.GetCleave("Berserker"));

            Assert.AreEqual(10f, charge.HuntRadius, 0.0001f);
            Assert.AreEqual(2.2f, charge.ClusterRadius, 0.0001f);
            Assert.AreEqual(2, charge.RetargetCountMargin);
            Assert.AreEqual(0.4f, charge.MinDwellSec, 0.0001f);
            Assert.AreEqual(7f, charge.ArenaSoftRadius, 0.0001f);
            Assert.AreEqual(2.2f, cleave.Radius, 0.0001f);
            Assert.AreEqual(4, cleave.MaxTargets);
            Assert.AreEqual(0.5f, cleave.SecondaryMul, 0.0001f);
        }

        //# ===== 군집 점수 / 목표 선정 =====

        private ClusterCandidate Cand(float x, float z)
        {
            GameObject go = new GameObject("candidate");
            _spawned.Add(go);
            go.transform.position = new Vector3(x, 0f, z);
            return new ClusterCandidate { Transform = go.transform, Health = new FakeHealth(), Position = go.transform.position };
        }

        [Test]
        public void clusterScore는_반경_안_후보_수이며_자신을_포함하고_반경_밖은_세지_않는다()
        {
            List<ClusterCandidate> list = new List<ClusterCandidate> { Cand(0f, 5f), Cand(1f, 5f), Cand(1.5f, 5f), Cand(-5f, 0f) };

            Assert.AreEqual(3, ChargeBehavior.ClusterScore(list, 0, 2.2f));
            Assert.AreEqual(3, ChargeBehavior.ClusterScore(list, 1, 2.2f));
            Assert.AreEqual(1, ChargeBehavior.ClusterScore(list, 3, 2.2f), "혼자면 자신만");
        }

        [Test]
        public void 군집_수가_많은_쪽이_가까운_외톨이보다_우선한다()
        {
            ChargeBehavior charge = new ChargeBehavior(Shipped());
            List<ClusterCandidate> list = new List<ClusterCandidate> { Cand(1f, 0f), Cand(0f, 8f), Cand(1f, 8f), Cand(0.5f, 9f) };

            int picked = charge.SelectTarget(list, Vector3.zero, null);

            Assert.AreEqual(1, picked, "군집 3마리 중 영웅에 가장 가까운 (0,8)");
        }

        [Test]
        public void 군집_수가_같으면_영웅에_가까운_군집을_고른다()
        {
            ChargeBehavior charge = new ChargeBehavior(Shipped());
            List<ClusterCandidate> list = new List<ClusterCandidate> { Cand(-6f, 0f), Cand(-6f, 1f), Cand(3f, 0f), Cand(3f, 1f) };

            int picked = charge.SelectTarget(list, Vector3.zero, null);

            Assert.AreEqual(2, picked, "(3,0) 군집이 더 가깝고 그 안에서도 (3,0)이 가장 가깝다");
        }

        [Test]
        public void 후보가_없으면_목표는_없다()
        {
            ChargeBehavior charge = new ChargeBehavior(Shipped());

            Assert.AreEqual(-1, charge.SelectTarget(new List<ClusterCandidate>(), Vector3.zero, null));
            Assert.AreEqual(-1, charge.SelectTarget(null, Vector3.zero, null));
        }

        [Test]
        public void 현재_목표는_군집_수가_margin_2_이상_앞설_때만_교체된다()
        {
            ChargeBehavior charge = new ChargeBehavior(Shipped());
            ClusterCandidate lone = Cand(0f, 1f);
            ClusterCandidate pairA = Cand(0f, 8f);
            ClusterCandidate pairB = Cand(1f, 8f);
            List<ClusterCandidate> pair = new List<ClusterCandidate> { lone, pairA, pairB };

            Assert.AreEqual(0, charge.SelectTarget(pair, Vector3.zero, lone.Transform), "2 < 1 + 2 라 유지");

            ClusterCandidate tripleC = Cand(0.5f, 9f);
            List<ClusterCandidate> triple = new List<ClusterCandidate> { lone, pairA, pairB, tripleC };

            Assert.AreEqual(1, charge.SelectTarget(triple, Vector3.zero, lone.Transform), "3 >= 1 + 2 라 교체");
        }

        [Test]
        public void 현재_목표가_후보에_없으면_최고_점수로_즉시_선택한다()
        {
            ChargeBehavior charge = new ChargeBehavior(Shipped());
            GameObject gone = new GameObject("gone");
            _spawned.Add(gone);
            List<ClusterCandidate> list = new List<ClusterCandidate> { Cand(0f, 1f), Cand(5f, 5f), Cand(5.5f, 5f) };

            Assert.AreEqual(1, charge.SelectTarget(list, Vector3.zero, gone.transform));
        }

        //# ===== 재평가 주기 =====

        [Test]
        public void 재평가는_주기마다이고_목표가_무효면_즉시이며_갈고리_직후에는_유효_목표_교체를_막는다()
        {
            ChargeBehavior charge = new ChargeBehavior(Shipped());

            Assert.IsTrue(charge.ShouldReevaluate(0f, false), "첫 호출");
            Assert.IsFalse(charge.ShouldReevaluate(0.5f, false), "주기 1초 미만");
            Assert.IsTrue(charge.ShouldReevaluate(0.5f, true), "목표 무효는 즉시");
            Assert.IsTrue(charge.ShouldReevaluate(2.0f, false));

            charge.SuspendRetarget(3f, 0.6f);
            Assert.IsFalse(charge.ShouldReevaluate(3.2f, false), "차단 중");
            Assert.IsFalse(charge.ShouldReevaluate(3.5f, false), "차단 중 - 0.6초");
            Assert.IsTrue(charge.ShouldReevaluate(3.7f, false), "차단 해제");
        }

        //# ===== 돌진 상태기계 =====

        private static ChargeInput Frame(float dist, bool changed = false)
        {
            return new ChargeInput { HasTarget = true, TargetChanged = changed, TargetDist = dist, Range = 1.8f, EngageBuffer = 0.5f };
        }

        [Test]
        public void 목표가_없으면_Seek이고_멀면_Move_사거리_안이면_Engage다()
        {
            ChargeBehavior charge = new ChargeBehavior(Shipped());
            Assert.AreEqual(EChargeState.Seek, charge.State);

            charge.Update(0f, new ChargeInput { HasTarget = false });
            Assert.AreEqual(EChargeState.Seek, charge.State);

            charge.Update(0f, Frame(5f, true));
            Assert.AreEqual(EChargeState.Move, charge.State);
            charge.Update(1f, Frame(1.5f));
            Assert.AreEqual(EChargeState.Engage, charge.State);
        }

        [Test]
        public void Seek에서_사거리_안_목표를_만나면_최소_유지_시간_없이_바로_Engage다()
        {
            ChargeBehavior charge = new ChargeBehavior(Shipped());

            charge.Update(0f, Frame(1f));

            Assert.AreEqual(EChargeState.Engage, charge.State);
        }

        [Test]
        public void Move에서_Engage_전이는_minDwellSec_0_4초가_지나야_하고_새_목표는_면제다()
        {
            ChargeBehavior charge = new ChargeBehavior(Shipped());
            charge.Update(0f, Frame(5f, true));

            charge.Update(0.1f, Frame(1.5f));
            Assert.AreEqual(EChargeState.Move, charge.State, "0.1초 - 진동 방지");
            charge.Update(0.5f, Frame(1.5f));
            Assert.AreEqual(EChargeState.Engage, charge.State, "0.5초 경과");
        }

        [Test]
        public void Engage는_사거리_플러스_버퍼_0_5를_넘고_유지_시간이_지나야_Move로_돌아간다()
        {
            ChargeBehavior charge = new ChargeBehavior(Shipped());
            charge.Update(0f, Frame(1f));

            charge.Update(0.1f, Frame(3f));
            Assert.AreEqual(EChargeState.Engage, charge.State, "유지 시간 미경과");
            charge.Update(1f, Frame(2.2f));
            Assert.AreEqual(EChargeState.Engage, charge.State, "버퍼(2.3) 안");
            charge.Update(1.1f, Frame(2.4f));
            Assert.AreEqual(EChargeState.Move, charge.State, "버퍼 밖 + 유지 시간 경과");
        }

        [Test]
        public void 새_목표는_유지_시간을_무시하고_Engage에서_바로_Move가_된다()
        {
            ChargeBehavior charge = new ChargeBehavior(Shipped());
            charge.Update(0f, Frame(1f));

            charge.Update(0.1f, Frame(5f, true));

            Assert.AreEqual(EChargeState.Move, charge.State);
        }

        [Test]
        public void 목표를_잃으면_Seek이고_Reset은_상태를_초기화한다()
        {
            ChargeBehavior charge = new ChargeBehavior(Shipped());
            charge.Update(0f, Frame(1f));

            charge.Update(0.1f, new ChargeInput { HasTarget = false });
            Assert.AreEqual(EChargeState.Seek, charge.State);

            charge.Update(0.2f, Frame(1f));
            charge.Reset();
            Assert.AreEqual(EChargeState.Seek, charge.State);
            Assert.IsTrue(charge.ShouldReevaluate(0f, false), "Reset 후 평가 타이머도 초기화");
        }

        [Test]
        public void 목적지는_arenaSoftRadius_안으로_클램프된다()
        {
            Vector3 clamped = KiteBehavior.ClampToRadius(new Vector3(20f, 0f, 0f), Shipped().ArenaSoftRadius);

            Assert.AreEqual(7f, new Vector3(clamped.x, 0f, clamped.z).magnitude, 0.001f);
        }

        [Test]
        public void 돌진은_이동_클램프까지_반영해_안_닿는_위쪽_목표면_목표까지_나간다()
        {
            //# 씬과 같은 전장 — 중심 z -2, 클램프 10 x 5 (위쪽 경계 z 3).
            GameObject zoneGo = new GameObject("test");
            _spawned.Add(zoneGo);
            zoneGo.transform.position = new Vector3(0f, 0f, -2f);
            Lair.Battle.BattleZone zone = zoneGo.AddComponent<Lair.Battle.BattleZone>();
            TestReflection.SetField(zone, "_clampHalfExtentX", 10f);
            TestReflection.SetField(zone, "_clampHalfExtentZ", 5f);

            GameObject hero = new GameObject("test");
            _spawned.Add(hero);
            AutoCombatAI ai = hero.AddComponent<AutoCombatAI>();
            SimpleMover mover = hero.GetComponent<SimpleMover>();
            MeleeAttacker attacker = hero.GetComponent<MeleeAttacker>();
            mover.BindClampZone(zone);
            attacker.Configure(1.8f, 1f, 1);
            TestReflection.SetField(ai, "_mover", mover);
            TestReflection.SetField(ai, "_attacker", attacker);
            TestReflection.SetField(ai, "_moveClamp", mover);
            ai.ConfigureCharge(Shipped());

            GameObject monster = new GameObject("test");
            _spawned.Add(monster);
            Health health = monster.AddComponent<Health>();
            health.SetMax(10, true);
            //# 반경 7 로만 보면 1.72 로 닿아 보이지만, 위쪽 경계에 막히면 2.07 이라 닿지 않는 자리.
            monster.transform.position = new Vector3(7.5f, 0f, 4.45f);

            System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            typeof(AutoCombatAI).GetMethod("UpdateCharge", flags).Invoke(ai, new object[] { monster.transform, health });

            Assert.AreEqual(monster.transform.position, typeof(SimpleMover).GetField("_target", flags).GetValue(mover));
        }

        //# ===== 범위 베기 =====

        private class RecordingCleaveSource : ICleaveTargetSource
        {
            public readonly List<IHealth> Targets = new List<IHealth>();
            public float LastRadius;
            public int LastMax;
            public int Calls;

            public int CollectNearest(Vector3 center, float radius, int maxTargets, List<IHealth> results)
            {
                ++Calls;
                LastRadius = radius;
                LastMax = maxTargets;
                results.Clear();
                results.AddRange(Targets);
                return results.Count;
            }
        }

        private MeleeAttacker NewAttacker(int power)
        {
            GameObject go = new GameObject("BerserkerHost");
            _spawned.Add(go);
            MeleeAttacker attacker = go.AddComponent<MeleeAttacker>();
            attacker.Configure(2f, 1f, power);
            return attacker;
        }

        private static void Strike(MeleeAttacker attacker, IHealth primary)
        {
            Assert.IsTrue(attacker.TryBeginAttack(primary, Vector3.zero, new Vector3(1f, 0f, 0f), 0f));
            Assert.IsTrue(attacker.TryApplyStrike(0.2f));
        }

        [Test]
        public void DamageMulOf는_첫_대상_100퍼센트_나머지_SecondaryMul이다()
        {
            CleaveSettings cleave = new CleaveSettings(2.2f, 4, 0.5f);

            Assert.AreEqual(1f, cleave.DamageMulOf(0));
            Assert.AreEqual(0.5f, cleave.DamageMulOf(1));
            Assert.AreEqual(0.5f, cleave.DamageMulOf(3));
        }

        [Test]
        public void 범위_베기는_반경_2_2_최대_4마리를_조회하고_첫_대상_100퍼센트_나머지_50퍼센트를_준다()
        {
            MeleeAttacker attacker = NewAttacker(100);
            RecordingCleaveSource source = new RecordingCleaveSource();
            FakeHealth[] mobs = { new FakeHealth(), new FakeHealth(), new FakeHealth(), new FakeHealth() };
            source.Targets.AddRange(mobs);
            attacker.ConfigureCleave(new CleaveSettings(2.2f, 4, 0.5f), source);
            int hits = 0;
            attacker.OnHit += _ => ++hits;

            Strike(attacker, mobs[0]);

            Assert.AreEqual(2.2f, source.LastRadius, 0.0001f);
            Assert.AreEqual(4, source.LastMax);
            Assert.AreEqual(100, mobs[0].LastDamage);
            for (int i = 1; i < 4; ++i)
            {
                Assert.AreEqual(50, mobs[i].LastDamage, $"대상 {i}");
                Assert.AreEqual(1, mobs[i].DamageCallCount);
            }
            Assert.AreEqual(1, hits, "OnHit 은 베기 1회당 1번");
        }

        [Test]
        public void 범위_안_대상이_없으면_목표_1마리에게_단일_판정으로_돌아간다()
        {
            MeleeAttacker attacker = NewAttacker(100);
            RecordingCleaveSource source = new RecordingCleaveSource();
            attacker.ConfigureCleave(new CleaveSettings(2.2f, 4, 0.5f), source);
            FakeHealth primary = new FakeHealth();

            Strike(attacker, primary);

            Assert.AreEqual(1, source.Calls);
            Assert.AreEqual(100, primary.LastDamage);
            Assert.AreEqual(1, primary.DamageCallCount);
        }

        [Test]
        public void 베기_설정이_없는_근접_공격자는_조회_없이_단일_판정이다()
        {
            MeleeAttacker attacker = NewAttacker(100);
            FakeHealth primary = new FakeHealth();

            Strike(attacker, primary);

            Assert.AreEqual(100, primary.LastDamage);
            Assert.AreEqual(1, primary.DamageCallCount);
        }
    }
}

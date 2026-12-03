using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Lair.Battle;
using Lair.Card;
using Lair.Character;
using Lair.Data;
using Lair.Tests.Helpers;
using NUnit.Framework;
using UnityEngine;

namespace Lair.Tests.EditMode
{
    //# 성기사(챕터 5) 순수 로직 검증 - 응징 표적(GuardBehavior), 신앙의 가호(HeroAuraRunner 출처 한정 보정), 정화 대상 집계 (chapter-5 §3.3·§4·§9.1).
    //# 월드 의존(AutoCombatAI 응징 표적 해석 우선순위·FleeMode 우선·중앙 끌림 없음, 몬스터 기절·슬로우 구역, 회복의 HP 임계 재무장 없음, 다른 4영웅 경로 불변)은 PlayMode(G8)에서 확인한다.
    public class Chapter5PaladinLogicTests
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

        [Test]
        public void GuardSettings와_DebuffResistSettings_From은_row_값을_그대로_옮긴다()
        {
            GuardSettings guard = GuardSettings.From(new HeroArchetype_GuardRow { heroId = "Paladin", retributionLockSec = 2f });
            DebuffResistSettings resist = DebuffResistSettings.From(new HeroArchetype_DebuffResistRow { heroId = "Paladin", durationMul = 0.6f, penaltyMul = 0.5f });

            Assert.AreEqual(2f, guard.RetributionLockSec, 0.0001f);
            Assert.AreEqual(0.6f, resist.DurationMul, 0.0001f);
            Assert.AreEqual(0.5f, resist.PenaltyMul, 0.0001f);
        }

        [Test]
        public void 실제_JSON의_성기사_Guard_DebuffResist_설정이_기획서_값이다()
        {
            ChapterDatabase db = WorldMapTestSupport.FullDb();

            GuardSettings guard = GuardSettings.From(db.GetGuard("Paladin"));
            DebuffResistSettings resist = DebuffResistSettings.From(db.GetDebuffResist("Paladin"));
            HeroArchetypeRow hero = db.GetHero("Paladin");

            Assert.AreEqual(2.0f, guard.RetributionLockSec, 0.0001f);
            Assert.AreEqual(0.6f, resist.DurationMul, 0.0001f);
            Assert.AreEqual(0.6f, resist.PenaltyMul, 0.0001f);
            Assert.AreEqual("Guardian", hero.aiType);
            Assert.AreEqual(1.6f, hero.range, 0.0001f);
            Assert.AreEqual(1.1f, hero.cooldown, 0.0001f);
            Assert.AreEqual(2.9f, hero.moveSpeed, 0.0001f);
        }

        //# ===== 응징 표적 (GuardBehavior) =====

        private FakeHealth NewMob(out Transform t)
        {
            GameObject go = new GameObject("mob");
            _spawned.Add(go);
            t = go.transform;
            return new FakeHealth();
        }

        private static GuardBehavior NewGuard(float lockSec = 2f)
        {
            return new GuardBehavior(new GuardSettings(lockSec));
        }

        [Test]
        public void 가해_통지_직후_잠금_시간_2_0초_동안은_가해자가_강제_표적이다()
        {
            GuardBehavior guard = NewGuard();
            FakeHealth mob = NewMob(out Transform t);

            guard.NotifyDebuffedBy(t, mob, 10f);

            Assert.IsTrue(guard.TryGetLockedTarget(10f, out Transform target, out IHealth health));
            Assert.AreSame(t, target);
            Assert.AreSame(mob, health);
            Assert.IsTrue(guard.TryGetLockedTarget(11.99f, out _, out _), "만료 직전");
        }

        [Test]
        public void 잠금_시간이_지나면_표적을_풀고_이후에도_없다()
        {
            GuardBehavior guard = NewGuard();
            FakeHealth mob = NewMob(out Transform t);
            guard.NotifyDebuffedBy(t, mob, 10f);

            Assert.IsFalse(guard.TryGetLockedTarget(12f, out Transform target, out IHealth health), "now >= lockUntil");
            Assert.IsNull(target);
            Assert.IsNull(health);
            Assert.IsFalse(guard.TryGetLockedTarget(10.5f, out _, out _), "만료로 기억을 지웠다");
        }

        [Test]
        public void 가해자가_죽거나_비활성화되면_잠금이_풀린다()
        {
            GuardBehavior dead = NewGuard();
            FakeHealth deadMob = NewMob(out Transform deadT);
            dead.NotifyDebuffedBy(deadT, deadMob, 0f);
            deadMob.ForceSetCurrent(0);
            Assert.IsFalse(dead.TryGetLockedTarget(0.5f, out _, out _), "사망");

            GuardBehavior inactive = NewGuard();
            FakeHealth pooledMob = NewMob(out Transform pooledT);
            inactive.NotifyDebuffedBy(pooledT, pooledMob, 0f);
            pooledT.gameObject.SetActive(false);
            Assert.IsFalse(inactive.TryGetLockedTarget(0.5f, out _, out _), "풀 반환(비활성)");
        }

        [Test]
        public void 새_가해자가_통지되면_표적이_교체되고_잠금_시간을_새로_잰다()
        {
            GuardBehavior guard = NewGuard();
            FakeHealth first = NewMob(out Transform firstT);
            FakeHealth second = NewMob(out Transform secondT);
            guard.NotifyDebuffedBy(firstT, first, 0f);

            guard.NotifyDebuffedBy(secondT, second, 1.5f);

            Assert.IsTrue(guard.TryGetLockedTarget(3.0f, out Transform target, out _), "첫 잠금(2.0)이었다면 만료, 새 잠금은 3.5 까지");
            Assert.AreSame(secondT, target);
            Assert.IsFalse(guard.TryGetLockedTarget(3.5f, out _, out _));
        }

        [Test]
        public void Reset은_표적과_잠금을_지우고_null_통지는_무시한다()
        {
            GuardBehavior guard = NewGuard();
            FakeHealth mob = NewMob(out Transform t);
            guard.NotifyDebuffedBy(t, mob, 0f);

            guard.Reset();
            Assert.IsFalse(guard.TryGetLockedTarget(0.1f, out _, out _));

            guard.NotifyDebuffedBy(null, mob, 0f);
            guard.NotifyDebuffedBy(t, null, 0f);
            Assert.IsFalse(guard.TryGetLockedTarget(0.1f, out _, out _), "가해자 정보가 불완전하면 기억하지 않는다");
        }

        [Test]
        public void 잠금_시간은_설정값을_따른다()
        {
            GuardBehavior guard = NewGuard(0.5f);
            FakeHealth mob = NewMob(out Transform t);
            guard.NotifyDebuffedBy(t, mob, 0f);

            Assert.IsTrue(guard.TryGetLockedTarget(0.49f, out _, out _));
            Assert.IsFalse(guard.TryGetLockedTarget(0.5f, out _, out _));
        }

        //# ===== 신앙의 가호 / 정화 대상 집계 (HeroAuraRunner) =====

        //# 출처 한정 보정 검증용 시한 Debuff 축 더블 - PoisonAura 는 OnAttached 가 월드 FX 를 요청해 EditMode 에서 쓸 수 없어 같은 마커만 가진 더블로 대신한다.
        private class AxisStubAura : IHeroAura, IDebuffAxisAura
        {
            public bool IsDebuffAxis => true;
            public void OnAttached(IHealth hero) { }
            public void Tick(IHealth hero, float dt) { }
            public void OnDetached(IHealth hero) { }
        }

        private HeroAuraRunner NewRunner(bool withResist)
        {
            GameObject go = new GameObject("PaladinHero");
            _spawned.Add(go);
            go.AddComponent<Health>();
            HeroAuraRunner runner = go.AddComponent<HeroAuraRunner>();
            if (withResist)
            {
                runner.ConfigureDebuffResist(new DebuffResistSettings(0.6f, 0.6f));
            }
            return runner;
        }

        private static object SlotOf(HeroAuraRunner runner, System.Type auraType)
        {
            FieldInfo field = typeof(HeroAuraRunner).GetField("_slots", BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(field, "HeroAuraRunner._slots 존재 - 시그니처 변경 감지");
            foreach (object slot in (IList)field.GetValue(runner))
            {
                object aura = slot.GetType().GetField("Aura").GetValue(slot);
                if (aura.GetType() == auraType)
                    return slot;
            }
            return null;
        }

        private static float RemainOf(HeroAuraRunner runner, System.Type auraType)
        {
            object slot = SlotOf(runner, auraType);
            Assert.IsNotNull(slot, $"{auraType.Name} 슬롯");
            return (float)slot.GetType().GetField("Remain").GetValue(slot);
        }

        [Test]
        public void 대상_출처_시한_디버프는_부착_지속이_x0_6으로_줄어든다()
        {
            HeroAuraRunner runner = NewRunner(true);
            FakeMover mover = new FakeMover();
            FakeAttacker attacker = new FakeAttacker();

            runner.Attach(new SlowAura(mover, 0.8f, true), 1.5f);
            runner.Attach(new AxisStubAura(), 5f);
            runner.Attach(new FearAura(null), 3f);
            runner.Attach(new BleedAura(0.02f), 10f);
            runner.Attach(new WeakenAura(attacker, 0.5f), 10f);

            Assert.AreEqual(0.9f, RemainOf(runner, typeof(SlowAura)), 0.0001f, "역병귀 1.5 -> 0.9");
            Assert.AreEqual(3f, RemainOf(runner, typeof(AxisStubAura)), 0.0001f, "독 5 -> 3");
            Assert.AreEqual(1.8f, RemainOf(runner, typeof(FearAura)), 0.0001f, "공포 3 -> 1.8");
            Assert.AreEqual(6f, RemainOf(runner, typeof(BleedAura)), 0.0001f, "출혈 10 -> 6");
            Assert.AreEqual(6f, RemainOf(runner, typeof(WeakenAura)), 0.0001f, "약화 10 -> 6");
        }

        [Test]
        public void 같은_타입_재부착_연장분도_x0_6이다()
        {
            HeroAuraRunner runner = NewRunner(true);
            FakeMover mover = new FakeMover();

            runner.Attach(new SlowAura(mover, 0.8f, true), 1.5f);
            runner.Attach(new SlowAura(mover, 0.8f, true), 1.5f);

            Assert.AreEqual(1.8f, RemainOf(runner, typeof(SlowAura)), 0.0001f, "0.9 + 0.9");
        }

        [Test]
        public void 영구_디버프는_감소분이_x0_6이다_공격력_감소_0_75는_0_85_시너지_0_85는_0_91()
        {
            HeroAuraRunner cardRunner = NewRunner(true);
            FakeAttacker cardAttacker = new FakeAttacker();
            cardRunner.Attach(new HeroAttackDownAura(cardAttacker, 0.75f), -1f);

            HeroAuraRunner synergyRunner = NewRunner(true);
            FakeAttacker synergyAttacker = new FakeAttacker();
            synergyRunner.Attach(new HeroAttackDownAura(synergyAttacker, 0.85f), -1f);

            Assert.AreEqual(0.85f, cardAttacker.PowerScale, 0.0001f);
            Assert.AreEqual(0.91f, synergyAttacker.PowerScale, 0.0001f);
        }

        [Test]
        public void 영구_출혈_비율은_0_01에서_0_006으로_줄어든다()
        {
            HeroAuraRunner runner = NewRunner(true);
            runner.Attach(new EternalBleedAura(new FakeMover(), 0.01f), -1f);

            object slot = SlotOf(runner, typeof(EternalBleedAura));
            object aura = slot.GetType().GetField("Aura").GetValue(slot);
            float ratio = (float)typeof(EternalBleedAura).GetField("_ratio", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(aura);

            Assert.AreEqual(0.006f, ratio, 0.000001f);
        }

        [Test]
        public void 제외_출처_Slow_카드_TimeStop_MarkOfDeath는_지속이_그대로다()
        {
            HeroAuraRunner runner = NewRunner(true);
            FakeMover mover = new FakeMover();

            runner.Attach(new SlowAura(mover, 0.6f), 10f);
            runner.Attach(new TimeStopAura(new FakeMover(), new FakeAttacker()), 5f);
            runner.Attach(new MarkOfDeathAura(1.5f), 5f);

            Assert.AreEqual(10f, RemainOf(runner, typeof(SlowAura)), 0.0001f, "Slow 카드(비-Debuff 축)");
            Assert.AreEqual(5f, RemainOf(runner, typeof(TimeStopAura)), 0.0001f);
            Assert.AreEqual(5f, RemainOf(runner, typeof(MarkOfDeathAura)), 0.0001f);
        }

        [Test]
        public void 저항이_설정되지_않은_영웅은_모든_출처가_불변이다()
        {
            HeroAuraRunner runner = NewRunner(false);
            FakeAttacker attacker = new FakeAttacker();

            runner.Attach(new BleedAura(0.02f), 10f);
            runner.Attach(new HeroAttackDownAura(attacker, 0.75f), -1f);

            Assert.AreEqual(10f, RemainOf(runner, typeof(BleedAura)), 0.0001f);
            Assert.AreEqual(0.75f, attacker.PowerScale, 0.0001f);
        }

        [Test]
        public void ClearDebuffResist는_풀_재사용_시_저항을_끈다()
        {
            HeroAuraRunner runner = NewRunner(true);
            runner.ClearDebuffResist();

            runner.Attach(new BleedAura(0.02f), 10f);

            Assert.AreEqual(10f, RemainOf(runner, typeof(BleedAura)), 0.0001f);
        }

        [Test]
        public void 가해_몬스터가_있는_Debuff_축_부착만_가해자_통지를_발행한다()
        {
            HeroAuraRunner runner = NewRunner(true);
            FakeMover mover = new FakeMover();
            FakeHealth mobHealth = NewMob(out Transform mobT);
            int notices = 0;
            Transform notifiedSource = null;
            runner.OnDebuffedBy += (source, health) =>
            {
                ++notices;
                notifiedSource = source;
            };

            runner.Attach(new SlowAura(mover, 0.8f, true), 1.5f, mobT, mobHealth);
            Assert.AreEqual(1, notices);
            Assert.AreSame(mobT, notifiedSource);

            runner.Attach(new BleedAura(0.02f), 10f);
            Assert.AreEqual(1, notices, "카드 출처(가해자 없음)는 응징을 발동하지 않는다");

            runner.Attach(new SlowAura(new FakeMover(), 0.6f), 10f, mobT, mobHealth);
            Assert.AreEqual(1, notices, "Debuff 축이 아닌 Slow 카드는 가해자가 있어도 통지하지 않는다");
        }

        [Test]
        public void 정화_대상은_시한_슬롯만_세고_Slow_카드_슬롯도_1종으로_센다()
        {
            HeroAuraRunner runner = NewRunner(false);
            FakeAttacker attacker = new FakeAttacker();
            Assert.AreEqual(0, runner.CountTimedDebuffs());

            runner.Attach(new SlowAura(new FakeMover(), 0.6f), 10f);
            Assert.AreEqual(1, runner.CountTimedDebuffs(), "Swarm Slow 카드만으로 생긴 슬롯 포함");

            runner.Attach(new BleedAura(0.02f), 10f);
            runner.Attach(new HeroAttackDownAura(attacker, 0.75f), -1f);
            runner.Attach(new TimeStopAura(new FakeMover(), new FakeAttacker()), 5f);

            Assert.AreEqual(2, runner.CountTimedDebuffs(), "영구(HeroAttackDown)·TimeStop 은 대상 아님");
        }

        [Test]
        public void 정화는_시한_슬롯만_전부_해제하고_영구_디버프는_유지하며_원복한다()
        {
            HeroAuraRunner runner = NewRunner(false);
            FakeMover mover = new FakeMover { Speed = 5f };
            FakeAttacker attacker = new FakeAttacker();
            runner.Attach(new SlowAura(mover, 0.6f), 10f);
            runner.Attach(new WeakenAura(attacker, 0.5f), 10f);
            runner.Attach(new HeroAttackDownAura(new FakeAttacker(), 0.75f), -1f);
            int hidden = 0;
            runner.OnStatusHidden += _ => ++hidden;

            int cleared = runner.ClearTimedDebuffs();

            Assert.AreEqual(2, cleared);
            Assert.AreEqual(0, runner.CountTimedDebuffs());
            Assert.AreEqual(5f, mover.Speed, 0.0001f, "둔화 원복");
            Assert.AreEqual(1f, attacker.PowerScale, 0.0001f, "약화 원복");
            Assert.AreEqual(2, hidden, "상태 아이콘 숨김");
            Assert.IsNotNull(SlotOf(runner, typeof(HeroAttackDownAura)), "영구 디버프는 해제하지 않는다");
            Assert.AreEqual(0, runner.ClearTimedDebuffs(), "두 번째 호출은 해제할 것이 없다");
        }
    }
}

using System.Collections.Generic;
using System.Reflection;
using Lair.Battle;
using Lair.Character;
using Lair.Data;
using Lair.RunMode;
using Lair.Tests.Helpers;
using NUnit.Framework;
using UnityEngine;

namespace Lair.Tests.EditMode
{
    public class RunMonsterBasicTraitsTests
    {
        private readonly List<GameObject> _objects = new List<GameObject>();

        [SetUp]
        public void 등록부_격리()
        {
            CharacterRegistry.Monsters.Clear();
            CharacterRegistry.Heroes.Clear();
        }

        [TearDown]
        public void 등록부와_오브젝트_정리()
        {
            CharacterRegistry.Monsters.Clear();
            CharacterRegistry.Heroes.Clear();
            foreach (GameObject go in _objects)
                Object.DestroyImmediate(go);
            _objects.Clear();
        }

        [Test]
        public void 도깨비불은_다른_생존_개체만_세고_적중을_한번_발생시킨다()
        {
            MeleeAttacker attacker = 몬스터(EMonster.Wisp, Vector3.zero, out _);
            몬스터(EMonster.WispG2, Vector3.right, out Health other);
            몬스터(EMonster.Wraith, Vector3.right, out _);
            RunMonsterBasicTraits.ConfigureMonster(EMonster.Wisp, 20, attacker, null);
            FakeHealth hero = 표적();
            int hits = 0;
            attacker.OnHit += _ => { ++hits; };

            Assert.IsTrue(attacker.TryAttack(hero, Vector3.zero, Vector3.right, 0f));
            Assert.AreEqual(101, hero.LastDamage);
            Assert.AreEqual(1, hits);
            other.TakeDamage(other.Current);
            Assert.IsTrue(attacker.TryAttack(hero, Vector3.zero, Vector3.right, 2f));
            Assert.AreEqual(100, hero.LastDamage);
            Assert.AreEqual(2, hits);
        }

        [Test]
        public void 망령_두마리가_있어도_방벽은_한번이며_죽거나_멀어지면_해제된다()
        {
            MeleeAttacker hero = 공격자("hero", Vector3.zero);
            RunMonsterBasicTraits.ConfigureHero(hero);
            몬스터(EMonster.Wraith, Vector3.right, out Health wraith);
            MeleeAttacker second = 몬스터(EMonster.Wraith, Vector3.right * 2f, out _);
            몬스터(EMonster.Plague, Vector3.right, out Health ally);

            영웅_기본_공격(hero, ally, 0f);
            Assert.AreEqual(915, ally.Current);
            영웅_기본_공격(hero, wraith, 2f);
            Assert.AreEqual(915, wraith.Current);
            ally.TakeDamage(100);
            Assert.AreEqual(815, ally.Current, "스킬·지속 피해처럼 공격자를 거치지 않는 피해");
            wraith.TakeDamage(wraith.Current);
            second.transform.position = Vector3.right * 10f;
            영웅_기본_공격(hero, ally, 4f);
            Assert.AreEqual(715, ally.Current);
        }

        [Test]
        public void 사신_세번까지만_가속하고_이초_쉰_뒤_첫_적중부터_다시_쌓는다()
        {
            MeleeAttacker attacker = 공격자("reaper", Vector3.zero);
            RunMonsterBasicTraits.ConfigureMonster(EMonster.Reaper, 100, attacker, null);
            FakeHealth hero = 표적();

            Assert.IsTrue(attacker.TryAttack(hero, Vector3.zero, Vector3.right, 0f));
            Assert.IsFalse(attacker.TryAttack(hero, Vector3.zero, Vector3.right, 0.94f));
            Assert.IsTrue(attacker.TryAttack(hero, Vector3.zero, Vector3.right, 0.96f));
            Assert.IsTrue(attacker.TryAttack(hero, Vector3.zero, Vector3.right, 1.87f));
            Assert.IsTrue(attacker.TryAttack(hero, Vector3.zero, Vector3.right, 2.73f));
            Assert.IsFalse(attacker.TryAttack(hero, Vector3.zero, Vector3.right, 3.55f));
            Assert.IsTrue(attacker.TryAttack(hero, Vector3.zero, Vector3.right, 5f));
            Assert.IsFalse(attacker.TryAttack(hero, Vector3.zero, Vector3.right, 5.94f));
            Assert.IsTrue(attacker.TryAttack(hero, Vector3.zero, Vector3.right, 5.96f));
        }

        [Test]
        public void 풀에서_재사용한_사신은_이전_적중_중첩을_보존하지_않는다()
        {
            MeleeAttacker attacker = 공격자("reaper", Vector3.zero);
            RunMonsterBasicTraits.ConfigureMonster(EMonster.Reaper, 100, attacker, null);
            FakeHealth hero = 표적();
            Assert.IsTrue(attacker.TryAttack(hero, Vector3.zero, Vector3.right, 0f));
            Assert.IsTrue(attacker.TryAttack(hero, Vector3.zero, Vector3.right, 0.96f));

            //# EditMode 는 OnEnable 을 호출하지 않으므로 풀 재활성화 시점에 도달하는 Unity 메시지를 실행한다.
            수명_메시지(attacker, "OnEnable");
            RunMonsterBasicTraits.ConfigureMonster(EMonster.Reaper, 100, attacker, null);

            Assert.IsTrue(attacker.TryAttack(hero, Vector3.zero, Vector3.right, 1f));
            Assert.IsFalse(attacker.TryAttack(hero, Vector3.zero, Vector3.right, 1.93f));
            Assert.IsTrue(attacker.TryAttack(hero, Vector3.zero, Vector3.right, 1.96f));
        }

        [Test]
        public void 역병귀의_런_기본_특성은_기존_적중_독을_한번만_쌓는다()
        {
            MeleeAttacker attacker = 몬스터(EMonster.Plague, Vector3.zero, out _);
            PlagueToxinOnHit toxin = attacker.gameObject.AddComponent<PlagueToxinOnHit>();
            수명_메시지(toxin, "Awake");
            수명_메시지(toxin, "OnEnable");
            GameObject hero = new GameObject("hero");
            _objects.Add(hero);
            Health health = hero.AddComponent<Health>();
            health.SetMax(1000);
            HeroAuraRunner auras = hero.AddComponent<HeroAuraRunner>();
            toxin.BindHero(health, auras);
            RunMonsterBasicTraits.ConfigureMonster(EMonster.Plague, 100, attacker, null);
            int stacks = 0;
            auras.OnStatusCountChanged += (_, count) => { stacks = count; };

            Assert.IsTrue(attacker.TryAttack(health, Vector3.zero, Vector3.right, 0f));
            Assert.AreEqual(1, stacks);
            Assert.IsTrue(attacker.TryAttack(health, Vector3.zero, Vector3.right, 1f));
            Assert.AreEqual(2, stacks);
        }

        [TestCase(0f, 100)]
        [TestCase(2f, 110)]
        [TestCase(4f, 120)]
        public void 저주술사_현재_사거리에_따라_선형_추가_피해(float distance, int expectedDamage)
        {
            MeleeAttacker attacker = 공격자("hex", Vector3.zero);
            RunMonsterBasicTraits.ConfigureMonster(EMonster.Hex, 100, attacker, null);
            FakeHealth hero = 표적();

            Assert.IsTrue(attacker.TryAttack(hero, Vector3.zero, Vector3.right * distance, 0f));

            Assert.AreEqual(expectedDamage, hero.LastDamage);
        }

        [TestCase(0.5f, 1f)]
        [TestCase(1f, 1f)]
        [TestCase(3.5f, 1.125f)]
        [TestCase(6f, 1.25f)]
        [TestCase(10f, 1.25f)]
        public void 환령_사거리_경계부터_멀어질수록_가속한다(float distance, float multiplier)
        {
            Assert.AreEqual(multiplier, RunMonsterBasicTraits.PursuitSpeedMultiplier(distance, attackRange: 1f), 1e-5f);
        }

        private static void 수명_메시지(MonoBehaviour component, string method)
        {
            component.GetType().GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance)
                .Invoke(component, null);
        }

        private static void 영웅_기본_공격(MeleeAttacker attacker, Health target, float now)
        {
            Assert.IsTrue(attacker.TryBeginAttack(target, attacker.transform.position, target.transform.position, now));
            Assert.IsTrue(attacker.TryApplyStrike(now + 0.4f));
        }

        private MeleeAttacker 몬스터(EMonster key, Vector3 position, out Health health)
        {
            MeleeAttacker attacker = 공격자(key.ToString(), position);
            MonsterTag tag = attacker.gameObject.AddComponent<MonsterTag>();
            tag.Configure(key);
            health = attacker.gameObject.AddComponent<Health>();
            health.SetMax(1000);
            CharacterRegistry.RegisterMonster(attacker.transform, health, attacker, tag);
            return attacker;
        }

        private MeleeAttacker 공격자(string name, Vector3 position)
        {
            GameObject go = new GameObject(name);
            _objects.Add(go);
            go.transform.position = position;
            MeleeAttacker attacker = go.AddComponent<MeleeAttacker>();
            attacker.Configure(4f, 1f, 100);
            return attacker;
        }

        private static FakeHealth 표적()
        {
            FakeHealth health = new FakeHealth();
            health.SetMax(1000);
            return health;
        }
    }
}

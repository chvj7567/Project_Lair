using System.Collections.Generic;
using System.IO;
using System.Reflection;
using ChvjUnityInfra;
using Lair.Battle;
using Lair.Character;
using Lair.Data;
using Lair.RunMode;
using NUnit.Framework;
using UnityEngine;

namespace Lair.Tests.EditMode
{
    //# 런 카드가 실제 BattleController 를 거쳐 필드 몬스터·스포너에 닿는지 (run-roguelike-build §4.6·§11.4). 체력 감소 변신 회귀 포함.
    public class RunFieldMonsterEffectTests
    {
        private RunDatabase _db;
        private FormationDatabase _formation;
        private FormationDatabase _previousFormation;
        private BalanceConfig _balance;
        private BattleController _controller;
        private RunSession _session;
        private RunCardApplier _applier;
        private readonly List<GameObject> _spawned = new List<GameObject>();

        [OneTimeSetUp]
        public void 출하_데이터를_한_번_로드한다()
        {
            _db = RunTestKit.ShippedDb();
            _formation = FormationTestKit.ShippedDb();
            _balance = new BalanceConfig(new BalanceConfigRow(),
                JsonArrayUtility.FromJsonArray<MonsterStatRow>(File.ReadAllText(WorldMapTestSupport.JsonDir + "MonsterStat.json")));
        }

        [SetUp]
        public void 컨트롤러를_격리해서_만든다()
        {
            _previousFormation = FormationDatabase.Current;
            FormationDatabase.Current = _formation;
            CharacterRegistry.Monsters.Clear();
            CharacterRegistry.Heroes.Clear();

            _controller = NewController();
            _session = RunSliceKit.Session(_db);
            _applier = new RunCardApplier(_controller, _session, _db, _formation);
        }

        [TearDown]
        public void 정리한다()
        {
            CharacterRegistry.Monsters.Clear();
            CharacterRegistry.Heroes.Clear();
            FormationDatabase.Current = _previousFormation;
            foreach (GameObject go in _spawned)
            {
                if (go != null)
                {
                    Object.DestroyImmediate(go);
                }
            }
            _spawned.Clear();
        }

        private GameObject New(string name)
        {
            GameObject go = new GameObject(name);
            _spawned.Add(go);
            return go;
        }

        //# 비활성 오브젝트라 Start 가 돌지 않는다.
        private BattleController NewController()
        {
            GameObject go = New("BC_Run");
            go.SetActive(false);
            BattleController controller = go.AddComponent<BattleController>();
            Set(controller, "_balance", _balance);
            return controller;
        }

        private static void Set(object target, string field, object value)
        {
            FieldInfo info = target.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(info, target.GetType().Name + "." + field);
            info.SetValue(target, value);
        }

        //# 스폰 직후 상태의 필드 몬스터.
        private GameObject FieldMonster(EMonster key, bool register = true)
        {
            GameObject go = New(key.ToString());
            Health health = go.AddComponent<Health>();
            go.AddComponent<MeleeAttacker>();
            go.AddComponent<MonsterTag>().Configure(key);
            _controller.ApplyMonsterStats(go, key, resetCurrent: true);
            if (register)
            {
                CharacterRegistry.RegisterMonster(go.transform, health);
            }
            return go;
        }

        private void Acquire(string cardId, ERace? race)
        {
            _session.RecordPick(cardId, race, 4);
            _applier.ApplyCard(_db.Cards.GetCard(cardId), race, 4);
        }

        [Test]
        public void 체력_감소_변신은_필드_몬스터의_최대치와_현재값을_함께_낮춘다()
        {
            Health full = FieldMonster(EMonster.Wraith).GetComponent<Health>();
            Health hurt = FieldMonster(EMonster.Wraith).GetComponent<Health>();
            Health other = FieldMonster(EMonster.Reaper).GetComponent<Health>();
            hurt.TakeDamage(400);
            Assert.AreEqual(500, full.Max, "기준 수치");

            Acquire("Evolve_WraithSplit", ERace.Lemur);

            Assert.AreEqual(225, full.Max);
            Assert.AreEqual(225, full.Current, "줄어든 최대치를 넘지 않는다");
            Assert.AreEqual(1f, full.Ratio, 1e-5f);
            Assert.AreEqual(225, hurt.Max);
            Assert.AreEqual(100, hurt.Current, "최대치보다 낮은 현재값은 보존");
            Assert.AreEqual(100, other.Current, "다른 몬스터 불변");
            Assert.AreEqual(100, other.Max);
        }

        [Test]
        public void 체력_증가_카드는_필드_몬스터를_회복시키지_않는다()
        {
            Health health = FieldMonster(EMonster.Wraith).GetComponent<Health>();
            health.TakeDamage(100);

            Acquire("Boost_Hp", ERace.Lemur);

            Assert.AreEqual(650, health.Max);
            Assert.AreEqual(400, health.Current);
        }

        [Test]
        public void 변신_뒤_새로_나오는_몬스터와_등급_몬스터도_낮아진_체력으로_시작한다()
        {
            Acquire("Evolve_WraithSplit", ERace.Lemur);

            Health spawned = FieldMonster(EMonster.Wraith).GetComponent<Health>();
            Health graded = FieldMonster(EMonster.WraithG2).GetComponent<Health>();

            Assert.AreEqual(225, spawned.Current);
            Assert.AreEqual(Mathf.RoundToInt(500 * 0.45f * _formation.HpMulOf(EMonster.WraithG2)), graded.Current);
        }

        [Test]
        public void 사거리와_공격력_변신은_필드_몬스터의_공격에_바로_반영된다()
        {
            MeleeAttacker attacker = FieldMonster(EMonster.Reaper).GetComponent<MeleeAttacker>();

            Acquire("Evolve_ReaperThrow", ERace.Nox);

            Assert.AreEqual(4.5f, attacker.Range, 1e-4f);
            Assert.AreEqual(5, attacker.Power);
            Assert.AreEqual(80, attacker.GetComponent<Health>().Current);
        }

        [Test]
        public void 발사_연출은_런_대상에게만_켜지고_다음_비런_구성에서는_다시_꺼진다()
        {
            GameObject hex = New("Hex");
            hex.AddComponent<Health>();
            RangedHitFx shot = hex.AddComponent<RangedHitFx>();
            shot.enabled = false;
            hex.AddComponent<MonsterTag>().Configure(EMonster.Hex);
            _controller.ApplyMonsterStats(hex, EMonster.Hex, resetCurrent: true);
            CharacterRegistry.RegisterMonster(hex.transform, hex.GetComponent<Health>());
            Assert.IsFalse(shot.enabled);

            Acquire("Evolve_HexSnipe", ERace.Hexia);
            Assert.IsTrue(shot.enabled);

            //# 같은 풀 인스턴스를 다른 판(런 카드 없는 컨트롤러)이 다시 구성한다.
            NewController().ApplyMonsterStats(hex, EMonster.Hex, resetCurrent: true);
            Assert.IsFalse(shot.enabled);
        }

        private Spawner NewSpawner(EMonster output, float period)
        {
            Spawner spawner = New("Spawner").AddComponent<Spawner>();
            spawner.ReplaceOutput(output);
            spawner.SetBasePeriod(period);
            return spawner;
        }

        [Test]
        public void 마릿수_주기_성장_등급은_대상_둥지에만_반영되고_등급이_바뀐_둥지도_계속_대상이다()
        {
            Spawner wraith = NewSpawner(EMonster.Wraith, 20f);
            Spawner reaper = NewSpawner(EMonster.Reaper, 12f);
            Set(_controller, "_spawners", new[] { wraith, reaper });

            Acquire("Boost_Hp", ERace.Lemur);
            Assert.AreEqual(EMonster.Wraith, wraith.CurrentType);

            Acquire("Evolve_WraithSplit", ERace.Lemur);
            Assert.AreEqual(EMonster.WraithG2, wraith.CurrentType, "2장째에 2등급");
            Assert.AreEqual(2, wraith.OutputCount);

            Acquire("Boost_Period", ERace.Lemur);
            Assert.AreEqual(17f, wraith.SpawnPeriod, 1e-4f);
            Assert.AreEqual(EMonster.Reaper, reaper.CurrentType);
            Assert.AreEqual(1, reaper.OutputCount);
            Assert.AreEqual(12f, reaper.SpawnPeriod, 1e-4f);
        }
    }
}

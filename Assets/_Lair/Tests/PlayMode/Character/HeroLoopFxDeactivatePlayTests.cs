using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using ChvjUnityInfra;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Lair.Character;
using Lair.Data;

namespace Lair.Tests.PlayMode
{
    //# 회귀 — 루프 FX(성역·피의 광란)가 켜진 채 영웅이 비활성화(사망 → 풀 반환)돼도 에러 없이 FX 가 풀로 돌아간다.
    //# 근거 docs/qa-reports/2026-11-28.md — 영웅 자식 FX 를 부모 비활성화 중에 Push 해 SetParent 에러.
    public class HeroLoopFxDeactivatePlayTests : BattlePlayTestBase
    {
        private GameObject _hero;
        private GameObject _monster;
        private CHPoolable _fx;

        [TearDown]
        public void 정리()
        {
            //# 실패 시 FX 가 영웅 자식으로 남으면 영웅과 함께 파괴돼 풀 스택이 오염되므로 먼저 떼어낸다.
            if (_fx != null && _hero != null && _fx.transform.parent == _hero.transform)
            {
                _fx.transform.SetParent(null);
                Object.DontDestroyOnLoad(_fx.gameObject);
            }
            if (_hero != null)
            {
                Object.DestroyImmediate(_hero);
            }
            if (_monster != null)
            {
                CharacterRegistry.UnregisterMonster(_monster.transform);
                Object.DestroyImmediate(_monster);
            }
            _fx = null;
        }

        [UnityTest]
        public IEnumerator 성역_시전중_영웅_비활성화해도_에러없이_FX가_풀로_돌아간다()
        {
            SanctuarySkillData skill = new SanctuarySkillData(string.Empty, Params(
                ("durationSec", 60f), ("damageTakenMul", 0.5f), ("radius", 2.6f), ("monsterSpeedMul", 0.5f),
                ("cooldown", 0f), ("triggerMonsterCount", 1f), ("triggerRadius", 10f)));

            yield return 시전_후_비활성화_검증("Paladin", skill, EVisual.HeroSanctuaryFx, "_fx");
        }

        [UnityTest]
        public IEnumerator 피의광란_시전중_영웅_비활성화해도_에러없이_FX가_풀로_돌아간다()
        {
            BloodFrenzySkillData skill = new BloodFrenzySkillData(string.Empty, Params(
                ("durationSec", 60f), ("attackCooldownMul", 0.5f), ("damageTakenMul", 0.5f),
                ("cooldown", 0f), ("triggerMonsterCount", 1f), ("triggerRadius", 10f)));

            yield return 시전_후_비활성화_검증("Berserker", skill, EVisual.HeroBloodFrenzyFx, "_auraFx");
        }

        private IEnumerator 시전_후_비활성화_검증(string heroName, HeroSkillData skill, EVisual key, string fxField)
        {
            yield return EnsureCHMReady();

            Task<GameObject> load = CHMResource.Instance.LoadAsync<GameObject>(key);
            yield return new WaitUntil(() => load.IsCompleted);
            GameObject prefab = load.Result;
            Assert.IsNotNull(prefab, $"{key} 프리팹 로드");

            string poolKey = key.ToString();
            if (CHMPool.Instance.GetOriginal(poolKey) == null)
            {
                CHMPool.Instance.CreatePool(prefab, 1);
            }
            if (CHMPool.Instance.GetPooledCount(poolKey) == 0)
            {
                CHMPool.Instance.Push(CHMPool.Instance.Pop(prefab));
            }
            int idleBefore = CHMPool.Instance.GetPooledCount(poolKey);
            Time.timeScale = 1f;   //# 앞선 테스트가 팝업 일시정지를 남기면 스킬 타이머가 멈춘다.

            //# 공격자 없는 영웅 — IsHeroActive 는 생존만 본다.
            _hero = new GameObject(heroName);
            _hero.transform.localScale = Vector3.one * 1.3f;   //# x-5 스테이지의 영웅 확대
            Health heroHealth = _hero.AddComponent<Health>();
            heroHealth.SetMax(1000, true);
            HeroSkillRunner runner = _hero.AddComponent<HeroSkillRunner>();
            runner.Bind(new List<HeroSkillPhase> { new HeroSkillPhase(0.9f, skill) });

            _monster = new GameObject("Mon");
            _monster.transform.position = new Vector3(0f, 0f, 2f);
            Health monsterHealth = _monster.AddComponent<Health>();
            monsterHealth.SetMax(1000, true);
            CharacterRegistry.RegisterMonster(_monster.transform, monsterHealth);
            CharacterRegistry.SetMonsterEngaging(_monster.transform, true);

            heroHealth.TakeDamage(110);

            //# 시전은 트리거 검사 주기(0.25초) 뒤에 일어난다.
            float deadline = Time.realtimeSinceStartup + 5f;
            while (_fx == null && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                _fx = ReadFx(runner, fxField);
            }
            Assert.IsNotNull(_fx, "시전 중 FX 핸들 존재");
            Assert.IsTrue(_fx.gameObject.activeInHierarchy, "시전 중 FX 활성");
            Assert.AreEqual(idleBefore - 1, CHMPool.Instance.GetPooledCount(poolKey), "풀에서 1개 사용 중");

            _hero.transform.position = new Vector3(7f, 0f, -3f);
            yield return null;
            Assert.Less(Vector3.Distance(_hero.transform.position, _fx.transform.position), 0.001f, "FX 가 영웅을 따라 이동");
            Assert.Less(Vector3.Distance(_hero.transform.lossyScale, _fx.transform.lossyScale), 0.001f, "FX 크기가 영웅 크기를 따른다");

            _hero.SetActive(false);

            LogAssert.NoUnexpectedReceived();
            Assert.AreNotSame(_hero.transform, _fx.transform.parent, "FX 가 영웅 자식이 아님");
            Assert.IsFalse(_fx.gameObject.activeSelf, "FX 비활성");
            Assert.AreEqual(idleBefore, CHMPool.Instance.GetPooledCount(poolKey), "풀 대기 개수 원복");
        }

        //# 진행 중 런타임이 쥔 FX 핸들 — 스킬이 아직 해금 전이면 null.
        private static CHPoolable ReadFx(HeroSkillRunner runner, string fxField)
        {
            FieldInfo activeField = typeof(HeroSkillRunner).GetField("_active", BindingFlags.NonPublic | BindingFlags.Instance);
            List<IHeroSkillRuntime> active = (List<IHeroSkillRuntime>)activeField.GetValue(runner);
            if (active.Count == 0)
                return null;
            FieldInfo field = active[0].GetType().GetField(fxField, BindingFlags.NonPublic | BindingFlags.Instance);
            return (CHPoolable)field.GetValue(active[0]);
        }

        private static HeroSkillParams Params(params (string key, float value)[] pairs)
        {
            Dictionary<string, float> values = new Dictionary<string, float>();
            foreach ((string key, float value) pair in pairs)
            {
                values[pair.key] = pair.value;
            }
            return new HeroSkillParams(values);
        }
    }
}

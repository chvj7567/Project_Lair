using System;
using System.Collections.Generic;
using Lair.Card;
using Lair.Character;
using Lair.Data;
using UnityEngine;

namespace Lair.RunMode
{
    //# 런 티어 강타 (run-roguelike-build §5.6) — 티어 1 이상인 종이 영웅에게 N번째로 실제 피해를 줄 때마다 추가 피해를 직접 준다.
    //# MonsterTraitService 와 같은 훅 방식: 몬스터 구성 때마다 OnMonsterConfigured, 인스턴스당 구독 1회, Dispose 에서 해제. 전투 1판당 1개.
    //# 공격력 오버레이(PowerScale)를 바꾸지 않고 OnHit 을 다시 발행하지 않으므로 독·저주 누적이 두 번 걸리지 않는다.
    public sealed class RunStrikeService : IDisposable
    {
        //# 강타 순간 영웅 위치 타격 연출 크기 — 티어 1/2/3 (§5.6 표시). 기존 HitImpact 만 재사용한다.
        private static readonly float[] TierFxScale = { 1.5f, 1.8f, 2.2f };

        //# 종 단위 공유 카운터 — 같은 종 몬스터의 적중을 합산한다.
        private sealed class State
        {
            public int Hits;
            public float ExtraRatio;
            public float FxScale;
            public int Count;
        }

        private sealed class Hook
        {
            public MeleeAttacker Attacker;
            public Action<IHealth, int> Handler;
        }

        private readonly Health _hero;
        private readonly IDamageColorSink _colorSink;
        private readonly Dictionary<EMonster, State> _states = new Dictionary<EMonster, State>();
        private readonly Dictionary<GameObject, Hook> _hooks = new Dictionary<GameObject, Hook>();

        public RunStrikeService(IRunSession session, RunDatabase db, FormationDatabase formation, Health hero, IDamageColorSink colorSink)
        {
            _hero = hero;
            _colorSink = colorSink;
            if (db == null || db.Shop == null || formation == null)
                return;
            foreach (ERace race in db.Races)
            {
                int tier = session.TierOf(race);
                IReadOnlyList<EMonster> members = formation.MonstersOf(race);
                if (tier < 1 || members.Count == 0 || db.Shop.TryGetStrike(race, tier, out RunStrikeRule rule) == false)
                    continue;
                _states[members[0]] = new State
                {
                    Hits = rule.Hits,
                    ExtraRatio = rule.ExtraRatio,
                    FxScale = TierFxScale[Math.Min(tier, TierFxScale.Length) - 1],
                };
            }
        }

        //# 강타가 켜진 종이 하나라도 있는가.
        public bool HasAny => _states.Count > 0;

        //# 스폰·소급마다 호출 — 강타가 없는 종은 무시, 같은 GameObject 는 한 번만 구독한다(풀 재사용).
        public void OnMonsterConfigured(GameObject monster, EMonster species)
        {
            if (monster == null || _states.TryGetValue(species, out State state) == false || _hooks.ContainsKey(monster))
                return;
            MeleeAttacker attacker = monster.GetComponent<MeleeAttacker>();
            if (attacker == null)
                return;
            Hook hook = new Hook { Attacker = attacker };
            hook.Handler = (target, amount) => HandleDamageDealt(state, attacker, target, amount);
            attacker.OnDamageDealt += hook.Handler;
            _hooks[monster] = hook;
        }

        //# 영웅에게 실제 피해가 들어간 적중만 센다(무적·회피로 0 이면 제외). 영웅이 죽었으면 더 세지 않는다.
        private void HandleDamageDealt(State state, MeleeAttacker attacker, IHealth target, int amount)
        {
            if (amount <= 0 || _hero == null || _hero.IsAlive == false || ReferenceEquals(target, _hero) == false)
                return;
            ++state.Count;
            if (state.Count < state.Hits)
                return;
            state.Count = 0;
            int damage = Math.Max(1, Mathf.RoundToInt(attacker.Power * attacker.PowerScale * state.ExtraRatio));
            Vector3 position = _hero.transform.position;
            //# 색 스탬프는 TakeDamage 가 OnChanged 를 발행하기 전에 찍는다.
            _colorSink?.StampDamageColor(HitFeedbackPalette.Strike);
            _hero.TakeDamage(damage);
            HeroSkillFx.SpawnAt(EVisual.HitImpact, position, state.FxScale);
            HeroSkillFx.PlaySound(EAudio.Hit);
        }

        public void Dispose()
        {
            foreach (Hook hook in _hooks.Values)
            {
                if (hook.Attacker != null)
                {
                    hook.Attacker.OnDamageDealt -= hook.Handler;
                }
            }
            _hooks.Clear();
        }
    }
}

using System.Collections.Generic;
using ChvjUnityInfra;
using UnityEngine;

namespace Lair.Character
{
    //# 한 영웅의 스킬 3개가 공유하는 상태. 각 항목은 만든 스킬이 진행시키고 지운다.
    public sealed class HeroSkillBoard
    {
        public readonly SkillMarks EarMarks = new SkillMarks();
        public readonly SkillMarks ThreadMarks = new SkillMarks();
        public readonly List<HeroSkillZone> Zones = new List<HeroSkillZone>();
        public int GuardStacks;
        //# 이동 스킬의 착지 처리가 아직 남음 — 그동안 어떤 스킬도 새로 시전하지 않는다.
        public bool LandingPending;

        private readonly List<ISkillTarget> _buffer = new List<ISkillTarget>();

        //# owner 가 만든 지대만 dt 진행 — 틱 피해를 주고 수명이 끝난 지대를 제거.
        public void TickZones(object owner, ICombatSkillContext ctx, float dt)
        {
            for (int i = Zones.Count - 1; i >= 0; --i)
            {
                HeroSkillZone zone = Zones[i];
                if (zone.Owner != owner)
                    continue;
                zone.Remain -= dt;
                zone.TickRemain -= dt;
                while (zone.TicksLeft > 0 && zone.TickRemain <= 0f)
                {
                    ctx.CollectTargets(_buffer, false);
                    foreach (ISkillTarget target in _buffer)
                    {
                        if (zone.Contains(target.Position, 1f))
                        {
                            ctx.Damage(target, zone.TickDamage);
                        }
                    }
                    zone.TicksLeft--;
                    zone.TickRemain += zone.TickInterval;
                }
                //# 폭발 예고에 잡힌 지대(Held)는 폭발까지 남긴다.
                if (zone.Held == false && zone.TicksLeft == 0 && zone.Remain <= 0.0001f)
                {
                    RemoveZone(zone);
                }
            }
        }

        public void RemoveZone(HeroSkillZone zone)
        {
            SkillFx.Release(zone.Fx);
            Zones.Remove(zone);
        }

        public void RemoveZones(object owner)
        {
            for (int i = Zones.Count - 1; i >= 0; --i)
            {
                if (Zones[i].Owner == owner)
                {
                    RemoveZone(Zones[i]);
                }
            }
        }
    }

    //# 바닥에 남는 지대 — Start 와 End 가 같으면 원, 다르면 선(캡슐). TickDamage 0 이면 피해 없는 지대.
    public sealed class HeroSkillZone
    {
        public object Owner;
        public Vector3 Start;
        public Vector3 End;
        public float Radius;
        public float Remain;
        public float TickInterval;
        public float TickRemain;
        public int TicksLeft;
        public int TickDamage;
        public bool Held;
        public readonly List<CHPoolable> Fx = new List<CHPoolable>();

        public bool Contains(Vector3 position, float widthMul) => SkillGeometry.InCapsule(position, Start, End, Radius * widthMul);
    }

    //# 몬스터 표식(귀울림·실) — 대상별 남은 시간. 죽거나 풀로 돌아간 대상은 제거.
    public sealed class SkillMarks
    {
        private readonly Dictionary<ISkillTarget, float> _remain = new Dictionary<ISkillTarget, float>();
        private readonly List<ISkillTarget> _keys = new List<ISkillTarget>();

        public void Set(ISkillTarget target, float seconds) => _remain[target] = seconds;

        public bool Has(ISkillTarget target) => _remain.ContainsKey(target) && target.IsAlive;

        public void Remove(ISkillTarget target) => _remain.Remove(target);

        public void Clear() => _remain.Clear();

        public void Tick(float dt)
        {
            _keys.Clear();
            _keys.AddRange(_remain.Keys);
            foreach (ISkillTarget target in _keys)
            {
                float left = _remain[target] - dt;
                if (left <= 0f || target.IsAlive == false)
                {
                    _remain.Remove(target);
                    continue;
                }
                _remain[target] = left;
            }
        }

        //# 남은 시간이 가장 긴(가장 최근에 건) 살아 있는 대상.
        public bool TryGetLatest(out ISkillTarget latest)
        {
            latest = null;
            float best = 0f;
            foreach (KeyValuePair<ISkillTarget, float> pair in _remain)
            {
                if (pair.Value > best && pair.Key.IsAlive)
                {
                    best = pair.Value;
                    latest = pair.Key;
                }
            }
            return latest != null;
        }
    }
}

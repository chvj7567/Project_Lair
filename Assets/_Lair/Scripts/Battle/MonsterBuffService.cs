using System.Collections.Generic;
using Lair.Character;
using Lair.Data;
using UnityEngine;

namespace Lair.Battle
{
    //# 모든 몬스터에 글로벌 버프를 매 tick 재적용. HeroAuraRunner 의 몬스터판.
    //# "상태 보존" 이 아니라 "매 tick 강제" — 중간 스폰 몬스터도 자동 포함, 만료 시 자연 복원.
    public class MonsterBuffService
    {
        private class Buff { public EMonsterBuff Type; public float Remain; }

        private readonly List<Buff> _buffs = new();

        //# 카드 리뉴얼 v0.6 — EMonsterBuff 의 적용 종 한정 매핑.
        //# 미지정 buff 는 "전체 종" — 기존 Frenzy/IronWill/BerserkPower 동작 보존.
        private static readonly Dictionary<EMonsterBuff, HashSet<EMonster>> TargetTypes
            = new Dictionary<EMonsterBuff, HashSet<EMonster>>
            {
                { EMonsterBuff.GuardianRage, new HashSet<EMonster> { EMonster.Wisp, EMonster.Wraith } },
                { EMonsterBuff.ToughHide,    new HashSet<EMonster> { EMonster.Wisp, EMonster.Wraith } },
            };

        //# 유물 값 오버레이(relic-rework §4.3) — 개전 버프·잃은 HP 비례 강화의 현재 배율. 매 tick 리셋·활성 버프 곱 "뒤"에 곱해 다음 tick 에 덮이지 않는다.
        private float _relicPowerMul = 1f;
        private float _relicSpeedMul = 1f;

        public void SetRelicOverlay(float powerMul, float speedMul)
        {
            _relicPowerMul = powerMul;
            _relicSpeedMul = speedMul;
        }

        public bool IsActive(EMonsterBuff type)
        {
            foreach (Buff b in _buffs) if (b.Type == type) return true;
            return false;
        }

        //# 같은 type 이 있으면 Remain 을 더 큰 값으로 연장.
        //# 카드 리뉴얼 v0.6 — duration < 0 면 영구 (Tick 에서 Remain 감소 X).
        public void AddBuff(EMonsterBuff type, float duration)
        {
            foreach (Buff b in _buffs)
            {
                if (b.Type == type)
                {
                    if (b.Remain < 0f || duration < 0f) b.Remain = -1f;
                    else b.Remain = Mathf.Max(b.Remain, duration);
                    return;
                }
            }
            _buffs.Add(new Buff { Type = type, Remain = duration < 0f ? -1f : duration });
        }

        //# 1) 만료 제거 2) 전체 몬스터 스케일 base 리셋 3) 활성 버프 곱셈 적용 (적용 종 한정).
        public void Tick(float dt)
        {
            for (int i = _buffs.Count - 1; i >= 0; --i)
            {
                //# 카드 리뉴얼 v0.6 — Remain < 0 은 영구 buff. 감소·제거 X.
                if (_buffs[i].Remain < 0f) continue;
                _buffs[i].Remain -= dt;
                if (_buffs[i].Remain <= 0f) _buffs.RemoveAt(i);
            }

            foreach (CharacterRegistry.Entry e in CharacterRegistry.Monsters)
            {
                if (e?.Transform == null) continue;
                MeleeAttacker atk = e.Transform.GetComponent<MeleeAttacker>();
                Health hp  = e.Transform.GetComponent<Health>();
                SimpleMover mv = e.Transform.GetComponent<SimpleMover>();
                MonsterTag tag = e.Transform.GetComponent<MonsterTag>();
                //# 매 tick 오버레이 리셋. 이후 활성 buff 가 다시 곱연산.
                if (atk != null) { atk.CooldownScale = 1f; atk.PowerScale = 1f; }
                if (hp  != null)
                {
                    hp.DamageTakenScale = 1f;
                    //# [B1] HpMaxScale 도 매 tick 리셋. setter 가 비율 보존 로직을 자동 처리.
                    hp.HpMaxScale = 1f;
                }
                if (mv  != null) mv.SpeedScale = 1f;

                foreach (Buff b in _buffs)
                {
                    //# 적용 종 한정 매핑이 있으면 tag.Key 가 그 집합에 들어있을 때만 적용.
                    if (TargetTypes.TryGetValue(b.Type, out HashSet<EMonster> allowed))
                    {
                        if (tag == null || allowed.Contains(MonsterGrades.BaseOf(tag.Key)) == false) continue;
                    }

                    switch (b.Type)
                    {
                        case EMonsterBuff.Frenzy:
                            if (atk != null)
                            {
                                atk.CooldownScale *= 0.67f;
                            }
                            break;
                        case EMonsterBuff.IronWill:
                            if (hp != null)
                            {
                                hp.DamageTakenScale *= 0.7f;
                            }
                            break;
                        case EMonsterBuff.BerserkPower:
                            if (atk != null)
                            {
                                atk.PowerScale *= 3f;
                            }
                            break;
                        case EMonsterBuff.GuardianRage:
                            //# 적용 종 한정 {Wisp, Wraith} (위 TargetTypes 매핑으로 필터).
                            //# 받는 데미지 ×0.5 만 (구 HP ×2.0 제거 — SO description "받는 데미지 -50%" 와 정합, spec 2026-06-01).
                            if (hp != null)
                            {
                                hp.DamageTakenScale *= 0.5f;
                            }
                            break;
                        case EMonsterBuff.ToughHide:
                            //# 카드 리뉴얼 v0.6 — Tank 한정 {Wisp, Wraith}: 받는 데미지 ×0.75 영구.
                            //# AddBuff(ToughHide, duration<0) 으로 영구 등록 시 매 tick 유지.
                            if (hp != null)
                            {
                                hp.DamageTakenScale *= 0.75f;
                            }
                            break;
                        case EMonsterBuff.SwarmSpeed:
                            //# 카드 리뉴얼 v0.6 [B2] — Slow 카드의 이중 효과 (모든 몬스터 이동속도 ×1.3 시한).
                            //# 적용 종 한정 없음 (TargetTypes 매핑에 미등록 → "전체 종") — 기획서 §3.4 #7 단정.
                            if (mv != null)
                            {
                                mv.SpeedScale *= 1.3f;
                            }
                            break;
                    }
                }

                if (atk != null)
                {
                    atk.PowerScale *= _relicPowerMul;
                }
                if (mv != null)
                {
                    mv.SpeedScale *= _relicSpeedMul;
                }
            }
        }
    }
}

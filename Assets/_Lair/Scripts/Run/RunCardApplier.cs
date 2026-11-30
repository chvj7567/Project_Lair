using System;
using System.Collections.Generic;
using Lair.Data;

namespace Lair.RunMode
{
    //# 런 카드·숨은 능력의 효과를 전투 표면(IRunBattleEffects)에 옮긴다 (run-roguelike-build §11.4). 전투 1판당 1개.
    public sealed class RunCardApplier
    {
        private readonly IRunBattleEffects _battle;
        private readonly IRunSession _session;
        private readonly RunDatabase _db;
        private readonly FormationDatabase _formation;
        //# 종족별로 지금 둥지에 반영한 성장 등급 — 전투 시작은 전부 풋내기.
        private readonly Dictionary<ERace, int> _grades = new Dictionary<ERace, int>();

        public RunCardApplier(IRunBattleEffects battle, IRunSession session, RunDatabase db, FormationDatabase formation)
        {
            _battle = battle;
            _session = session;
            _db = db;
            _formation = formation;
        }

        //# 획득 기록(SoulSlotService)이 끝난 뒤에 호출한다 — 성장 등급이 이번 카드까지 센다.
        //# replay = 전투 시작 인계 재적용 — 엽전(Coin)은 이미 받았으므로 다시 주지 않는다(§6.4 2번).
        public void ApplyCard(RunCard card, ERace? race, int grade, bool replay = false)
        {
            bool scalable = card.Category == ERunCardCategory.Boost;
            float effectMul = scalable ? _db.EffectMulOf(grade) : 1f;
            IReadOnlyList<ERace> targets = race.HasValue ? new[] { race.Value }
                : card.Target == ERunTarget.Team ? _session.JoinedRaces : (IReadOnlyList<ERace>)card.Races;

            foreach (RunOp op in card.Ops)
            {
                float value = scalable ? RunCardScale.Apply(op.Value, effectMul) : op.Value;
                if (op.Op == ERunOp.Coin)
                {
                    if (replay == false)
                    {
                        _session.AddCoins((int)Math.Round(value));
                    }
                    continue;
                }
                foreach (ERace target in targets)
                {
                    if (op.OnlyRace.HasValue && op.OnlyRace.Value != target)
                        continue;
                    ApplyOp(target, op.Op, value);
                }
            }
            if (card.ShotFx.HasValue)
            {
                foreach (ERace target in targets)
                {
                    if (TryBaseMonster(target, out EMonster monster))
                    {
                        _battle.SetRunShotFx(monster, card.ShotFx.Value);
                    }
                }
            }
            SyncGrowth();
        }

        //# 종류 보너스 (§5.5) — 전투 시작에 1회, 출전(둥지 1곳 이상) 몬스터 전부의 HP·공격력에 곱한다. 배율이 1 이하면 아무것도 하지 않는다.
        public void ApplySpeciesBonus()
        {
            RunTeamBonus bonus = RunSpeciesBonusRules.Resolve(_db, _session.ActiveRaceCount);
            if (bonus.HpMul <= 1f && bonus.PowerMul <= 1f)
                return;
            foreach (ERace race in _session.JoinedRaces)
            {
                if (_session.NestCountOf(race) == 0)
                    continue;
                ApplyOp(race, ERunOp.HpMul, bonus.HpMul);
                ApplyOp(race, ERunOp.PowerMul, bonus.PowerMul);
            }
        }

        //# 숨은 능력 보상 — 보유 카드 수·성장 등급에는 넣지 않는다.
        public void ApplySecret(RunSecret secret)
        {
            foreach (RunOp op in secret.Rewards)
            {
                ApplyOp(secret.Race, op.Op, op.Value);
            }
        }

        private void ApplyOp(ERace race, ERunOp op, float value)
        {
            if (TryBaseMonster(race, out EMonster monster) == false)
                return;
            switch (op)
            {
                case ERunOp.HpMul: _battle.RegisterMonsterTypeBuff(monster, EMonsterStatKind.Hp, value); break;
                case ERunOp.PowerMul: _battle.RegisterMonsterTypeBuff(monster, EMonsterStatKind.Power, value); break;
                case ERunOp.CooldownMul: _battle.RegisterMonsterTypeBuff(monster, EMonsterStatKind.Cooldown, value); break;
                case ERunOp.RangeMul: _battle.RegisterMonsterTypeBuff(monster, EMonsterStatKind.Range, value); break;
                case ERunOp.MoveSpeedMul: _battle.RegisterMonsterTypeBuff(monster, EMonsterStatKind.MoveSpeed, value); break;
                case ERunOp.DamageTakenMul: _battle.RegisterMonsterTypeBuff(monster, EMonsterStatKind.DamageTaken, value); break;
                case ERunOp.PoisonDamageMul: _battle.RegisterMonsterTypeBuff(monster, EMonsterStatKind.PoisonDamage, value); break;
                case ERunOp.PoisonStackAdd: _battle.AddPlagueToxinMaxStack((int)Math.Round(value)); break;
                case ERunOp.PeriodMul: _battle.ScaleSpawnerPeriodForType(monster, value); break;
                case ERunOp.OutputAdd:
                    for (int i = 0; i < (int)Math.Round(value); ++i)
                    {
                        _battle.IncrementSpawnerOutput(monster);
                    }
                    break;
                case ERunOp.SizeMul: _battle.ScaleRunMonsterSize(monster, value); break;
                case ERunOp.TraitTier: _battle.SetRunTraitTier(monster, (int)Math.Round(value)); break;
            }
        }

        //# 성장 등급이 오른 종족의 둥지 출력을 그 등급 몬스터로 바꾼다. 합류 보정만으로 오른 등급도 카드 획득 없이 반영하도록 전투 시작에도 부른다.
        public void SyncGrowth()
        {
            foreach (ERace race in _session.JoinedRaces)
            {
                int grade = RunGrowth.GradeOf(_session.CardCountOf(race), _db.Config.growthCardCounts);
                int applied = _grades.TryGetValue(race, out int found) ? found : MonsterGrades.MinGrade;
                if (grade == applied || TryBaseMonster(race, out EMonster monster) == false)
                    continue;
                IReadOnlyList<EMonster> members = _formation.MonstersOf(race);
                _grades[race] = grade;
                _battle.ReplaceSpawnerOutput(monster, members[Math.Min(grade, members.Count) - 1]);
            }
        }

        private bool TryBaseMonster(ERace race, out EMonster monster)
        {
            IReadOnlyList<EMonster> members = _formation.MonstersOf(race);
            monster = members.Count > 0 ? members[0] : default;
            return members.Count > 0;
        }
    }
}

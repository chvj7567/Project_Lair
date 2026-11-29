using System;
using System.Collections.Generic;
using Lair.Data;

namespace Lair.Meta
{
    //# 장착 유물 → 전투 시작 스냅샷 집계 (relics §6.1, relic-rework §2.2). MetaBattleBonus 와 같은 모양 — 전투 중 장착은 변하지 않으므로 1회 집계.
    //# Unity 비의존. DB 에 없는 id·장착 칸 밖은 무시, 효과값은 고정값(중첩 없음).
    public class RelicBattleBonus
    {
        //# 곱 하한 — 능력치 배율·스포너 주기가 이보다 내려가지 않는다(설계 방어, relics §6.3).
        public const float MulFloor = 0.5f;
        //# 영웅 공격력 배율 하한 — 감소 유물이 늘어도 0 이 되지 않게(설계 방어).
        public const float AttackFactorFloor = 0.1f;

        public struct LightningSpec
        {
            public float IntervalSec;
            public float HpRatio;
        }

        //# 개전 버프 — 전투 시작 후 DurationSec 동안 몬스터 Stat(Power/MoveSpeed)에 x(1+Amount).
        public struct OpeningBuffSpec
        {
            public float DurationSec;
            public EMonsterStatKind Stat;
            public float Amount;
        }

        //# 잃은 HP 비례 강화 — 영웅이 잃은 HP 가 StepFraction 의 정수배에 이를 때마다 Stat 에 AmountPerStep 가산.
        public struct LostHpEmpowerSpec
        {
            public EMonsterStatKind Stat;
            public float StepFraction;
            public float AmountPerStep;
        }

        private readonly Dictionary<EMonsterStatKind, float> _statMuls = new Dictionary<EMonsterStatKind, float>();
        private float _spawnerPeriodMul = 1f;
        private float _attackDownAmount;

        public static RelicBattleBonus None => new RelicBattleBonus();

        public float SpawnerPeriodMul => Math.Max(MulFloor, _spawnerPeriodMul);
        public float SpawnPreludeAdvanceSec { get; private set; }
        public float HeroBurnRatioPerSec { get; private set; }
        public List<LightningSpec> Lightnings { get; } = new List<LightningSpec>();
        public List<OpeningBuffSpec> OpeningBuffs { get; } = new List<OpeningBuffSpec>();
        public List<LostHpEmpowerSpec> LostHpEmpowers { get; } = new List<LostHpEmpowerSpec>();
        //# 2배속 유물 장착 시 목표 속도(speedScale), 미장착 0.
        public float BattleSpeedScale { get; private set; }
        public float SoulBonus { get; private set; }
        public float XpBonus { get; private set; }
        public float LoseSoulBonus { get; private set; }

        public bool HasBattleSpeed => BattleSpeedScale > 0f;

        //# 영웅 공격력 감소 유물이 있을 때만 true — 값은 HeroAttackFactor.
        public bool HasHeroAttackDown => _attackDownAmount > 0f;
        public float HeroAttackFactor => Math.Max(AttackFactorFloor, 1f - _attackDownAmount);

        public float GetStatMul(EMonsterStatKind kind)
            => _statMuls.TryGetValue(kind, out float mul) ? Math.Max(MulFloor, mul) : 1f;

        //# 장착한 유물만 집계 — 보유·미장착 유물은 효과 0.
        public static RelicBattleBonus From(MetaProfile profile, RelicDatabase db)
        {
            RelicBattleBonus bonus = new RelicBattleBonus();
            if (profile == null || db == null)
                return bonus;

            foreach (string relicId in RelicEquipment.EquippedIds(profile, db))
            {
                bonus.AddRelic(db, relicId, false);
            }
            return bonus;
        }

        //# 런 전용 유물(run-roguelike-build §5.7) — 메타 유물 데이터·프로필과 무관하게 영웅 쪽 2종과 출정 북 값만 채운다.
        //# 몬스터 스탯형(쇠말뚝 부적)은 하한 0.5 에 걸려 0 이 못 되므로 여기 넣지 않고 전투가 직접 곱한다.
        public static RelicBattleBonus FromRun(IEnumerable<RunRelicDef> relics)
        {
            RelicBattleBonus bonus = new RelicBattleBonus();
            foreach (RunRelicDef relic in relics)
            {
                switch (relic.EffectKind)
                {
                    case ERelicEffectKind.HeroBurn:
                        bonus.HeroBurnRatioPerSec += relic.Param("hpRatioPerSec");
                        break;
                    case ERelicEffectKind.HeroAttackDown:
                        bonus._attackDownAmount += relic.Param("amount");
                        break;
                    case ERelicEffectKind.SpawnPrelude:
                        bonus.SpawnPreludeAdvanceSec += relic.Param("advanceSec");
                        break;
                }
            }
            return bonus;
        }

        //# 데일리 공정성 (daily-challenge §3, D-4) — 장착 유물은 보상·배속 효과만 남기고, 오늘의 유물 2개를 이 판에만 전부 더한다.
        public static RelicBattleBonus FromDaily(MetaProfile profile, RelicDatabase db, string relicA, string relicB)
        {
            RelicBattleBonus bonus = new RelicBattleBonus();
            if (db == null)
                return bonus;
            foreach (string relicId in RelicEquipment.EquippedIds(profile, db))
            {
                bonus.AddRelic(db, relicId, true);
            }
            bonus.AddRelic(db, relicA, false);
            bonus.AddRelic(db, relicB, false);
            return bonus;
        }

        //# 데일리에서 개인 유물 중 유지되는 효과 — 2배속(게임 시간 기준이라 결과 불변)과 보상 가산(순위 무관).
        public static bool IsKeptInDaily(ERelicEffectKind kind)
        {
            return kind == ERelicEffectKind.BattleSpeed || kind == ERelicEffectKind.SoulBonus
                || kind == ERelicEffectKind.XpBonus || kind == ERelicEffectKind.LoseSoulBonus;
        }

        private void AddRelic(RelicDatabase db, string relicId, bool dailyPersonal)
        {
            RelicData data = db.Get(relicId);
            if (data == null)
                return;
            foreach (RelicEffectData effect in data.Effects)
            {
                if (dailyPersonal && IsKeptInDaily(effect.Kind) == false)
                    continue;
                Accumulate(effect);
            }
        }

        private void Accumulate(RelicEffectData effect)
        {
            switch (effect.Kind)
            {
                case ERelicEffectKind.MonsterStat:
                {
                    int statValue = (int)effect.Get("statKind");
                    if (Enum.IsDefined(typeof(EMonsterStatKind), statValue) == false)
                        return;
                    EMonsterStatKind kind = (EMonsterStatKind)statValue;
                    float mul = 1f + effect.Get("amount");
                    _statMuls[kind] = (_statMuls.TryGetValue(kind, out float current) ? current : 1f) * mul;
                    break;
                }
                case ERelicEffectKind.SpawnerPeriod:
                    _spawnerPeriodMul *= 1f + effect.Get("amount");
                    break;
                case ERelicEffectKind.SpawnPrelude:
                    SpawnPreludeAdvanceSec += effect.Get("advanceSec");
                    break;
                case ERelicEffectKind.HeroBurn:
                    HeroBurnRatioPerSec += effect.Get("hpRatioPerSec");
                    break;
                case ERelicEffectKind.HeroLightning:
                    Lightnings.Add(new LightningSpec
                    {
                        IntervalSec = effect.Get("intervalSec"),
                        HpRatio = effect.Get("hpRatio"),
                    });
                    break;
                case ERelicEffectKind.HeroAttackDown:
                    _attackDownAmount += effect.Get("amount");
                    break;
                case ERelicEffectKind.OpeningBuff:
                {
                    int statValue = (int)effect.Get("statKind");
                    if (Enum.IsDefined(typeof(EMonsterStatKind), statValue) == false)
                        return;
                    OpeningBuffs.Add(new OpeningBuffSpec
                    {
                        DurationSec = effect.Get("durationSec"),
                        Stat = (EMonsterStatKind)statValue,
                        Amount = effect.Get("amount"),
                    });
                    break;
                }
                case ERelicEffectKind.LostHpEmpower:
                {
                    int statValue = (int)effect.Get("statKind");
                    if (Enum.IsDefined(typeof(EMonsterStatKind), statValue) == false)
                        return;
                    LostHpEmpowers.Add(new LostHpEmpowerSpec
                    {
                        Stat = (EMonsterStatKind)statValue,
                        StepFraction = effect.Get("stepFraction"),
                        AmountPerStep = effect.Get("amountPerStep"),
                    });
                    break;
                }
                case ERelicEffectKind.BattleSpeed:
                    BattleSpeedScale = Math.Max(BattleSpeedScale, effect.Get("speedScale"));
                    break;
                case ERelicEffectKind.SoulBonus:
                    SoulBonus += effect.Get("amount");
                    break;
                case ERelicEffectKind.XpBonus:
                    XpBonus += effect.Get("amount");
                    break;
                case ERelicEffectKind.LoseSoulBonus:
                    LoseSoulBonus += effect.Get("amount");
                    break;
            }
        }

        //# 보상 가산 (relics §6.4) — 승리: 소울 x(1+SoulBonus), XP x(1+XpBonus). 패배: 소울 x(1+SoulBonus+LoseSoulBonus) 합산 후 1회 floor, XP 는 XpBonus 만.
        public SoulReward ApplyReward(SoulReward reward, bool win)
        {
            double soulRate = 1.0 + SoulBonus + (win ? 0.0 : LoseSoulBonus);
            double xpRate = 1.0 + XpBonus;
            return new SoulReward
            {
                Souls = FloorScaled(reward.Souls, soulRate),
                Xp = FloorScaled(reward.Xp, xpRate),
            };
        }

        //# 부동소수 오차로 정수 경계가 한 칸 내려가지 않도록 아주 작은 보정 후 floor.
        private static int FloorScaled(int value, double rate)
        {
            //# 비율의 float 합산 오차(예: 0.52499998)를 6자리 반올림으로 제거한 뒤 내림 — 값 크기와 무관하게 안전.
            return (int)Math.Floor(value * Math.Round(rate, 6) + 1e-6);
        }
    }
}

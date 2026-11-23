using System;
using System.Collections.Generic;
using Lair.Data;

namespace Lair.Meta
{
    public enum ERelicDropOutcome
    {
        NoCandidates,   //# 영웅 드랍 테이블이 비어 있음 — 굴리지 않음(연패 카운터 불변)
        Missed,         //# 굴렸으나 미획득
        Acquired,       //# 미보유 유물 획득(빈 칸이 있으면 자동 장착)
        Dissolved,      //# 이미 가진 유물이 뽑혀 등급별 조각으로 분해 (relic-rework §2.3). "획득"으로 본다
    }

    //# 드랍 굴림 결과 — 결과창 ResultPopupArg 로 옮길 확정값.
    public struct RelicDropResult
    {
        public ERelicDropOutcome Outcome;
        public string RelicId;            //# Acquired·Dissolved 일 때 유효
        public bool IsNew;                //# 처음 얻은 유물인가 (Acquired 는 항상 true)
        public bool AutoEquipped;         //# Acquired 이고 빈 칸에 자동 장착됐는가
        public bool ShowNextChance;       //# 승리 + 미획득
        public int NextWinChancePercent;  //# 다음 승리의 예상 확률(정수 %)
        public int ShardAmount;           //# Dissolved 일 때만 유효 — 지급 조각
        public ERelicRarity ShardRarity;  //# Dissolved 일 때만 유효 — 분해된 유물의 등급

        public bool Acquired => Outcome == ERelicDropOutcome.Acquired;
        public bool IsDissolved => Outcome == ERelicDropOutcome.Dissolved;
    }

    //# 유물 드랍 굴림 순수 함수 (relics §2, relic-rework §2.3). 난수원 주입(Func<float> [0,1)) — 단위 테스트·시뮬레이터 재현용. Unity 비의존.
    public static class RelicDropRoller
    {
        //# 이번 굴림의 확률. 승리: stage x diff + pity (보유 0개면 1.0), 패배: stage x diff x lossMul (pity 미사용). maxChance 로 절단.
        public static float ComputeChance(RelicDatabase db, MetaProfile profile, int chapterId, int stageIndex, int difficulty, bool win)
        {
            RelicConfigRow cfg = db.Config;
            float baseChance = db.StageDropChance(chapterId, stageIndex) * db.DifficultyChanceMul(difficulty);
            if (win == false)
                return Clamp(baseChance * cfg.lossChanceMul, 0f, cfg.maxChance);

            if (OwnsAnyKnownRelic(db, profile) == false)
                return 1f;
            float pity = Math.Min(cfg.pityMaxBonus, Math.Max(0, profile.RelicMissStreak) * cfg.pityPerMiss);
            return Clamp(baseChance + pity, 0f, cfg.maxChance);
        }

        //# 한 번 굴리고 profile 을 갱신한다(Relics, EquippedRelics, RelicMissStreak, 조각). 영웅 테이블이 비면 아무것도 바꾸지 않는다.
        //# 뽑힌 유물이 보유 중이면 growth 의 shardAmount 만큼 조각으로 분해(growth 가 없으면 0). 난수는 등급 1 + 유물 1 회 소비.
        public static RelicDropResult Roll(RelicDatabase db, MetaProfile profile, string heroId, int chapterId, int stageIndex,
            int difficulty, bool win, Func<float> rng, GrowthDatabase growth = null)
        {
            if (db == null || profile == null || rng == null)
                return new RelicDropResult { Outcome = ERelicDropOutcome.NoCandidates };

            List<Relic_DropRow> table = TableOf(db, heroId);
            if (table.Count == 0)
                return new RelicDropResult { Outcome = ERelicDropOutcome.NoCandidates };

            float chance = ComputeChance(db, profile, chapterId, stageIndex, difficulty, win);
            if (rng() >= chance)
            {
                if (win)
                {
                    profile.RelicMissStreak++;
                }
                return new RelicDropResult
                {
                    Outcome = ERelicDropOutcome.Missed,
                    ShowNextChance = win,
                    NextWinChancePercent = win ? (int)Math.Round(ComputeChance(db, profile, chapterId, stageIndex, difficulty, true) * 100f) : 0,
                };
            }

            profile.RelicMissStreak = 0;
            return Grant(db, profile, table, difficulty, rng, growth);
        }

        //# 데일리 첫 승리 확정 굴림 (daily-challenge §7.1) — 확률 단계를 건너뛰고(chance 1.0) 등급 → 유물 추첨만 한다.
        //# RelicMissStreak 은 읽지도 쓰지도 않는다(챕터 판의 천장 진행 보존). 영웅 테이블이 비면 NoCandidates(E-12). 보유 중이면 분해.
        public static RelicDropResult RollGuaranteed(RelicDatabase db, MetaProfile profile, string heroId, int difficulty, Func<float> rng, GrowthDatabase growth = null)
        {
            if (db == null || profile == null || rng == null)
                return new RelicDropResult { Outcome = ERelicDropOutcome.NoCandidates };

            List<Relic_DropRow> table = TableOf(db, heroId);
            if (table.Count == 0)
                return new RelicDropResult { Outcome = ERelicDropOutcome.NoCandidates };
            return Grant(db, profile, table, difficulty, rng, growth);
        }

        //# 성공한 굴림의 등급 → 유물 추첨 후 획득(+자동 장착) 또는 분해.
        private static RelicDropResult Grant(RelicDatabase db, MetaProfile profile, List<Relic_DropRow> table, int difficulty, Func<float> rng, GrowthDatabase growth)
        {
            ERelicRarity rarity = PickRarity(db, table, difficulty, rng);
            List<Relic_DropRow> pool = table.FindAll(c => db.Get(c.relicId).Rarity == rarity);
            Relic_DropRow picked = PickInPool(pool, rng);
            RelicData data = db.Get(picked.relicId);

            if (profile.AddRelic(picked.relicId))
            {
                return new RelicDropResult
                {
                    Outcome = ERelicDropOutcome.Acquired,
                    RelicId = picked.relicId,
                    IsNew = true,
                    AutoEquipped = RelicEquipment.TryAutoEquip(profile, db, picked.relicId),
                };
            }

            int amount = growth != null ? growth.ShardAmount(data.Rarity) : 0;
            profile.AddCurrency(ECurrency.RelicShard, amount);
            return new RelicDropResult
            {
                Outcome = ERelicDropOutcome.Dissolved,
                RelicId = picked.relicId,
                ShardAmount = amount,
                ShardRarity = data.Rarity,
            };
        }

        //# 영웅 드랍 테이블 전체(데이터가 있는 유물) — 보유 여부와 무관(relic-rework §2.3).
        private static List<Relic_DropRow> TableOf(RelicDatabase db, string heroId)
        {
            List<Relic_DropRow> rows = new List<Relic_DropRow>();
            foreach (Relic_DropRow drop in db.DropsOf(heroId))
            {
                if (db.Get(drop.relicId) != null)
                {
                    rows.Add(drop);
                }
            }
            return rows;
        }

        //# 1단계 — rows 에 있는 등급들 중 (baseWeight x 난이도 배율) 비례로 등급 하나. 난수 1회 소비.
        private static ERelicRarity PickRarity(RelicDatabase db, List<Relic_DropRow> rows, int difficulty, Func<float> rng)
        {
            ERelicRarity[] order = (ERelicRarity[])Enum.GetValues(typeof(ERelicRarity));
            List<ERelicRarity> present = new List<ERelicRarity>();
            List<float> weights = new List<float>();
            float total = 0f;
            foreach (ERelicRarity rarity in order)
            {
                bool any = rows.Exists(c => db.Get(c.relicId).Rarity == rarity);
                if (any == false)
                    continue;
                float w = db.RarityBaseWeight(rarity) * db.RarityWeightMul(difficulty, rarity);
                present.Add(rarity);
                weights.Add(w);
                total += w;
            }

            ERelicRarity chosen = present[present.Count - 1];
            float t = rng() * total;
            for (int i = 0; i < present.Count; ++i)
            {
                if (t < weights[i])
                {
                    chosen = present[i];
                    break;
                }
                t -= weights[i];
            }
            return chosen;
        }

        //# 2단계 — 그 등급 후보 중 weight 비례로 유물 하나. 난수 1회 소비.
        private static Relic_DropRow PickInPool(List<Relic_DropRow> pool, Func<float> rng)
        {
            float sum = 0f;
            foreach (Relic_DropRow row in pool)
            {
                sum += row.weight;
            }
            float r = rng() * sum;
            foreach (Relic_DropRow row in pool)
            {
                if (r < row.weight)
                    return row;
                r -= row.weight;
            }
            return pool[pool.Count - 1];
        }

        //# 첫 유물 보장 판정 — 보유 목록 기준(장착 여부와 무관, relic-rework §2.3).
        private static bool OwnsAnyKnownRelic(RelicDatabase db, MetaProfile profile)
        {
            if (profile.Relics == null)
                return false;
            foreach (RelicEntry entry in profile.Relics)
            {
                if (entry != null && entry.Stack >= 1 && db.Get(entry.RelicId) != null)
                    return true;
            }
            return false;
        }

        private static float Clamp(float v, float min, float max) => v < min ? min : (v > max ? max : v);
    }
}

using System;
using System.Collections.Generic;

namespace Lair.Data
{
    //# 티어 한 단계의 가격·강타 기준값 (RunShopItem_TierPrice + RunShopItem_TierEffect).
    public readonly struct RunTierStep
    {
        public readonly int Tier;
        public readonly int Price;
        public readonly int BaseHits;
        public readonly float ExtraRatio;

        public RunTierStep(int tier, int price, int baseHits, float extraRatio)
        {
            Tier = tier;
            Price = price;
            BaseHits = baseHits;
            ExtraRatio = extraRatio;
        }
    }

    //# (종, 티어)의 강타 규칙 — Hits 번째 적중마다 공격력 x ExtraRatio 추가 피해.
    public readonly struct RunStrikeRule
    {
        public readonly int Hits;
        public readonly float ExtraRatio;
        public readonly int NameKey;

        public RunStrikeRule(int hits, float extraRatio, int nameKey)
        {
            Hits = hits;
            ExtraRatio = extraRatio;
            NameKey = nameKey;
        }
    }

    //# 일반 칸 상품 정의. TierUp 은 Price 대신 RunShopDatabase.TierSteps 를 쓴다.
    public sealed class RunShopItemDef
    {
        public string Id;
        public ERunShopKind Kind;
        public int Weight;
        public int NameKey;
        public int DescKey;
        public int Price;        //# 단일 가격 상품만(TierUp 은 0)
        public float Value;      //# RunShopItem_Value — 행이 없는 상품은 0
        public int MaxPerNest;   //# RunShopItem_NestLimit — 0 = 한도 없음(행 없음)
    }

    //# 런 전용 유물 정의 + 효과 수치 표.
    public sealed class RunRelicDef
    {
        public string Id;
        public ERelicEffectKind EffectKind;
        public int Price;
        public int Weight;
        public int NameKey;
        public int DescKey;
        public readonly Dictionary<string, float> Params = new Dictionary<string, float>();

        public float Param(string key) => Params.TryGetValue(key, out float value) ? value : 0f;
    }

    //# 런 상점·티어 강타·유물 상인 데이터 조립 + 검증 (run-roguelike-build §9.3). Unity 비의존. 위반은 RunDatabase 가 모아 한 번에 던진다.
    public sealed class RunShopDatabase
    {
        //# EMonsterTierSheet T1~T3 와 같아야 하는 티어 수.
        public const int MaxTier = 3;
        private const float RatioEpsilon = 0.0001f;
        private const string HpRatioPerSec = "hpRatioPerSec";
        private const string Amount = "amount";
        private const string StatKind = "statKind";
        private const string AdvanceSec = "advanceSec";

        private readonly List<RunShopItemDef> _items = new List<RunShopItemDef>();
        private readonly Dictionary<string, RunShopItemDef> _itemById = new Dictionary<string, RunShopItemDef>();
        private readonly Dictionary<string, int> _singlePrice = new Dictionary<string, int>();
        private readonly SortedDictionary<int, int> _tierPrices = new SortedDictionary<int, int>();
        private readonly SortedDictionary<int, KeyValuePair<int, float>> _tierEffects = new SortedDictionary<int, KeyValuePair<int, float>>();
        private readonly SortedDictionary<int, RunTierStep> _steps = new SortedDictionary<int, RunTierStep>();
        private readonly Dictionary<ERace, Race_Run_StrikeRow> _strikes = new Dictionary<ERace, Race_Run_StrikeRow>();
        private readonly List<RunRelicDef> _relics = new List<RunRelicDef>();
        private readonly Dictionary<string, RunRelicDef> _relicById = new Dictionary<string, RunRelicDef>();

        public RunShopRow Shop { get; private set; }

        //# JSON 행 순서.
        public IReadOnlyList<RunShopItemDef> Items => _items;
        public IReadOnlyList<RunRelicDef> Relics => _relics;

        //# 티어 1..MaxTier 오름차순.
        public IEnumerable<RunTierStep> TierSteps => _steps.Values;

        public RunShopItemDef GetItem(string itemId) => itemId != null && _itemById.TryGetValue(itemId, out RunShopItemDef item) ? item : null;
        public RunRelicDef GetRelic(string relicId) => relicId != null && _relicById.TryGetValue(relicId, out RunRelicDef relic) ? relic : null;

        //# tier(1~MaxTier) 구매 단계 — 없으면 false.
        public bool TryGetTierStep(int tier, out RunTierStep step) => _steps.TryGetValue(tier, out step);

        //# 횟수 N = max(1, 반올림(baseHits x hitsScale)), 추가 배율 = N x extraRatio x powerFactor (§5.6). tier 0 이거나 데이터가 없으면 false.
        public bool TryGetStrike(ERace race, int tier, out RunStrikeRule rule)
        {
            rule = default;
            if (_strikes.TryGetValue(race, out Race_Run_StrikeRow strike) == false || _steps.TryGetValue(tier, out RunTierStep step) == false)
                return false;
            int hits = Math.Max(1, (int)Math.Floor(step.BaseHits * (double)strike.hitsScale + 0.5 + 1e-4));
            rule = new RunStrikeRule(hits, (float)(hits * (double)step.ExtraRatio * strike.powerFactor), strike.nameKey);
            return true;
        }

        //# 종의 강타 이름 문구 id — 행이 없으면 0.
        public int StrikeNameKey(ERace race) => _strikes.TryGetValue(race, out Race_Run_StrikeRow strike) ? strike.nameKey : 0;

        //# runRaces = Race_Run 의 종 전체(Strike 1:1 검증). stringExists 가 null 이면 문구 존재 검사만 생략.
        public static RunShopDatabase Load(RunShopDataSet data, IReadOnlyList<ERace> runRaces, Func<int, bool> stringExists, List<string> errors)
        {
            RunShopDatabase db = new RunShopDatabase();
            if (data == null || data.Shop == null)
            {
                errors.Add("런 상점 데이터(RunShop)가 비어 있음");
                return db;
            }
            db.Shop = data.Shop;
            db.LoadItems(data.Items, stringExists, errors);
            db.LoadPrices(data.Prices, errors);
            db.LoadTierPrices(data.TierPrices, errors);
            db.LoadTierEffects(data.TierEffects, errors);
            db.LoadValues(data.Values, errors);
            db.LoadNestLimits(data.NestLimits, errors);
            db.ValidateShop(runRaces, errors);
            db.ValidateItems(errors);
            db.ValidateTiers(errors);
            db.LoadStrikes(data.Strikes, runRaces, stringExists, errors);
            db.LoadRelics(data.Relics, stringExists, errors);
            db.LoadRelicParams(data.RelicParams, errors);
            db.ValidateRelics(errors);
            return db;
        }

        private static IEnumerable<T> Rows<T>(T[] rows) where T : class
        {
            foreach (T row in rows ?? Array.Empty<T>())
            {
                if (row != null)
                    yield return row;
            }
        }

        private void ValidateShop(IReadOnlyList<ERace> runRaces, List<string> errors)
        {
            if (Shop.generalSlotCount < 1 || Shop.generalSlotCount > _items.Count)
            {
                errors.Add($"RunShop generalSlotCount {Shop.generalSlotCount} 는 1~RunShopItem 행 수({_items.Count}) 여야 함");
            }
            if (Shop.recruitSlotCount < 0 || Shop.recruitSlotCount > runRaces.Count)
            {
                errors.Add($"RunShop recruitSlotCount {Shop.recruitSlotCount} 는 0~Race_Run 행 수({runRaces.Count}) 여야 함");
            }
            if (Shop.recruitPrice < 1 || Shop.recruitNewWeight < 1 || Shop.recruitOwnedWeight < 1)
            {
                errors.Add("RunShop recruitPrice·recruitNewWeight·recruitOwnedWeight 는 1 이상이어야 함");
            }
            if (Shop.refreshBaseCost < 0 || Shop.refreshStepCost < 0 || Shop.clearCoins < 0 || Shop.coinsPer10Sec < 0)
            {
                errors.Add("RunShop refreshBaseCost·refreshStepCost·clearCoins·coinsPer10Sec 는 0 이상이어야 함");
            }
        }

        private void LoadItems(RunShopItemRow[] rows, Func<int, bool> stringExists, List<string> errors)
        {
            foreach (RunShopItemRow row in Rows(rows))
            {
                if (string.IsNullOrEmpty(row.itemId) || _itemById.ContainsKey(row.itemId))
                {
                    errors.Add($"RunShopItem.json itemId '{row.itemId}' 가 비었거나 중복");
                    continue;
                }
                if (FormationDatabase.TryParseEnum(row.kind, out ERunShopKind kind) == false)
                {
                    errors.Add($"RunShopItem.json {row.itemId} kind '{row.kind}' 가 알 수 없는 값");
                    continue;
                }
                if (row.weight < 1)
                {
                    errors.Add($"RunShopItem.json {row.itemId} weight 는 1 이상이어야 함");
                }
                if (stringExists != null && (row.nameKey < 1 || stringExists(row.nameKey) == false || row.descKey < 1 || stringExists(row.descKey) == false))
                {
                    errors.Add($"RunShopItem.json {row.itemId} nameKey {row.nameKey}·descKey {row.descKey} 가 Strings_Ko 에 없음");
                }
                RunShopItemDef item = new RunShopItemDef { Id = row.itemId, Kind = kind, Weight = row.weight, NameKey = row.nameKey, DescKey = row.descKey };
                _items.Add(item);
                _itemById[row.itemId] = item;
            }
            int tierUps = 0;
            foreach (RunShopItemDef item in _items)
            {
                if (item.Kind == ERunShopKind.TierUp)
                {
                    ++tierUps;
                }
            }
            if (tierUps > 1)
            {
                errors.Add("RunShopItem.json TierUp 행은 최대 1개");
            }
        }

        private void LoadPrices(RunShopItem_PriceRow[] rows, List<string> errors)
        {
            foreach (RunShopItem_PriceRow row in Rows(rows))
            {
                RunShopItemDef item = GetItem(row.itemId);
                if (item == null || item.Kind == ERunShopKind.TierUp)
                {
                    errors.Add($"RunShopItem_Price.json itemId '{row.itemId}' 가 RunShopItem 에 없거나 TierUp 행(TierPrice 를 써야 함)");
                    continue;
                }
                if (_singlePrice.ContainsKey(row.itemId) || row.price < 1)
                {
                    errors.Add($"RunShopItem_Price.json {row.itemId} 가 중복이거나 price {row.price} < 1");
                    continue;
                }
                _singlePrice[row.itemId] = row.price;
                item.Price = row.price;
            }
        }

        private void LoadTierPrices(RunShopItem_TierPriceRow[] rows, List<string> errors)
        {
            foreach (RunShopItem_TierPriceRow row in Rows(rows))
            {
                RunShopItemDef item = GetItem(row.itemId);
                if (item == null || item.Kind != ERunShopKind.TierUp)
                {
                    errors.Add($"RunShopItem_TierPrice.json itemId '{row.itemId}' 가 TierUp 행이 아님");
                    continue;
                }
                if (row.tier < 1 || _tierPrices.ContainsKey(row.tier) || row.price < 1)
                {
                    errors.Add($"RunShopItem_TierPrice.json tier {row.tier} 가 1 미만·중복이거나 price {row.price} < 1");
                    continue;
                }
                _tierPrices[row.tier] = row.price;
            }
        }

        private void LoadTierEffects(RunShopItem_TierEffectRow[] rows, List<string> errors)
        {
            foreach (RunShopItem_TierEffectRow row in Rows(rows))
            {
                RunShopItemDef item = GetItem(row.itemId);
                if (item == null || item.Kind != ERunShopKind.TierUp)
                {
                    errors.Add($"RunShopItem_TierEffect.json itemId '{row.itemId}' 가 TierUp 행이 아님");
                    continue;
                }
                if (row.tier < 1 || _tierEffects.ContainsKey(row.tier))
                {
                    errors.Add($"RunShopItem_TierEffect.json tier {row.tier} 가 1 미만이거나 중복");
                    continue;
                }
                if (row.baseHits < 1 || row.extraRatio > 0f == false)
                {
                    errors.Add($"RunShopItem_TierEffect.json tier {row.tier} baseHits 는 1 이상, extraRatio 는 0 초과여야 함");
                    continue;
                }
                _tierEffects[row.tier] = new KeyValuePair<int, float>(row.baseHits, row.extraRatio);
            }
        }

        private void LoadValues(RunShopItem_ValueRow[] rows, List<string> errors)
        {
            HashSet<string> seen = new HashSet<string>();
            foreach (RunShopItem_ValueRow row in Rows(rows))
            {
                RunShopItemDef item = GetItem(row.itemId);
                if (item == null || seen.Add(row.itemId) == false || row.value > 0f == false)
                {
                    errors.Add($"RunShopItem_Value.json itemId '{row.itemId}' 가 RunShopItem 에 없거나 중복이거나 value 가 0 이하");
                    continue;
                }
                item.Value = row.value;
            }
        }

        private void LoadNestLimits(RunShopItem_NestLimitRow[] rows, List<string> errors)
        {
            HashSet<string> seen = new HashSet<string>();
            foreach (RunShopItem_NestLimitRow row in Rows(rows))
            {
                RunShopItemDef item = GetItem(row.itemId);
                if (item == null || seen.Add(row.itemId) == false || row.maxPerNest < 1)
                {
                    errors.Add($"RunShopItem_NestLimit.json itemId '{row.itemId}' 가 RunShopItem 에 없거나 중복이거나 maxPerNest 가 1 미만");
                    continue;
                }
                item.MaxPerNest = row.maxPerNest;
            }
        }

        //# 가격은 Price·TierPrice 중 정확히 하나, 종류별 필수 수치·한도 행.
        private void ValidateItems(List<string> errors)
        {
            foreach (RunShopItemDef item in _items)
            {
                if (item.Kind == ERunShopKind.TierUp)
                {
                    if (_tierPrices.Count == 0)
                    {
                        errors.Add($"RunShopItem {item.Id}(TierUp) 에 RunShopItem_TierPrice 행이 없음");
                    }
                    continue;
                }
                if (_singlePrice.ContainsKey(item.Id) == false)
                {
                    errors.Add($"RunShopItem {item.Id} 에 RunShopItem_Price 행이 없음");
                }
                bool needsValue = item.Kind != ERunShopKind.BoostCard;
                if (needsValue && item.Value > 0f == false)
                {
                    errors.Add($"RunShopItem {item.Id} 에 RunShopItem_Value 행이 없음");
                }
                if ((item.Kind == ERunShopKind.NestOutput || item.Kind == ERunShopKind.NestHaste) && item.MaxPerNest < 1)
                {
                    errors.Add($"RunShopItem {item.Id} 에 RunShopItem_NestLimit 행이 없음");
                }
                if (item.Kind == ERunShopKind.NestHaste && item.Value >= 1f)
                {
                    errors.Add($"RunShopItem {item.Id}(NestHaste) value 는 1 미만이어야 함(주기 배율)");
                }
                bool wholeCount = item.Kind == ERunShopKind.NestOutput || item.Kind == ERunShopKind.SoulShard || item.Kind == ERunShopKind.Reroll;
                if (wholeCount && Math.Abs(item.Value - (float)Math.Round(item.Value)) > RatioEpsilon)
                {
                    errors.Add($"RunShopItem {item.Id} value 는 정수여야 함");
                }
            }
        }

        //# tier 는 1..MaxTier 연속, 가격·효과 두 표의 집합이 같고, baseHits 비증가·extraRatio 순증가.
        private void ValidateTiers(List<string> errors)
        {
            bool tiersOk = _tierPrices.Count == MaxTier && _tierEffects.Count == MaxTier;
            for (int tier = 1; tiersOk && tier <= MaxTier; ++tier)
            {
                tiersOk = _tierPrices.ContainsKey(tier) && _tierEffects.ContainsKey(tier);
            }
            if (tiersOk == false)
            {
                if (_tierPrices.Count > 0 || _tierEffects.Count > 0)
                {
                    errors.Add($"RunShopItem_TierPrice·TierEffect 의 tier 는 둘 다 1~{MaxTier} 연속이고 같은 집합이어야 함");
                }
                return;
            }
            int prevHits = int.MaxValue;
            float prevRatio = 0f;
            for (int tier = 1; tier <= MaxTier; ++tier)
            {
                KeyValuePair<int, float> effect = _tierEffects[tier];
                if (effect.Key > prevHits)
                {
                    errors.Add($"RunShopItem_TierEffect tier {tier} baseHits {effect.Key} 가 이전 단계보다 큼(같거나 작아야 함)");
                }
                if (effect.Value > prevRatio == false)
                {
                    errors.Add($"RunShopItem_TierEffect tier {tier} extraRatio {effect.Value} 가 이전 단계보다 커야 함");
                }
                prevHits = effect.Key;
                prevRatio = effect.Value;
                _steps[tier] = new RunTierStep(tier, _tierPrices[tier], effect.Key, effect.Value);
            }
        }

        private void LoadStrikes(Race_Run_StrikeRow[] rows, IReadOnlyList<ERace> runRaces, Func<int, bool> stringExists, List<string> errors)
        {
            foreach (Race_Run_StrikeRow row in Rows(rows))
            {
                if (FormationDatabase.TryParseEnum(row.race, out ERace race) == false || ContainsRace(runRaces, race) == false)
                {
                    errors.Add($"Race_Run_Strike.json race '{row.race}' 가 Race_Run 에 없음");
                    continue;
                }
                if (_strikes.ContainsKey(race))
                {
                    errors.Add($"Race_Run_Strike.json race {race} 중복");
                    continue;
                }
                if (row.hitsScale > 0f == false || row.powerFactor > 0f == false)
                {
                    errors.Add($"Race_Run_Strike.json {race} hitsScale·powerFactor 는 0 보다 커야 함");
                }
                if (stringExists != null && (row.nameKey < 1 || stringExists(row.nameKey) == false))
                {
                    errors.Add($"Race_Run_Strike.json {race} nameKey {row.nameKey} 가 Strings_Ko 에 없음");
                }
                _strikes[race] = row;
            }
            foreach (ERace race in runRaces)
            {
                if (_strikes.ContainsKey(race) == false)
                {
                    errors.Add($"Race_Run_Strike.json 에 {race} 행이 없음(Race_Run 의 모든 종이 1행씩 필요)");
                }
            }
            if (_steps.Count != MaxTier)
                return;
            foreach (KeyValuePair<ERace, Race_Run_StrikeRow> pair in _strikes)
            {
                if (pair.Value.hitsScale > 0f == false || pair.Value.powerFactor > 0f == false)
                    continue;
                float previous = 0f;
                for (int tier = 1; tier <= MaxTier; ++tier)
                {
                    TryGetStrike(pair.Key, tier, out RunStrikeRule rule);
                    if (rule.ExtraRatio < previous - RatioEpsilon)
                    {
                        errors.Add($"Race_Run_Strike {pair.Key} 의 추가 배율이 tier {tier} 에서 이전 단계보다 작아짐");
                        break;
                    }
                    previous = rule.ExtraRatio;
                }
            }
        }

        private static bool ContainsRace(IReadOnlyList<ERace> races, ERace race)
        {
            foreach (ERace candidate in races)
            {
                if (candidate == race)
                    return true;
            }
            return false;
        }

        private void LoadRelics(RunRelicRow[] rows, Func<int, bool> stringExists, List<string> errors)
        {
            foreach (RunRelicRow row in Rows(rows))
            {
                if (string.IsNullOrEmpty(row.relicId) || _relicById.ContainsKey(row.relicId))
                {
                    errors.Add($"RunRelic.json relicId '{row.relicId}' 가 비었거나 중복");
                    continue;
                }
                bool kindOk = FormationDatabase.TryParseEnum(row.effectKind, out ERelicEffectKind kind)
                    && (kind == ERelicEffectKind.HeroBurn || kind == ERelicEffectKind.HeroAttackDown
                        || kind == ERelicEffectKind.MonsterStat || kind == ERelicEffectKind.SpawnPrelude);
                if (kindOk == false)
                {
                    errors.Add($"RunRelic.json {row.relicId} effectKind '{row.effectKind}' 는 HeroBurn·HeroAttackDown·MonsterStat·SpawnPrelude 만 허용");
                    continue;
                }
                if (row.price < 1 || row.weight < 1)
                {
                    errors.Add($"RunRelic.json {row.relicId} price·weight 는 1 이상이어야 함");
                }
                if (stringExists != null && (row.nameKey < 1 || stringExists(row.nameKey) == false || row.descKey < 1 || stringExists(row.descKey) == false))
                {
                    errors.Add($"RunRelic.json {row.relicId} nameKey {row.nameKey}·descKey {row.descKey} 가 Strings_Ko 에 없음");
                }
                RunRelicDef relic = new RunRelicDef { Id = row.relicId, EffectKind = kind, Price = row.price, Weight = row.weight, NameKey = row.nameKey, DescKey = row.descKey };
                _relics.Add(relic);
                _relicById[row.relicId] = relic;
            }
        }

        private void LoadRelicParams(RunRelic_ParamRow[] rows, List<string> errors)
        {
            foreach (RunRelic_ParamRow row in Rows(rows))
            {
                RunRelicDef relic = GetRelic(row.relicId);
                if (relic == null)
                {
                    errors.Add($"RunRelic_Param.json relicId '{row.relicId}' 가 RunRelic 에 없음");
                    continue;
                }
                if (string.IsNullOrEmpty(row.paramKey) || relic.Params.ContainsKey(row.paramKey))
                {
                    errors.Add($"RunRelic_Param.json ({row.relicId}, '{row.paramKey}') 가 비었거나 중복");
                    continue;
                }
                relic.Params[row.paramKey] = row.value;
            }
        }

        //# 효과 종류별 필수 paramKey 와 값 범위. 유물이 0행이면 유물 상인이 나타나지 않을 뿐 예외가 아니다.
        private void ValidateRelics(List<string> errors)
        {
            foreach (RunRelicDef relic in _relics)
            {
                switch (relic.EffectKind)
                {
                    case ERelicEffectKind.HeroBurn:
                        if (RequireParams(relic, errors, HpRatioPerSec) && (relic.Param(HpRatioPerSec) > 0f && relic.Param(HpRatioPerSec) < 1f) == false)
                        {
                            errors.Add($"RunRelic {relic.Id} hpRatioPerSec 는 0 초과 1 미만이어야 함");
                        }
                        break;
                    case ERelicEffectKind.HeroAttackDown:
                        if (RequireParams(relic, errors, Amount) && (relic.Param(Amount) > 0f && relic.Param(Amount) < 1f) == false)
                        {
                            errors.Add($"RunRelic {relic.Id} amount 는 0 초과 1 미만이어야 함");
                        }
                        break;
                    case ERelicEffectKind.SpawnPrelude:
                        if (RequireParams(relic, errors, AdvanceSec) && relic.Param(AdvanceSec) > 0f == false)
                        {
                            errors.Add($"RunRelic {relic.Id} advanceSec 는 0 보다 커야 함");
                        }
                        break;
                    case ERelicEffectKind.MonsterStat:
                        ValidateMonsterStatRelic(relic, errors);
                        break;
                }
            }
        }

        //# statKind 는 KnockbackTaken 한정(카드가 올리는 스탯과 겹침 방지). 곱 1+amount 는 0 이거나 0.5 초과 1 미만(정지 구간 방지, §9.3).
        private static void ValidateMonsterStatRelic(RunRelicDef relic, List<string> errors)
        {
            if (RequireParams(relic, errors, StatKind, Amount) == false)
                return;
            if (Math.Abs(relic.Param(StatKind) - (int)EMonsterStatKind.KnockbackTaken) > RatioEpsilon)
            {
                errors.Add($"RunRelic {relic.Id} statKind 는 KnockbackTaken({(int)EMonsterStatKind.KnockbackTaken}) 만 허용");
            }
            float mul = 1f + relic.Param(Amount);
            bool mulOk = Math.Abs(mul) < RatioEpsilon || (mul > 0.5f && mul < 1f);
            if (mulOk == false)
            {
                errors.Add($"RunRelic {relic.Id} 곱 1+amount({mul}) 는 0 이거나 0.5 초과 1 미만이어야 함");
            }
        }

        private static bool RequireParams(RunRelicDef relic, List<string> errors, params string[] keys)
        {
            bool ok = true;
            foreach (string key in keys)
            {
                if (relic.Params.ContainsKey(key) == false)
                {
                    errors.Add($"RunRelic {relic.Id}({relic.EffectKind}) 에 RunRelic_Param '{key}' 가 없음");
                    ok = false;
                }
            }
            return ok;
        }
    }
}

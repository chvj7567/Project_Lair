using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Lair.Data
{
    //# 런 카드·숨은 능력의 효과 한 줄. OnlyRace 가 없으면 카드 대상 전원.
    public sealed class RunOp
    {
        public ERunOp Op;
        public float Value;
        public ERace? OnlyRace;
    }

    //# 조립된 런 카드 1장.
    public sealed class RunCard
    {
        public string Id;
        public ERunCardCategory Category;
        public ERunTarget Target;
        public int NameKey;
        public int DescKey;
        public readonly List<ERace> Races = new List<ERace>();
        public int MaxStack;   //# 0 = 상한 없음(RunCard_Limit 행 없음)
        public readonly List<RunOp> Ops = new List<RunOp>();
        public EVisual? ShotFx;
        public ERunCardIcon? Icon;
        public ERunCardSymbol? IconSymbol;
    }

    public sealed class RunSecretCondition
    {
        public ERunSecretCondition Kind;
        public int Value;
        public string CardId;
    }

    //# 조립된 숨은 능력 1개.
    public sealed class RunSecret
    {
        public string Id;
        public ERace Race;
        public int NameKey;
        public int DescKey;
        public readonly List<RunSecretCondition> Conditions = new List<RunSecretCondition>();
        public readonly List<RunOp> Rewards = new List<RunOp>();
    }

    //# 런 카드·숨은 능력 데이터 조립 + 검증 (run-roguelike-build §9.3). Unity 비의존. 위반은 RunDatabase 가 모아 한 번에 던진다.
    public sealed class RunCardDatabase
    {
        private const int TraitMaxTier = 3;
        //# 독을 거는 몬스터(역병귀) — PoisonDamageMul·PoisonStackAdd 는 이 종 대상 효과 줄에만 쓸 수 있다(§9.3).
        public const ERace PoisonRace = ERace.Miar;
        private static readonly Regex Placeholder = new Regex(@"\{(\d+)[^{}]*\}");

        private readonly List<RunCard> _cards = new List<RunCard>();
        private readonly Dictionary<string, RunCard> _cardById = new Dictionary<string, RunCard>();
        private readonly Dictionary<ERunCardCategory, RunCardCategoryRow> _categories = new Dictionary<ERunCardCategory, RunCardCategoryRow>();
        private readonly List<RunSecret> _secrets = new List<RunSecret>();
        private readonly Dictionary<string, RunSecret> _secretById = new Dictionary<string, RunSecret>();

        //# JSON 행 순서.
        public IReadOnlyList<RunCard> Cards => _cards;
        public IReadOnlyList<RunSecret> Secrets => _secrets;
        public RunCard GetCard(string cardId) => cardId != null && _cardById.TryGetValue(cardId, out RunCard card) ? card : null;
        public RunSecret GetSecret(string secretId) => secretId != null && _secretById.TryGetValue(secretId, out RunSecret secret) ? secret : null;
        public int OfferWeight(ERunCardCategory category) => _categories.TryGetValue(category, out RunCardCategoryRow row) ? row.offerWeight : 0;
        public int MinSpeciesCards(ERunCardCategory category) => _categories.TryGetValue(category, out RunCardCategoryRow row) ? row.minSpeciesCards : 0;

        //# growth 가 null 이면 특성 존재 대조만, stringExists 가 null 이면 문구 존재 검사만, text 가 null 이면 문구 자리표시자 검사만 생략.
        public static RunCardDatabase Load(RunCardDataSet data, FormationDatabase formation, int offerCount, Func<int, bool> stringExists, GrowthDatabase growth, List<string> errors,
            Func<int, string> text = null)
        {
            RunCardDatabase db = new RunCardDatabase();
            if (data == null)
            {
                errors.Add("런 카드 데이터(RunCard*)가 비어 있음");
                return db;
            }
            db.LoadCategories(data.Categories, errors);
            db.LoadCards(data.Cards, stringExists, errors);
            db.LoadSpecies(data.Species, formation, errors);
            db.LoadLimits(data.Limits, errors);
            db.LoadOps(data.Ops, errors);
            db.LoadOpRaces(data.OpRaces, errors);
            db.ValidatePoisonOps(errors);
            db.LoadShotFx(data.ShotFx, errors);
            db.LoadIcons(data.Icons, data.IconSymbols, errors);
            db.ValidateCards(offerCount, errors);
            db.ValidatePlaceholders(text, errors);
            db.LoadSecrets(data.Secrets, formation, stringExists, errors);
            db.LoadConditions(data.Conditions, data.ConditionCards, errors);
            db.LoadRewards(data.Rewards, formation, growth, errors);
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

        private void LoadCategories(RunCardCategoryRow[] rows, List<string> errors)
        {
            foreach (RunCardCategoryRow row in Rows(rows))
            {
                if (FormationDatabase.TryParseEnum(row.category, out ERunCardCategory category) == false || _categories.ContainsKey(category))
                {
                    errors.Add($"RunCardCategory.json category '{row.category}' 가 알 수 없는 값이거나 중복");
                    continue;
                }
                if (row.offerWeight < 0 || row.minSpeciesCards < 0)
                {
                    errors.Add($"RunCardCategory.json {category} 의 offerWeight·minSpeciesCards 는 0 이상이어야 함");
                }
                _categories[category] = row;
            }
            foreach (ERunCardCategory category in (ERunCardCategory[])Enum.GetValues(typeof(ERunCardCategory)))
            {
                if (_categories.ContainsKey(category) == false)
                {
                    errors.Add($"RunCardCategory.json 에 {category} 행이 없음");
                }
            }
        }

        private void LoadCards(RunCardRow[] rows, Func<int, bool> stringExists, List<string> errors)
        {
            foreach (RunCardRow row in Rows(rows))
            {
                if (string.IsNullOrEmpty(row.cardId) || _cardById.ContainsKey(row.cardId))
                {
                    errors.Add($"RunCard.json cardId '{row.cardId}' 가 비었거나 중복");
                    continue;
                }
                if (FormationDatabase.TryParseEnum(row.category, out ERunCardCategory category) == false
                    || FormationDatabase.TryParseEnum(row.targetKind, out ERunTarget target) == false)
                {
                    errors.Add($"RunCard.json {row.cardId} category '{row.category}' 또는 targetKind '{row.targetKind}' 가 알 수 없는 값");
                    continue;
                }
                if (stringExists != null && (stringExists(row.nameKey) == false || stringExists(row.descKey) == false))
                {
                    errors.Add($"RunCard.json {row.cardId} nameKey {row.nameKey}·descKey {row.descKey} 가 Strings_Ko 에 없음");
                }
                RunCard card = new RunCard { Id = row.cardId, Category = category, Target = target, NameKey = row.nameKey, DescKey = row.descKey };
                _cards.Add(card);
                _cardById[card.Id] = card;
            }
        }

        private void LoadSpecies(RunCard_SpeciesRow[] rows, FormationDatabase formation, List<string> errors)
        {
            foreach (RunCard_SpeciesRow row in Rows(rows))
            {
                RunCard card = GetCard(row.cardId);
                if (card == null || FormationDatabase.TryParseEnum(row.race, out ERace race) == false || formation.RaceRowOf(race) == null || card.Races.Contains(race))
                {
                    errors.Add($"RunCard_Species.json ({row.cardId}, {row.race}) 가 RunCard·Race 에 없거나 중복");
                    continue;
                }
                card.Races.Add(race);
            }
        }

        private void LoadLimits(RunCard_LimitRow[] rows, List<string> errors)
        {
            foreach (RunCard_LimitRow row in Rows(rows))
            {
                RunCard card = GetCard(row.cardId);
                if (card == null || card.MaxStack != 0 || row.maxStack < 1)
                {
                    errors.Add($"RunCard_Limit.json {row.cardId} 가 RunCard 에 없거나 중복이거나 maxStack 이 1 미만");
                    continue;
                }
                card.MaxStack = row.maxStack;
            }
        }

        //# 배율은 0 보다 크게, 개수형은 양의 정수.
        private static bool IsValidValue(ERunOp op, float value)
        {
            if (op == ERunOp.OutputAdd || op == ERunOp.TraitTier || op == ERunOp.Coin || op == ERunOp.PoisonStackAdd)
                return value >= 1f && Math.Abs(value - (float)Math.Round(value)) < 1e-6f;
            return value > 0f;
        }

        private void LoadOps(RunCard_OpRow[] rows, List<string> errors)
        {
            List<RunCard_OpRow> sorted = new List<RunCard_OpRow>(Rows(rows));
            sorted.Sort((a, b) => a.opIndex.CompareTo(b.opIndex));
            foreach (RunCard_OpRow row in sorted)
            {
                RunCard card = GetCard(row.cardId);
                if (card == null || FormationDatabase.TryParseEnum(row.op, out ERunOp op) == false)
                {
                    errors.Add($"RunCard_Op.json ({row.cardId}, {row.opIndex}) 의 카드 또는 op '{row.op}' 가 알 수 없는 값");
                    continue;
                }
                if (row.opIndex != card.Ops.Count)
                {
                    errors.Add($"RunCard_Op.json {row.cardId} opIndex 가 0부터 연속이 아님({row.opIndex})");
                    continue;
                }
                if (op == ERunOp.TraitTier)
                {
                    errors.Add($"RunCard_Op.json {row.cardId} TraitTier 는 RunSecret_Reward 에서만 쓸 수 있음");
                }
                if (IsValidValue(op, row.value) == false)
                {
                    errors.Add($"RunCard_Op.json ({row.cardId}, {row.opIndex}) 값 {row.value} 가 {op} 에 맞지 않음");
                }
                //# 영혼 슬롯 적용식(1 + (v-1) x mul) 전제 — 강화 카드는 배율 줄만.
                if (card.Category == ERunCardCategory.Boost && (op == ERunOp.OutputAdd || op == ERunOp.Coin || op == ERunOp.PoisonStackAdd))
                {
                    errors.Add($"RunCard_Op.json {row.cardId} 강화 카드는 배율 효과만 쓸 수 있음({op})");
                }
                card.Ops.Add(new RunOp { Op = op, Value = row.value });
            }
        }

        private void LoadOpRaces(RunCard_Op_RaceRow[] rows, List<string> errors)
        {
            foreach (RunCard_Op_RaceRow row in Rows(rows))
            {
                RunCard card = GetCard(row.cardId);
                if (card == null || row.opIndex < 0 || row.opIndex >= card.Ops.Count || card.Ops[row.opIndex].OnlyRace.HasValue
                    || FormationDatabase.TryParseEnum(row.race, out ERace race) == false || card.Races.Contains(race) == false)
                {
                    errors.Add($"RunCard_Op_Race.json ({row.cardId}, {row.opIndex}, {row.race}) 가 효과 줄·카드 대상과 맞지 않거나 중복");
                    continue;
                }
                card.Ops[row.opIndex].OnlyRace = race;
            }
        }

        //# 독 효과 줄의 대상(OnlyRace 가 있으면 그 종, 없으면 카드 대상 전원)이 모두 역병귀여야 한다 — 대상이 정해지지 않는 카드(EachSpecies·Team)는 불가.
        private void ValidatePoisonOps(List<string> errors)
        {
            foreach (RunCard card in _cards)
            {
                for (int i = 0; i < card.Ops.Count; ++i)
                {
                    RunOp op = card.Ops[i];
                    if (op.Op != ERunOp.PoisonDamageMul && op.Op != ERunOp.PoisonStackAdd)
                        continue;
                    bool ok = op.OnlyRace.HasValue ? op.OnlyRace.Value == PoisonRace : card.Races.Count > 0 && card.Races.TrueForAll(race => race == PoisonRace);
                    if (ok == false)
                    {
                        errors.Add($"RunCard_Op.json ({card.Id}, {i}) {op.Op} 는 {PoisonRace} 대상 효과 줄에만 쓸 수 있음");
                    }
                }
            }
        }

        private void LoadShotFx(RunCard_ShotFxRow[] rows, List<string> errors)
        {
            foreach (RunCard_ShotFxRow row in Rows(rows))
            {
                RunCard card = GetCard(row.cardId);
                if (card == null || card.ShotFx.HasValue || FormationDatabase.TryParseEnum(row.fx, out EVisual fx) == false)
                {
                    errors.Add($"RunCard_ShotFx.json ({row.cardId}, {row.fx}) 가 알 수 없는 값이거나 중복");
                    continue;
                }
                card.ShotFx = fx;
            }
        }

        private void LoadIcons(RunCard_IconRow[] icons, RunCard_IconSymbolRow[] symbols, List<string> errors)
        {
            foreach (RunCard_IconRow row in Rows(icons))
            {
                RunCard card = GetCard(row.cardId);
                if (card == null || card.Icon.HasValue || FormationDatabase.TryParseEnum(row.icon, out ERunCardIcon icon) == false)
                {
                    errors.Add($"RunCard_Icon.json ({row.cardId}, {row.icon}) 가 알 수 없는 값이거나 중복");
                    continue;
                }
                card.Icon = icon;
            }
            foreach (RunCard_IconSymbolRow row in Rows(symbols))
            {
                RunCard card = GetCard(row.cardId);
                if (card == null || card.IconSymbol.HasValue || FormationDatabase.TryParseEnum(row.symbol, out ERunCardSymbol symbol) == false)
                {
                    errors.Add($"RunCard_IconSymbol.json ({row.cardId}, {row.symbol}) 가 알 수 없는 값이거나 중복");
                    continue;
                }
                card.IconSymbol = symbol;
            }
        }

        private void ValidateCards(int offerCount, List<string> errors)
        {
            int fillers = 0;
            foreach (RunCard card in _cards)
            {
                if (card.Ops.Count == 0)
                {
                    errors.Add($"RunCard {card.Id} 에 RunCard_Op 행이 없음");
                }
                bool filler = card.Category == ERunCardCategory.Filler;
                if (filler)
                {
                    ++fillers;
                }
                if (filler != (card.Target == ERunTarget.Team))
                {
                    errors.Add($"RunCard {card.Id} 채움 카드만 Team 대상이어야 함");
                }
                if ((card.Target == ERunTarget.Species) != (card.Races.Count > 0))
                {
                    errors.Add($"RunCard {card.Id} Species 카드만 RunCard_Species 행을 가져야 함");
                }
                if ((card.Category == ERunCardCategory.Combo && card.Races.Count != 2) || (card.Category == ERunCardCategory.Evolve && card.Races.Count != 1))
                {
                    errors.Add($"RunCard {card.Id} 대상 몬스터 수 {card.Races.Count} 가 분류에 맞지 않음(조합 2, 변신 1)");
                }
                if (card.Category == ERunCardCategory.Boost && card.Races.Count > 1)
                {
                    errors.Add($"RunCard {card.Id} 강화 카드의 대상은 한 몬스터여야 함");
                }
                if (filler == (card.MaxStack > 0))
                {
                    errors.Add($"RunCard {card.Id} 채움 카드만 RunCard_Limit 행이 없어야 함");
                }
                if (card.Icon.HasValue == filler || card.IconSymbol.HasValue != filler)
                {
                    errors.Add($"RunCard {card.Id} 아이콘 관계가 분류에 맞지 않음(채움은 RunCard_IconSymbol 만, 그 밖은 RunCard_Icon 만)");
                }
            }
            if (fillers < offerCount)
            {
                errors.Add($"Filler 카드 수 {fillers} 가 offerCount {offerCount} 보다 적음");
            }
        }

        //# 설명의 {n} 은 효과 줄과, 공통 강화 이름의 {0} 은 몬스터 이름과 맞아야 한다 — 어긋나면 전투 중 FormatException 으로 정지가 풀리지 않는다.
        private void ValidatePlaceholders(Func<int, string> text, List<string> errors)
        {
            if (text == null)
                return;
            foreach (RunCard card in _cards)
            {
                if (MatchesArguments(text(card.DescKey), card.Ops.Count) == false)
                {
                    errors.Add($"RunCard {card.Id} 설명(descKey {card.DescKey})의 {{n}} 이 RunCard_Op {card.Ops.Count}줄과 맞지 않음");
                }
                if (card.Target == ERunTarget.EachSpecies && MatchesArguments(text(card.NameKey), 1) == false)
                {
                    errors.Add($"RunCard {card.Id} 이름(nameKey {card.NameKey})에는 {{0}} 하나만 있어야 함");
                }
            }
        }

        //# 쓰인 번호가 0..count-1 과 정확히 같고 포맷이 성립하는가. 빈 문구는 존재 검사 소관이라 통과.
        private static bool MatchesArguments(string format, int count)
        {
            if (string.IsNullOrEmpty(format))
                return true;
            HashSet<int> used = new HashSet<int>();
            foreach (Match match in Placeholder.Matches(format))
            {
                if (int.TryParse(match.Groups[1].Value, out int index) == false || index >= count)
                    return false;
                used.Add(index);
            }
            if (used.Count != count)
                return false;
            try
            {
                string.Format(format, new object[count]);
                return true;
            }
            catch (FormatException)
            {
                return false;
            }
        }

        private void LoadSecrets(RunSecretRow[] rows, FormationDatabase formation, Func<int, bool> stringExists, List<string> errors)
        {
            foreach (RunSecretRow row in Rows(rows))
            {
                if (string.IsNullOrEmpty(row.secretId) || _secretById.ContainsKey(row.secretId)
                    || FormationDatabase.TryParseEnum(row.race, out ERace race) == false || formation.RaceRowOf(race) == null)
                {
                    errors.Add($"RunSecret.json secretId '{row.secretId}' 가 비었거나 중복이거나 race '{row.race}' 가 알 수 없는 값");
                    continue;
                }
                if (stringExists != null && (stringExists(row.nameKey) == false || stringExists(row.descKey) == false))
                {
                    errors.Add($"RunSecret.json {row.secretId} 문구가 Strings_Ko 에 없음");
                }
                RunSecret secret = new RunSecret { Id = row.secretId, Race = race, NameKey = row.nameKey, DescKey = row.descKey };
                _secrets.Add(secret);
                _secretById[secret.Id] = secret;
            }
        }

        private void LoadConditions(RunSecret_ConditionRow[] rows, RunSecret_Condition_CardRow[] cardRows, List<string> errors)
        {
            Dictionary<string, string> cards = new Dictionary<string, string>();
            foreach (RunSecret_Condition_CardRow row in Rows(cardRows))
            {
                string key = row.secretId + "|" + row.conditionIndex;
                if (cards.ContainsKey(key))
                {
                    errors.Add($"RunSecret_Condition_Card.json ({row.secretId}, {row.conditionIndex}) 중복");
                    continue;
                }
                cards[key] = row.cardId;
            }
            List<RunSecret_ConditionRow> sorted = new List<RunSecret_ConditionRow>(Rows(rows));
            sorted.Sort((a, b) => a.conditionIndex.CompareTo(b.conditionIndex));
            foreach (RunSecret_ConditionRow row in sorted)
            {
                RunSecret secret = GetSecret(row.secretId);
                if (secret == null || FormationDatabase.TryParseEnum(row.kind, out ERunSecretCondition kind) == false || row.conditionIndex != secret.Conditions.Count)
                {
                    errors.Add($"RunSecret_Condition.json ({row.secretId}, {row.conditionIndex}) 가 알 수 없는 값이거나 0부터 연속이 아님");
                    continue;
                }
                int minValue = kind == ERunSecretCondition.SpeciesCardsAtMost ? 0 : 1;
                if (row.value < minValue)
                {
                    errors.Add($"RunSecret_Condition.json ({row.secretId}, {row.conditionIndex}) value 는 {minValue} 이상이어야 함");
                }
                string key = row.secretId + "|" + row.conditionIndex;
                bool hasCardRow = cards.TryGetValue(key, out string cardId);
                cards.Remove(key);
                if (kind == ERunSecretCondition.CardPickAtLeast)
                {
                    RunCard card = GetCard(cardId);
                    if (card == null || (card.Target != ERunTarget.EachSpecies && card.Races.Contains(secret.Race) == false))
                    {
                        errors.Add($"RunSecret_Condition_Card.json ({row.secretId}, {row.conditionIndex}) 카드 '{cardId}' 가 없거나 {secret.Race} 를 대상으로 할 수 없음");
                    }
                }
                else if (hasCardRow)
                {
                    errors.Add($"RunSecret_Condition_Card.json ({row.secretId}, {row.conditionIndex}) 는 {kind} 조건이라 카드 행을 둘 수 없음");
                }
                secret.Conditions.Add(new RunSecretCondition { Kind = kind, Value = row.value, CardId = cardId });
            }
            foreach (string orphan in cards.Keys)
            {
                errors.Add($"RunSecret_Condition_Card.json {orphan} 에 대응하는 조건 줄이 없음");
            }
        }

        private void LoadRewards(RunSecret_RewardRow[] rows, FormationDatabase formation, GrowthDatabase growth, List<string> errors)
        {
            List<RunSecret_RewardRow> sorted = new List<RunSecret_RewardRow>(Rows(rows));
            sorted.Sort((a, b) => a.rewardIndex.CompareTo(b.rewardIndex));
            foreach (RunSecret_RewardRow row in sorted)
            {
                RunSecret secret = GetSecret(row.secretId);
                if (secret == null || FormationDatabase.TryParseEnum(row.op, out ERunOp op) == false || row.rewardIndex != secret.Rewards.Count)
                {
                    errors.Add($"RunSecret_Reward.json ({row.secretId}, {row.rewardIndex}) 가 알 수 없는 값이거나 0부터 연속이 아님");
                    continue;
                }
                if (op == ERunOp.Coin || IsValidValue(op, row.value) == false || (op == ERunOp.TraitTier && row.value > TraitMaxTier))
                {
                    errors.Add($"RunSecret_Reward.json ({row.secretId}, {row.rewardIndex}) {op} {row.value} 는 쓸 수 없음");
                }
                if ((op == ERunOp.PoisonDamageMul || op == ERunOp.PoisonStackAdd) && secret.Race != PoisonRace)
                {
                    errors.Add($"RunSecret_Reward.json ({row.secretId}, {row.rewardIndex}) {op} 는 {PoisonRace} 숨은 능력에만 쓸 수 있음");
                }
                IReadOnlyList<EMonster> members = formation.MonstersOf(secret.Race);
                if (op == ERunOp.TraitTier && growth != null && (members.Count == 0 || growth.TraitOf(members[0]) == null))
                {
                    errors.Add($"RunSecret_Reward.json {row.secretId} 대상 {secret.Race} 에 MonsterTrait 행이 없음");
                }
                secret.Rewards.Add(new RunOp { Op = op, Value = row.value });
            }
            foreach (RunSecret secret in _secrets)
            {
                if (secret.Conditions.Count == 0 || secret.Rewards.Count == 0)
                {
                    errors.Add($"RunSecret {secret.Id} 는 조건과 보상이 각각 1행 이상이어야 함");
                }
            }
        }
    }
}

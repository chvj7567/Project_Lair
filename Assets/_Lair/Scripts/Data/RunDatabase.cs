using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Lair.Data
{
    //# 런 시작 종족 편성 + 영혼 슬롯 데이터 검증 + 조회 (run-start-formation-soul-slot §8). Unity 비의존 순수 클래스.
    //# 위반은 ChapterDataException 으로 전부 모아 던진다. 실패하면 Current=null — 마을 "런 시작" 버튼이 준비 중 안내만 한다.
    public sealed class RunDatabase
    {
        public const int ExpectedWeightSum = 100;
        private const float FractionEpsilon = 0.0001f;
        private static readonly Regex HexColor = new Regex("^#[0-9a-fA-F]{6}$");
        private static readonly Dictionary<string, ECardGradeScaleMode> EmptyScales = new Dictionary<string, ECardGradeScaleMode>();

        //# 로드·검증 성공 시에만 채워진다.
        public static RunDatabase Current { get; set; }

        private readonly List<ERace> _races = new List<ERace>();
        private readonly Dictionary<ERace, int> _orderOf = new Dictionary<ERace, int>();
        private readonly Dictionary<ERace, string> _iconBgOf = new Dictionary<ERace, string>();
        private readonly SortedDictionary<int, SoulGradeRow> _grades = new SortedDictionary<int, SoulGradeRow>();
        private readonly SortedDictionary<int, int> _spinCost = new SortedDictionary<int, int>();
        private readonly Dictionary<ECardId, Dictionary<string, ECardGradeScaleMode>> _scales = new Dictionary<ECardId, Dictionary<string, ECardGradeScaleMode>>();
        private readonly Dictionary<ECardId, List<EMonster>> _speciesAll = new Dictionary<ECardId, List<EMonster>>();
        private readonly List<RunConfig_NestRow> _nestMap = new List<RunConfig_NestRow>();
        private readonly Dictionary<string, HeroArchetype_RunHintRow> _hints = new Dictionary<string, HeroArchetype_RunHintRow>();
        private readonly Dictionary<string, int> _skillDescKeys = new Dictionary<string, int>();
        private readonly List<RunSpeciesBonusRow> _speciesBonuses = new List<RunSpeciesBonusRow>();

        private RunDatabase(RunConfigRow config, SoulSlotRow slot)
        {
            Config = config;
            Slot = slot;
        }

        public RunConfigRow Config { get; }
        //# 런이 끝나는 선형 스테이지 번호(RunConfig_StageCap). null 이면 상한 없음.
        public int? LastStageLinear { get; private set; }
        //# 런 카드·숨은 능력 (run-roguelike-build §9).
        public RunCardDatabase Cards { get; private set; }
        //# 런 상점·티어 강타·유물 상인 (run-roguelike-build §5, §9). 입력(RunDataSet.Shop)이 없으면 null.
        public RunShopDatabase Shop { get; private set; }
        public SoulSlotRow Slot { get; }
        //# 출전 종류 수별 팀 강화 (run-roguelike-build §5.5) — speciesCount 오름차순. 행이 없으면 빈 목록(보너스 없음).
        public IReadOnlyList<RunSpeciesBonusRow> SpeciesBonuses => _speciesBonuses;

        //# 고른 순서 -> 둥지 번호 표(RunConfig_Nest). 둥지 수 = 행 수.
        public IReadOnlyList<RunConfig_NestRow> NestMap => _nestMap;

        //# 영웅의 런 시작 힌트 — 행이 없으면 null(힌트 영역만 숨김).
        public HeroArchetype_RunHintRow HintOf(string heroId)
        {
            return heroId != null && _hints.TryGetValue(heroId, out HeroArchetype_RunHintRow row) ? row : null;
        }

        //# 스킬 설명 문구 id — 행이 없으면 false(설명줄만 숨김).
        public bool TryGetSkillDescKey(string skillId, out int descKey)
        {
            descKey = 0;
            return skillId != null && _skillDescKeys.TryGetValue(skillId, out descKey);
        }

        //# 후보 종족 — order 오름차순.
        public IReadOnlyList<ERace> Races => _races;
        public int OrderOf(ERace race) => _orderOf.TryGetValue(race, out int order) ? order : int.MaxValue;
        public bool IsRunRace(ERace race) => _orderOf.ContainsKey(race);
        //# 런 카드 아이콘 바탕색 "#RRGGBB" — 런 종족이 아니면 null.
        public string IconBgHexOf(ERace race) => _iconBgOf.TryGetValue(race, out string hex) ? hex : null;

        //# 등급 1~n 오름차순.
        public IEnumerable<SoulGradeRow> Grades => _grades.Values;
        public int MinGrade => FirstKey(_grades.Keys);
        public int MaxGrade => LastKey(_grades.Keys);
        public SoulGradeRow GradeRow(int grade) => _grades.TryGetValue(grade, out SoulGradeRow row) ? row : null;

        //# 등급 효과 배율 — 없는 등급은 중립(1).
        public float EffectMulOf(int grade) => _grades.TryGetValue(grade, out SoulGradeRow row) ? row.effectMul : 1f;

        //# 회전 횟수(1부터) 비용 — 허용 회전 수를 넘으면 -1.
        public int SpinCost(int spinIndex) => _spinCost.TryGetValue(spinIndex, out int cost) ? cost : -1;
        public int MaxSpins => _spinCost.Count;

        //# 등급 영향을 받는 카드인가(Card_GradeScale 행 존재).
        public bool IsScalable(ECardId card) => _scales.ContainsKey(card);

        //# 카드의 (paramKey → 방식). 행이 없으면 빈 표.
        public IReadOnlyDictionary<string, ECardGradeScaleMode> ScalesOf(ECardId card)
        {
            return _scales.TryGetValue(card, out Dictionary<string, ECardGradeScaleMode> map) ? map : EmptyScales;
        }

        //# all-of — 행이 없는 카드는 항상 true. 행의 몬스터가 전부 출전 종이어야 true (두 종이 함께 있어야 발동하는 카드).
        public bool IsAllAvailable(ECardId card, Func<EMonster, bool> isOutputting)
        {
            if (_speciesAll.TryGetValue(card, out List<EMonster> list) == false)
                return true;
            foreach (EMonster monster in list)
            {
                if (isOutputting(monster) == false)
                    return false;
            }
            return true;
        }

        //# formation·cards 는 FK 검증 대상(필수). stringExists 가 null 이면 Strings_Ko 존재 검사를 생략한다.
        public static RunDatabase Build(RunDataSet data, FormationDatabase formation, CardDatabase cards, Func<int, bool> stringExists = null, ChapterDatabase chapters = null, HeroSkillDatabase heroSkills = null, GrowthDatabase growth = null, Func<int, string> text = null)
        {
            if (data == null || data.Config == null || data.Slot == null)
                throw new ChapterDataException("런 데이터(RunConfig/SoulSlot)가 비어 있음");
            if (formation == null || cards == null)
                throw new ChapterDataException("런 데이터 검증에는 편성·카드 데이터가 필요함");

            List<string> errors = new List<string>();
            RunDatabase db = new RunDatabase(data.Config, data.Slot);
            db.LoadConfig(errors);
            db.LoadStageCap(data.StageCap, chapters, errors);
            db.ValidateHpThresholds(chapters, heroSkills, errors);
            db.Cards = RunCardDatabase.Load(data.Cards, formation, data.Config.offerCount, stringExists, growth, errors, text);
            db.LoadNests(data.Nests, errors);
            db.LoadRaces(data.Races, formation, errors);
            db.ValidateCardRaces(errors);
            if (data.Shop != null)
            {
                db.Shop = RunShopDatabase.Load(data.Shop, db._races, stringExists, errors);
            }
            db.LoadGrades(data.Grades, stringExists, errors);
            db.LoadSlot(errors);
            db.LoadSpins(data.Spins, errors);
            db.LoadScales(data.Scales, cards, errors);
            db.LoadSpeciesAll(data.SpeciesAll, formation, cards, errors);
            db.LoadHints(data.Hints, stringExists, chapters, errors);
            db.LoadSkillDescs(data.SkillDescs, stringExists, heroSkills, errors);
            db.LoadSpeciesBonuses(data.SpeciesBonus, errors);
            if (errors.Count > 0)
                throw new ChapterDataException("런 데이터 검증 실패:\n - " + string.Join("\n - ", errors));
            return db;
        }

        private void LoadConfig(List<string> errors)
        {
            if (Config.pickCount < 1)
            {
                errors.Add("RunConfig pickCount 는 1 이상이어야 함");
            }
            if (Config.startStageLinear < 1)
            {
                errors.Add("RunConfig startStageLinear 는 1 이상이어야 함");
            }
            if (Config.battleSeconds > 0f == false || Config.offerCount < 1)
            {
                errors.Add("RunConfig battleSeconds·offerCount 는 0 보다 커야 함");
            }
            if (Config.heroHpBase > 0f == false || Config.heroPowerBase > 0f == false || Config.bossHpMul > 0f == false
                || Config.heroHpStep < 0f || Config.heroPowerStep < 0f)
            {
                errors.Add("RunConfig 영웅 배율(base·bossHpMul)은 0 보다 크고 step 은 0 이상이어야 함");
            }
            if (Config.joinCardsMin < 0 || Config.joinGuaranteeCount < 0)
            {
                errors.Add("RunConfig joinCardsMin·joinGuaranteeCount 는 0 이상이어야 함");
            }
            if (Config.relicMerchantChance < 0 || Config.relicMerchantChance > 100)
            {
                errors.Add("RunConfig relicMerchantChance 는 0~100 정수여야 함");
            }
            int[] growth = Config.growthCardCounts;
            bool growthOk = growth != null && growth.Length == MonsterGrades.MaxGrade - MonsterGrades.MinGrade;
            for (int i = 0; growthOk && i < growth.Length; ++i)
            {
                growthOk = growth[i] > (i == 0 ? 0 : growth[i - 1]);
            }
            if (growthOk == false)
            {
                errors.Add("RunConfig growthCardCounts 는 4개의 양수 오름차순이어야 함");
            }
            float[] thresholds = Config.cardHpThresholds;
            bool thresholdsOk = thresholds != null && thresholds.Length > 0;
            for (int i = 0; thresholdsOk && i < thresholds.Length; ++i)
            {
                //# 각 값 0<v<=1 엄격 내림차순 — 1.0 은 최대 1회·맨 앞(전투 시작 제시).
                thresholdsOk = thresholds[i] > 0f && thresholds[i] <= 1f && (i == 0 || thresholds[i] < thresholds[i - 1]);
            }
            if (thresholdsOk == false)
            {
                errors.Add("RunConfig cardHpThresholds 는 0 초과 1 이하의 내림차순이어야 함(1.0 은 맨 앞 1회, 전투 시작 제시)");
            }
        }

        //# 상한은 0~1행. 챕터 DB 가 없으면 스테이지 존재 대조만 생략.
        private void LoadStageCap(RunConfig_StageCapRow[] rows, ChapterDatabase chapters, List<string> errors)
        {
            if (rows == null || rows.Length == 0)
                return;
            if (rows.Length > 1)
            {
                errors.Add($"RunConfig_StageCap.json 은 0~1행이어야 함(현재 {rows.Length}행)");
                return;
            }
            int last = rows[0].lastStageLinear;
            if (last < Config.startStageLinear)
            {
                errors.Add($"RunConfig_StageCap.json lastStageLinear {last} 는 startStageLinear {Config.startStageLinear} 이상이어야 함");
            }
            else if (chapters != null && (chapters.GetStageByLinear(last) == null || chapters.GetHeroOfLinear(last) == null))
            {
                errors.Add($"RunConfig_StageCap.json lastStageLinear {last} 의 스테이지·영웅 데이터가 없음");
            }
            LastStageLinear = last;
        }

        //# 첫 값이 1.0 이면 전투 시작 제시. 없으면 시작 제시 없이 전투가 시작된다.
        public static bool HasStartCard(float[] thresholds)
        {
            return thresholds != null && thresholds.Length > 0 && Math.Abs(thresholds[0] - 1f) < FractionEpsilon;
        }

        //# 카드 제시 시점은 영웅 스킬 해금 비율·보스 규칙 트리거와 겹치면 안 된다(§9.3). DB 가 없으면 그 대조만 생략.
        private void ValidateHpThresholds(ChapterDatabase chapters, HeroSkillDatabase heroSkills, List<string> errors)
        {
            if (chapters == null)
                return;
            float[] cardThresholds = Config.cardHpThresholds ?? Array.Empty<float>();
            for (int t = HasStartCard(cardThresholds) ? 1 : 0; t < cardThresholds.Length; ++t)
            {
                float threshold = cardThresholds[t];
                if (heroSkills != null)
                {
                    foreach (string heroId in chapters.HeroIds)
                    {
                        foreach (HeroSkillPhaseEntry phase in heroSkills.GetPhases(heroId))
                        {
                            if (Math.Abs(phase.HpFraction - threshold) < FractionEpsilon)
                            {
                                errors.Add($"RunConfig cardHpThresholds {threshold} 가 {heroId} 스킬 해금 비율과 겹침");
                            }
                        }
                    }
                }
                foreach (ChapterRow chapter in chapters.Chapters)
                {
                    for (int stage = 1; stage <= Lair.Battle.StageProgress.StagesPerChapter; ++stage)
                    {
                        foreach (StageRuleData rule in chapters.GetRules(chapter.chapterId, stage))
                        {
                            if (rule.HasTrigger && Math.Abs(rule.TriggerHpFraction - threshold) < FractionEpsilon)
                            {
                                errors.Add($"RunConfig cardHpThresholds {threshold} 가 {chapter.chapterId}-{stage} 규칙 트리거와 겹침");
                            }
                        }
                    }
                }
            }
        }

        //# 둥지 표 — 총 SlotCount 행, slot 1..SlotCount 각 1회, pickIndex 는 0..pickCount-1 을 모두 포함하고 pickIndex 별 행 수가 같다.
        private void LoadNests(RunConfig_NestRow[] rows, List<string> errors)
        {
            HashSet<int> slots = new HashSet<int>();
            Dictionary<int, int> perPick = new Dictionary<int, int>();
            foreach (RunConfig_NestRow row in rows ?? Array.Empty<RunConfig_NestRow>())
            {
                if (row == null)
                    continue;
                if (row.slot < 1 || row.slot > FormationDatabase.SlotCount)
                {
                    errors.Add($"RunConfig_Nest.json slot {row.slot} 는 1~{FormationDatabase.SlotCount} 여야 함");
                    continue;
                }
                if (row.pickIndex < 0 || row.pickIndex >= Config.pickCount)
                {
                    errors.Add($"RunConfig_Nest.json pickIndex {row.pickIndex} 는 0~{Config.pickCount - 1} 여야 함");
                    continue;
                }
                if (slots.Add(row.slot) == false)
                {
                    errors.Add($"RunConfig_Nest.json slot {row.slot} 중복");
                    continue;
                }
                perPick[row.pickIndex] = perPick.TryGetValue(row.pickIndex, out int count) ? count + 1 : 1;
                _nestMap.Add(row);
            }
            if (slots.Count != FormationDatabase.SlotCount)
            {
                errors.Add($"RunConfig_Nest.json 행 수 {slots.Count} 가 둥지 수 {FormationDatabase.SlotCount} 와 다름");
            }
            int expected = -1;
            for (int k = 0; k < Config.pickCount; ++k)
            {
                int count = perPick.TryGetValue(k, out int found) ? found : 0;
                if (count == 0 || (expected >= 0 && count != expected))
                {
                    errors.Add($"RunConfig_Nest.json pickIndex {k} 의 행 수 {count} 가 비었거나 다른 순서와 다름");
                    break;
                }
                expected = count;
            }
        }

        //# heroId FK(chapters 가 있을 때) + strongKey·weakKey 는 Strings_Ko 에 존재. 행이 없는 영웅은 오류가 아니라 힌트 영역 숨김.
        private void LoadHints(HeroArchetype_RunHintRow[] rows, Func<int, bool> stringExists, ChapterDatabase chapters, List<string> errors)
        {
            foreach (HeroArchetype_RunHintRow row in rows ?? Array.Empty<HeroArchetype_RunHintRow>())
            {
                if (row == null || string.IsNullOrEmpty(row.heroId) || (chapters != null && chapters.GetHero(row.heroId) == null))
                {
                    errors.Add($"HeroArchetype_RunHint.json heroId '{row?.heroId}' 가 HeroArchetype 에 없음");
                    continue;
                }
                if (_hints.ContainsKey(row.heroId))
                {
                    errors.Add($"HeroArchetype_RunHint.json heroId {row.heroId} 중복");
                    continue;
                }
                if (stringExists != null && (row.strongKey < 1 || stringExists(row.strongKey) == false || row.weakKey < 1 || stringExists(row.weakKey) == false))
                {
                    errors.Add($"HeroArchetype_RunHint.json {row.heroId} strongKey {row.strongKey}·weakKey {row.weakKey} 가 Strings_Ko 에 없음");
                    continue;
                }
                _hints[row.heroId] = row;
            }
        }

        //# skillId FK(heroSkills 가 있을 때) + descKey 는 Strings_Ko 에 존재.
        private void LoadSkillDescs(HeroSkill_DescRow[] rows, Func<int, bool> stringExists, HeroSkillDatabase heroSkills, List<string> errors)
        {
            foreach (HeroSkill_DescRow row in rows ?? Array.Empty<HeroSkill_DescRow>())
            {
                if (row == null
                    || FormationDatabase.TryParseEnum(row.skillId, out EHeroSkill skill) == false
                    || (heroSkills != null && heroSkills.GetSkill(skill) == null))
                {
                    errors.Add($"HeroSkill_Desc.json skillId '{row?.skillId}' 가 HeroSkill 에 없음");
                    continue;
                }
                if (_skillDescKeys.ContainsKey(row.skillId))
                {
                    errors.Add($"HeroSkill_Desc.json skillId {row.skillId} 중복");
                    continue;
                }
                if (stringExists != null && (row.descKey < 1 || stringExists(row.descKey) == false))
                {
                    errors.Add($"HeroSkill_Desc.json {row.skillId} descKey {row.descKey} 가 Strings_Ko 에 없음");
                    continue;
                }
                _skillDescKeys[row.skillId] = row.descKey;
            }
        }

        private void LoadRaces(Race_RunRow[] rows, FormationDatabase formation, List<string> errors)
        {
            List<KeyValuePair<int, ERace>> sorted = new List<KeyValuePair<int, ERace>>();
            HashSet<int> orders = new HashSet<int>();
            foreach (Race_RunRow row in rows ?? Array.Empty<Race_RunRow>())
            {
                if (row == null || FormationDatabase.TryParseEnum(row.race, out ERace race) == false || formation.RaceRowOf(race) == null)
                {
                    errors.Add($"Race_Run.json race '{row?.race}' 가 Race 에 없음");
                    continue;
                }
                if (_orderOf.ContainsKey(race))
                {
                    errors.Add($"Race_Run.json race {race} 중복");
                    continue;
                }
                if (orders.Add(row.order) == false)
                {
                    errors.Add($"Race_Run.json order {row.order} 중복");
                    continue;
                }
                if (row.iconBgHex == null || HexColor.IsMatch(row.iconBgHex) == false)
                {
                    errors.Add($"Race_Run.json {race} iconBgHex '{row.iconBgHex}' 는 #RRGGBB 여야 함");
                }
                _orderOf[race] = row.order;
                _iconBgOf[race] = row.iconBgHex;
                sorted.Add(new KeyValuePair<int, ERace>(row.order, race));
            }
            sorted.Sort((a, b) => a.Key.CompareTo(b.Key));
            foreach (KeyValuePair<int, ERace> pair in sorted)
            {
                _races.Add(pair.Value);
            }
            if (_races.Count < Config.pickCount)
            {
                errors.Add($"Race_Run.json 행 수 {_races.Count} 가 pickCount {Config.pickCount} 보다 적음");
            }
        }

        //# 카드 대상 몬스터는 아이콘 바탕색이 있어야 하므로 Race_Run 에 있어야 한다 — LoadRaces 다음에 부른다.
        private void ValidateCardRaces(List<string> errors)
        {
            foreach (RunCard card in Cards.Cards)
            {
                foreach (ERace race in card.Races)
                {
                    if (IsRunRace(race) == false)
                    {
                        errors.Add($"RunCard_Species.json ({card.Id}, {race}) 의 몬스터가 Race_Run 에 없음(아이콘 바탕색이 없음)");
                    }
                }
            }
        }

        private void LoadGrades(SoulGradeRow[] rows, Func<int, bool> stringExists, List<string> errors)
        {
            int weightSum = 0;
            foreach (SoulGradeRow row in rows ?? Array.Empty<SoulGradeRow>())
            {
                if (row == null || row.grade < 1)
                {
                    errors.Add("SoulGrade.json grade 는 1 이상이어야 함");
                    continue;
                }
                if (_grades.ContainsKey(row.grade))
                {
                    errors.Add($"SoulGrade.json grade {row.grade} 중복");
                    continue;
                }
                if (row.weight < 0)
                {
                    errors.Add($"SoulGrade.json grade {row.grade} weight 는 0 이상이어야 함");
                }
                if (row.effectMul > 0f == false)
                {
                    errors.Add($"SoulGrade.json grade {row.grade} effectMul 은 0 보다 커야 함");
                }
                if (string.IsNullOrEmpty(row.colorHex) || HexColor.IsMatch(row.colorHex) == false)
                {
                    errors.Add($"SoulGrade.json grade {row.grade} colorHex '{row.colorHex}' 는 #rrggbb 여야 함");
                }
                if (stringExists != null && (row.nameKey < 1 || stringExists(row.nameKey) == false))
                {
                    errors.Add($"SoulGrade.json grade {row.grade} nameKey {row.nameKey} 가 Strings_Ko 에 없음");
                }
                weightSum += row.weight;
                _grades[row.grade] = row;
            }
            if (_grades.Count == 0)
            {
                errors.Add("SoulGrade.json 이 비어 있음");
                return;
            }
            if (weightSum != ExpectedWeightSum)
            {
                errors.Add($"SoulGrade.json weight 합 {weightSum} 가 {ExpectedWeightSum} 이 아님");
            }
            int expected = 1;
            float previous = 0f;
            foreach (SoulGradeRow row in _grades.Values)
            {
                if (row.grade != expected)
                {
                    errors.Add($"SoulGrade.json grade 가 1..n 연속이 아님({row.grade} 앞에 {expected} 누락)");
                    break;
                }
                if (row.effectMul > previous == false)
                {
                    errors.Add($"SoulGrade.json effectMul 은 grade 순으로 단조 증가해야 함(grade {row.grade})");
                }
                previous = row.effectMul;
                ++expected;
            }
        }

        private void LoadSlot(List<string> errors)
        {
            if (Slot.startShards < 0)
            {
                errors.Add("SoulSlot startShards 는 0 이상이어야 함");
            }
            if (Slot.reelSeconds > 0f == false)
            {
                errors.Add("SoulSlot reelSeconds 는 0 보다 커야 함");
            }
            SoulGradeRow neutral = GradeRow(Slot.neutralGrade);
            if (neutral == null)
            {
                errors.Add($"SoulSlot neutralGrade {Slot.neutralGrade} 가 SoulGrade 에 없음");
            }
            else if (Math.Abs(neutral.effectMul - 1f) > 1e-6f)
            {
                errors.Add($"SoulSlot neutralGrade {Slot.neutralGrade} 의 effectMul 이 1.0 이 아님");
            }
        }

        private void LoadSpins(SoulSlot_SpinRow[] rows, List<string> errors)
        {
            foreach (SoulSlot_SpinRow row in rows ?? Array.Empty<SoulSlot_SpinRow>())
            {
                if (row == null || row.spinIndex < 1)
                {
                    errors.Add("SoulSlot_Spin.json spinIndex 는 1 이상이어야 함");
                    continue;
                }
                if (_spinCost.ContainsKey(row.spinIndex))
                {
                    errors.Add($"SoulSlot_Spin.json spinIndex {row.spinIndex} 중복");
                    continue;
                }
                if (row.cost < 1)
                {
                    errors.Add($"SoulSlot_Spin.json spinIndex {row.spinIndex} cost 는 1 이상이어야 함");
                }
                _spinCost[row.spinIndex] = row.cost;
            }
            if (_spinCost.Count == 0)
            {
                errors.Add("SoulSlot_Spin.json 이 비어 있음");
                return;
            }
            int expected = 1;
            foreach (int index in _spinCost.Keys)
            {
                if (index != expected)
                {
                    errors.Add($"SoulSlot_Spin.json spinIndex 가 1..n 연속이 아님({index} 앞에 {expected} 누락)");
                    break;
                }
                ++expected;
            }
        }

        //# FK(Card, Card_Param) + 모든 등급에서 결과 > 0 + Delta 는 v != 1(등급에 따라 효과가 단조로 변해야 함).
        private void LoadScales(Card_GradeScaleRow[] rows, CardDatabase cards, List<string> errors)
        {
            HashSet<string> seen = new HashSet<string>();
            foreach (Card_GradeScaleRow row in rows ?? Array.Empty<Card_GradeScaleRow>())
            {
                if (row == null
                    || FormationDatabase.TryParseEnum(row.cardId, out ECardId card) == false
                    || FormationDatabase.TryParseEnum(row.mode, out ECardGradeScaleMode mode) == false)
                {
                    errors.Add($"Card_GradeScale.json cardId '{row?.cardId}' 또는 mode '{row?.mode}' 가 Enum 값명이 아님");
                    continue;
                }
                CardEntry entry = cards.GetCard(card);
                if (entry == null || entry.Params == null || entry.Params.Values.TryGetValue(row.paramKey ?? string.Empty, out float value) == false)
                {
                    errors.Add($"Card_GradeScale.json ({row.cardId}, {row.paramKey}) 가 Card_Param 에 없음");
                    continue;
                }
                if (seen.Add(row.cardId + "|" + row.paramKey) == false)
                {
                    errors.Add($"Card_GradeScale.json ({row.cardId}, {row.paramKey}) 중복");
                    continue;
                }
                if (mode == ECardGradeScaleMode.Delta && Math.Abs(value - 1f) < 1e-6f)
                {
                    errors.Add($"Card_GradeScale.json ({row.cardId}, {row.paramKey}) Delta 의 기준값이 1 이라 등급 효과가 없음");
                }
                foreach (SoulGradeRow grade in _grades.Values)
                {
                    if (SoulGradeRules.ScaleParam(mode, value, grade.effectMul) > 0f == false)
                    {
                        errors.Add($"Card_GradeScale.json ({row.cardId}, {row.paramKey}) 등급 {grade.grade} 결과가 0 이하");
                        break;
                    }
                }
                if (_scales.TryGetValue(card, out Dictionary<string, ECardGradeScaleMode> map) == false)
                {
                    map = new Dictionary<string, ECardGradeScaleMode>();
                    _scales[card] = map;
                }
                map[row.paramKey] = mode;
            }
        }

        private void LoadSpeciesAll(Card_SpeciesAllRow[] rows, FormationDatabase formation, CardDatabase cards, List<string> errors)
        {
            HashSet<string> seen = new HashSet<string>();
            foreach (Card_SpeciesAllRow row in rows ?? Array.Empty<Card_SpeciesAllRow>())
            {
                if (row == null)
                    continue;
                bool cardOk = FormationDatabase.TryParseEnum(row.cardId, out ECardId card) && cards.GetCard(card) != null;
                if (cardOk == false)
                {
                    errors.Add($"Card_SpeciesAll.json cardId '{row.cardId}' 가 Card 에 없음");
                }
                bool monsterOk = FormationDatabase.TryParseMonster(row.monster, out EMonster monster) && formation.HasMonster(monster);
                if (monsterOk == false)
                {
                    errors.Add($"Card_SpeciesAll.json monster '{row.monster}' 가 Race_Monster 에 없음");
                }
                if (seen.Add(row.cardId + "|" + row.monster) == false)
                {
                    errors.Add($"Card_SpeciesAll.json ({row.cardId}, {row.monster}) 중복");
                    continue;
                }
                if (cardOk == false || monsterOk == false)
                    continue;
                if (_speciesAll.TryGetValue(card, out List<EMonster> list) == false)
                {
                    list = new List<EMonster>();
                    _speciesAll[card] = list;
                }
                list.Add(monster);
            }
        }

        //# speciesCount 유일·시작 선택 수 초과, 배율 1 이상(§9.3). 오름차순으로 보관한다.
        private void LoadSpeciesBonuses(RunSpeciesBonusRow[] rows, List<string> errors)
        {
            HashSet<int> seen = new HashSet<int>();
            foreach (RunSpeciesBonusRow row in rows ?? Array.Empty<RunSpeciesBonusRow>())
            {
                if (row == null)
                    continue;
                if (row.speciesCount <= Config.pickCount || seen.Add(row.speciesCount) == false)
                {
                    errors.Add($"RunSpeciesBonus.json speciesCount {row.speciesCount} 가 시작 선택 수 {Config.pickCount} 이하이거나 중복");
                    continue;
                }
                if (row.hpMul >= 1f == false || row.powerMul >= 1f == false)
                {
                    errors.Add($"RunSpeciesBonus.json speciesCount {row.speciesCount} 의 hpMul·powerMul 은 1 이상이어야 함");
                    continue;
                }
                _speciesBonuses.Add(row);
            }
            _speciesBonuses.Sort((a, b) => a.speciesCount.CompareTo(b.speciesCount));
        }

        private static int FirstKey(IEnumerable<int> keys)
        {
            foreach (int key in keys)
                return key;
            return 0;
        }

        private static int LastKey(IEnumerable<int> keys)
        {
            int last = 0;
            foreach (int key in keys)
            {
                last = key;
            }
            return last;
        }
    }
}

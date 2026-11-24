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
        private static readonly Regex HexColor = new Regex("^#[0-9a-fA-F]{6}$");
        private static readonly Dictionary<string, ECardGradeScaleMode> EmptyScales = new Dictionary<string, ECardGradeScaleMode>();

        //# 로드·검증 성공 시에만 채워진다.
        public static RunDatabase Current { get; set; }

        private readonly List<ERace> _races = new List<ERace>();
        private readonly Dictionary<ERace, int> _orderOf = new Dictionary<ERace, int>();
        private readonly SortedDictionary<int, SoulGradeRow> _grades = new SortedDictionary<int, SoulGradeRow>();
        private readonly SortedDictionary<int, int> _spinCost = new SortedDictionary<int, int>();
        private readonly Dictionary<ECardId, Dictionary<string, ECardGradeScaleMode>> _scales = new Dictionary<ECardId, Dictionary<string, ECardGradeScaleMode>>();
        private readonly Dictionary<ECardId, List<EMonster>> _speciesAll = new Dictionary<ECardId, List<EMonster>>();

        private RunDatabase(RunConfigRow config, SoulSlotRow slot)
        {
            Config = config;
            Slot = slot;
        }

        public RunConfigRow Config { get; }
        public SoulSlotRow Slot { get; }

        //# 후보 종족 — order 오름차순.
        public IReadOnlyList<ERace> Races => _races;
        public int OrderOf(ERace race) => _orderOf.TryGetValue(race, out int order) ? order : int.MaxValue;
        public bool IsRunRace(ERace race) => _orderOf.ContainsKey(race);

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
        public static RunDatabase Build(RunDataSet data, FormationDatabase formation, CardDatabase cards, Func<int, bool> stringExists = null)
        {
            if (data == null || data.Config == null || data.Slot == null)
                throw new ChapterDataException("런 데이터(RunConfig/SoulSlot)가 비어 있음");
            if (formation == null || cards == null)
                throw new ChapterDataException("런 데이터 검증에는 편성·카드 데이터가 필요함");

            List<string> errors = new List<string>();
            RunDatabase db = new RunDatabase(data.Config, data.Slot);
            db.LoadConfig(errors);
            db.LoadRaces(data.Races, formation, errors);
            db.LoadGrades(data.Grades, stringExists, errors);
            db.LoadSlot(errors);
            db.LoadSpins(data.Spins, errors);
            db.LoadScales(data.Scales, cards, errors);
            db.LoadSpeciesAll(data.SpeciesAll, formation, cards, errors);
            if (errors.Count > 0)
                throw new ChapterDataException("런 데이터 검증 실패:\n - " + string.Join("\n - ", errors));
            return db;
        }

        private void LoadConfig(List<string> errors)
        {
            if (Config.pickCount < 1 || Config.nestsPerRace < 1)
            {
                errors.Add("RunConfig pickCount·nestsPerRace 는 1 이상이어야 함");
            }
            else if (Config.pickCount * Config.nestsPerRace != FormationDatabase.SlotCount)
            {
                errors.Add($"RunConfig pickCount x nestsPerRace({Config.pickCount * Config.nestsPerRace}) 가 둥지 수 {FormationDatabase.SlotCount} 와 다름");
            }
            if (Config.startStageLinear < 1)
            {
                errors.Add("RunConfig startStageLinear 는 1 이상이어야 함");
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
                _orderOf[race] = row.order;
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

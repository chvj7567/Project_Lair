using System.Collections.Generic;
using System.IO;
using ChvjUnityInfra;
using Lair.Data;
using Lair.RunMode;
using UnityEngine;

namespace Lair.Tests.EditMode
{
    //# Run(런 시작 종족 편성 + 영혼 슬롯) 본격 스위트 공용 — 출하 JSON 7종을 변경 가능한 리스트로 읽어 한 곳만 비틀어 RunDatabase 를 만든다(위반 케이스용).
    public class RunTestData
    {
        public RunConfigRow Config;
        public List<RunConfig_NestRow> Nests;
        public List<RunConfig_StageCapRow> StageCap;
        public List<HeroArchetype_RunHintRow> Hints;
        public List<HeroSkill_DescRow> SkillDescs;
        public List<Race_RunRow> Races;
        public List<SoulGradeRow> Grades;
        public SoulSlotRow Slot;
        public List<SoulSlot_SpinRow> Spins;
        public List<Card_GradeScaleRow> Scales;
        public List<Card_SpeciesAllRow> SpeciesAll;
        public RunCardDataSet Cards;
        public List<RunSpeciesBonusRow> SpeciesBonus;

        private static string Dir => WorldMapTestSupport.JsonDir;

        private static List<T> Load<T>(string name)
        {
            return new List<T>(JsonArrayUtility.FromJsonArray<T>(File.ReadAllText(Dir + name + ".json")));
        }

        public static RunTestData Shipped()
        {
            return new RunTestData
            {
                Config = JsonUtility.FromJson<RunConfigRow>(File.ReadAllText(Dir + "RunConfig.json")),
                Nests = Load<RunConfig_NestRow>("RunConfig_Nest"),
                StageCap = Load<RunConfig_StageCapRow>("RunConfig_StageCap"),
                Hints = Load<HeroArchetype_RunHintRow>("HeroArchetype_RunHint"),
                SkillDescs = Load<HeroSkill_DescRow>("HeroSkill_Desc"),
                Races = Load<Race_RunRow>("Race_Run"),
                Grades = Load<SoulGradeRow>("SoulGrade"),
                Slot = JsonUtility.FromJson<SoulSlotRow>(File.ReadAllText(Dir + "SoulSlot.json")),
                Spins = Load<SoulSlot_SpinRow>("SoulSlot_Spin"),
                Scales = Load<Card_GradeScaleRow>("Card_GradeScale"),
                SpeciesAll = Load<Card_SpeciesAllRow>("Card_SpeciesAll"),
                Cards = ShippedCardSet(),
                SpeciesBonus = Load<RunSpeciesBonusRow>("RunSpeciesBonus"),
            };
        }

        public static RunCardDataSet ShippedCardSet()
        {
            return new RunCardDataSet
            {
                Categories = Load<RunCardCategoryRow>("RunCardCategory").ToArray(),
                Cards = Load<RunCardRow>("RunCard").ToArray(),
                Species = Load<RunCard_SpeciesRow>("RunCard_Species").ToArray(),
                Limits = Load<RunCard_LimitRow>("RunCard_Limit").ToArray(),
                Ops = Load<RunCard_OpRow>("RunCard_Op").ToArray(),
                OpRaces = Load<RunCard_Op_RaceRow>("RunCard_Op_Race").ToArray(),
                ShotFx = Load<RunCard_ShotFxRow>("RunCard_ShotFx").ToArray(),
                Icons = Load<RunCard_IconRow>("RunCard_Icon").ToArray(),
                IconSymbols = Load<RunCard_IconSymbolRow>("RunCard_IconSymbol").ToArray(),
                Secrets = Load<RunSecretRow>("RunSecret").ToArray(),
                Conditions = Load<RunSecret_ConditionRow>("RunSecret_Condition").ToArray(),
                ConditionCards = Load<RunSecret_Condition_CardRow>("RunSecret_Condition_Card").ToArray(),
                Rewards = Load<RunSecret_RewardRow>("RunSecret_Reward").ToArray(),
            };
        }

        public RunTestData UseSixRaces()
        {
            Races.Clear();
            for (int i = 0; i < RunTestKit.Order.Length; ++i)
            {
                Races.Add(new Race_RunRow { race = RunTestKit.Order[i].ToString(), order = i + 1, iconBgHex = RunTestKit.OrderIconBgHex[i] });
            }
            return this;
        }

        public RunDataSet ToSet()
        {
            return new RunDataSet
            {
                Config = Config,
                Nests = Nests.ToArray(),
                StageCap = StageCap.ToArray(),
                Hints = Hints.ToArray(),
                SkillDescs = SkillDescs.ToArray(),
                Races = Races.ToArray(),
                Grades = Grades.ToArray(),
                Slot = Slot,
                Spins = Spins.ToArray(),
                Scales = Scales.ToArray(),
                SpeciesAll = SpeciesAll.ToArray(),
                Cards = Cards,
                SpeciesBonus = SpeciesBonus?.ToArray(),
            };
        }

        //# Strings_Ko 존재 검사까지 포함한 출하 조건 조립.
        public RunDatabase Build()
        {
            return RunDatabase.Build(ToSet(), FormationTestKit.ShippedDb(), WorldMapTestSupport.ShippedCards(), id => WorldMapTestSupport.Text(id).Length > 0,
                WorldMapTestSupport.FullDb(), WorldMapTestSupport.ShippedHeroSkills(), text: WorldMapTestSupport.Text);
        }
    }

    //# 결과를 미리 지정하는 가짜 난수 — 큐가 비면 예외(의도치 않은 추가 추첨 검출).
    public sealed class FakeSoulRandom : ISoulRandom
    {
        private readonly Queue<int> _values;

        public FakeSoulRandom(params int[] percents)
        {
            _values = new Queue<int>(percents);
        }

        public int Remaining => _values.Count;

        public int NextPercent()
        {
            if (_values.Count == 0)
                throw new System.InvalidOperationException("FakeSoulRandom 큐가 비었는데 추첨이 호출됨");
            return _values.Dequeue();
        }
    }

    public static class RunTestKit
    {
        //# 6종 후보 순서 (= ERace 정의 순). 출하 Race_Run 도 2B 부터 같은 6행(order 는 Ignis 1·Lemur 2·Nox 3·Hexia 4·Miar 5·Phantas 6)이다.
        public static readonly ERace[] Order = { ERace.Ignis, ERace.Lemur, ERace.Nox, ERace.Hexia, ERace.Miar, ERace.Phantas };

        //# Order 와 같은 순서의 아이콘 바탕색 (run-card-icons §3.1).
        public static readonly string[] OrderIconBgHex = { "#C2551F", "#2F7D8C", "#6D4A9E", "#9C3F74", "#4D7D2C", "#9A8A35" };

        public static RunDatabase ShippedDb()
        {
            return RunTestData.Shipped().Build();
        }

        //# 종족 선택·배정 로직 검증용 — Race_Run 만 6종 후보로 바꾼 데이터.
        public static RunDatabase SixRaceDb()
        {
            return RunTestData.Shipped().UseSixRaces().Build();
        }

        //# 기획서 §4 배치(첫째 3·2, 둘째 4·1, 셋째 5·6)를 JSON 과 무관하게 손으로 적은 기대값 — 인덱스 = 둥지 번호 - 1.
        public static ERace?[] ExpectedNests(IReadOnlyList<ERace> picks)
        {
            ERace?[] nests = new ERace?[6];
            if (picks.Count > 0) { nests[2] = picks[0]; nests[1] = picks[0]; }
            if (picks.Count > 1) { nests[3] = picks[1]; nests[0] = picks[1]; }
            if (picks.Count > 2) { nests[4] = picks[2]; nests[5] = picks[2]; }
            return nests;
        }

        public static IReadOnlyList<RunConfig_NestRow> ShippedNests()
        {
            return RunTestData.Shipped().Nests;
        }

        //# 시작 조각만 지정한 세션 — 고른 순서 이그니스·눅스·미아르.
        public static RunSession SessionWith(int shards)
        {
            ERace[] selected = { ERace.Ignis, ERace.Nox, ERace.Miar };
            ERace[] nests = { ERace.Nox, ERace.Ignis, ERace.Ignis, ERace.Nox, ERace.Miar, ERace.Miar };
            return new RunSession(selected, nests, shards, 1);
        }

        //# n 개 중 k 개 조합(원소 순서 = source 순서).
        public static List<List<T>> Combinations<T>(IReadOnlyList<T> source, int k)
        {
            List<List<T>> result = new List<List<T>>();
            Combine(source, k, 0, new List<T>(), result);
            return result;
        }

        private static void Combine<T>(IReadOnlyList<T> source, int k, int start, List<T> current, List<List<T>> result)
        {
            if (current.Count == k)
            {
                result.Add(new List<T>(current));
                return;
            }
            for (int i = start; i < source.Count; ++i)
            {
                current.Add(source[i]);
                Combine(source, k, i + 1, current, result);
                current.RemoveAt(current.Count - 1);
            }
        }

        public static List<List<T>> Permutations<T>(IReadOnlyList<T> source)
        {
            List<List<T>> result = new List<List<T>>();
            Permute(new List<T>(source), 0, result);
            return result;
        }

        //# n 개 중 k 개를 순서 있게 뽑은 모든 열(nPk) — 6P3 = 120.
        public static List<List<T>> KPermutations<T>(IReadOnlyList<T> source, int k)
        {
            List<List<T>> result = new List<List<T>>();
            foreach (List<T> combo in Combinations(source, k))
            {
                result.AddRange(Permutations(combo));
            }
            return result;
        }

        private static void Permute<T>(List<T> items, int index, List<List<T>> result)
        {
            if (index == items.Count)
            {
                result.Add(new List<T>(items));
                return;
            }
            for (int i = index; i < items.Count; ++i)
            {
                T temp = items[index];
                items[index] = items[i];
                items[i] = temp;
                Permute(items, index + 1, result);
                temp = items[index];
                items[index] = items[i];
                items[i] = temp;
            }
        }
    }
}

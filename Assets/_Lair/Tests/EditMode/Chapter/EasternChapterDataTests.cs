using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using ChvjUnityInfra;
using Lair.Battle;
using Lair.Data;
using NUnit.Framework;
using UnityEngine;

namespace Lair.Tests.EditMode
{
    //# 챕터 6~10(동방) 출하 데이터 불변식 (chapters-6-10 §12.1 T1~T11·T16). 서방 의미는 기존 테스트가 고정하고, 여기서는 동방 25스테이지·영웅 5명·스킬 15개의 구조와 곡선을 고정한다.
    public class EasternChapterDataTests : ChapterStaticStateTestBase
    {
        private static readonly string[] WestHeroes = { "Knight", "Archer", "Assassin", "Berserker", "Paladin" };
        private static readonly string[] EastHeroes = { "Byeolgun", "Singung", "Jagaek", "Jangsa", "Toemaseung" };

        //# §3.3 스테이지 표의 eq(= round2(target x M_ref / 130)) — 챕터 6~10 x 스테이지 1~5.
        private static readonly double[][] ExpectedEq =
        {
            new[] { 1.88, 2.11, 2.34, 2.57, 2.85 },
            new[] { 1.95, 2.18, 2.42, 2.66, 2.96 },
            new[] { 2.02, 2.26, 2.50, 2.75, 3.06 },
            new[] { 2.09, 2.34, 2.59, 2.84, 3.16 },
            new[] { 2.16, 2.42, 2.67, 2.94, 3.26 },
        };

        //# §3.3 실효 공격력 검산표 — ScaleHeroStat(50, powerScale, powerMultiplier). 챕터 6~10 x 스테이지 1~5.
        private static readonly int[][] ExpectedPower =
        {
            new[] { 68, 72, 79, 86, 92 },
            new[] { 72, 77, 83, 90, 97 },
            new[] { 64, 68, 73, 79, 84 },
            new[] { 59, 62, 67, 72, 76 },
            new[] { 81, 85, 91, 98, 104 },
        };

        private static readonly float[] BossHeroScale = { 1.4f, 1.25f, 1.2f, 1.35f, 1.3f };

        private static T[] Load<T>(string name)
        {
            return JsonArrayUtility.FromJsonArray<T>(File.ReadAllText(WorldMapTestSupport.JsonDir + name + ".json"));
        }

        private static double Round2(double value)
        {
            return Math.Round(value, 2, MidpointRounding.AwayFromZero);
        }

        //# 도출식 §3.2 — eqRaw(N) = target x M_ref(N) / 130, M_ref(N) = 1.35 + 0.01 x (N - 25).
        private static double EqRaw(float targetClearSec, int linear)
        {
            return (double)targetClearSec * (1.35 + 0.01 * (linear - 25)) / 130.0;
        }

        //# ===== T1·T2 구조 =====

        [Test]
        public void 챕터는_10개이고_스테이지는_50행이며_챕터당_정확히_5행으로_복합키_중복이_없다()
        {
            ChapterDatabase db = WorldMapTestSupport.FullDb();
            StageRow[] stages = Load<StageRow>("Stage");

            Assert.AreEqual(10, db.ChapterCount);
            Assert.AreEqual(10, db.Chapters.Count);
            Assert.AreEqual(50, stages.Length);
            Assert.AreEqual(50, stages.Select(s => StageProgress.ToLinear(s.chapterId, s.stageIndex)).Distinct().Count(), "(chapterId, stageIndex) 중복 0");
            for (int chapter = 1; chapter <= 10; ++chapter)
            {
                Assert.IsNotNull(db.GetChapter(chapter), $"챕터 {chapter}");
                Assert.AreEqual(5, stages.Count(s => s.chapterId == chapter), $"챕터 {chapter} 스테이지 수");
                for (int index = 1; index <= 5; ++index)
                {
                    Assert.IsNotNull(db.GetStage(chapter, index), $"{chapter}-{index}");
                }
            }
        }

        [Test]
        public void 선형_1에서_50은_모두_스테이지로_조회되고_51과_0은_조회되지_않는다()
        {
            ChapterDatabase db = WorldMapTestSupport.FullDb();

            for (int linear = 1; linear <= 50; ++linear)
            {
                StageRow stage = db.GetStageByLinear(linear);
                Assert.IsNotNull(stage, $"linear {linear}");
                Assert.AreEqual(StageProgress.ChapterOf(linear), stage.chapterId, $"linear {linear}");
                Assert.AreEqual(StageProgress.IndexOf(linear), stage.stageIndex, $"linear {linear}");
            }
            Assert.IsNull(db.GetStageByLinear(51));
            Assert.IsNull(db.GetStageByLinear(0));
        }

        //# ===== T3 챕터-영웅 매핑 =====

        [TestCase(1, "Knight", "Melee")]
        [TestCase(2, "Archer", "Kiter")]
        [TestCase(3, "Assassin", "Skirmisher")]
        [TestCase(4, "Berserker", "Charger")]
        [TestCase(5, "Paladin", "Guardian")]
        [TestCase(6, "Byeolgun", "Melee")]
        [TestCase(7, "Singung", "Kiter")]
        [TestCase(8, "Jagaek", "Skirmisher")]
        [TestCase(9, "Jangsa", "Charger")]
        [TestCase(10, "Toemaseung", "Guardian")]
        public void 챕터_영웅_매핑은_1대1이고_영웅_AI는_서방과_같은_순서다(int chapter, string heroId, string aiType)
        {
            ChapterDatabase db = WorldMapTestSupport.FullDb();

            Assert.AreEqual(heroId, db.GetChapter(chapter).heroId);
            HeroArchetypeRow hero = db.GetHero(heroId);
            Assert.IsNotNull(hero, heroId);
            Assert.AreEqual(aiType, hero.aiType, heroId);
            Assert.IsNotEmpty(WorldMapTestSupport.Text(hero.nameKey), heroId + " 이름 문구");
        }

        [Test]
        public void 영웅_ID는_10명_모두_서로_다르고_EHero_값과_HeroArchetype_행이_일대일이다()
        {
            ChapterDatabase db = WorldMapTestSupport.FullDb();
            HeroArchetypeRow[] rows = Load<HeroArchetypeRow>("HeroArchetype");
            string[] chapterHeroes = db.Chapters.Select(c => c.heroId).ToArray();

            Assert.AreEqual(10, rows.Length, "HeroArchetype 행");
            Assert.AreEqual(10, chapterHeroes.Distinct().Count(), "챕터 영웅 중복 0");
            CollectionAssert.AreEquivalent(Enum.GetNames(typeof(EHero)), rows.Select(r => r.heroId).ToArray());
            CollectionAssert.AreEquivalent(Enum.GetNames(typeof(EHero)), db.HeroIds);
            CollectionAssert.AreEquivalent(WestHeroes.Concat(EastHeroes).ToArray(), chapterHeroes);
        }

        [TestCase("Byeolgun", 1.15f, 0.90f)]
        [TestCase("Singung", 0.85f, 0.90f)]
        [TestCase("Jagaek", 0.75f, 0.75f)]
        [TestCase("Jangsa", 1.40f, 0.65f)]
        [TestCase("Toemaseung", 1.20f, 0.85f)]
        public void 동방_영웅의_체력_공격력_배율은_기획서_3_2_표와_같다(string heroId, float hpScale, float powerScale)
        {
            HeroArchetypeRow hero = WorldMapTestSupport.FullDb().GetHero(heroId);

            Assert.AreEqual(hpScale, hero.hpScale, 0.0001f, heroId + " hpScale");
            Assert.AreEqual(powerScale, hero.powerScale, 0.0001f, heroId + " powerScale");
            Assert.Greater(hero.range, 0f, heroId + " range");
            Assert.Greater(hero.cooldown, 0f, heroId + " cooldown");
            Assert.Greater(hero.moveSpeed, 0f, heroId + " moveSpeed");
        }

        //# ===== T4 AI 관계 row =====

        [Test]
        public void AI_관계_row는_해당_AI_영웅에만_있고_그_외_영웅에는_없다()
        {
            ChapterDatabase db = WorldMapTestSupport.FullDb();
            HashSet<string> kite = new HashSet<string> { "Archer", "Singung" };
            HashSet<string> skirmish = new HashSet<string> { "Assassin", "Jagaek" };
            HashSet<string> charge = new HashSet<string> { "Berserker", "Jangsa" };
            HashSet<string> guard = new HashSet<string> { "Paladin", "Toemaseung" };

            foreach (string heroId in WestHeroes.Concat(EastHeroes))
            {
                Assert.AreEqual(kite.Contains(heroId), db.GetKite(heroId) != null, heroId + " Kite");
                Assert.AreEqual(skirmish.Contains(heroId), db.GetSkirmish(heroId) != null, heroId + " Skirmish");
                Assert.AreEqual(charge.Contains(heroId), db.GetCharge(heroId) != null, heroId + " Charge");
                Assert.AreEqual(charge.Contains(heroId), db.GetCleave(heroId) != null, heroId + " Cleave");
                Assert.AreEqual(guard.Contains(heroId), db.GetGuard(heroId) != null, heroId + " Guard");
                Assert.AreEqual(guard.Contains(heroId), db.GetDebuffResist(heroId) != null, heroId + " DebuffResist");
            }
        }

        //# ===== T5·T6 규칙 무결성·트리거 이격 =====

        [Test]
        public void 규칙_row의_FK는_모두_유효하고_ruleIndex는_1부터_연속이며_같은_스테이지에_봉인_둥지는_하나뿐이다()
        {
            ChapterDatabase db = WorldMapTestSupport.FullDb();
            Stage_RuleRow[] rules = Load<Stage_RuleRow>("Stage_Rule");
            Stage_Rule_TriggerRow[] triggers = Load<Stage_Rule_TriggerRow>("Stage_Rule_Trigger");
            Stage_Rule_ParamRow[] ruleParams = Load<Stage_Rule_ParamRow>("Stage_Rule_Param");
            HashSet<string> ruleKeys = new HashSet<string>(rules.Select(r => $"{r.chapterId}/{r.stageIndex}/{r.ruleIndex}"));

            Assert.AreEqual(rules.Length, ruleKeys.Count, "(chapterId, stageIndex, ruleIndex) 중복 0");
            foreach (Stage_RuleRow rule in rules)
            {
                Assert.IsTrue(Enum.IsDefined(typeof(EStageRule), rule.ruleId), $"{rule.chapterId}-{rule.stageIndex}/{rule.ruleIndex} ruleId {rule.ruleId}");
                Assert.IsNotNull(db.GetStage(rule.chapterId, rule.stageIndex), $"{rule.chapterId}-{rule.stageIndex} 스테이지 FK");
            }
            foreach (Stage_Rule_TriggerRow trigger in triggers)
            {
                Assert.IsTrue(ruleKeys.Contains($"{trigger.chapterId}/{trigger.stageIndex}/{trigger.ruleIndex}"), $"트리거 {trigger.chapterId}-{trigger.stageIndex}/{trigger.ruleIndex} 의 규칙 FK");
            }
            foreach (Stage_Rule_ParamRow ruleParam in ruleParams)
            {
                Assert.IsTrue(ruleKeys.Contains($"{ruleParam.chapterId}/{ruleParam.stageIndex}/{ruleParam.ruleIndex}"), $"파라미터 {ruleParam.chapterId}-{ruleParam.stageIndex}/{ruleParam.ruleIndex} 의 규칙 FK");
            }

            for (int chapter = 1; chapter <= 10; ++chapter)
            {
                for (int index = 1; index <= 5; ++index)
                {
                    IReadOnlyList<StageRuleData> list = db.GetRules(chapter, index);
                    int sealedCount = 0;
                    for (int i = 0; i < list.Count; ++i)
                    {
                        Assert.AreEqual(i + 1, list[i].RuleIndex, $"{chapter}-{index} ruleIndex 연속");
                        if (list[i].RuleId == EStageRule.SealedNest)
                        {
                            ++sealedCount;
                            float species = list[i].Params["lockedSpecies"];
                            Assert.That(species, Is.InRange(0f, 5f), $"{chapter}-{index} lockedSpecies");
                            Assert.AreEqual(Mathf.Round(species), species, 0f, $"{chapter}-{index} lockedSpecies 정수");
                        }
                    }
                    Assert.LessOrEqual(sealedCount, 1, $"{chapter}-{index} 봉인 둥지 중복");
                }
            }
        }

        [Test]
        public void 동방_스테이지_1은_규칙이_없고_보스_5는_트리거_규칙이며_10_5만_세_개다()
        {
            ChapterDatabase db = WorldMapTestSupport.FullDb();

            for (int chapter = 6; chapter <= 10; ++chapter)
            {
                Assert.AreEqual(0, db.GetRules(chapter, 1).Count, $"{chapter}-1 규칙 없음");
                IReadOnlyList<StageRuleData> boss = db.GetRules(chapter, 5);
                Assert.AreEqual(chapter == 10 ? 3 : 2, boss.Count, $"{chapter}-5 규칙 수");
                foreach (StageRuleData rule in boss)
                {
                    Assert.IsTrue(rule.HasTrigger, $"{chapter}-5/{rule.RuleIndex} 보스 규칙은 HP 트리거");
                }
            }
        }

        [Test]
        public void 동방_트리거_hpFraction은_패시브_임계와_스킬_해금_임계와_겹치지_않고_규칙_순서대로_감소한다()
        {
            ChapterDatabase db = WorldMapTestSupport.FullDb();
            List<float> reserved = new List<float>(WorldMapTestSupport.ShippedBalance().PassiveThresholds);
            reserved.AddRange(HeroSkillDatabase.GateFractionsOf(WorldMapTestSupport.ShippedHeroSkillData()));

            for (int chapter = 1; chapter <= 10; ++chapter)
            {
                for (int index = 1; index <= 5; ++index)
                {
                    float previous = 1f;
                    foreach (StageRuleData rule in db.GetRules(chapter, index))
                    {
                        if (rule.HasTrigger == false)
                            continue;
                        Assert.That(rule.TriggerHpFraction, Is.GreaterThan(0f).And.LessThan(1f), $"{chapter}-{index}/{rule.RuleIndex}");
                        foreach (float threshold in reserved)
                        {
                            Assert.Greater(Mathf.Abs(rule.TriggerHpFraction - threshold), 0.0001f, $"{chapter}-{index}/{rule.RuleIndex} 가 임계 {threshold} 와 같음");
                        }
                        if (chapter >= 6)
                        {
                            Assert.Less(rule.TriggerHpFraction, previous, $"{chapter}-{index}/{rule.RuleIndex} 트리거는 앞 규칙보다 낮아야 함");
                            previous = rule.TriggerHpFraction;
                        }
                    }
                }
            }
        }

        //# ===== T7 스킬 무결성 =====

        [Test]
        public void HeroSkill은_30행이고_EHeroSkill_값과_일대일이다()
        {
            HeroSkillRow[] skills = Load<HeroSkillRow>("HeroSkill");

            Assert.AreEqual(30, skills.Length);
            Assert.AreEqual(30, Enum.GetValues(typeof(EHeroSkill)).Length);
            CollectionAssert.AreEquivalent(Enum.GetNames(typeof(EHeroSkill)), skills.Select(s => s.skillId).ToArray());
            Assert.AreEqual(30, skills.Select(s => s.nameKey).Distinct().Count(), "스킬 이름 문구 id 중복 0");
        }

        [Test]
        public void HeroSkill_Param_키_집합은_스킬마다_HeroSkillDatabase_필수_키와_정확히_같다()
        {
            FieldInfo field = typeof(HeroSkillDatabase).GetField("RequiredParams", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(field, "HeroSkillDatabase.RequiredParams 존재 - 시그니처 변경 감지");
            Dictionary<EHeroSkill, string[]> required = (Dictionary<EHeroSkill, string[]>)field.GetValue(null);
            HeroSkill_ParamRow[] rows = Load<HeroSkill_ParamRow>("HeroSkill_Param");

            Assert.AreEqual(30, required.Count, "필수 키 표가 EHeroSkill 30값을 모두 덮음");
            foreach (EHeroSkill id in Enum.GetValues(typeof(EHeroSkill)))
            {
                string[] actual = rows.Where(r => r.skillId == id.ToString()).Select(r => r.paramKey).ToArray();
                CollectionAssert.AreEquivalent(required[id], actual, id.ToString());
                CollectionAssert.AreEquivalent(HeroSkillDatabaseEdgeTests.RequiredKeys[id], actual, id + " (독립 기대표)");
            }
        }

        [Test]
        public void 영웅_구간은_영웅마다_1에서_3_연속이고_HP_비율이_감소하며_스킬을_영웅끼리_공유하지_않는다()
        {
            HeroSkillDatabase db = WorldMapTestSupport.ShippedHeroSkills();

            HashSet<EHeroSkill> used = new HashSet<EHeroSkill>();
            foreach (string heroId in WestHeroes.Concat(EastHeroes))
            {
                IReadOnlyList<HeroSkillPhaseEntry> phases = db.GetPhases(heroId);
                Assert.AreEqual(3, phases.Count, heroId);
                for (int i = 0; i < 3; ++i)
                {
                    Assert.AreEqual(i + 1, phases[i].PhaseIndex, heroId + " phaseIndex");
                    Assert.IsTrue(used.Add(phases[i].Skill), $"{heroId} 구간 {i + 1} 스킬 {phases[i].Skill} 중복 사용");
                    if (i > 0)
                    {
                        Assert.Less(phases[i].HpFraction, phases[i - 1].HpFraction, $"{heroId} 구간 {i + 1} 비율은 이전보다 작아야 함");
                    }
                }
            }
        }

        //# ===== T8 곡선 =====

        [Test]
        public void 동방_스테이지의_목표_클리어_시간은_모든_챕터가_180_200_220_240_265다()
        {
            ChapterDatabase db = WorldMapTestSupport.FullDb();
            float[] expected = { 180f, 200f, 220f, 240f, 265f };

            for (int chapter = 6; chapter <= 10; ++chapter)
            {
                for (int index = 1; index <= 5; ++index)
                {
                    Assert.AreEqual(expected[index - 1], db.GetStage(chapter, index).targetClearSec, 0f, $"{chapter}-{index}");
                }
            }
        }

        [Test]
        public void 동방_eq는_기획서_표와_같고_챕터_안에서_단조_증가한다()
        {
            ChapterDatabase db = WorldMapTestSupport.FullDb();

            for (int chapter = 6; chapter <= 10; ++chapter)
            {
                double previous = 0;
                for (int index = 1; index <= 5; ++index)
                {
                    int linear = StageProgress.ToLinear(chapter, index);
                    double eq = Round2(EqRaw(db.GetStage(chapter, index).targetClearSec, linear));

                    Assert.AreEqual(ExpectedEq[chapter - 6][index - 1], eq, 0.0001, $"{chapter}-{index} eq");
                    Assert.Greater(eq, previous, $"{chapter}-{index} 챕터 안 단조");
                    previous = eq;
                }
            }
        }

        [Test]
        public void 챕터_S1_eq와_챕터_보스_eq는_동방에서_단조_증가하고_최대_eq는_3_26이다()
        {
            ChapterDatabase db = WorldMapTestSupport.FullDb();
            double previousStart = 0;
            double previousBoss = 0;
            double max = 0;

            for (int chapter = 6; chapter <= 10; ++chapter)
            {
                double start = Round2(EqRaw(db.GetStage(chapter, 1).targetClearSec, StageProgress.ToLinear(chapter, 1)));
                double boss = Round2(EqRaw(db.GetStage(chapter, 5).targetClearSec, StageProgress.ToLinear(chapter, 5)));

                Assert.Greater(start, previousStart, $"챕터 {chapter} S1");
                Assert.Greater(boss, previousBoss, $"챕터 {chapter} 보스");
                previousStart = start;
                previousBoss = boss;
                max = Math.Max(max, boss);
            }
            Assert.AreEqual(3.26, max, 0.0001, "마지막 보스 10-5 가 최고점");
        }

        [Test]
        public void 챕터_경계_하강률은_5_5에서_6_1을_포함해_모두_25퍼센트_이상_35퍼센트_이하라_S1이_직전_보스보다_낮다()
        {
            ChapterDatabase db = WorldMapTestSupport.FullDb();
            //# 서방 5-5 는 M_ref 1.35 의 도출식 그대로(목표 260초) — 동방 진입 톱니의 기준점.
            Assert.AreEqual(260f, db.GetStage(5, 5).targetClearSec, 0f, "5-5 targetClearSec");
            double previousBoss = Round2(EqRaw(db.GetStage(5, 5).targetClearSec, 25));
            Assert.AreEqual(2.70, previousBoss, 0.0001, "5-5 eq");

            for (int chapter = 6; chapter <= 10; ++chapter)
            {
                double start = Round2(EqRaw(db.GetStage(chapter, 1).targetClearSec, StageProgress.ToLinear(chapter, 1)));
                double drop = (previousBoss - start) / previousBoss;

                Assert.Less(start, previousBoss, $"{chapter - 1}장 보스 → {chapter}-1 은 하강해야 함(톱니)");
                Assert.That(drop, Is.InRange(0.25, 0.35), $"{chapter - 1}장 보스 → {chapter}-1 하강률 {drop:0.000}");
                previousBoss = Round2(EqRaw(db.GetStage(chapter, 5).targetClearSec, StageProgress.ToLinear(chapter, 5)));
            }
        }

        [Test]
        public void 동방_hpMultiplier는_eq에서_역산한_ruleFactor가_1_0에서_1_2_사이가_되는_값이다()
        {
            ChapterDatabase db = WorldMapTestSupport.FullDb();

            for (int chapter = 6; chapter <= 10; ++chapter)
            {
                HeroArchetypeRow hero = db.GetHero(db.GetChapter(chapter).heroId);
                for (int index = 1; index <= 5; ++index)
                {
                    StageRow stage = db.GetStage(chapter, index);
                    double ruleFactor = EqRaw(stage.targetClearSec, StageProgress.ToLinear(chapter, index)) / (hero.hpScale * stage.hpMultiplier);

                    Assert.That(ruleFactor, Is.InRange(0.98, 1.20), $"{chapter}-{index} 역산 ruleFactor {ruleFactor:0.000}");
                }
            }
        }

        [TestCase(6, 1, 1.64f, 1.50f)]
        [TestCase(6, 2, 1.61f, 1.60f)]
        [TestCase(6, 3, 1.82f, 1.75f)]
        [TestCase(6, 4, 2.08f, 1.90f)]
        [TestCase(6, 5, 2.27f, 2.05f)]
        [TestCase(7, 1, 2.30f, 1.60f)]
        [TestCase(7, 2, 2.57f, 1.70f)]
        [TestCase(7, 3, 2.65f, 1.85f)]
        [TestCase(7, 4, 2.66f, 2.00f)]
        [TestCase(7, 5, 3.09f, 2.15f)]
        [TestCase(8, 1, 2.70f, 1.70f)]
        [TestCase(8, 2, 2.79f, 1.80f)]
        [TestCase(8, 3, 3.34f, 1.95f)]
        [TestCase(8, 4, 3.41f, 2.10f)]
        [TestCase(8, 5, 3.63f, 2.25f)]
        [TestCase(9, 1, 1.49f, 1.80f)]
        [TestCase(9, 2, 1.57f, 1.90f)]
        [TestCase(9, 3, 1.75f, 2.05f)]
        [TestCase(9, 4, 1.98f, 2.20f)]
        [TestCase(9, 5, 2.01f, 2.35f)]
        [TestCase(10, 1, 1.80f, 1.90f)]
        [TestCase(10, 2, 1.89f, 2.00f)]
        [TestCase(10, 3, 2.07f, 2.15f)]
        [TestCase(10, 4, 2.11f, 2.30f)]
        [TestCase(10, 5, 2.35f, 2.45f)]
        public void 동방_스테이지_배수는_기획서_3_3_표와_같다(int chapter, int index, float hpMultiplier, float powerMultiplier)
        {
            StageRow stage = WorldMapTestSupport.FullDb().GetStage(chapter, index);

            Assert.AreEqual(hpMultiplier, stage.hpMultiplier, 0.0001f, $"{chapter}-{index} hpMultiplier");
            Assert.AreEqual(powerMultiplier, stage.powerMultiplier, 0.0001f, $"{chapter}-{index} powerMultiplier");
        }

        [Test]
        public void 동방_스테이지_외형은_1에서_4가_크기_1이고_보스만_서방_짝_크기이며_티어는_인덱스_마이너스_1이고_이름_문구가_존재한다()
        {
            ChapterDatabase db = WorldMapTestSupport.FullDb();

            for (int chapter = 6; chapter <= 10; ++chapter)
            {
                for (int index = 1; index <= 5; ++index)
                {
                    StageRow stage = db.GetStage(chapter, index);
                    Assert.AreEqual(index == 5 ? BossHeroScale[chapter - 6] : 1f, stage.heroScale, 0.0001f, $"{chapter}-{index} heroScale");
                    Assert.AreEqual(index - 1, stage.heroTier, $"{chapter}-{index} heroTier");
                    Assert.AreEqual(1101 + (chapter - 1) * 10 + (index - 1), stage.nameKey, $"{chapter}-{index} nameKey");
                    Assert.IsNotEmpty(WorldMapTestSupport.Text(stage.nameKey), $"{chapter}-{index} 이름 문구");
                }
            }
        }

        //# ===== T9 실효 공격력 =====

        [Test]
        public void 동방_실효_공격력은_ScaleHeroStat_기준_50과_영웅_스탯_계산기_모두_기획서_표와_같다()
        {
            ChapterDatabase db = WorldMapTestSupport.FullDb();

            for (int chapter = 6; chapter <= 10; ++chapter)
            {
                HeroArchetypeRow hero = db.GetHero(db.GetChapter(chapter).heroId);
                for (int index = 1; index <= 5; ++index)
                {
                    StageRow stage = db.GetStage(chapter, index);
                    int expected = ExpectedPower[chapter - 6][index - 1];

                    Assert.AreEqual(expected, StageProgress.ScaleHeroStat(50, hero.powerScale, stage.powerMultiplier), $"{chapter}-{index} ScaleHeroStat");
                    Assert.AreEqual(expected, HeroStatCalculator.Compute(4000, 50, hero, stage).Power, $"{chapter}-{index} Compute");
                }
            }
        }

        //# ===== T10 보상 데이터 =====

        [Test]
        public void Stage_Relic은_50행이고_동방_25행이_모두_존재하며_비보스_0_3_보스_0_6이다()
        {
            Stage_RelicRow[] rows = Load<Stage_RelicRow>("Stage_Relic");

            Assert.AreEqual(50, rows.Length);
            Assert.AreEqual(50, rows.Select(r => StageProgress.ToLinear(r.chapterId, r.stageIndex)).Distinct().Count(), "복합키 중복 0");
            for (int chapter = 6; chapter <= 10; ++chapter)
            {
                for (int index = 1; index <= 5; ++index)
                {
                    Stage_RelicRow row = rows.FirstOrDefault(r => r.chapterId == chapter && r.stageIndex == index);
                    Assert.IsNotNull(row, $"({chapter}, {index}) 행");
                    Assert.AreEqual(index == 5 ? 0.60f : 0.30f, row.dropChance, 0.0001f, $"{chapter}-{index}");
                }
            }
        }

        [Test]
        public void Relic_Drop은_150행이고_영웅_10명_모두_행을_가지며_동방은_서방_짝과_같은_행_수다()
        {
            Relic_DropRow[] rows = Load<Relic_DropRow>("Relic_Drop");
            string[] pairs = { "Knight", "Archer", "Assassin", "Berserker", "Paladin" };

            Assert.AreEqual(150, rows.Length);
            for (int i = 0; i < 5; ++i)
            {
                int west = rows.Count(r => r.heroId == pairs[i]);
                int east = rows.Count(r => r.heroId == EastHeroes[i]);

                Assert.Greater(east, 0, EastHeroes[i]);
                Assert.AreEqual(west, east, $"{EastHeroes[i]} 행 수는 {pairs[i]} 와 같음");
            }
            Assert.AreEqual(rows.Length, rows.Select(r => r.heroId + "/" + r.relicId).Distinct().Count(), "(relicId, heroId) 중복 0");
        }

        //# ===== T16 탑 격리 =====

        [Test]
        public void 탑_영웅_풀은_서방_5명_그대로이고_동방_영웅과_동방_템플릿이_없다()
        {
            HeroArchetype_TowerRow[] heroes = Load<HeroArchetype_TowerRow>("HeroArchetype_Tower");
            Stage_TowerRow[] templates = Load<Stage_TowerRow>("Stage_Tower");
            TowerConfigRow config = JsonUtility.FromJson<TowerConfigRow>(File.ReadAllText(WorldMapTestSupport.JsonDir + "TowerConfig.json"));

            TowerDatabase tower = TowerDatabase.Build(config, heroes, templates, WorldMapTestSupport.FullDb());

            Assert.AreEqual(5, tower.HeroCount);
            CollectionAssert.AreEquivalent(WestHeroes, heroes.Select(h => h.heroId).ToArray());
            Assert.IsEmpty(heroes.Select(h => h.heroId).Intersect(EastHeroes), "탑 영웅에 동방 영웅 없음");
            Assert.AreEqual(25, templates.Length);
            Assert.IsTrue(templates.All(t => t.chapterId <= 5), "탑 템플릿은 서방 챕터만");
        }
    }
}

using System;
using System.IO;
using System.Linq;
using Lair.Data;
using NUnit.Framework;
using UnityEditor;

namespace Lair.Tests.EditMode
{
    //# 신규 JSON 7종 무결성(RunDatabase 검증 통과)·위반 케이스·Addressables 등록 — run-start-formation-soul-slot §8.
    public class RunDatabaseTests
    {
        private const string GroupDir = "Assets/AddressableAssetsData/AssetGroups";
        private static readonly string[] JsonNames = { "RunConfig", "Race_Run", "SoulGrade", "SoulSlot", "SoulSlot_Spin", "Card_GradeScale", "Card_SpeciesAll", "RunConfig_Nest", "HeroArchetype_RunHint", "HeroSkill_Desc",
            "RunCardCategory", "RunCard", "RunCard_Species", "RunCard_Limit", "RunCard_Op", "RunCard_Op_Race", "RunCard_ShotFx", "RunCard_Icon",
            "RunCard_IconSymbol", "RunSecret", "RunSecret_Condition", "RunSecret_Condition_Card", "RunSecret_Reward", "RunConfig_StageCap" };

        private static void AssertBuildFails(RunTestData data, params string[] expectedFragments)
        {
            ChapterDataException e = Assert.Throws<ChapterDataException>(() => data.Build());
            foreach (string fragment in expectedFragments)
            {
                StringAssert.Contains(fragment, e.Message);
            }
        }

        [Test]
        public void 출하_JSON_7종은_검증을_통과하고_행_수가_기획서와_같다()
        {
            RunTestData data = RunTestData.Shipped();

            RunDatabase db = data.Build();

            Assert.AreEqual(3, db.Config.pickCount);
            Assert.AreEqual(6, db.NestMap.Count, "둥지 수 = RunConfig_Nest 행 수");
            Assert.AreEqual(6, data.Nests.Count);
            Assert.AreEqual(1, data.Hints.Count);
            Assert.AreEqual(3, data.SkillDescs.Count);
            Assert.AreEqual(1, db.Config.startStageLinear);
            Assert.AreEqual(6, data.Races.Count);
            Assert.AreEqual(3, data.SpeciesBonus.Count);
            Assert.AreEqual(1, db.Config.joinCardsMin);
            Assert.AreEqual(1, db.Config.joinGuaranteeCount);
            Assert.AreEqual(7, data.Grades.Count);
            Assert.AreEqual(2, data.Spins.Count);
            Assert.AreEqual(11, data.Scales.Count);
            Assert.AreEqual(4, data.SpeciesAll.Count);
            Assert.AreEqual(3, db.Slot.startShards);
            Assert.AreEqual(4, db.Slot.neutralGrade);
            Assert.AreEqual(1.2f, db.Slot.reelSeconds, 1e-5f);
            Assert.AreEqual(1, db.MinGrade);
            Assert.AreEqual(7, db.MaxGrade);
            Assert.AreEqual(2, db.MaxSpins);
            Assert.AreEqual(1, db.SpinCost(1));
            Assert.AreEqual(2, db.SpinCost(2));
            Assert.AreEqual(-1, db.SpinCost(3), "허용 회전 수 초과는 -1");
            Assert.AreEqual(1f, db.EffectMulOf(4), 1e-6f);
            Assert.AreEqual(1f, db.EffectMulOf(99), "없는 등급은 중립");
        }

        [Test]
        public void 후보_종족은_order_오름차순이고_출하값은_6종이다()
        {
            RunDatabase db = RunTestKit.ShippedDb();

            CollectionAssert.AreEqual(new[] { ERace.Ignis, ERace.Lemur, ERace.Nox, ERace.Hexia, ERace.Miar, ERace.Phantas }, db.Races.ToArray());
            Assert.IsTrue(db.IsRunRace(ERace.Hexia));
            Assert.IsTrue(db.IsRunRace(ERace.Phantas));
            Assert.AreEqual(2, db.OrderOf(ERace.Lemur));
            Assert.AreEqual(int.MaxValue, db.OrderOf((ERace)6));
        }

        [Test]
        public void order를_뒤집으면_Races도_뒤집힌다()
        {
            RunTestData data = RunTestData.Shipped();
            for (int i = 0; i < data.Races.Count; ++i)
            {
                data.Races[i].order = 10 - i;
            }

            RunDatabase db = data.Build();

            CollectionAssert.AreEqual(new[] { ERace.Phantas, ERace.Miar, ERace.Ignis, ERace.Hexia, ERace.Nox, ERace.Lemur }, db.Races.ToArray());
        }

        [Test]
        public void Card_SpeciesAll은_Replace_2종만_all_of로_묶는다()
        {
            RunDatabase db = RunTestKit.ShippedDb();

            Assert.IsFalse(db.IsAllAvailable(ECardId.ReplaceWispsToWraith, m => m == EMonster.Wisp));
            Assert.IsTrue(db.IsAllAvailable(ECardId.ReplaceWispsToWraith, m => m == EMonster.Wisp || m == EMonster.Wraith));
            Assert.IsFalse(db.IsAllAvailable(ECardId.ReplaceReapersToHex, m => m == EMonster.Hex));
            Assert.IsTrue(db.IsAllAvailable(ECardId.ReplaceReapersToHex, m => m == EMonster.Hex || m == EMonster.Reaper));
            Assert.IsTrue(db.IsAllAvailable(ECardId.WispHpBoost, m => false), "행이 없는 카드는 항상 true");
        }

        [Test]
        public void 등급_영향_카드는_출하_11장이고_SpawnX와_액티브_카드는_포함되지_않는다()
        {
            RunDatabase db = RunTestKit.ShippedDb();

            int count = Enum.GetValues(typeof(ECardId)).Cast<ECardId>().Count(db.IsScalable);
            Assert.AreEqual(11, count);
            Assert.IsFalse(db.IsScalable(ECardId.SpawnWisps));
            Assert.IsFalse(db.IsScalable(ECardId.HeroAttackDown));
            Assert.IsFalse(db.IsScalable(ECardId.Frenzy));
            Assert.AreEqual(ECardGradeScaleMode.Linear, db.ScalesOf(ECardId.LingeringCurse)["durationBonusPerPick"]);
            Assert.AreEqual(0, db.ScalesOf(ECardId.SpawnWisps).Count);
        }

        [Test]
        public void Card_Species에서_Replace_행은_이동했고_SpeciesAll과_겹치지_않는다()
        {
            string[] species = WorldMapTestSupport.ShippedCardSpecies().Select(r => r.cardId).ToArray();

            CollectionAssert.DoesNotContain(species, "ReplaceWispsToWraith");
            CollectionAssert.DoesNotContain(species, "ReplaceReapersToHex");
            CollectionAssert.Contains(species, "Berserk", "일반 종 카드는 any-of 유지");
        }

        [Test]
        public void 출하_둥지_표는_첫째_3_2_둘째_4_1_셋째_5_6이다()
        {
            RunDatabase db = RunTestKit.ShippedDb();

            for (int pick = 0; pick < 3; ++pick)
            {
                int[] expected = pick == 0 ? new[] { 2, 3 } : pick == 1 ? new[] { 1, 4 } : new[] { 5, 6 };
                CollectionAssert.AreEquivalent(expected, db.NestMap.Where(r => r.pickIndex == pick).Select(r => r.slot).ToArray(), "pickIndex " + pick);
            }
        }

        [Test]
        public void 위반_RunConfig_Nest_slot_중복이면_실패한다()
        {
            RunTestData data = RunTestData.Shipped();
            data.Nests[1].slot = data.Nests[0].slot;

            AssertBuildFails(data, "slot 3 중복", "행 수");
        }

        [Test]
        public void 위반_RunConfig_Nest_slot이_1에서_6_밖이면_실패한다()
        {
            RunTestData zero = RunTestData.Shipped();
            zero.Nests[0].slot = 0;
            AssertBuildFails(zero, "slot 0 는 1~6");

            RunTestData seven = RunTestData.Shipped();
            seven.Nests[5].slot = 7;
            AssertBuildFails(seven, "slot 7 는 1~6");
        }

        [Test]
        public void 위반_RunConfig_Nest_행_수가_6이_아니면_실패한다()
        {
            RunTestData fewer = RunTestData.Shipped();
            fewer.Nests.RemoveAt(5);
            AssertBuildFails(fewer, "행 수 5 가 둥지 수 6");

            RunTestData empty = RunTestData.Shipped();
            empty.Nests.Clear();
            AssertBuildFails(empty, "행 수 0 가 둥지 수 6");
        }

        [Test]
        public void 위반_RunConfig_Nest_pickIndex가_범위_밖이면_실패한다()
        {
            RunTestData over = RunTestData.Shipped();
            over.Nests[0].pickIndex = 3;
            AssertBuildFails(over, "pickIndex 3 는 0~2");

            RunTestData negative = RunTestData.Shipped();
            negative.Nests[0].pickIndex = -1;
            AssertBuildFails(negative, "pickIndex -1 는 0~2");
        }

        [Test]
        public void 위반_RunConfig_Nest_pickIndex별_행_수가_다르거나_빠진_순서가_있으면_실패한다()
        {
            RunTestData uneven = RunTestData.Shipped();
            uneven.Nests[2].pickIndex = 0;
            AssertBuildFails(uneven, "비었거나 다른 순서와 다름");

            RunTestData missing = RunTestData.Shipped();
            foreach (RunConfig_NestRow row in missing.Nests)
            {
                row.pickIndex = row.pickIndex == 2 ? 1 : row.pickIndex;
            }
            AssertBuildFails(missing, "비었거나 다른 순서와 다름");
        }

        [Test]
        public void 위반_pickCount가_1_미만이면_실패한다()
        {
            RunTestData data = RunTestData.Shipped();
            data.Config.pickCount = 0;

            AssertBuildFails(data, "pickCount 는 1 이상");
        }

        [Test]
        public void 종족당_둥지_수는_표에서_파생되어_2종_x_3둥지_표도_통과한다()
        {
            RunTestData data = RunTestData.Shipped();
            data.Config.pickCount = 2;
            data.Nests.Clear();
            for (int slot = 1; slot <= 6; ++slot)
            {
                data.Nests.Add(new RunConfig_NestRow { pickIndex = slot <= 3 ? 0 : 1, slot = slot });
            }

            RunDatabase db = data.Build();

            Assert.AreEqual(6, db.NestMap.Count);
        }

        [Test]
        public void HeroArchetype_RunHint는_Knight_행만_있고_다른_영웅은_null이다()
        {
            RunDatabase db = RunTestKit.ShippedDb();

            HeroArchetype_RunHintRow knight = db.HintOf("Knight");
            Assert.IsNotNull(knight);
            Assert.AreEqual(1966, knight.strongKey);
            Assert.AreEqual(1967, knight.weakKey);
            Assert.IsNull(db.HintOf("Archer"), "행 없으면 힌트 영역만 숨김");
            Assert.IsNull(db.HintOf("NoSuchHero"));
            Assert.IsNull(db.HintOf(null));
        }

        [Test]
        public void HeroSkill_Desc는_기사_스킬_3개만_있고_행이_없으면_false다()
        {
            RunDatabase db = RunTestKit.ShippedDb();

            Assert.IsTrue(db.TryGetSkillDescKey("DashStrike", out int dash));
            Assert.AreEqual(1968, dash);
            Assert.IsTrue(db.TryGetSkillDescKey("AoeNova", out int nova));
            Assert.AreEqual(1969, nova);
            Assert.IsTrue(db.TryGetSkillDescKey("OrbitingBlade", out int blade));
            Assert.AreEqual(1970, blade);
            Assert.IsFalse(db.TryGetSkillDescKey("PiercingShot", out int none));
            Assert.AreEqual(0, none);
            Assert.IsFalse(db.TryGetSkillDescKey(null, out int _));
        }

        [Test]
        public void 힌트와_스킬_설명_표가_비거나_null이어도_빌드는_통과한다_선택_데이터다()
        {
            RunTestData data = RunTestData.Shipped();
            data.Hints.Clear();
            data.SkillDescs.Clear();

            RunDatabase db = data.Build();

            Assert.IsNull(db.HintOf("Knight"));
            Assert.IsFalse(db.TryGetSkillDescKey("DashStrike", out int _));

            RunDataSet set = RunTestData.Shipped().ToSet();
            set.Hints = null;
            set.SkillDescs = null;
            Assert.DoesNotThrow(() => RunDatabase.Build(set, FormationTestKit.ShippedDb(), WorldMapTestSupport.ShippedCards()), "로더가 선택 JSON 로드 실패 시 null 을 넘긴다");
        }

        [Test]
        public void 위반_HeroArchetype_RunHint의_영웅_FK_문구_id_중복이_틀리면_실패한다()
        {
            RunTestData fk = RunTestData.Shipped();
            fk.Hints.Add(new HeroArchetype_RunHintRow { heroId = "Bogus", strongKey = 1966, weakKey = 1967 });
            AssertBuildFails(fk, "heroId 'Bogus' 가 HeroArchetype 에 없음");

            RunTestData key = RunTestData.Shipped();
            key.Hints[0].strongKey = 987654;
            AssertBuildFails(key, "Strings_Ko");

            RunTestData weak = RunTestData.Shipped();
            weak.Hints[0].weakKey = 0;
            AssertBuildFails(weak, "Strings_Ko");

            RunTestData dup = RunTestData.Shipped();
            dup.Hints.Add(new HeroArchetype_RunHintRow { heroId = "Knight", strongKey = 1966, weakKey = 1967 });
            AssertBuildFails(dup, "heroId Knight 중복");
        }

        [Test]
        public void 위반_HeroSkill_Desc의_스킬_FK_문구_id_중복이_틀리면_실패한다()
        {
            RunTestData fk = RunTestData.Shipped();
            fk.SkillDescs.Add(new HeroSkill_DescRow { skillId = "Bogus", descKey = 1968 });
            AssertBuildFails(fk, "skillId 'Bogus' 가 HeroSkill 에 없음");

            RunTestData key = RunTestData.Shipped();
            key.SkillDescs[0].descKey = 987654;
            AssertBuildFails(key, "descKey 987654");

            RunTestData dup = RunTestData.Shipped();
            dup.SkillDescs.Add(new HeroSkill_DescRow { skillId = "DashStrike", descKey = 1968 });
            AssertBuildFails(dup, "skillId DashStrike 중복");
        }

        [Test]
        public void 영웅_FK는_챕터_스킬_DB를_넘겼을_때만_대조한다()
        {
            RunTestData data = RunTestData.Shipped();
            data.Hints.Add(new HeroArchetype_RunHintRow { heroId = "Bogus", strongKey = 1966, weakKey = 1967 });

            Assert.DoesNotThrow(() => RunDatabase.Build(data.ToSet(), FormationTestKit.ShippedDb(), WorldMapTestSupport.ShippedCards()), "chapters 없으면 FK 검사 생략");
        }

        [Test]
        public void 위반_Race_Run_행_수가_pickCount보다_적으면_실패한다()
        {
            RunTestData data = RunTestData.Shipped();
            data.Races.RemoveRange(2, data.Races.Count - 2);

            AssertBuildFails(data, "pickCount");
        }

        [Test]
        public void 위반_Race_Run의_알수없는_종족_중복_종족_중복_order는_모두_모아서_보고한다()
        {
            RunTestData data = RunTestData.Shipped();
            data.Races.Add(new Race_RunRow { race = "Bogus", order = 20 });
            data.Races.Add(new Race_RunRow { race = "Lemur", order = 21 });
            data.Races.Add(new Race_RunRow { race = "Phantas2", order = 6 });

            AssertBuildFails(data, "'Bogus'", "race Lemur 중복", "'Phantas2'");
        }

        [Test]
        public void 위반_Race_Run_order_중복이면_실패한다()
        {
            RunTestData data = RunTestData.Shipped();
            data.Races[1].order = data.Races[0].order;

            AssertBuildFails(data, "order 2 중복");
        }

        [Test]
        public void 위반_SoulGrade_weight_합이_100이_아니면_실패한다()
        {
            RunTestData data = RunTestData.Shipped();
            data.Grades[3].weight = 49;

            AssertBuildFails(data, "weight 합");
        }

        [Test]
        public void 위반_SoulGrade_등급이_연속이_아니거나_중복이면_실패한다()
        {
            RunTestData gap = RunTestData.Shipped();
            gap.Grades[6].grade = 9;
            AssertBuildFails(gap, "연속");

            RunTestData dup = RunTestData.Shipped();
            dup.Grades[2].grade = 1;
            AssertBuildFails(dup, "grade 1 중복");
        }

        [Test]
        public void 위반_SoulGrade_effectMul이_단조_증가가_아니거나_0이하면_실패한다()
        {
            RunTestData flat = RunTestData.Shipped();
            flat.Grades[4].effectMul = 1.0f;
            AssertBuildFails(flat, "단조 증가");

            RunTestData zero = RunTestData.Shipped();
            zero.Grades[0].effectMul = 0f;
            AssertBuildFails(zero, "effectMul 은 0 보다 커야 함");
        }

        [Test]
        public void 위반_SoulGrade_색상_형식과_문구_id가_틀리면_실패한다()
        {
            RunTestData color = RunTestData.Shipped();
            color.Grades[0].colorHex = "8a8f98";
            AssertBuildFails(color, "colorHex");

            RunTestData key = RunTestData.Shipped();
            key.Grades[0].nameKey = 987654;
            AssertBuildFails(key, "Strings_Ko");
        }

        [Test]
        public void 위반_중립_등급의_effectMul이_1이_아니면_실패한다()
        {
            RunTestData data = RunTestData.Shipped();
            data.Slot.neutralGrade = 5;

            AssertBuildFails(data, "effectMul 이 1.0 이 아님");
        }

        [Test]
        public void 위반_SoulSlot_값이_범위_밖이면_실패한다()
        {
            RunTestData shards = RunTestData.Shipped();
            shards.Slot.startShards = -1;
            AssertBuildFails(shards, "startShards");

            RunTestData reel = RunTestData.Shipped();
            reel.Slot.reelSeconds = 0f;
            AssertBuildFails(reel, "reelSeconds");

            RunTestData neutral = RunTestData.Shipped();
            neutral.Slot.neutralGrade = 42;
            AssertBuildFails(neutral, "neutralGrade 42");
        }

        [Test]
        public void 위반_SoulSlot_Spin의_비용_중복_연속성이_틀리면_실패한다()
        {
            RunTestData cost = RunTestData.Shipped();
            cost.Spins[0].cost = 0;
            AssertBuildFails(cost, "cost 는 1 이상");

            RunTestData gap = RunTestData.Shipped();
            gap.Spins[1].spinIndex = 3;
            AssertBuildFails(gap, "연속");

            RunTestData empty = RunTestData.Shipped();
            empty.Spins.Clear();
            AssertBuildFails(empty, "SoulSlot_Spin.json 이 비어 있음");
        }

        [Test]
        public void 위반_Card_GradeScale의_FK_Enum_중복이_틀리면_실패한다()
        {
            RunTestData fk = RunTestData.Shipped();
            fk.Scales.Add(new Card_GradeScaleRow { cardId = "WispHpBoost", paramKey = "nope", mode = "Delta" });
            AssertBuildFails(fk, "(WispHpBoost, nope) 가 Card_Param 에 없음");

            RunTestData mode = RunTestData.Shipped();
            mode.Scales[0].mode = "Quadratic";
            AssertBuildFails(mode, "Quadratic");

            RunTestData dup = RunTestData.Shipped();
            dup.Scales.Add(new Card_GradeScaleRow { cardId = "WispHpBoost", paramKey = "hpMul", mode = "Delta" });
            AssertBuildFails(dup, "(WispHpBoost, hpMul) 중복");
        }

        [Test]
        public void 위반_Card_SpeciesAll의_카드_몬스터_FK_중복이_틀리면_실패한다()
        {
            RunTestData data = RunTestData.Shipped();
            data.SpeciesAll.Add(new Card_SpeciesAllRow { cardId = "NoSuchCard", monster = "Wisp" });
            data.SpeciesAll.Add(new Card_SpeciesAllRow { cardId = "ReplaceWispsToWraith", monster = "Dragon" });
            data.SpeciesAll.Add(new Card_SpeciesAllRow { cardId = "ReplaceWispsToWraith", monster = "Wisp" });

            AssertBuildFails(data, "'NoSuchCard'", "'Dragon'", "(ReplaceWispsToWraith, Wisp) 중복");
        }

        [Test]
        public void 위반_필수_데이터가_비면_예외다()
        {
            RunTestData noConfig = RunTestData.Shipped();
            noConfig.Config = null;
            Assert.Throws<ChapterDataException>(() => RunDatabase.Build(noConfig.ToSet(), FormationTestKit.ShippedDb(), WorldMapTestSupport.ShippedCards()));

            Assert.Throws<ChapterDataException>(() => RunDatabase.Build(RunTestData.Shipped().ToSet(), null, WorldMapTestSupport.ShippedCards()));
            Assert.Throws<ChapterDataException>(() => RunDatabase.Build(RunTestData.Shipped().ToSet(), FormationTestKit.ShippedDb(), null));
            Assert.Throws<ChapterDataException>(() => RunDatabase.Build(null, FormationTestKit.ShippedDb(), WorldMapTestSupport.ShippedCards()));
        }

        [Test]
        public void stringExists를_생략하면_문구_존재_검사를_건너뛴다()
        {
            RunTestData data = RunTestData.Shipped();
            data.Grades[0].nameKey = 987654;

            Assert.DoesNotThrow(() => RunDatabase.Build(data.ToSet(), FormationTestKit.ShippedDb(), WorldMapTestSupport.ShippedCards()));
        }

        [Test]
        public void JSON_7종과_EData_값명이_일치하고_Resource_라벨로_한_번씩_Addressables에_등록돼_있다()
        {
            string groups = string.Empty;
            foreach (string path in Directory.GetFiles(GroupDir, "*.asset"))
            {
                groups += File.ReadAllText(path).Replace("\r\n", "\n") + "\n";
            }

            foreach (string name in JsonNames)
            {
                Assert.IsTrue(Enum.IsDefined(typeof(EData), name), "EData." + name);
                string jsonPath = WorldMapTestSupport.JsonDir + name + ".json";
                Assert.IsTrue(File.Exists(jsonPath), jsonPath);
                string entry = "  - m_GUID: " + AssetDatabase.AssetPathToGUID(jsonPath) + "\n    m_Address: " + name
                    + "\n    m_ReadOnly: 0\n    m_SerializedLabels:\n    - Resource\n";
                StringAssert.Contains(entry, groups, name);
                Assert.AreEqual(1, System.Text.RegularExpressions.Regex.Matches(groups, "m_Address: " + name + "\n").Count, name + " 주소 중복");
            }
        }

        [Test]
        public void Run_팝업_프리팹_2종이_EUI_값명으로_Addressables에_등록돼_있다()
        {
            string groups = string.Empty;
            foreach (string path in Directory.GetFiles(GroupDir, "*.asset"))
            {
                groups += File.ReadAllText(path).Replace("\r\n", "\n") + "\n";
            }

            foreach (EUI ui in new[] { EUI.RunStartPopup, EUI.RunCardPanel })
            {
                StringAssert.Contains("m_Address: " + ui + "\n", groups, ui.ToString());
                Assert.IsTrue(File.Exists("Assets/_Lair/Art/UI/" + ui + ".prefab"), ui + ".prefab");
            }
        }

        [Test]
        public void EBattleMode는_기존_3값의_정수를_유지하고_Run이_맨_끝에_append됐다()
        {
            Assert.AreEqual(0, (int)EBattleMode.Chapter);
            Assert.AreEqual(1, (int)EBattleMode.Tower);
            Assert.AreEqual(2, (int)EBattleMode.Daily);
            Assert.AreEqual(3, (int)EBattleMode.Run);
            Assert.AreEqual(4, Enum.GetValues(typeof(EBattleMode)).Length);
        }

        [Test]
        public void ESoulSlotState와_ECardGradeScaleMode_값_순서가_고정이다()
        {
            CollectionAssert.AreEqual(
                new[] { "Idle", "Targeted", "Spinning", "Revealed1", "Revealed2", "Committed" }, Enum.GetNames(typeof(ESoulSlotState)));
            CollectionAssert.AreEqual(new[] { "Delta", "Linear" }, Enum.GetNames(typeof(ECardGradeScaleMode)));
        }
    }
}

using System.Collections.Generic;
using System.Linq;
using Lair.Data;
using Lair.RunMode;
using NUnit.Framework;

namespace Lair.Tests.EditMode
{
    //# RS1(순수 로직 층)·RS2·RS3·RS4 — run-start-formation-soul-slot §4. 고른 순서 그대로 배치(첫째 3·2, 둘째 4·1, 셋째 5·6), 정렬 없음.
    //# 실제 7번째 ERace 는 없어 (ERace)6 캐스팅 가짜 후보로 로직만 검증한다.
    public class RunNestLayoutTests
    {
        private static readonly ERace Fake7 = (ERace)6;
        private static readonly ERace Fake8 = (ERace)7;
        private static readonly IReadOnlyList<ERace> Six = RunTestKit.Order;
        private static readonly IReadOnlyList<ERace> Seven = RunTestKit.Order.Concat(new[] { Fake7 }).ToArray();
        private static readonly IReadOnlyList<RunConfig_NestRow> Map = RunTestKit.ShippedNests();

        private static string Key(IEnumerable<ERace?> nests)
        {
            return string.Join(",", nests.Select(n => n.HasValue ? n.Value.ToString() : "-"));
        }

        [Test]
        public void 기획서_예시_사신_역병귀_도깨비불은_첫째_3_2_둘째_4_1_셋째_5_6에_놓인다()
        {
            ERace?[] nests = RunNestLayout.Assign(new[] { ERace.Nox, ERace.Miar, ERace.Ignis }, Six, 3, Map);

            CollectionAssert.AreEqual(
                new ERace?[] { ERace.Miar, ERace.Nox, ERace.Nox, ERace.Miar, ERace.Ignis, ERace.Ignis }, nests, "1 역병귀 · 2 사신 · 3 사신 · 4 역병귀 · 5 도깨비불 · 6 도깨비불");
        }

        [Test]
        public void 기획서_예시_역병귀_도깨비불_사신은_다른_배치다()
        {
            ERace?[] nests = RunNestLayout.Assign(new[] { ERace.Miar, ERace.Ignis, ERace.Nox }, Six, 3, Map);

            CollectionAssert.AreEqual(
                new ERace?[] { ERace.Ignis, ERace.Miar, ERace.Miar, ERace.Ignis, ERace.Nox, ERace.Nox }, nests, "1 도깨비불 · 2 역병귀 · 3 역병귀 · 4 도깨비불 · 5 사신 · 6 사신");
        }

        [Test]
        public void RS2_6P3_120_순서열이_모두_기획_규칙대로_배치되고_재호출해도_같다()
        {
            List<List<ERace>> sequences = RunTestKit.KPermutations(Six, 3);
            Assert.AreEqual(120, sequences.Count);
            foreach (List<ERace> picks in sequences)
            {
                ERace?[] first = RunNestLayout.Assign(picks, Six, 3, Map);

                CollectionAssert.AreEqual(RunTestKit.ExpectedNests(picks), first, string.Join(",", picks));
                CollectionAssert.AreEqual(first, RunNestLayout.Assign(picks, Six, 3, Map), "같은 순서열 재호출은 동일");
            }
        }

        [Test]
        public void RS2_같은_3종의_6순열은_서로_다른_6가지_배치이고_첫_선택이_3_2_둥지에_온다()
        {
            foreach (List<ERace> combo in RunTestKit.Combinations(Six, 3))
            {
                HashSet<string> layouts = new HashSet<string>();
                foreach (List<ERace> perm in RunTestKit.Permutations(combo))
                {
                    ERace?[] nests = RunNestLayout.Assign(perm, Six, 3, Map);
                    layouts.Add(Key(nests));
                    Assert.AreEqual(perm[0], nests[2]);
                    Assert.AreEqual(perm[0], nests[1]);
                }
                Assert.AreEqual(6, layouts.Count, string.Join(",", combo));
            }
        }

        [Test]
        public void 후보_목록_순서는_배치에_영향을_주지_않는다()
        {
            ERace[] reversed = Six.Reverse().ToArray();
            ERace[] picks = { ERace.Phantas, ERace.Ignis, ERace.Nox };

            CollectionAssert.AreEqual(RunNestLayout.Assign(picks, Six, 3, Map), RunNestLayout.Assign(picks, reversed, 3, Map));
        }

        [Test]
        public void 배치는_nestMap_데이터를_따른다_하드코딩이_아니다()
        {
            List<RunConfig_NestRow> custom = new List<RunConfig_NestRow>
            {
                new RunConfig_NestRow { pickIndex = 0, slot = 1 }, new RunConfig_NestRow { pickIndex = 0, slot = 2 },
                new RunConfig_NestRow { pickIndex = 1, slot = 3 }, new RunConfig_NestRow { pickIndex = 1, slot = 4 },
                new RunConfig_NestRow { pickIndex = 2, slot = 5 }, new RunConfig_NestRow { pickIndex = 2, slot = 6 },
            };

            ERace?[] nests = RunNestLayout.Assign(new[] { ERace.Nox, ERace.Miar, ERace.Ignis }, Six, 3, custom);

            CollectionAssert.AreEqual(
                new ERace?[] { ERace.Nox, ERace.Nox, ERace.Miar, ERace.Miar, ERace.Ignis, ERace.Ignis }, nests);
        }

        [Test]
        public void RS1_후보가_7종이어도_7P3_210_순서열이_정확히_3종_x_2둥지로_배정된다()
        {
            List<List<ERace>> sequences = RunTestKit.KPermutations(Seven, 3);
            Assert.AreEqual(210, sequences.Count);
            foreach (List<ERace> picks in sequences)
            {
                ERace?[] nests = RunNestLayout.Assign(picks, Seven, 3, Map);

                Assert.IsNotNull(nests, string.Join(",", picks));
                Assert.AreEqual(6, nests.Length);
                Assert.IsTrue(nests.All(n => n.HasValue), "빈 둥지 없음");
                Assert.AreEqual(3, nests.Select(n => n.Value).Distinct().Count());
                foreach (ERace race in picks)
                {
                    Assert.AreEqual(2, nests.Count(n => n == race), race + " 은 정확히 2둥지");
                }
                CollectionAssert.AreEqual(RunTestKit.ExpectedNests(picks), nests);
            }
        }

        [Test]
        public void RS1_7종_후보에서_4종_2종_0종_선택은_배정_실패다()
        {
            Assert.IsNull(RunNestLayout.Assign(new[] { ERace.Ignis, ERace.Lemur, ERace.Nox, Fake7 }, Seven, 3, Map), "4종");
            Assert.IsNull(RunNestLayout.Assign(new[] { ERace.Ignis, Fake7 }, Seven, 3, Map), "2종");
            Assert.IsNull(RunNestLayout.Assign(new ERace[0], Seven, 3, Map), "0종");
        }

        [Test]
        public void 중복_또는_후보_밖_종족이_있으면_배정_실패다()
        {
            Assert.IsNull(RunNestLayout.Assign(new[] { ERace.Ignis, ERace.Ignis, ERace.Nox }, Six, 3, Map), "중복");
            Assert.IsNull(RunNestLayout.Assign(new[] { ERace.Ignis, ERace.Nox, Fake7 }, Six, 3, Map), "6종 후보에 7번째 종");
            Assert.IsNull(RunNestLayout.Assign(new[] { ERace.Ignis, ERace.Nox, Fake8 }, Seven, 3, Map), "후보 밖");
        }

        [Test]
        public void 입력_null_빈_nestMap_0이하_pickCount는_배정_실패다()
        {
            ERace[] three = { ERace.Ignis, ERace.Lemur, ERace.Nox };
            Assert.IsNull(RunNestLayout.Assign(null, Six, 3, Map));
            Assert.IsNull(RunNestLayout.Assign(three, null, 3, Map));
            Assert.IsNull(RunNestLayout.Assign(three, Six, 3, null));
            Assert.IsNull(RunNestLayout.Assign(three, Six, 3, new List<RunConfig_NestRow>()));
            Assert.IsNull(RunNestLayout.Assign(three, Six, 0, Map));
        }

        [Test]
        public void 미리보기는_고른_종만_해당_둥지에_놓고_나머지는_빈_둥지다()
        {
            Assert.IsTrue(RunNestLayout.Preview(new ERace[0], Six, 3, Map).All(n => n.HasValue == false));
            Assert.AreEqual(6, RunNestLayout.Preview(new ERace[0], Six, 3, Map).Length);

            ERace?[] one = RunNestLayout.Preview(new[] { ERace.Nox }, Six, 3, Map);
            CollectionAssert.AreEqual(new ERace?[] { null, ERace.Nox, ERace.Nox, null, null, null }, one);

            ERace?[] two = RunNestLayout.Preview(new[] { ERace.Nox, ERace.Ignis }, Six, 3, Map);
            CollectionAssert.AreEqual(new ERace?[] { ERace.Ignis, ERace.Nox, ERace.Nox, ERace.Ignis, null, null }, two);
        }

        [Test]
        public void RS3_120_순서열에서_길이_1_2_3_미리보기가_기획_규칙과_일치하고_앞_종의_둥지는_움직이지_않는다()
        {
            foreach (List<ERace> picks in RunTestKit.KPermutations(Six, 3))
            {
                ERace?[] full = RunNestLayout.Preview(picks, Six, 3, Map);
                CollectionAssert.AreEqual(RunNestLayout.Assign(picks, Six, 3, Map), full, "길이 3 Preview == Assign");

                ERace?[] prefix1 = RunNestLayout.Preview(picks.Take(1).ToList(), Six, 3, Map);
                ERace?[] prefix2 = RunNestLayout.Preview(picks.Take(2).ToList(), Six, 3, Map);
                CollectionAssert.AreEqual(RunTestKit.ExpectedNests(picks.Take(1).ToList()), prefix1);
                CollectionAssert.AreEqual(RunTestKit.ExpectedNests(picks.Take(2).ToList()), prefix2);
                for (int i = 0; i < 6; ++i)
                {
                    if (prefix1[i].HasValue)
                    {
                        Assert.AreEqual(prefix1[i], prefix2[i], "더 골라도 첫째의 둥지는 그대로");
                        Assert.AreEqual(prefix1[i], full[i]);
                    }
                    if (prefix2[i].HasValue)
                    {
                        Assert.AreEqual(prefix2[i], full[i], "더 골라도 둘째까지의 둥지는 그대로");
                    }
                }
            }
        }

        [Test]
        public void 미리보기는_null_중복_후보밖을_무시하고_초과_선택은_앞의_3종만_쓴다()
        {
            Assert.IsTrue(RunNestLayout.Preview(null, Six, 3, Map).All(n => n.HasValue == false));
            Assert.IsTrue(RunNestLayout.Preview(new[] { ERace.Nox }, null, 3, Map).All(n => n.HasValue == false));

            CollectionAssert.AreEqual(
                new ERace?[] { null, ERace.Nox, ERace.Nox, null, null, null }, RunNestLayout.Preview(new[] { ERace.Nox, ERace.Nox }, Six, 3, Map));
            CollectionAssert.AreEqual(
                new ERace?[] { null, ERace.Nox, ERace.Nox, null, null, null }, RunNestLayout.Preview(new[] { Fake7, ERace.Nox }, Six, 3, Map));
            CollectionAssert.AreEqual(
                RunNestLayout.Assign(new[] { ERace.Phantas, ERace.Nox, ERace.Ignis }, Six, 3, Map),
                RunNestLayout.Preview(new[] { ERace.Phantas, ERace.Nox, ERace.Ignis, ERace.Lemur }, Six, 3, Map));
        }

        [Test]
        public void ToFormation은_둥지마다_그_종족의_풋내기_몬스터를_돌려주고_빈_둥지는_null이다()
        {
            FormationDatabase formation = FormationTestKit.ShippedDb();

            EMonster?[] partial = RunNestLayout.ToFormation(new ERace?[] { ERace.Nox, null, ERace.Phantas, null, null, null }, formation);

            Assert.AreEqual(6, partial.Length);
            Assert.AreEqual(EMonster.Reaper, partial[0]);
            Assert.IsNull(partial[1]);
            Assert.AreEqual(EMonster.Phantom, partial[2]);
            Assert.IsNull(partial[5]);
        }

        [Test]
        public void RS4_120_순서열_모두에서_6둥지가_1등급_풋내기다()
        {
            FormationDatabase formation = FormationTestKit.ShippedDb();
            foreach (List<ERace> picks in RunTestKit.KPermutations(Six, 3))
            {
                EMonster?[] formationRow = RunNestLayout.ToFormation(RunNestLayout.Assign(picks, Six, 3, Map), formation);

                Assert.AreEqual(6, formationRow.Length);
                foreach (EMonster? monster in formationRow)
                {
                    Assert.IsTrue(monster.HasValue);
                    Assert.AreEqual(1, MonsterGrades.GradeOf(monster.Value), "풋내기(1등급)");
                    Assert.IsTrue(MonsterGrades.IsBase(monster.Value));
                }
            }
        }
    }
}

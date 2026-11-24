using System.Collections.Generic;
using System.Linq;
using Lair.Data;
using Lair.RunMode;
using NUnit.Framework;

namespace Lair.Tests.EditMode
{
    //# RS1(순수 로직 층)·RS2·RS4 — run-start-formation-soul-slot §4. 실제 7번째 ERace 는 없어 (ERace)6 캐스팅 가짜 후보로 로직만 검증한다.
    public class RunNestLayoutTests
    {
        private static readonly ERace Fake7 = (ERace)6;
        private static readonly ERace Fake8 = (ERace)7;
        private static readonly IReadOnlyList<ERace> Six = RunTestKit.Order;
        private static readonly IReadOnlyList<ERace> Seven = RunTestKit.Order.Concat(new[] { Fake7 }).ToArray();

        private static ERace?[] Expected(IEnumerable<ERace> sortedByOrder)
        {
            ERace[] s = sortedByOrder.ToArray();
            return new ERace?[] { s[0], s[1], s[2], s[0], s[1], s[2] };
        }

        [Test]
        public void 기획서_예시_3종은_1_4_2_5_3_6_둥지에_배정된다()
        {
            ERace?[] nests = RunNestLayout.Assign(new[] { ERace.Nox, ERace.Miar, ERace.Ignis }, Six, 3, 2);

            CollectionAssert.AreEqual(new ERace?[] { ERace.Ignis, ERace.Nox, ERace.Miar, ERace.Ignis, ERace.Nox, ERace.Miar }, nests);
        }

        [Test]
        public void 망령_저주술사_환령_예시는_정렬_순서대로_배정된다()
        {
            ERace?[] nests = RunNestLayout.Assign(new[] { ERace.Phantas, ERace.Lemur, ERace.Hexia }, Six, 3, 2);

            CollectionAssert.AreEqual(new ERace?[] { ERace.Lemur, ERace.Hexia, ERace.Phantas, ERace.Lemur, ERace.Hexia, ERace.Phantas }, nests);
        }

        [Test]
        public void RS2_20조합_x_6순열_모두_같은_배치다()
        {
            List<List<ERace>> combos = RunTestKit.Combinations(Six, 3);
            Assert.AreEqual(20, combos.Count);
            foreach (List<ERace> combo in combos)
            {
                ERace?[] baseline = RunNestLayout.Assign(combo, Six, 3, 2);
                CollectionAssert.AreEqual(Expected(combo), baseline, "정렬 입력 기준");
                List<List<ERace>> perms = RunTestKit.Permutations(combo);
                Assert.AreEqual(6, perms.Count);
                foreach (List<ERace> perm in perms)
                {
                    CollectionAssert.AreEqual(baseline, RunNestLayout.Assign(perm, Six, 3, 2), string.Join(",", perm));
                }
            }
        }

        [Test]
        public void 정렬_기준은_ERace_값이_아니라_후보_목록_order다()
        {
            ERace[] reversed = Six.Reverse().ToArray();

            ERace?[] nests = RunNestLayout.Assign(new[] { ERace.Ignis, ERace.Nox, ERace.Phantas }, reversed, 3, 2);

            CollectionAssert.AreEqual(new ERace?[] { ERace.Phantas, ERace.Nox, ERace.Ignis, ERace.Phantas, ERace.Nox, ERace.Ignis }, nests);
        }

        [Test]
        public void RS1_후보가_7종이어도_모든_35조합이_정확히_3종_x_2둥지로_배정된다()
        {
            List<List<ERace>> combos = RunTestKit.Combinations(Seven, 3);
            Assert.AreEqual(35, combos.Count);
            List<ERace> sevenList = Seven.ToList();
            foreach (List<ERace> combo in combos)
            {
                ERace?[] nests = RunNestLayout.Assign(combo, Seven, 3, 2);

                Assert.IsNotNull(nests, string.Join(",", combo));
                Assert.AreEqual(6, nests.Length);
                Assert.IsTrue(nests.All(n => n.HasValue), "빈 둥지 없음");
                Assert.AreEqual(3, nests.Select(n => n.Value).Distinct().Count());
                foreach (ERace race in combo)
                {
                    Assert.AreEqual(2, nests.Count(n => n == race), race + " 은 정확히 2둥지");
                }
                CollectionAssert.AreEqual(Expected(combo.OrderBy(r => sevenList.IndexOf(r))), nests);
            }
        }

        [Test]
        public void RS1_7종_후보에서_4종_2종_0종_선택은_배정_실패다()
        {
            Assert.IsNull(RunNestLayout.Assign(new[] { ERace.Ignis, ERace.Lemur, ERace.Nox, Fake7 }, Seven, 3, 2), "4종");
            Assert.IsNull(RunNestLayout.Assign(new[] { ERace.Ignis, Fake7 }, Seven, 3, 2), "2종");
            Assert.IsNull(RunNestLayout.Assign(new ERace[0], Seven, 3, 2), "0종");
        }

        [Test]
        public void 중복_또는_후보_밖_종족이_있으면_배정_실패다()
        {
            Assert.IsNull(RunNestLayout.Assign(new[] { ERace.Ignis, ERace.Ignis, ERace.Nox }, Six, 3, 2), "중복");
            Assert.IsNull(RunNestLayout.Assign(new[] { ERace.Ignis, ERace.Nox, Fake7 }, Six, 3, 2), "6종 후보에 7번째 종");
            Assert.IsNull(RunNestLayout.Assign(new[] { ERace.Ignis, ERace.Nox, Fake8 }, Seven, 3, 2), "후보 밖");
        }

        [Test]
        public void 입력_null_과_0이하_파라미터는_배정_실패다()
        {
            ERace[] three = { ERace.Ignis, ERace.Lemur, ERace.Nox };
            Assert.IsNull(RunNestLayout.Assign(null, Six, 3, 2));
            Assert.IsNull(RunNestLayout.Assign(three, null, 3, 2));
            Assert.IsNull(RunNestLayout.Assign(three, Six, 0, 2));
            Assert.IsNull(RunNestLayout.Assign(three, Six, 3, 0));
        }

        [Test]
        public void SlotIndex는_기획서_공식_k_더하기_j_x_pickCount_의_0기반이다()
        {
            Assert.AreEqual(0, RunNestLayout.SlotIndex(0, 0, 3));
            Assert.AreEqual(3, RunNestLayout.SlotIndex(0, 1, 3));
            Assert.AreEqual(1, RunNestLayout.SlotIndex(1, 0, 3));
            Assert.AreEqual(5, RunNestLayout.SlotIndex(2, 1, 3));
        }

        [Test]
        public void 미리보기는_3종_미만이면_고른_종만_놓고_나머지는_빈_둥지다()
        {
            ERace?[] none = RunNestLayout.Preview(new ERace[0], Six, 3, 2);
            Assert.AreEqual(6, none.Length);
            Assert.IsTrue(none.All(n => n.HasValue == false));

            ERace?[] one = RunNestLayout.Preview(new[] { ERace.Nox }, Six, 3, 2);
            CollectionAssert.AreEqual(new ERace?[] { ERace.Nox, null, null, ERace.Nox, null, null }, one);

            ERace?[] two = RunNestLayout.Preview(new[] { ERace.Nox, ERace.Ignis }, Six, 3, 2);
            CollectionAssert.AreEqual(new ERace?[] { ERace.Ignis, ERace.Nox, null, ERace.Ignis, ERace.Nox, null }, two, "종을 더 고르면 앞 종의 둥지 번호가 바뀐다");
        }

        [Test]
        public void 미리보기는_null_중복_후보밖을_무시하고_초과_선택은_앞의_3종만_쓴다()
        {
            Assert.IsTrue(RunNestLayout.Preview(null, Six, 3, 2).All(n => n.HasValue == false));

            ERace?[] dup = RunNestLayout.Preview(new[] { ERace.Nox, ERace.Nox }, Six, 3, 2);
            CollectionAssert.AreEqual(new ERace?[] { ERace.Nox, null, null, ERace.Nox, null, null }, dup);

            ERace?[] outside = RunNestLayout.Preview(new[] { Fake7, ERace.Nox }, Six, 3, 2);
            CollectionAssert.AreEqual(new ERace?[] { ERace.Nox, null, null, ERace.Nox, null, null }, outside);

            ERace?[] over = RunNestLayout.Preview(new[] { ERace.Phantas, ERace.Nox, ERace.Ignis, ERace.Lemur }, Six, 3, 2);
            CollectionAssert.AreEqual(RunNestLayout.Assign(new[] { ERace.Phantas, ERace.Nox, ERace.Ignis }, Six, 3, 2), over);
        }

        [Test]
        public void 미리보기는_3종이_차면_확정_배정과_같다()
        {
            foreach (List<ERace> combo in RunTestKit.Combinations(Six, 3))
            {
                CollectionAssert.AreEqual(RunNestLayout.Assign(combo, Six, 3, 2), RunNestLayout.Preview(combo, Six, 3, 2));
            }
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
        public void RS4_모든_20조합에서_6둥지가_모두_1등급_풋내기다()
        {
            FormationDatabase formation = FormationTestKit.ShippedDb();
            foreach (List<ERace> combo in RunTestKit.Combinations(Six, 3))
            {
                EMonster?[] formationRow = RunNestLayout.ToFormation(RunNestLayout.Assign(combo, Six, 3, 2), formation);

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

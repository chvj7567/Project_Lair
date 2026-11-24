using System;
using System.Collections.Generic;
using Lair.Data;
using Lair.RunMode;
using NUnit.Framework;

namespace Lair.Tests.EditMode
{
    //# RS12(등급별 효과 단조)·RS13(확률 분포)·스케일 산식 — run-start-formation-soul-slot §7.1·§7.2.
    public class SoulGradeRulesTests
    {
        private RunDatabase _db;

        [OneTimeSetUp]
        public void 출하_런_데이터를_한_번_로드한다()
        {
            _db = RunTestKit.ShippedDb();
        }

        [TestCase(0, 1)]
        [TestCase(1, 1)]
        [TestCase(2, 2)]
        [TestCase(7, 2)]
        [TestCase(8, 3)]
        [TestCase(24, 3)]
        [TestCase(25, 4)]
        [TestCase(74, 4)]
        [TestCase(75, 5)]
        [TestCase(91, 5)]
        [TestCase(92, 6)]
        [TestCase(97, 6)]
        [TestCase(98, 7)]
        [TestCase(99, 7)]
        public void Roll은_누적_weight_구간_경계에서_등급이_바뀐다(int percent, int expectedGrade)
        {
            Assert.AreEqual(expectedGrade, SoulGradeRules.Roll(_db, percent));
        }

        [Test]
        public void Roll은_범위_밖_입력을_0에서_합_빼기_1로_클램프한다()
        {
            Assert.AreEqual(1, SoulGradeRules.Roll(_db, -5));
            Assert.AreEqual(1, SoulGradeRules.Roll(_db, int.MinValue));
            Assert.AreEqual(7, SoulGradeRules.Roll(_db, 100));
            Assert.AreEqual(7, SoulGradeRules.Roll(_db, int.MaxValue));
        }

        [Test]
        public void 가중합은_100이고_0부터_99를_한_번씩_넣으면_등급별_빈도가_weight와_정확히_같다()
        {
            Dictionary<int, int> counts = new Dictionary<int, int>();
            for (int percent = 0; percent < 100; ++percent)
            {
                int grade = SoulGradeRules.Roll(_db, percent);
                counts[grade] = counts.TryGetValue(grade, out int c) ? c + 1 : 1;
            }

            int weightSum = 0;
            foreach (SoulGradeRow row in _db.Grades)
            {
                weightSum += row.weight;
                Assert.AreEqual(row.weight, counts.TryGetValue(row.grade, out int actual) ? actual : 0, "grade " + row.grade);
            }
            Assert.AreEqual(100, weightSum);
        }

        [Test]
        public void 기댓값_가중평균_effectMul은_기획서_1점01이다()
        {
            float expected = 0f;
            foreach (SoulGradeRow row in _db.Grades)
            {
                expected += row.weight / 100f * row.effectMul;
            }

            Assert.AreEqual(1.01f, expected, 1e-4f);
        }

        [Test]
        public void RS13_시드_고정_10만회_추첨의_등급별_빈도가_기획서_확률_플러스_마이너스_1점5퍼센트p_이내다()
        {
            SystemSoulRandom random = new SystemSoulRandom(12345);
            const int n = 100000;
            Dictionary<int, int> counts = new Dictionary<int, int>();
            for (int i = 0; i < n; ++i)
            {
                int percent = random.NextPercent();
                Assert.That(percent, Is.InRange(0, 99));
                int grade = SoulGradeRules.Roll(_db, percent);
                counts[grade] = counts.TryGetValue(grade, out int c) ? c + 1 : 1;
            }

            foreach (SoulGradeRow row in _db.Grades)
            {
                double ratio = (counts.TryGetValue(row.grade, out int actual) ? actual : 0) / (double)n * 100.0;
                Assert.AreEqual(row.weight, ratio, 1.5, "grade " + row.grade);
            }
        }

        [Test]
        public void SystemSoulRandom은_같은_시드면_같은_수열이다()
        {
            SystemSoulRandom a = new SystemSoulRandom(777);
            SystemSoulRandom b = new SystemSoulRandom(777);
            for (int i = 0; i < 50; ++i)
            {
                Assert.AreEqual(a.NextPercent(), b.NextPercent());
            }
        }

        [Test]
        public void Delta_산식은_1_더하기_v_빼기_1_곱_배율이다()
        {
            Assert.AreEqual(0.46f, SoulGradeRules.ScaleParam(ECardGradeScaleMode.Delta, 0.7f, 1.8f), 1e-5f, "초월 사신 cdMul");
            Assert.AreEqual(0.88f, SoulGradeRules.ScaleParam(ECardGradeScaleMode.Delta, 0.7f, 0.4f), 1e-5f, "잔재 사신 cdMul");
            Assert.AreEqual(0.7f, SoulGradeRules.ScaleParam(ECardGradeScaleMode.Delta, 0.7f, 1f), 1e-5f, "중급은 원값");
            Assert.AreEqual(1.75f, SoulGradeRules.ScaleParam(ECardGradeScaleMode.Delta, 1.5f, 1.5f), 1e-5f, "도깨비불 hpMul 상급");
            Assert.AreEqual(1f, SoulGradeRules.ScaleParam(ECardGradeScaleMode.Delta, 1f, 1.8f), 1e-5f, "v=1 은 배율과 무관");
        }

        [Test]
        public void Linear_산식은_v_곱_배율이다()
        {
            Assert.AreEqual(3f, SoulGradeRules.ScaleParam(ECardGradeScaleMode.Linear, 2f, 1.5f), 1e-5f);
            Assert.AreEqual(0.8f, SoulGradeRules.ScaleParam(ECardGradeScaleMode.Linear, 2f, 0.4f), 1e-5f);
            Assert.AreEqual(2f, SoulGradeRules.ScaleParam(ECardGradeScaleMode.Linear, 2f, 1f), 1e-5f);
        }

        private static CardParams OriginalOf(ECardId id)
        {
            return WorldMapTestSupport.ShippedCards().GetCard(id).Params;
        }

        [Test]
        public void ScaleParams는_새_묶음을_돌려주고_공유_원본_CardParams는_절대_바뀌지_않는다()
        {
            CardParams original = OriginalOf(ECardId.ReaperAtkSpeed);
            float before = original.Get("cdMul");

            CardParams top = SoulGradeRules.ScaleParams(ECardId.ReaperAtkSpeed, original, 7, _db);
            CardParams low = SoulGradeRules.ScaleParams(ECardId.ReaperAtkSpeed, original, 1, _db);

            Assert.AreNotSame(original, top);
            Assert.AreEqual(before, original.Get("cdMul"), 1e-6f, "원본 불변");
            Assert.AreEqual(1f + (before - 1f) * 1.8f, top.Get("cdMul"), 1e-5f);
            Assert.AreEqual(1f + (before - 1f) * 0.4f, low.Get("cdMul"), 1e-5f);
            Assert.Less(top.Get("cdMul"), before, "초월일수록 쿨다운 배율이 더 낮다(더 빠름)");
        }

        [Test]
        public void ScaleParams는_중립_등급에서_원값과_같은_수치를_준다()
        {
            foreach (ECardId card in Enum.GetValues(typeof(ECardId)))
            {
                if (_db.IsScalable(card) == false)
                    continue;
                CardParams original = OriginalOf(card);
                CardParams neutral = SoulGradeRules.ScaleParams(card, original, _db.Slot.neutralGrade, _db);
                foreach (KeyValuePair<string, float> pair in original.Values)
                {
                    Assert.AreEqual(pair.Value, neutral.Get(pair.Key), 1e-5f, card + "/" + pair.Key);
                }
            }
        }

        [Test]
        public void ScaleParams는_Card_GradeScale_행이_없는_paramKey와_카드는_건드리지_않는다()
        {
            foreach (ECardId card in Enum.GetValues(typeof(ECardId)))
            {
                CardEntry entry = WorldMapTestSupport.ShippedCards().GetCard(card);
                if (entry == null || entry.Params == null)
                    continue;
                CardParams scaled = SoulGradeRules.ScaleParams(card, entry.Params, 7, _db);
                if (_db.IsScalable(card) == false)
                {
                    Assert.AreSame(entry.Params, scaled, card + " 은 대상 행이 없어 원본 그대로");
                    continue;
                }
                foreach (KeyValuePair<string, float> pair in entry.Params.Values)
                {
                    if (_db.ScalesOf(card).ContainsKey(pair.Key) == false)
                    {
                        Assert.AreEqual(pair.Value, scaled.Get(pair.Key), 1e-6f, card + "/" + pair.Key + " 비대상 키는 불변");
                    }
                }
            }
        }

        [Test]
        public void ScaleParams는_null_입력이면_원본을_그대로_돌려준다()
        {
            CardParams original = OriginalOf(ECardId.WispHpBoost);

            Assert.IsNull(SoulGradeRules.ScaleParams(ECardId.WispHpBoost, null, 4, _db));
            Assert.AreSame(original, SoulGradeRules.ScaleParams(ECardId.WispHpBoost, original, 4, null));
        }

        [Test]
        public void RS12_출하_Card_GradeScale_11행_x_7등급은_결과가_0보다_크고_등급순으로_단조다()
        {
            int rows = 0;
            foreach (ECardId card in Enum.GetValues(typeof(ECardId)))
            {
                if (_db.IsScalable(card) == false)
                    continue;
                CardParams original = OriginalOf(card);
                foreach (KeyValuePair<string, ECardGradeScaleMode> scale in _db.ScalesOf(card))
                {
                    ++rows;
                    float baseValue = original.Get(scale.Key);
                    float previous = 0f;
                    int previousRounded = 0;
                    bool first = true;
                    foreach (SoulGradeRow grade in _db.Grades)
                    {
                        float scaled = SoulGradeRules.ScaleParam(scale.Value, baseValue, grade.effectMul);
                        Assert.Greater(scaled, 0f, $"{card}/{scale.Key} grade {grade.grade}");
                        //# 효과가 강해지는 방향 — Delta 는 |v-1| 이 커지고 Linear 는 값이 커진다.
                        float strength = scale.Value == ECardGradeScaleMode.Delta ? Math.Abs(scaled - 1f) : scaled;
                        int rounded = (int)Math.Round(strength * 100f);
                        if (first == false)
                        {
                            Assert.Greater(strength, previous, $"{card}/{scale.Key} grade {grade.grade} 단조 증가");
                            Assert.GreaterOrEqual(rounded, previousRounded, $"{card}/{scale.Key} 반올림 표시 순서 역전 없음");
                        }
                        previous = strength;
                        previousRounded = rounded;
                        first = false;
                    }
                }
            }
            Assert.AreEqual(11, rows, "기획서 §7.2 의 11행");
        }
    }
}

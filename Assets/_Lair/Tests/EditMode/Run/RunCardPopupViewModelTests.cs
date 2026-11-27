using System.Collections.Generic;
using System.Linq;
using Lair.Data;
using Lair.RunMode;
using NUnit.Framework;

namespace Lair.Tests.EditMode
{
    //# RunCardPopupViewModel (run-roguelike-build §6.6, RB7·RB12 의 순수 로직) — 룰렛 대상·회전·다시 뽑기·획득 1회.
    public class RunCardPopupViewModelTests
    {
        private RunDatabase _db;
        private readonly List<(RunCardChoice choice, int grade)> _acquired = new List<(RunCardChoice, int)>();
        private int _changed;

        [OneTimeSetUp]
        public void 출하_런_데이터를_한_번_로드한다()
        {
            _db = RunTestKit.ShippedDb();
        }

        [SetUp]
        public void 기록을_비운다()
        {
            _acquired.Clear();
            _changed = 0;
        }

        private RunCardPopupViewModel Make(RunSession session, params int[] percents)
        {
            RunCardPopupViewModel vm = new RunCardPopupViewModel(session, _db, new FakeSoulRandom(percents), 0, "부제",
                WorldMapTestSupport.Text, race => race.ToString(), (choice, grade) => _acquired.Add((choice, grade)));
            vm.Changed += () => ++_changed;
            return vm;
        }

        private static string Text(int id) => WorldMapTestSupport.Text(id);

        //# 강화와 비강화가 함께 나오는 제시를 가진 세션.
        private RunSession MixedSession(int shards = 3)
        {
            return RunSliceKit.SessionWhere(_db,
                offer => offer.Any(c => c.Card.Category == ERunCardCategory.Boost) && offer.Any(c => c.Card.Category != ERunCardCategory.Boost),
                RunSliceKit.PickBoostForEach, shards);
        }

        private static int IndexWhere(RunCardPopupViewModel vm, bool boost)
        {
            for (int i = 0; i < vm.ChoiceCount; ++i)
            {
                if ((vm.Card(i).Category == ERunCardCategory.Boost) == boost)
                    return i;
            }
            Assert.Fail("원하는 분류의 칸이 없음");
            return -1;
        }

        [Test]
        public void 첫_표시는_3장이고_결정_함수의_제시와_같으며_대상_회전_공개가_없다()
        {
            RunSession session = RunSliceKit.Session(_db, 7);
            List<RunCardChoice> expected = RunCardOffer.Draw(_db, session, 0, 0);

            RunCardPopupViewModel vm = Make(session);

            Assert.AreEqual(3, vm.ChoiceCount);
            for (int i = 0; i < 3; ++i)
            {
                Assert.AreEqual(expected[i].Card.Id, vm.Card(i).CardId);
                Assert.AreEqual(expected[i].Race, vm.Card(i).Race);
                Assert.IsTrue(vm.Card(i).CanAcquire);
                Assert.IsFalse(vm.Card(i).IsTarget);
                Assert.IsNull(vm.Card(i).TargetColorHex);
            }
            Assert.IsFalse(vm.SpinInteractable, "대상 없이는 못 돌린다");
            Assert.IsFalse(vm.IsSpinning);
            Assert.IsFalse(vm.IsRespin);
            Assert.IsNull(vm.RevealedEntry);
            Assert.AreEqual(7, vm.Reel.Count);
            Assert.AreEqual(_db.Slot.reelSeconds, vm.ReelSeconds);
            Assert.AreEqual("부제", vm.SubtitleText);
            Assert.AreEqual(string.Format(Text(RunStrings.ShardLabel), 3), vm.ShardText);
        }

        [Test]
        public void 룰렛_대상은_강화_칸에만_걸리고_획득과는_별개다()
        {
            RunCardPopupViewModel vm = Make(MixedSession());
            int boost = IndexWhere(vm, true);
            int other = IndexWhere(vm, false);

            vm.SelectTarget(other);
            Assert.IsFalse(vm.Card(other).ShowTargetButton);
            Assert.IsFalse(vm.Card(other).IsTarget);
            Assert.IsFalse(vm.SpinInteractable);

            Assert.AreEqual(Text(RunStrings.TargetButton), vm.Card(boost).TargetButtonText);
            vm.SelectTarget(boost);

            Assert.IsTrue(vm.Card(boost).IsTarget);
            Assert.IsTrue(vm.Card(boost).ShowTargetButton);
            Assert.AreEqual(Text(RunStrings.TargetOn), vm.Card(boost).TargetButtonText);
            Assert.IsNull(vm.Card(boost).TargetColorHex, "공개 전에는 등급 색 없음");
            Assert.IsTrue(vm.SpinInteractable);
            Assert.AreEqual(1, _changed);
            Assert.AreEqual(0, _acquired.Count);
            Assert.IsFalse(vm.IsCommitted);
        }

        [Test]
        public void 범위_밖_대상_지정과_획득은_아무것도_바꾸지_않는다()
        {
            RunSession session = RunSliceKit.Session(_db, 3);
            RunCardPopupViewModel vm = Make(session);

            vm.SelectTarget(-1);
            vm.SelectTarget(3);
            vm.Acquire(-1);
            vm.Acquire(3);

            Assert.AreEqual(0, _changed);
            Assert.AreEqual(0, _acquired.Count);
            Assert.AreEqual(0, session.Picks.Count);
            Assert.AreEqual(0, session.OfferCount);
            Assert.IsFalse(vm.IsCommitted);
        }

        [Test]
        public void 회전_중에는_획득_대상_변경_다시_뽑기_추가_회전이_모두_거절된다()
        {
            RunSession session = RunSliceKit.Session(_db, 3);
            session.AddRerolls(1);
            RunCardPopupViewModel vm = Make(session, 99);
            string[] before = Enumerable.Range(0, 3).Select(i => vm.Card(i).CardId + vm.Card(i).Race).ToArray();
            vm.SelectTarget(0);

            vm.Spin();
            vm.Spin();
            vm.SelectTarget(1);
            vm.Reroll();
            vm.Acquire(0);
            vm.Acquire(1);

            Assert.IsTrue(vm.IsSpinning);
            Assert.AreEqual(2, session.SoulShards, "연타해도 조각 차감 1회");
            Assert.AreEqual(1, session.Rerolls);
            Assert.AreEqual(0, _acquired.Count);
            Assert.AreEqual(0, session.Picks.Count);
            Assert.IsTrue(vm.Card(0).IsTarget);
            Assert.IsNull(vm.RevealedEntry, "연출이 끝나기 전에는 결과를 공개하지 않는다");
            Assert.IsFalse(vm.SpinInteractable);
            Assert.IsFalse(vm.RerollInteractable);
            for (int i = 0; i < 3; ++i)
            {
                Assert.IsFalse(vm.Card(i).CanAcquire);
                Assert.IsFalse(vm.Card(i).CanTarget);
                Assert.AreEqual(before[i], vm.Card(i).CardId + vm.Card(i).Race);
            }
        }

        [Test]
        public void 결과가_공개되면_대상_줄의_수치_등급_이름_색만_바뀐다()
        {
            RunSession session = RunSliceKit.Session(_db, 3);
            RunCardPopupViewModel vm = Make(session, 99);
            string[] before = Enumerable.Range(0, 3).Select(i => vm.Card(i).DescriptionText).ToArray();
            vm.SelectTarget(1);
            vm.Spin();
            Assert.AreEqual(before[1], vm.Card(1).DescriptionText, "회전 중에는 원래 수치");

            vm.CompleteSpin();

            SoulGradeRow top = _db.GradeRow(7);
            RunCard card = _db.Cards.GetCard(vm.Card(1).CardId);
            float scaled = 1f + (card.Ops[0].Value - 1f) * top.effectMul;
            Assert.AreEqual(string.Format(Text(card.DescKey), string.Format("{0:+0;-0;0}%", (scaled - 1f) * 100f)), vm.Card(1).DescriptionText);
            Assert.AreNotEqual(before[1], vm.Card(1).DescriptionText);
            Assert.AreEqual(before[0], vm.Card(0).DescriptionText);
            Assert.AreEqual(before[2], vm.Card(2).DescriptionText);
            Assert.AreEqual(Text(top.nameKey), vm.Card(1).TargetButtonText);
            Assert.AreEqual(top.colorHex, vm.Card(1).TargetColorHex);
            Assert.AreEqual(7, vm.RevealedEntry.Grade);
            Assert.IsTrue(vm.IsRespin);
            Assert.IsFalse(vm.Card(1).CanTarget, "공개 뒤에는 대상 변경 불가");
            Assert.IsTrue(vm.Card(1).CanAcquire);
        }

        [Test]
        public void 두_번_돌리면_조각_3개를_쓰고_더는_돌릴_수_없다()
        {
            RunSession session = RunSliceKit.Session(_db, 3);
            RunCardPopupViewModel vm = Make(session, 99, 0);
            vm.SelectTarget(0);
            vm.Spin();
            vm.CompleteSpin();
            Assert.AreEqual(string.Format(Text(RunStrings.RespinButton), 2), vm.SpinButtonText);

            vm.Spin();
            vm.CompleteSpin();
            vm.Spin();

            Assert.AreEqual(0, session.SoulShards);
            Assert.AreEqual(1, vm.RevealedEntry.Grade, "마지막 결과가 적용 대상");
            Assert.IsFalse(vm.SpinInteractable);
            Assert.AreEqual(Text(RunStrings.SpinDone), vm.SpinButtonText);
            vm.Acquire(0);
            Assert.AreEqual(1, session.Picks[0].Grade);
        }

        [Test]
        public void 조각이_부족하면_버튼이_꺼지고_부족_문구를_보인다()
        {
            RunSession session = RunSliceKit.Session(_db, 3, shards: 0);
            RunCardPopupViewModel vm = Make(session);
            vm.SelectTarget(0);

            vm.Spin();

            Assert.IsFalse(vm.SpinInteractable);
            Assert.IsFalse(vm.IsSpinning);
            Assert.AreEqual(0, session.SoulShards);
            Assert.AreEqual(Text(RunStrings.ShardsShort), vm.SpinButtonText);
        }

        [Test]
        public void 대상_줄을_획득하면_공개_등급이_다른_줄을_획득하면_중립_등급이_전달된다()
        {
            foreach (bool takeTarget in new[] { true, false })
            {
                _acquired.Clear();
                RunSession session = RunSliceKit.Session(_db, 3);
                RunCardPopupViewModel vm = Make(session, 99);
                vm.SelectTarget(0);
                vm.Spin();
                vm.CompleteSpin();

                vm.Acquire(takeTarget ? 0 : 1);

                int expected = takeTarget ? 7 : _db.Slot.neutralGrade;
                Assert.AreEqual(expected, _acquired[0].grade);
                Assert.AreEqual(expected, session.Picks[0].Grade);
                Assert.AreEqual(vm.Card(takeTarget ? 0 : 1).CardId, _acquired[0].choice.Card.Id);
            }
        }

        [Test]
        public void 획득은_1회이고_콜백_시점에_획득_기록이_이미_남아_있다()
        {
            RunSession session = RunSliceKit.Session(_db, 3);
            session.AddRerolls(1);
            int picksAtCallback = -1;
            int calls = 0;
            RunCardPopupViewModel vm = new RunCardPopupViewModel(session, _db, new FakeSoulRandom(), 0, "부제",
                Text, race => race.ToString(), (choice, grade) =>
                {
                    ++calls;
                    picksAtCallback = session.Picks.Count;
                });

            vm.Acquire(1);
            vm.Acquire(1);
            vm.Acquire(0);
            vm.Reroll();
            vm.SelectTarget(0);
            vm.Spin();

            Assert.AreEqual(1, calls);
            Assert.AreEqual(1, picksAtCallback);
            Assert.AreEqual(1, session.Picks.Count);
            Assert.AreEqual(1, session.OfferCount);
            Assert.AreEqual(1, session.Rerolls);
            Assert.AreEqual(3, session.SoulShards);
            Assert.IsTrue(vm.IsCommitted);
            Assert.IsFalse(vm.RerollInteractable);
            Assert.IsFalse(vm.SpinInteractable);
            Assert.IsFalse(vm.Card(0).CanAcquire);
        }

        [Test]
        public void 다시_뽑기는_1장을_쓰고_다음_시드의_3장으로_바꾸며_대상을_초기화한다()
        {
            RunSession session = RunSliceKit.Session(_db, 11);
            session.AddRerolls(2);
            RunCardPopupViewModel vm = Make(session);
            vm.SelectTarget(0);
            _changed = 0;

            vm.Reroll();

            CollectionAssert.AreEqual(RunSliceKit.Keys(RunCardOffer.Draw(_db, session, 0, 1)),
                Enumerable.Range(0, 3).Select(i => vm.Card(i).CardId + "/" + vm.Card(i).Race).ToArray());
            Assert.AreEqual(1, session.Rerolls);
            Assert.AreEqual(1, _changed);
            Assert.IsFalse(Enumerable.Range(0, 3).Any(i => vm.Card(i).IsTarget));
            Assert.AreEqual(0, session.OfferCount, "다시 뽑기는 제시 횟수에 세지 않는다");
            Assert.AreEqual(string.Format(Text(RunStrings.RerollButton), 1), vm.RerollButtonText);

            vm.Reroll();
            vm.Reroll();

            Assert.AreEqual(0, session.Rerolls);
            CollectionAssert.AreEqual(RunSliceKit.Keys(RunCardOffer.Draw(_db, session, 0, 2)),
                Enumerable.Range(0, 3).Select(i => vm.Card(i).CardId + "/" + vm.Card(i).Race).ToArray(), "권이 없으면 3번째는 바뀌지 않는다");
            Assert.IsFalse(vm.RerollInteractable);
        }

        [Test]
        public void 다시_뽑은_뒤에도_새_칸에_대상_회전_획득이_동작하고_알림이_중복되지_않는다()
        {
            RunSession session = RunSliceKit.Session(_db, 3);
            session.AddRerolls(1);
            RunCardPopupViewModel vm = Make(session, 99);
            vm.Reroll();
            _changed = 0;

            vm.SelectTarget(0);

            Assert.AreEqual(1, _changed, "옛 슬롯 구독이 남지 않는다");
            vm.Spin();
            vm.CompleteSpin();
            vm.Acquire(0);
            Assert.AreEqual(vm.Card(0).CardId, session.Picks[0].CardId);
            Assert.AreEqual(7, session.Picks[0].Grade);
        }

        [Test]
        public void 한_번이라도_돌린_제시에서는_다시_뽑을_수_없고_권도_남는다()
        {
            RunSession session = RunSliceKit.Session(_db, 3);
            session.AddRerolls(1);
            RunCardPopupViewModel vm = Make(session, 50);
            vm.SelectTarget(0);
            vm.Spin();
            vm.CompleteSpin();

            Assert.IsFalse(vm.RerollInteractable);
            vm.Reroll();

            Assert.AreEqual(1, session.Rerolls);
        }

        [Test]
        public void Detach_뒤에는_변경_알림이_오지_않는다()
        {
            RunCardPopupViewModel vm = Make(RunSliceKit.Session(_db, 3));
            vm.Detach();

            vm.SelectTarget(0);

            Assert.AreEqual(0, _changed);
        }

        [Test]
        public void 변신이_보였던_제시를_획득하면_다시_뽑아_사라졌어도_변신_제시로_기록한다()
        {
            RunSession session = RunSliceKit.SessionWhere(_db,
                offer => offer.Any(c => c.Card.Category == ERunCardCategory.Evolve), RunSliceKit.PickBoostForEach);
            session.AddRerolls(1);
            RunCardPopupViewModel vm = Make(session);
            Assert.IsFalse(session.EvolveOffered, "획득 전에는 기록하지 않는다");

            vm.Reroll();
            vm.Acquire(0);

            Assert.IsTrue(session.EvolveOffered);
        }

        [Test]
        public void 변신이_없던_제시를_획득하면_변신_제시_기록이_없다()
        {
            RunSession session = RunSliceKit.Session(_db, 3);

            Make(session).Acquire(0);

            Assert.IsFalse(session.EvolveOffered);
            Assert.AreEqual(1, session.OfferCount);
        }

        [Test]
        public void 안내는_분류_구성에_따라_최대_2줄이다()
        {
            RunCardPopupViewModel allBoost = Make(RunSliceKit.Session(_db, 3));
            Assert.AreEqual(Text(RunStrings.PickTarget), allBoost.GuideText);

            RunCardPopupViewModel mixed = Make(MixedSession());
            Assert.AreEqual(Text(RunStrings.PickTarget) + "\n" + Text(RunStrings.BoostOnly), mixed.GuideText);

            RunCardPopupViewModel noBoost = Make(RunSliceKit.SessionWhere(_db,
                offer => offer.All(c => c.Card.Category != ERunCardCategory.Boost),
                session =>
                {
                    RunSliceKit.PickBoostForEach(session);
                    RunSliceKit.PickBoostForEach(session);
                }));
            Assert.AreEqual(Text(RunStrings.BoostOnly), noBoost.GuideText);
        }

        [Test]
        public void RB14_선택창의_모든_글자에_숨은_능력의_이름과_설명이_없다()
        {
            string[] hidden = _db.Cards.Secrets.SelectMany(s => new[] { Text(s.NameKey), Text(s.DescKey) }).ToArray();
            Assert.IsNotEmpty(hidden);
            CollectionAssert.DoesNotContain(hidden, string.Empty);

            for (int seed = 1; seed <= 300; ++seed)
            {
                RunSession session = RunSliceKit.Session(_db, seed);
                for (int i = 0; i < seed % 3; ++i)
                {
                    RunSliceKit.PickBoostForEach(session);
                }
                RunCardPopupViewModel vm = Make(session);
                vm.SelectTarget(seed % 3);
                List<string> shown = new List<string> { vm.GuideText, vm.ShardText, vm.SpinButtonText, vm.RerollButtonText };
                for (int i = 0; i < vm.ChoiceCount; ++i)
                {
                    RunCardViewData data = vm.Card(i);
                    shown.AddRange(new[] { data.NameText, data.DescriptionText, data.CategoryText, data.TargetButtonText });
                }
                string all = string.Join("\n", shown);
                foreach (string text in hidden)
                {
                    Assert.IsFalse(all.Contains(text), "seed " + seed);
                }
            }
        }

        [Test]
        public void 여러_제시의_모든_줄은_문구가_채워지고_대표_아이콘이_하나이며_중첩_표시값이_맞다()
        {
            for (int seed = 1; seed <= 300; ++seed)
            {
                RunSession session = RunSliceKit.Session(_db, seed);
                RunSliceKit.PickBoostForEach(session);
                RunSliceKit.PickBoostForEach(session);
                RunCardPopupViewModel vm = Make(session);
                for (int i = 0; i < vm.ChoiceCount; ++i)
                {
                    RunCardViewData data = vm.Card(i);
                    RunCard card = _db.Cards.GetCard(data.CardId);
                    string context = "seed " + seed + " " + data.CardId;
                    Assert.IsNotEmpty(data.NameText, context);
                    Assert.IsNotEmpty(data.DescriptionText, context);
                    Assert.IsNotEmpty(data.CategoryText, context);
                    StringAssert.DoesNotContain("{", data.NameText + data.DescriptionText, context);
                    Assert.IsTrue(data.IconRace.HasValue != data.IconSymbol.HasValue, context + " 아이콘은 정확히 하나");
                    Assert.AreEqual(session.PickCountOf(data.CardId, data.Race), data.Stack, context);
                    Assert.AreEqual(card.MaxStack, data.MaxStack, context);
                    Assert.AreEqual(card.Category == ERunCardCategory.Boost, data.ShowTargetButton, context);
                    if (card.Target == ERunTarget.EachSpecies)
                    {
                        StringAssert.Contains(data.Race.Value.ToString(), data.NameText, context);
                    }
                }
            }
        }
    }
}

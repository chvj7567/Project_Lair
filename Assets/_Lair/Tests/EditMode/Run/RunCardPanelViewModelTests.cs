using System.Collections.Generic;
using Lair.Card;
using Lair.Data;
using Lair.RunMode;
using Lair.Tests.Helpers;
using NUnit.Framework;

namespace Lair.Tests.EditMode
{
    //# RunCardPanelViewModel — View 없이 슬롯 서비스 상태를 표시값으로 가공하고 입력을 전달하는지 검증 (Rule 02 §6). RS7~RS11 의 입력 경로.
    public class RunCardPanelViewModelTests
    {
        private const int PercentGrade5 = 80;
        private const int PercentGrade3 = 10;

        private RunDatabase _db;
        private RunSession _session;
        private SoulSlotService _slot;
        private RunCardPanelViewModel _vm;
        private List<(CardData card, int grade)> _acquired;
        private int _changed;

        [OneTimeSetUp]
        public void 출하_런_데이터를_한_번_로드한다()
        {
            _db = RunTestKit.ShippedDb();
        }

        //# FakeCardData.FromShipped 는 Params 없는 새 entry 를 쓰므로 출하 entry(Params 포함)로 교체해 BaseParams 를 채운다.
        private static CardData WithParams(ECardId id)
        {
            CardData card = FakeCardData.FromShipped(id);
            TestReflection.SetField(card, "_entry", WorldMapTestSupport.ShippedCards().GetCard(id));
            return card;
        }

        private void Make(int shards, bool isPassive, params int[] percents)
        {
            List<CardData> choices = new List<CardData>
            {
                WithParams(ECardId.WispHpBoost),
                WithParams(ECardId.PlagueSlowBoost),
                WithParams(ECardId.HeroAttackDown),
            };
            _session = RunTestKit.SessionWith(shards);
            _slot = new SoulSlotService(_session, _db, new FakeSoulRandom(percents), new[] { ECardId.WispHpBoost, ECardId.PlagueSlowBoost, ECardId.HeroAttackDown }, isPassive);
            _acquired = new List<(CardData card, int grade)>();
            _changed = 0;
            _vm = new RunCardPanelViewModel(_slot, choices, _db, WorldMapTestSupport.Text, null, (card, grade) => _acquired.Add((card, grade)));
            _vm.Changed += () => ++_changed;
        }

        [Test]
        public void 초기_표시는_중급_등급_3장_대상_없음_돌리기_비활성이다()
        {
            Make(3, true);

            Assert.IsTrue(_vm.IsSlotEnabled);
            Assert.AreEqual(3, _vm.ChoiceCount);
            Assert.AreEqual(_db.Slot.reelSeconds, _vm.ReelSeconds, 1e-6f);
            Assert.IsFalse(_vm.IsSpinning);
            Assert.IsFalse(_vm.IsCommitted);
            Assert.IsFalse(_vm.SpinInteractable);
            Assert.IsFalse(_vm.IsRespin);
            Assert.IsNull(_vm.RevealedEntry);
            Assert.IsNotEmpty(_vm.ShardText);
            StringAssert.Contains("3", _vm.ShardText);
            Assert.AreEqual(WorldMapTestSupport.Text(RunStrings.PickTarget), _vm.TargetText);
            Assert.AreEqual(string.Format(WorldMapTestSupport.Text(RunStrings.SpinButton), 1), _vm.SpinButtonText);
            string neutralName = WorldMapTestSupport.Text(_db.GradeRow(4).nameKey);
            for (int i = 0; i < 3; ++i)
            {
                Assert.AreEqual(neutralName, _vm.Slot(i).GradeText);
            }
        }

        [Test]
        public void 릴은_등급_순_7칸이고_이름과_색은_JSON에서_온다()
        {
            Make(3, true);

            Assert.AreEqual(7, _vm.Reel.Count);
            for (int i = 0; i < 7; ++i)
            {
                Assert.AreEqual(i + 1, _vm.Reel[i].Grade);
                Assert.AreEqual(WorldMapTestSupport.Text(_db.GradeRow(i + 1).nameKey), _vm.Reel[i].NameText);
                Assert.AreEqual(_db.GradeRow(i + 1).colorHex, _vm.Reel[i].ColorHex);
            }
        }

        [Test]
        public void 카드별_표시는_대상_가능_여부와_안내_문구를_구분한다()
        {
            Make(3, true);

            RunCardSlotData scalable = _vm.Slot(0);
            RunCardSlotData fixedCard = _vm.Slot(2);

            Assert.IsTrue(scalable.ShowTargetButton);
            Assert.IsTrue(scalable.CanTarget);
            Assert.IsTrue(scalable.CanAcquire);
            Assert.IsFalse(scalable.IsTarget);
            Assert.IsNotEmpty(scalable.ValueText);
            Assert.IsEmpty(scalable.TargetHintText);
            Assert.IsFalse(fixedCard.CanTarget);
            Assert.IsTrue(fixedCard.CanAcquire, "등급 영향 없는 카드도 획득 가능");
            Assert.IsEmpty(fixedCard.ValueText);
            Assert.AreEqual(fixedCard.Card.Description, fixedCard.DescriptionText);
            Assert.AreEqual(WorldMapTestSupport.Text(RunStrings.NotTargetable), fixedCard.TargetHintText);
        }

        [TestCase(ECardId.WispHpBoost, "도깨비불", "HP +40%")]
        [TestCase(ECardId.WraithDamageBoost, "망령", "HP +40%")]
        [TestCase(ECardId.ReaperAtkSpeed, "사신", "쿨다운 -24%")]
        [TestCase(ECardId.HexRangeBoost, "저주술사", "사거리 +32%")]
        [TestCase(ECardId.PlagueSlowBoost, "역병귀", "독 피해 +32%")]
        [TestCase(ECardId.PhantomMoveSpeedBoost, "환령", "이동속도 +40%")]
        [TestCase(ECardId.ReplaceWispsToWraith, "도깨비불·망령", "공격력 +24%")]
        [TestCase(ECardId.ReplaceReapersToHex, "사신·저주술사", "공격력 +24%")]
        [TestCase(ECardId.Multiply, "환령 스포너", "소환 주기 -32%")]
        [TestCase(ECardId.SpawnerHaste, "모든 스포너", "소환 주기 -16%")]
        [TestCase(ECardId.LingeringCurse, "시한 디버프", "지속시간 +20%")]
        public void 새_등급_수치는_한_곳에만_표시하고_적용_대상과_별도_안내를_유지한다(ECardId cardId, string target, string revealedValue)
        {
            CardData card = WithParams(cardId);
            SoulSlotService slot = new SoulSlotService(RunTestKit.SessionWith(3), _db, new FakeSoulRandom(PercentGrade3), new[] { cardId }, true);
            const string notice = "편성에 적용 대상이 없어요";
            RunCardPanelViewModel vm = new RunCardPanelViewModel(slot, new[] { card }, _db, WorldMapTestSupport.Text, _ => notice, null);
            RunCardSlotData initial = vm.Slot(0);
            StringAssert.Contains(target, initial.DescriptionText);
            StringAssert.EndsWith("\n" + notice, initial.DescriptionText);
            StringAssert.DoesNotContain("%", initial.DescriptionText);
            Assert.IsNotEmpty(initial.ValueText);

            vm.SelectTarget(0);
            vm.Spin();
            vm.CompleteSpin();

            RunCardSlotData result = vm.Slot(0);
            Assert.AreEqual(initial.DescriptionText, result.DescriptionText);
            Assert.AreEqual(revealedValue, result.ValueText);
            Assert.AreNotEqual(initial.ValueText, result.ValueText);
        }

        [Test]
        public void 등급_효과를_표시할_수_없으면_원래_카드_설명을_사용한다()
        {
            ECardId id = ECardId.WispHpBoost;
            CardData card = FakeCardData.FromShipped(id);
            SoulSlotService slot = new SoulSlotService(RunTestKit.SessionWith(3), _db, new FakeSoulRandom(), new[] { id }, true);
            RunCardPanelViewModel vm = new RunCardPanelViewModel(slot, new[] { card }, _db, WorldMapTestSupport.Text, null, null);

            Assert.IsEmpty(vm.Slot(0).ValueText);
            Assert.AreEqual(card.Description, vm.Slot(0).DescriptionText);
        }

        [Test]
        public void 대상_지정_후_돌리기는_조각을_한_번만_차감하고_연타해도_중복되지_않는다()
        {
            Make(3, true, PercentGrade5, PercentGrade3);
            _vm.SelectTarget(0);
            Assert.IsTrue(_vm.SpinInteractable);
            Assert.IsTrue(_vm.Slot(0).IsTarget);

            _vm.Spin();
            _vm.Spin();
            _vm.Spin();

            Assert.IsTrue(_vm.IsSpinning);
            Assert.AreEqual(2, _session.SoulShards);
            Assert.IsFalse(_vm.SpinInteractable);
            Assert.IsFalse(_vm.Slot(0).CanAcquire, "회전 중 획득 비활성");
            Assert.IsNull(_vm.RevealedEntry, "릴이 멈추기 전에는 결과 비공개");

            _vm.CompleteSpin();

            Assert.IsFalse(_vm.IsSpinning);
            Assert.AreEqual(5, _vm.RevealedEntry.Grade);
            Assert.IsTrue(_vm.IsRespin);
            Assert.AreEqual(string.Format(WorldMapTestSupport.Text(RunStrings.RespinButton), 2), _vm.SpinButtonText);
            Assert.AreEqual(WorldMapTestSupport.Text(RunStrings.RespinWarning), _vm.SpinHintText);
            Assert.AreEqual(WorldMapTestSupport.Text(_db.GradeRow(5).nameKey), _vm.Slot(0).GradeText);
            Assert.AreEqual(WorldMapTestSupport.Text(_db.GradeRow(4).nameKey), _vm.Slot(1).GradeText, "다른 카드는 중급 유지");
        }

        [Test]
        public void 조각이_부족하면_힌트에_필요_보유가_표시되고_돌리기가_비활성이다()
        {
            Make(0, true);
            _vm.SelectTarget(0);

            Assert.IsFalse(_vm.SpinInteractable);
            Assert.AreEqual(string.Format(WorldMapTestSupport.Text(RunStrings.ShardsNeeded), 1, 0), _vm.SpinHintText);
        }

        [Test]
        public void 등급_영향_없는_카드를_대상으로_누르면_무시된다_범위_밖_인덱스도_안전하다()
        {
            Make(3, true);

            _vm.SelectTarget(2);
            _vm.SelectTarget(-1);
            _vm.SelectTarget(3);

            Assert.AreEqual(ESoulSlotState.Idle, _slot.State);
            Assert.AreEqual(WorldMapTestSupport.Text(RunStrings.PickTarget), _vm.TargetText);
            _vm.Acquire(-1);
            _vm.Acquire(3);
            Assert.AreEqual(0, _acquired.Count);
        }

        [Test]
        public void 획득은_콜백을_한_번만_호출하고_연타해도_중복되지_않는다()
        {
            Make(3, true, PercentGrade3);
            _vm.SelectTarget(0);
            _vm.Spin();
            _vm.CompleteSpin();

            _vm.Acquire(1);
            _vm.Acquire(1);
            _vm.Acquire(0);

            Assert.AreEqual(1, _acquired.Count);
            Assert.AreEqual(ECardId.PlagueSlowBoost, _acquired[0].card.Id);
            Assert.AreEqual(4, _acquired[0].grade, "대상이 아닌 카드는 중급");
            Assert.IsTrue(_vm.IsCommitted);
            Assert.AreEqual(2, _session.SoulShards);
            Assert.AreEqual(1, _session.PassivePicks.Count);
        }

        [Test]
        public void 회전_중_획득은_콜백도_기록도_없다()
        {
            Make(3, true, PercentGrade5);
            _vm.SelectTarget(0);
            _vm.Spin();

            _vm.Acquire(0);

            Assert.AreEqual(0, _acquired.Count);
            Assert.AreEqual(0, _session.PassivePicks.Count);
        }

        [Test]
        public void 액티브_선택은_대상_버튼이_숨겨지고_안내_문구만_보이며_획득은_중급이다()
        {
            Make(3, false, PercentGrade5);

            Assert.IsFalse(_vm.IsSlotEnabled);
            Assert.AreEqual(WorldMapTestSupport.Text(RunStrings.ActiveNoSlot), _vm.TargetText);
            Assert.IsEmpty(_vm.SpinHintText);
            for (int i = 0; i < 3; ++i)
            {
                RunCardSlotData slot = _vm.Slot(i);
                Assert.IsFalse(slot.ShowTargetButton);
                Assert.IsFalse(slot.CanTarget);
                Assert.IsEmpty(slot.GradeText);
                Assert.IsEmpty(slot.ValueText);
                Assert.IsEmpty(slot.TargetHintText);
                Assert.AreEqual(slot.Card.Description, slot.DescriptionText);
            }
            _vm.SelectTarget(0);
            _vm.Spin();
            Assert.AreEqual(3, _session.SoulShards);

            _vm.Acquire(0);

            Assert.AreEqual(1, _acquired.Count);
            Assert.AreEqual(4, _acquired[0].grade);
            Assert.AreEqual(0, _session.PassivePicks.Count);
        }

        [Test]
        public void Changed는_슬롯_상태_변화를_전달하고_Detach_후에는_끊긴다()
        {
            Make(3, true, PercentGrade5);

            _vm.SelectTarget(0);
            Assert.AreEqual(1, _changed);
            _vm.Detach();
            _vm.Spin();

            Assert.AreEqual(1, _changed, "Detach 후 알림 없음");
            Assert.AreEqual(2, _session.SoulShards, "입력 전달 자체는 동작");
        }
    }
}

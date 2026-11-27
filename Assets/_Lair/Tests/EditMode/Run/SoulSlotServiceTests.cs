using System.Collections.Generic;
using Lair.Data;
using Lair.RunMode;
using NUnit.Framework;

namespace Lair.Tests.EditMode
{
    //# RS7~RS11 — 영혼 슬롯 상태 머신 (run-start-formation-soul-slot §7.3·§7.4). 가짜 난수로 결과를 지정한다. 중급(neutral)=4, 시작 조각 3, 비용 1·2.
    public class SoulSlotServiceTests
    {
        //# 제시 칸 인덱스 — A·B 는 강화(등급 영향), NoScale 은 변신.
        private const int A = 0;
        private const int B = 1;
        private const int NoScale = 2;
        private const int Outside = 3;
        private const float BaseHpMul = 1.3f;

        private static readonly SoulChoice[] Choices =
        {
            new SoulChoice("Boost_Hp", ERace.Lemur, true),
            new SoulChoice("Boost_Hp", ERace.Nox, true),
            new SoulChoice("Evolve_ReaperThrow", ERace.Nox, false),
        };

        //# percent → 등급: 0=잔재(1) · 10=하급(3) · 50=중급(4) · 80=상급(5) · 99=초월(7)
        private const int PercentGrade1 = 0;
        private const int PercentGrade3 = 10;
        private const int PercentGrade5 = 80;
        private const int PercentGrade7 = 99;

        private RunDatabase _db;
        private RunSession _session;
        private FakeSoulRandom _random;
        private SoulSlotService _slot;
        private int _changed;

        [OneTimeSetUp]
        public void 출하_런_데이터를_한_번_로드한다()
        {
            _db = RunTestKit.ShippedDb();
        }

        private void Make(int shards, bool isPassive, params int[] percents)
        {
            _session = RunTestKit.SessionWith(shards);
            _random = new FakeSoulRandom(percents);
            _slot = new SoulSlotService(_session, _db, _random, Choices, isPassive);
            _changed = 0;
            _slot.Changed += () => ++_changed;
        }

        private float ScaledHpMul(int grade) => RunCardScale.Apply(BaseHpMul, _db.EffectMulOf(grade));

        private float OriginalHpMul() => BaseHpMul;

        private void AssertPick(int index, int choice, int grade)
        {
            Assert.AreEqual(Choices[choice].CardId, _session.Picks[index].CardId);
            Assert.AreEqual(Choices[choice].Race, _session.Picks[index].Race);
            Assert.AreEqual(grade, _session.Picks[index].Grade);
        }

        [Test]
        public void 초기_상태는_Idle이고_대상_결과_회전_없음이며_모든_카드가_중립_등급이다()
        {
            Make(3, true);

            Assert.AreEqual(ESoulSlotState.Idle, _slot.State);
            Assert.IsNull(_slot.Target);
            Assert.IsNull(_slot.RevealedGrade);
            Assert.AreEqual(0, _slot.SpinCount);
            Assert.AreEqual(3, _slot.Shards);
            Assert.AreEqual(1, _slot.NextSpinCost);
            Assert.IsFalse(_slot.CanSpin, "대상이 없으면 못 돌린다");
            Assert.AreEqual(4, _slot.GradeOf(A));
            Assert.AreEqual(4, _slot.GradeOf(NoScale));
        }

        [Test]
        public void RS7_회전_없이_획득하면_조각_3개가_유지되고_중급_원값으로_기록된다()
        {
            Make(3, true);

            bool ok = _slot.TryCommit(A, out int grade);

            Assert.IsTrue(ok);
            Assert.AreEqual(4, grade);
            Assert.AreEqual(3, _session.SoulShards);
            Assert.AreEqual(ESoulSlotState.Committed, _slot.State);
            Assert.AreEqual(1, _session.Picks.Count);
            AssertPick(0, A, 4);
            Assert.AreEqual(OriginalHpMul(), ScaledHpMul(grade), 1e-6f, "효과 값 = Card_Param 원값");
            Assert.AreEqual(0, _random.Remaining, "난수 소비 없음");
        }

        [Test]
        public void RS7_대상을_지정만_하고_돌리지_않고_획득해도_중급이다()
        {
            Make(3, true);
            Assert.IsTrue(_slot.TryTarget(A));

            _slot.TryCommit(A, out int grade);

            Assert.AreEqual(4, grade);
            Assert.AreEqual(3, _session.SoulShards);
        }

        [Test]
        public void RS8_조각_0이면_첫_회전이_불가하고_차감_난수_소비가_없다_획득은_가능하다()
        {
            Make(0, true, PercentGrade7);
            _slot.TryTarget(A);

            Assert.IsFalse(_slot.CanSpin);
            Assert.IsFalse(_slot.TrySpin());
            Assert.AreEqual(0, _session.SoulShards);
            Assert.AreEqual(0, _slot.SpinCount);
            Assert.AreEqual(ESoulSlotState.Targeted, _slot.State);
            Assert.AreEqual(1, _random.Remaining, "추첨이 일어나지 않았다");
            Assert.IsTrue(_slot.TryCommit(A, out int grade));
            Assert.AreEqual(4, grade);
        }

        [Test]
        public void RS8_조각_1이면_첫_회전은_되고_재회전은_비용_2라_불가하다()
        {
            Make(1, true, PercentGrade5, PercentGrade7);
            _slot.TryTarget(A);

            Assert.IsTrue(_slot.TrySpin());
            Assert.AreEqual(0, _session.SoulShards);
            _slot.CompleteSpin();
            Assert.AreEqual(2, _slot.NextSpinCost);
            Assert.IsFalse(_slot.CanSpin);
            Assert.IsFalse(_slot.TrySpin());
            Assert.AreEqual(0, _session.SoulShards, "실패한 재회전은 차감하지 않는다");
            Assert.AreEqual(1, _random.Remaining);
            Assert.IsTrue(_slot.TryCommit(A, out int grade));
            Assert.AreEqual(5, grade, "첫 결과가 유지된다");
        }

        [Test]
        public void RS8_조각_2에서_첫_회전_후_1이_남아도_재회전은_불가하다()
        {
            Make(2, true, PercentGrade3, PercentGrade7);
            _slot.TryTarget(A);

            _slot.TrySpin();
            _slot.CompleteSpin();

            Assert.AreEqual(1, _session.SoulShards);
            Assert.IsFalse(_slot.CanSpin, "필요 2 보유 1");
            Assert.IsFalse(_slot.TrySpin());
        }

        [Test]
        public void RS9_재회전은_첫_결과를_덮어쓰고_총_3개를_차감하며_3번째_회전은_불가하다()
        {
            Make(3, true, PercentGrade5, PercentGrade3);
            _slot.TryTarget(A);

            Assert.IsTrue(_slot.TrySpin());
            Assert.AreEqual(2, _session.SoulShards);
            Assert.AreEqual(ESoulSlotState.Spinning, _slot.State);
            _slot.CompleteSpin();
            Assert.AreEqual(ESoulSlotState.Revealed1, _slot.State);
            Assert.AreEqual(5, _slot.RevealedGrade, "첫 결과 상급");
            Assert.AreEqual(5, _slot.GradeOf(A));

            Assert.IsTrue(_slot.TrySpin());
            Assert.AreEqual(0, _session.SoulShards);
            _slot.CompleteSpin();
            Assert.AreEqual(ESoulSlotState.Revealed2, _slot.State);
            Assert.AreEqual(3, _slot.RevealedGrade, "두 번째 결과 하급이 덮어쓴다");
            Assert.AreEqual(3, _slot.GradeOf(A));
            Assert.AreEqual(2, _slot.SpinCount);
            Assert.AreEqual(-1, _slot.NextSpinCost);
            Assert.IsFalse(_slot.CanSpin);
            Assert.IsFalse(_slot.TrySpin());

            Assert.IsTrue(_slot.TryCommit(A, out int grade));
            Assert.AreEqual(3, grade);
            Assert.AreEqual(0, _session.SoulShards, "소비 조각 3");
            Assert.Less(ScaledHpMul(grade), OriginalHpMul(), "하급이라 효과가 중급보다 약하다");
            Assert.AreEqual(1f + (OriginalHpMul() - 1f) * 0.8f, ScaledHpMul(grade), 1e-5f);
            Assert.AreEqual(0, _random.Remaining);
        }

        [Test]
        public void RS9_조각이_충분해도_회전은_최대_2회다()
        {
            Make(10, true, PercentGrade1, PercentGrade7, PercentGrade3);
            _slot.TryTarget(A);

            _slot.TrySpin();
            _slot.CompleteSpin();
            _slot.TrySpin();
            _slot.CompleteSpin();

            Assert.IsFalse(_slot.TrySpin());
            Assert.AreEqual(7, _session.SoulShards, "1 + 2 만 차감");
            Assert.AreEqual(7, _slot.RevealedGrade);
            Assert.AreEqual(1, _random.Remaining);
        }

        [Test]
        public void RS9_재회전이_더_높은_등급으로_올라가는_경우도_덮어쓴다()
        {
            Make(3, true, PercentGrade1, PercentGrade7);
            _slot.TryTarget(A);

            _slot.TrySpin();
            _slot.CompleteSpin();
            _slot.TrySpin();
            _slot.CompleteSpin();

            Assert.AreEqual(7, _slot.GradeOf(A));
        }

        [Test]
        public void RS10_대상이_하급이어도_다른_카드를_획득하면_그_카드는_중급이고_조각은_반환되지_않는다()
        {
            Make(3, true, PercentGrade3);
            _slot.TryTarget(A);
            _slot.TrySpin();
            _slot.CompleteSpin();

            Assert.AreEqual(3, _slot.GradeOf(A));
            Assert.AreEqual(4, _slot.GradeOf(B), "나머지 두 장은 중급 유지");
            Assert.AreEqual(4, _slot.GradeOf(NoScale));

            Assert.IsTrue(_slot.TryCommit(B, out int grade));

            Assert.AreEqual(4, grade);
            Assert.AreEqual(2, _session.SoulShards, "이미 쓴 조각 반환 없음");
            Assert.AreEqual(1, _session.Picks.Count);
            AssertPick(0, B, 4);
        }

        [Test]
        public void RS10_대상_카드를_획득하면_대상_등급으로_기록된다()
        {
            Make(3, true, PercentGrade7);
            _slot.TryTarget(B);
            _slot.TrySpin();
            _slot.CompleteSpin();

            _slot.TryCommit(B, out int grade);

            Assert.AreEqual(7, grade);
            AssertPick(0, B, 7);
        }

        [Test]
        public void RS11_돌리기를_연속_2회_호출해도_차감과_추첨은_1회다()
        {
            Make(3, true, PercentGrade5, PercentGrade7);
            _slot.TryTarget(A);

            bool first = _slot.TrySpin();
            bool second = _slot.TrySpin();

            Assert.IsTrue(first);
            Assert.IsFalse(second, "Spinning 중 입력 무시");
            Assert.AreEqual(2, _session.SoulShards);
            Assert.AreEqual(1, _slot.SpinCount);
            Assert.AreEqual(1, _random.Remaining, "추첨 1회");
        }

        [Test]
        public void RS11_한_번_더도_연속_호출하면_차감_1회다()
        {
            Make(3, true, PercentGrade5, PercentGrade3, PercentGrade7);
            _slot.TryTarget(A);
            _slot.TrySpin();
            _slot.CompleteSpin();

            bool first = _slot.TrySpin();
            bool second = _slot.TrySpin();

            Assert.IsTrue(first);
            Assert.IsFalse(second);
            Assert.AreEqual(0, _session.SoulShards, "1 + 2 = 3 이고 추가 차감 없음");
            Assert.AreEqual(1, _random.Remaining);
        }

        [Test]
        public void RS11_획득을_연속_2회_호출해도_획득은_1회다()
        {
            Make(3, true);
            int changedBefore = _changed;

            bool first = _slot.TryCommit(A, out int g1);
            bool second = _slot.TryCommit(A, out int g2);
            bool third = _slot.TryCommit(B, out int g3);

            Assert.IsTrue(first);
            Assert.IsFalse(second);
            Assert.IsFalse(third, "다른 카드도 Committed 이후엔 거절");
            Assert.AreEqual(4, g1);
            Assert.AreEqual(1, _session.Picks.Count);
            Assert.AreEqual(1, _changed - changedBefore, "Changed 도 1회");
            Assert.AreEqual(3, _session.SoulShards);
        }

        [Test]
        public void 회전_중에는_획득_대상변경_재회전이_모두_거절된다()
        {
            Make(3, true, PercentGrade5);
            _slot.TryTarget(A);
            _slot.TrySpin();

            Assert.IsFalse(_slot.TryCommit(A, out int grade));
            Assert.AreEqual(4, grade, "실패 시 grade 는 중립값");
            Assert.IsFalse(_slot.TryTarget(B));
            Assert.AreEqual(A, _slot.Target);
            Assert.AreEqual(0, _session.Picks.Count);
            Assert.AreEqual(ESoulSlotState.Spinning, _slot.State);
        }

        [Test]
        public void 회전_결과는_CompleteSpin_전에는_공개되지_않고_CompleteSpin을_반복해도_상태는_한_번만_바뀐다()
        {
            Make(3, true, PercentGrade5);
            _slot.TryTarget(A);
            _slot.TrySpin();

            Assert.IsNull(_slot.RevealedGrade);
            Assert.AreEqual(4, _slot.GradeOf(A), "연출 중에는 아직 중급 표시");
            _slot.CompleteSpin();
            int changed = _changed;
            _slot.CompleteSpin();

            Assert.AreEqual(5, _slot.RevealedGrade);
            Assert.AreEqual(changed, _changed, "두 번째 CompleteSpin 은 무시");
            Assert.AreEqual(ESoulSlotState.Revealed1, _slot.State);
        }

        [Test]
        public void 회전_전_CompleteSpin은_아무것도_바꾸지_않는다()
        {
            Make(3, true);

            _slot.CompleteSpin();

            Assert.AreEqual(ESoulSlotState.Idle, _slot.State);
            Assert.AreEqual(0, _changed);
        }

        [Test]
        public void 대상은_Idle_Targeted에서만_바꿀_수_있고_비용은_없다()
        {
            Make(3, true, PercentGrade5);

            Assert.IsTrue(_slot.TryTarget(A));
            Assert.IsTrue(_slot.TryTarget(B), "대상 변경 무료");
            Assert.AreEqual(B, _slot.Target);
            Assert.AreEqual(3, _session.SoulShards);
            Assert.AreEqual(ESoulSlotState.Targeted, _slot.State);

            _slot.TrySpin();
            _slot.CompleteSpin();

            Assert.IsFalse(_slot.TryTarget(A), "회전 후에는 대상 고정");
            Assert.AreEqual(B, _slot.Target);
        }

        [Test]
        public void 등급_영향_없는_카드와_선택에_없는_카드는_대상이_못_되고_조각을_쓰지_않는다()
        {
            Make(3, true);

            Assert.IsFalse(_slot.IsTargetable(NoScale));
            Assert.IsFalse(_slot.TryTarget(NoScale));
            Assert.IsFalse(_slot.IsTargetable(Outside), "이번 선택에 없는 칸");
            Assert.IsFalse(_slot.TryTarget(Outside));
            Assert.IsNull(_slot.Target);
            Assert.AreEqual(ESoulSlotState.Idle, _slot.State);
            Assert.IsFalse(_slot.TrySpin());
            Assert.AreEqual(3, _session.SoulShards);
            Assert.IsTrue(_slot.IsTargetable(A));
        }

        [Test]
        public void 등급_영향_없는_카드도_중급으로_획득할_수_있다()
        {
            Make(3, true);

            Assert.IsTrue(_slot.TryCommit(NoScale, out int grade));
            Assert.AreEqual(4, grade);
        }

        [Test]
        public void 선택에_없는_카드는_획득할_수_없다()
        {
            Make(3, true);

            Assert.IsFalse(_slot.TryCommit(Outside, out int grade));
            Assert.AreEqual(4, grade);
            Assert.AreEqual(ESoulSlotState.Idle, _slot.State);
            Assert.AreEqual(0, _session.Picks.Count);
        }

        [Test]
        public void 액티브_선택은_슬롯이_비활성이라_대상_회전이_거절되고_획득은_중립_등급이며_기록하지_않는다()
        {
            Make(3, false, PercentGrade7);

            Assert.IsFalse(_slot.IsEnabled);
            Assert.IsFalse(_slot.IsTargetable(A));
            Assert.IsFalse(_slot.TryTarget(A));
            Assert.IsFalse(_slot.CanSpin);
            Assert.IsFalse(_slot.TrySpin());
            Assert.AreEqual(3, _session.SoulShards);
            Assert.IsTrue(_slot.TryCommit(A, out int grade));
            Assert.AreEqual(4, grade);
            Assert.AreEqual(0, _session.Picks.Count, "비활성 슬롯은 획득을 기록하지 않는다");
            Assert.AreEqual(1, _random.Remaining);
        }

        [Test]
        public void 조각은_런_단위로_유지되어_다음_선택에서_이어_쓴다()
        {
            Make(3, true, PercentGrade5);
            _slot.TryTarget(A);
            _slot.TrySpin();
            _slot.CompleteSpin();
            _slot.TryCommit(B, out int _);
            Assert.AreEqual(2, _session.SoulShards);

            SoulSlotService next = new SoulSlotService(_session, _db, new FakeSoulRandom(PercentGrade3), Choices, true);

            Assert.AreEqual(2, next.Shards, "남은 2개 보존");
            Assert.AreEqual(ESoulSlotState.Idle, next.State);
            Assert.AreEqual(0, next.SpinCount);
            Assert.IsNull(next.Target);
            next.TryTarget(A);
            Assert.IsTrue(next.TrySpin());
            next.CompleteSpin();
            Assert.IsFalse(next.CanSpin, "다음 선택도 첫 회전 비용 1, 재회전 비용 2 부터 다시 시작");
            Assert.AreEqual(1, _session.SoulShards);
        }

        [Test]
        public void Changed는_대상_회전_공개_획득마다_한_번씩_통지된다()
        {
            Make(3, true, PercentGrade5);

            _slot.TryTarget(A);
            _slot.TrySpin();
            _slot.CompleteSpin();
            _slot.TryCommit(A, out int _);

            Assert.AreEqual(4, _changed);
        }

        [Test]
        public void 연타_시나리오_돌리기_획득_섞어도_차감_1회_획득_1회다()
        {
            Make(3, true, PercentGrade5, PercentGrade7);
            _slot.TryTarget(A);
            List<bool> results = new List<bool>
            {
                _slot.TrySpin(), _slot.TrySpin(), _slot.TrySpin(),
            };
            _slot.CompleteSpin();
            results.Add(_slot.TryCommit(A, out int _));
            results.Add(_slot.TryCommit(A, out int _));
            results.Add(_slot.TrySpin());

            CollectionAssert.AreEqual(new[] { true, false, false, true, false, false }, results);
            Assert.AreEqual(2, _session.SoulShards);
            Assert.AreEqual(1, _session.Picks.Count);
            Assert.AreEqual(5, _session.Picks[0].Grade);
        }
    }
}

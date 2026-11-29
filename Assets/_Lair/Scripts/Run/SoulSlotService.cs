using System;
using System.Collections.Generic;
using Lair.Data;

namespace Lair.RunMode
{
    //# 기본 난수 — System.Random. seed 가 0 이면 무작위 시드(CardDeck 규약과 같다).
    public sealed class SystemSoulRandom : ISoulRandom
    {
        private readonly System.Random _rng;

        public SystemSoulRandom(int seed = 0)
        {
            _rng = seed == 0 ? new System.Random() : new System.Random(seed);
        }

        public int NextPercent() => _rng.Next(0, 100);
    }

    //# 제시 칸 하나의 슬롯 입력 — 획득 기록 식별자와 등급 영향 여부.
    public readonly struct SoulChoice
    {
        public readonly string CardId;
        public readonly ERace? Race;
        public readonly bool Scalable;

        public SoulChoice(string cardId, ERace? race, bool scalable)
        {
            CardId = cardId;
            Race = race;
            Scalable = scalable;
        }
    }

    //# 영혼 슬롯 상태 머신 (run-start-formation-soul-slot §7.3) — 카드 3장 선택 1회당 인스턴스 1개. Unity 비의존.
    //# 모든 입력은 같은 프레임 동기 처리다: 가드 → 조각 차감 → 상태 전환 → 결과 추첨 순이라 연타해도 차감·획득이 1회다.
    public sealed class SoulSlotService : ISoulSlotService
    {
        private readonly IRunSession _session;
        private readonly RunDatabase _db;
        private readonly ISoulRandom _random;
        private readonly List<SoulChoice> _choices;
        private int _pendingGrade;

        //# enabled=false 면 슬롯 비활성 — 대상·회전은 모두 거절되고 획득만 중립 등급으로 가능하다.
        public SoulSlotService(IRunSession session, RunDatabase db, ISoulRandom random, IReadOnlyList<SoulChoice> choices, bool enabled = true)
        {
            _session = session;
            _db = db;
            _random = random;
            _choices = new List<SoulChoice>(choices);
            IsEnabled = enabled;
            State = ESoulSlotState.Idle;
        }

        public event Action Changed;

        public bool IsEnabled { get; }
        public ESoulSlotState State { get; private set; }
        public int? Target { get; private set; }
        public int SpinCount { get; private set; }
        public int? RevealedGrade { get; private set; }

        public int Shards => _session.SoulShards;

        public int NextSpinCost => SpinCount < _db.MaxSpins ? _db.SpinCost(SpinCount + 1) : -1;

        public bool CanSpin
        {
            get
            {
                if (IsEnabled == false || Target.HasValue == false || IsSpinnableState() == false)
                    return false;
                int cost = NextSpinCost;
                return cost >= 0 && _session.SoulShards >= cost;
            }
        }

        public bool IsTargetable(int index) => IsEnabled && IsInRange(index) && _choices[index].Scalable;

        public int GradeOf(int index)
        {
            if (Target == index && RevealedGrade.HasValue)
                return RevealedGrade.Value;
            return _db.Slot.neutralGrade;
        }

        public bool TryTarget(int index)
        {
            if (State != ESoulSlotState.Idle && State != ESoulSlotState.Targeted)
                return false;
            if (IsTargetable(index) == false)
                return false;
            Target = index;
            State = ESoulSlotState.Targeted;
            Changed?.Invoke();
            return true;
        }

        public bool TrySpin()
        {
            if (CanSpin == false)
                return false;
            //# 차감 → 전환 → 추첨을 한 호출 안에서 끝낸다 — 다음 입력은 이미 Spinning 이라 거절된다.
            if (_session.TrySpendShards(NextSpinCost) == false)
                return false;
            ++SpinCount;
            State = ESoulSlotState.Spinning;
            _pendingGrade = SoulGradeRules.Roll(_db, _random.NextPercent());
            Changed?.Invoke();
            return true;
        }

        public void CompleteSpin()
        {
            if (State != ESoulSlotState.Spinning)
                return;
            RevealedGrade = _pendingGrade;
            State = SpinCount >= _db.MaxSpins ? ESoulSlotState.Revealed2 : ESoulSlotState.Revealed1;
            Changed?.Invoke();
        }

        public bool TryCommit(int index, out int grade)
        {
            grade = _db.Slot.neutralGrade;
            if (State == ESoulSlotState.Spinning || State == ESoulSlotState.Committed)
                return false;
            if (IsInRange(index) == false)
                return false;
            grade = GradeOf(index);
            bool rolled = Target == index && RevealedGrade.HasValue;
            State = ESoulSlotState.Committed;
            if (IsEnabled)
            {
                _session.RecordPick(_choices[index].CardId, _choices[index].Race, grade, rolled);
            }
            Changed?.Invoke();
            return true;
        }

        private bool IsInRange(int index) => index >= 0 && index < _choices.Count;

        private bool IsSpinnableState()
        {
            return State == ESoulSlotState.Targeted || State == ESoulSlotState.Revealed1 || State == ESoulSlotState.Revealed2;
        }
    }
}

using System;
using System.Collections.Generic;
using Lair.Data;

namespace Lair.RunMode
{
    //# 팝업의 카드 한 줄 표시 확정값 — View 는 그대로 표시만 한다(Rule 02 §6).
    public sealed class RunCardViewData
    {
        public string CardId;
        public string NameText;
        public string DescriptionText;      //# 대상 + 룰렛 결과가 있으면 등급이 적용된 수치
        public ERunCardCategory Category;
        public string CategoryText;
        public string CategoryColorHex;
        public ERace? Race;                 //# 대상 몬스터(조합·Team 은 null)
        public int Stack;                   //# 같은 카드의 보유 중첩
        public int MaxStack;                //# 0 = 상한 없음
        public ERunCardIcon? Icon;          //# 아이콘 그림 — Icon 아니면 IconSymbol
        public ERunCardSymbol? IconSymbol;
        public IReadOnlyList<ERace> FaceRaces;   //# 얼굴 칩 0~2개(첫째 = 왼쪽 아래)
        public string BgColorHex;           //# 첫 몬스터 바탕색, 대상 몬스터가 없으면 null
        public string BgColor2Hex;          //# 조합의 둘째 바탕색, 그 밖은 null
        public ERunRouletteState Roulette;
        public bool CanTarget;
        public bool IsTarget;
        public string TargetButtonText;     //# "강화 / 카드만" / "룰렛 걸기" / "룰렛 걸림" / 결과 공개 후 등급 이름
        public string TargetColorHex;       //# 결과 공개 후 등급 색, 그 전에는 null
        public bool CanAcquire;
    }

    //# 런 카드 선택 팝업 ViewModel (run-roguelike-build §6.6) — 제시 3장·영혼 슬롯·다시 뽑기·획득 확정. View 를 모른다.
    public sealed class RunCardPopupViewModel
    {
        private const string BoostColor = "#7fb08a";
        private const string EvolveColor = "#f6c15a";
        private const string ComboColor = "#7fb6f2";
        private const string FillerColor = "#c9c2b4";

        private readonly IRunSession _session;
        private readonly RunDatabase _db;
        private readonly ISoulRandom _random;
        private readonly int _offerIndexInStage;
        private readonly Func<int, string> _text;
        private readonly Func<ERace, string> _speciesName;
        private readonly Action<RunCardChoice, int> _onAcquired;
        private readonly List<RunReelEntry> _reel = new List<RunReelEntry>();
        private List<RunCardChoice> _choices;
        private SoulSlotService _slot;
        private int _rerollCount;

        //# onAcquired = 획득 확정 시 1회(카드, 적용 등급).
        public RunCardPopupViewModel(
            IRunSession session, RunDatabase db, ISoulRandom random, int offerIndexInStage, string subtitle,
            Func<int, string> text, Func<ERace, string> speciesName, Action<RunCardChoice, int> onAcquired)
        {
            _session = session;
            _db = db;
            _random = random;
            _offerIndexInStage = offerIndexInStage;
            SubtitleText = subtitle;
            _text = text;
            _speciesName = speciesName;
            _onAcquired = onAcquired;
            foreach (SoulGradeRow row in db.Grades)
            {
                _reel.Add(new RunReelEntry { Grade = row.grade, NameText = text(row.nameKey), ColorHex = row.colorHex });
            }
            Deal();
        }

        public event Action Changed;

        public string SubtitleText { get; }
        public int ChoiceCount => _choices.Count;
        public IReadOnlyList<RunReelEntry> Reel => _reel;
        public float ReelSeconds => _db.Slot.reelSeconds;
        public bool IsSpinning => _slot.State == ESoulSlotState.Spinning;
        public bool IsCommitted => _slot.State == ESoulSlotState.Committed;
        public string ShardText => string.Format(_text(RunStrings.ShardLabel), _slot.Shards);
        public string RerollButtonText => string.Format(_text(RunStrings.RerollButton), _session.Rerolls);
        public bool RerollInteractable => CanReroll && _session.Rerolls > 0;

        //# 회전을 한 번이라도 한 제시, 회전 중·획득 후에는 다시 뽑을 수 없다.
        private bool CanReroll => _slot.SpinCount == 0 && IsCommitted == false;

        public bool IsRespin => _slot.SpinCount >= 1;
        public bool SpinInteractable => _slot.CanSpin;

        public string SpinButtonText
        {
            get
            {
                int cost = _slot.NextSpinCost;
                if (cost < 0 && IsRespin)
                    return _text(RunStrings.SpinDone);
                if (cost >= 0 && IsSpinnableState() && _slot.Shards < cost)
                    return _text(RunStrings.ShardsShort);
                int shown = cost >= 0 ? cost : _db.SpinCost(_db.MaxSpins);
                return string.Format(_text(IsRespin ? RunStrings.RespinButton : RunStrings.SpinButton), shown);
            }
        }

        //# 안내 최대 2줄 — 슬롯 상태 한 줄 + 강화가 아닌 카드가 섞여 있으면 제한 안내.
        public string GuideText
        {
            get
            {
                bool hasBoost = false;
                bool hasOther = false;
                foreach (RunCardChoice choice in _choices)
                {
                    if (choice.Card.Category == ERunCardCategory.Boost)
                    {
                        hasBoost = true;
                    }
                    else
                    {
                        hasOther = true;
                    }
                }
                List<string> lines = new List<string>();
                if (hasBoost)
                {
                    lines.Add(SlotLine());
                }
                if (hasOther)
                {
                    lines.Add(_text(RunStrings.BoostOnly));
                }
                return string.Join("\n", lines);
            }
        }

        //# 최근 확정 결과(릴이 멈출 자리) — 아직 없으면 null.
        public RunReelEntry RevealedEntry => _slot.RevealedGrade.HasValue ? EntryOf(_slot.RevealedGrade.Value) : null;

        public RunCardViewData Card(int index)
        {
            RunCardChoice choice = _choices[index];
            RunCard card = choice.Card;
            bool isTarget = _slot.Target == index;
            bool targetable = _slot.IsTargetable(index);
            SoulGradeRow revealed = isTarget && _slot.RevealedGrade.HasValue ? _db.GradeRow(_slot.RevealedGrade.Value) : null;
            float effectMul = revealed != null ? revealed.effectMul : 1f;
            string name = RunCardText.Name(card, choice.Race, _text, _speciesName);
            IReadOnlyList<ERace> faces = choice.Race.HasValue ? new[] { choice.Race.Value } : (IReadOnlyList<ERace>)card.Races;
            bool canTarget = targetable && (_slot.State == ESoulSlotState.Idle || _slot.State == ESoulSlotState.Targeted);
            ERunRouletteState roulette = RouletteOf(targetable, isTarget, revealed != null, canTarget);
            return new RunCardViewData
            {
                CardId = card.Id,
                NameText = name,
                DescriptionText = string.Format(_text(card.DescKey), ValueTexts(card, effectMul)),
                Category = card.Category,
                CategoryText = _text(RunStrings.CategoryBoost + (int)card.Category),
                CategoryColorHex = ColorOf(card.Category),
                Race = choice.Race,
                Stack = _session.PickCountOf(card.Id, choice.Race),
                MaxStack = card.MaxStack,
                Icon = card.Icon,
                IconSymbol = card.IconSymbol,
                FaceRaces = faces,
                BgColorHex = faces.Count > 0 ? _db.IconBgHexOf(faces[0]) : null,
                BgColor2Hex = faces.Count > 1 ? _db.IconBgHexOf(faces[1]) : null,
                Roulette = roulette,
                CanTarget = canTarget,
                IsTarget = isTarget,
                TargetButtonText = revealed != null ? _text(revealed.nameKey) : _text(RouletteTextKey(roulette)),
                TargetColorHex = revealed?.colorHex,
                CanAcquire = IsSpinning == false && IsCommitted == false,
            };
        }

        //# 위에서부터 첫 번째로 맞는 상태 (run-card-icons §6.2).
        private static ERunRouletteState RouletteOf(bool targetable, bool isTarget, bool revealed, bool canTarget)
        {
            if (targetable == false)
                return ERunRouletteState.Blocked;
            if (isTarget && revealed)
                return ERunRouletteState.Revealed;
            if (isTarget)
                return ERunRouletteState.Targeted;
            return canTarget ? ERunRouletteState.Idle : ERunRouletteState.Locked;
        }

        //# Revealed 는 등급 이름을 쓰므로 여기 오지 않는다.
        private static int RouletteTextKey(ERunRouletteState state)
        {
            switch (state)
            {
                case ERunRouletteState.Blocked: return RunStrings.RouletteBlocked;
                case ERunRouletteState.Targeted: return RunStrings.TargetOn;
                default: return RunStrings.TargetButton;
            }
        }

        //# 대상 지정 — 획득과는 별개다. 대상 변경은 비용 없음.
        public void SelectTarget(int index) => _slot.TryTarget(index);

        public void Spin() => _slot.TrySpin();

        //# 릴 연출이 끝났다 — 결과를 공개한다.
        public void CompleteSpin() => _slot.CompleteSpin();

        public void Reroll()
        {
            if (CanReroll == false || _session.TryUseReroll() == false)
                return;
            ++_rerollCount;
            _slot.Changed -= RaiseChanged;
            Deal();
            RaiseChanged();
        }

        public void Acquire(int index)
        {
            if (index < 0 || index >= _choices.Count)
                return;
            RunCardChoice choice = _choices[index];
            if (_slot.TryCommit(index, out int grade) == false)
                return;
            //# 첫 제시를 마쳤으니 합류 보장은 소멸한다(§4.5-3).
            _session.ConsumeJoinGuarantees();
            _onAcquired?.Invoke(choice, grade);
        }

        //# 팝업이 닫힐 때 서비스 구독을 끊는다.
        public void Detach()
        {
            _slot.Changed -= RaiseChanged;
        }

        private void Deal()
        {
            _choices = RunCardOffer.Draw(_db, _session, _offerIndexInStage, _rerollCount);
            List<SoulChoice> slots = new List<SoulChoice>(_choices.Count);
            foreach (RunCardChoice choice in _choices)
            {
                bool boost = choice.Card.Category == ERunCardCategory.Boost;
                slots.Add(new SoulChoice(choice.Card.Id, choice.Race, boost));
            }
            _slot = new SoulSlotService(_session, _db, _random, slots);
            _slot.Changed += RaiseChanged;
        }

        private void RaiseChanged() => Changed?.Invoke();

        //# 효과 줄 순서대로의 표시값 — 배율은 "+30%" / "-15%", 개수형은 정수. 등급 배율은 대상 강화 카드에만(effectMul 1 = 원본).
        private object[] ValueTexts(RunCard card, float effectMul)
        {
            object[] values = new object[card.Ops.Count];
            for (int i = 0; i < card.Ops.Count; ++i)
            {
                RunOp op = card.Ops[i];
                if (op.Op == ERunOp.OutputAdd || op.Op == ERunOp.Coin || op.Op == ERunOp.PoisonStackAdd)
                {
                    values[i] = ((int)Math.Round(op.Value)).ToString();
                    continue;
                }
                float scaled = RunCardScale.Apply(op.Value, effectMul);
                values[i] = string.Format("{0:+0;-0;0}%", (scaled - 1f) * 100f);
            }
            return values;
        }

        private string SlotLine()
        {
            int cost = _slot.NextSpinCost;
            bool spinnable = IsSpinnableState();
            if (cost < 0 && IsRespin && spinnable)
                return _text(RunStrings.SpinExhausted);
            if (cost >= 0 && spinnable && _slot.Shards < cost)
                return string.Format(_text(RunStrings.ShardsNeeded), cost, _slot.Shards);
            if (cost >= 0 && IsRespin && spinnable)
                return _text(RunStrings.RespinWarning);
            if (_slot.Target.HasValue)
                return string.Format(_text(RunStrings.TargetLabel), Card(_slot.Target.Value).NameText);
            return _text(RunStrings.PickTarget);
        }

        private bool IsSpinnableState()
            => _slot.State == ESoulSlotState.Targeted || _slot.State == ESoulSlotState.Revealed1 || _slot.State == ESoulSlotState.Revealed2;

        private RunReelEntry EntryOf(int grade)
        {
            foreach (RunReelEntry entry in _reel)
            {
                if (entry.Grade == grade)
                    return entry;
            }
            return null;
        }

        private static string ColorOf(ERunCardCategory category)
        {
            switch (category)
            {
                case ERunCardCategory.Boost: return BoostColor;
                case ERunCardCategory.Evolve: return EvolveColor;
                case ERunCardCategory.Combo: return ComboColor;
                default: return FillerColor;
            }
        }
    }
}

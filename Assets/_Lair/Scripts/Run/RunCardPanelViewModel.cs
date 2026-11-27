using System;
using System.Collections.Generic;
using Lair.Card;
using Lair.Data;

namespace Lair.RunMode
{
    //# 패널의 카드 한 장 표시 확정값 — View 는 이것을 그대로 표시만 한다(Rule 02 §6).
    public sealed class RunCardSlotData
    {
        public CardData Card;
        public string NameText;
        public string DescriptionText;   //# 적용 대상·조건 또는 카드 설명 + 대상 없음 안내
        public string GradeText;         //# 영혼 슬롯이 켜진 선택에서만(패시브) — 이 카드를 획득하면 적용될 등급 이름
        public string GradeColorHex;
        public string ValueText;         //# "HP +75%" 식 현재 등급 적용 수치 — 등급 영향이 있는 카드에서만(등급 이름은 GradeText)
        public string TargetHintText;    //# 대상 불가 안내("등급 영향 없음") — 슬롯이 켜져 있고 대상이 못 되는 카드에서만
        public bool IsTarget;            //# 현재 룰렛 대상
        public bool CanTarget;           //# 대상 버튼 활성(Idle/Targeted 이고 등급 영향이 있는 카드)
        public bool ShowTargetButton;    //# 슬롯이 켜진 선택(패시브)에서만 대상 버튼 표시
        public bool CanAcquire;          //# 획득 버튼 활성(회전 중·획득 후 비활성)
    }

    //# 영혼 슬롯 릴에 흐르는 한 등급.
    public sealed class RunReelEntry
    {
        public int Grade;
        public string NameText;
        public string ColorHex;
    }

    //# Run 카드 선택 패널 ViewModel — ISoulSlotService 상태를 View 가 쓰기 좋게 가공하고 입력을 서비스로 전달한다.
    //# View 를 모른다(테스트 가능). 슬롯 상태 변경은 Changed 로 통지한다.
    public sealed class RunCardPanelViewModel
    {
        private readonly ISoulSlotService _slot;
        private readonly IReadOnlyList<CardData> _choices;
        private readonly RunDatabase _db;
        private readonly Func<int, string> _text;
        private readonly Func<CardData, string> _noticeOf;
        private readonly Action<CardData, int> _onAcquired;
        private readonly List<RunReelEntry> _reel = new List<RunReelEntry>();

        //# noticeOf = 대상 없음 안내(카드 설명 뒤 줄), onAcquired = 획득 확정 시 1회(카드, 적용 등급).
        public RunCardPanelViewModel(
            ISoulSlotService slot, IReadOnlyList<CardData> choices, RunDatabase db, Func<int, string> text,
            Func<CardData, string> noticeOf, Action<CardData, int> onAcquired)
        {
            _slot = slot;
            _choices = choices;
            _db = db;
            _text = text;
            _noticeOf = noticeOf;
            _onAcquired = onAcquired;
            foreach (SoulGradeRow row in db.Grades)
            {
                _reel.Add(new RunReelEntry { Grade = row.grade, NameText = text(row.nameKey), ColorHex = row.colorHex });
            }
            _slot.Changed += RaiseChanged;
        }

        public event Action Changed;

        public bool IsSlotEnabled => _slot.IsEnabled;
        public int ChoiceCount => _choices.Count;
        public IReadOnlyList<RunReelEntry> Reel => _reel;
        public float ReelSeconds => _db.Slot.reelSeconds;
        public bool IsSpinning => _slot.State == ESoulSlotState.Spinning;
        public bool IsCommitted => _slot.State == ESoulSlotState.Committed;
        public string ShardText => string.Format(_text(RunStrings.ShardLabel), _slot.Shards);

        //# 슬롯이 꺼진 선택(액티브)이면 안내 문구, 켜진 선택이면 대상 줄.
        public string TargetText
        {
            get
            {
                if (_slot.IsEnabled == false)
                    return _text(RunStrings.ActiveNoSlot);
                if (_slot.Target.HasValue == false)
                    return _text(RunStrings.PickTarget);
                return string.Format(_text(RunStrings.TargetLabel), NameOf(_slot.Target.Value));
            }
        }

        //# 돌리기 / 한 번 더 — 한 번이라도 돌렸으면 재회전 라벨. 더 못 돌리면 마지막 라벨 유지(비활성).
        public bool IsRespin => _slot.SpinCount >= 1;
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

        public bool SpinInteractable => _slot.CanSpin;

        //# 버튼 아래 한 줄 — 조각 부족(필요/보유) > 재회전 경고. 해당 없으면 빈 문자열.
        public string SpinHintText
        {
            get
            {
                if (_slot.IsEnabled == false)
                    return string.Empty;
                int cost = _slot.NextSpinCost;
                bool spinnableState = IsSpinnableState();
                if (cost < 0 && IsRespin && spinnableState)
                    return _text(RunStrings.SpinExhausted);
                if (cost >= 0 && spinnableState && _slot.Shards < cost)
                    return string.Format(_text(RunStrings.ShardsNeeded), cost, _slot.Shards);
                if (cost >= 0 && _slot.SpinCount >= 1 && spinnableState)
                    return _text(RunStrings.RespinWarning);
                return string.Empty;
            }
        }

        private bool IsSpinnableState()
            => _slot.State == ESoulSlotState.Targeted || _slot.State == ESoulSlotState.Revealed1 || _slot.State == ESoulSlotState.Revealed2;

        //# 최근 확정 결과(릴이 멈출 자리) — 아직 없으면 null.
        public RunReelEntry RevealedEntry
        {
            get
            {
                if (_slot.RevealedGrade.HasValue == false)
                    return null;
                foreach (RunReelEntry entry in _reel)
                {
                    if (entry.Grade == _slot.RevealedGrade.Value)
                        return entry;
                }
                return null;
            }
        }

        public RunCardSlotData Slot(int index)
        {
            CardData card = _choices[index];
            bool enabled = _slot.IsEnabled;
            bool targetable = _slot.IsTargetable(card.Id);
            bool pickable = _slot.State == ESoulSlotState.Idle || _slot.State == ESoulSlotState.Targeted;
            int grade = _slot.GradeOf(card.Id);
            SoulGradeRow gradeRow = _db.GradeRow(grade);
            string valueText = enabled && targetable ? BuildValueText(card, gradeRow) : string.Empty;
            int contextKey = string.IsNullOrEmpty(valueText) ? 0 : RunStrings.ScaledCardContext(card.Id);
            string context = contextKey > 0 ? _text(contextKey) : string.Empty;
            string description = string.IsNullOrEmpty(context) ? card.Description : context;
            string notice = _noticeOf != null ? _noticeOf(card) : string.Empty;
            return new RunCardSlotData
            {
                Card = card,
                NameText = card.DisplayName,
                DescriptionText = string.IsNullOrEmpty(notice) ? description : description + "\n" + notice,
                GradeText = enabled && gradeRow != null ? _text(gradeRow.nameKey) : string.Empty,
                GradeColorHex = gradeRow != null ? gradeRow.colorHex : "#e9e2d4",
                ValueText = valueText,
                TargetHintText = enabled && targetable == false ? _text(RunStrings.NotTargetable) : string.Empty,
                IsTarget = _slot.Target.HasValue && _slot.Target.Value == card.Id,
                CanTarget = targetable && pickable,
                ShowTargetButton = enabled && (_slot.Target.HasValue == false || _slot.Target.Value != card.Id),   //# 이미 대상이면 TargetMarker 가 대신 표시
                CanAcquire = _slot.State != ESoulSlotState.Spinning && _slot.State != ESoulSlotState.Committed,
            };
        }

        //# 대상 지정 — 이미 같은 카드가 대상이어도 그대로 유지(토글 해제 없음, 대상 변경은 비용 없음).
        public void SelectTarget(int index)
        {
            if (index < 0 || index >= _choices.Count)
                return;
            _slot.TryTarget(_choices[index].Id);
        }

        public void Spin() => _slot.TrySpin();

        //# 릴 연출이 끝났다 — 결과를 공개한다.
        public void CompleteSpin() => _slot.CompleteSpin();

        public void Acquire(int index)
        {
            if (index < 0 || index >= _choices.Count)
                return;
            CardData card = _choices[index];
            if (_slot.TryCommit(card.Id, out int grade))
            {
                _onAcquired?.Invoke(card, grade);
            }
        }

        //# 패널이 닫힐 때 서비스 구독을 끊는다.
        public void Detach()
        {
            _slot.Changed -= RaiseChanged;
        }

        private void RaiseChanged() => Changed?.Invoke();

        private string NameOf(ECardId id)
        {
            foreach (CardData card in _choices)
            {
                if (card.Id == id)
                    return card.DisplayName;
            }
            return id.ToString();
        }

        //# 대표 수치 한 개(첫 Card_GradeScale 행)를 등급 배율로 환산해 사람이 읽는 줄로 만든다. Delta 는 변화율("HP +75%", "쿨다운 -30%"), Linear 는 "지속시간 +0.5초".
        private string BuildValueText(CardData card, SoulGradeRow gradeRow)
        {
            CardParams baseParams = card.BaseParams;
            if (baseParams == null || gradeRow == null)
                return string.Empty;
            foreach (KeyValuePair<string, ECardGradeScaleMode> scale in _db.ScalesOf(card.Id))
            {
                if (baseParams.Values.TryGetValue(scale.Key, out float value) == false)
                    continue;
                float scaled = SoulGradeRules.ScaleParam(scale.Value, value, gradeRow.effectMul);
                return FormatEffect(scale.Key, scale.Value, scaled);
            }
            return string.Empty;
        }

        //# paramKey → 라벨 문구 id. 매핑 없는 키는 일반 "효과 {0}".
        public static int LabelStringOf(string paramKey, ECardGradeScaleMode mode)
        {
            if (paramKey == "durationBonusPerPick")
                return RunStrings.EffectDebuffDuration;
            if (mode == ECardGradeScaleMode.Linear)
                return RunStrings.EffectDuration;
            switch (paramKey)
            {
                case "hpMul": return RunStrings.EffectHp;
                case "cdMul": return RunStrings.EffectCooldown;
                case "periodMul": return RunStrings.EffectPeriod;
                case "rangeMul": return RunStrings.EffectRange;
                case "toxinMul": return RunStrings.EffectToxin;
                case "speedMul": return RunStrings.EffectMoveSpeed;
                case "powerMul": return RunStrings.EffectPower;
                default: return RunStrings.GradeEffect;
            }
        }

        private string FormatEffect(string paramKey, ECardGradeScaleMode mode, float scaled)
        {
            bool isDurationMultiplierBonus = paramKey == "durationBonusPerPick";
            string number = mode == ECardGradeScaleMode.Delta || isDurationMultiplierBonus
                ? string.Format("{0:+0;-0;0}%", (isDurationMultiplierBonus ? scaled : scaled - 1f) * 100f)
                : string.Format("{0:+0.##;-0.##;0}", scaled);
            return string.Format(_text(LabelStringOf(paramKey, mode)), number);
        }
    }
}

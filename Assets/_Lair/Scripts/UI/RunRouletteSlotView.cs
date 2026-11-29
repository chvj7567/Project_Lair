using System;
using ChvjUnityInfra;
using Lair.Data;
using Lair.RunMode;
using UnityEngine;
using UnityEngine.UI;

namespace Lair.UI
{
    //# 카드 줄 안의 룰렛 칸 (run-card-icons §6) — 줄의 선택 버튼 자식이며 클릭을 먼저 받아 획득을 막는다. 표시·입력만 한다.
    //# 어떤 상태에서도 칸을 끄거나 Button.enabled·blocksRaycasts 를 끄지 않는다 — 끄면 클릭이 아래로 내려가 카드가 획득된다.
    public class RunRouletteSlotView : MonoBehaviour
    {
        private const float BlockedAlpha = 0.75f;
        private const float LockedAlpha = 0.4f;
        private static readonly Color BlockedFrameColor = new Color32(0x6B, 0x5A, 0x82, 0xFF);
        private static readonly Color TargetedFrameColor = new Color32(0xFF, 0xF0, 0xA8, 0xFF);
        private static readonly Color IdleFrameColor = new Color32(0xB5, 0x8F, 0x4E, 0xFF);

        [SerializeField] private CHButton _button;
        [SerializeField] private CanvasGroup _group;
        [SerializeField] private GameObject _selectFill;
        [SerializeField] private Image _frame;
        [SerializeField] private GameObject _idleMark;
        [SerializeField] private GameObject _targetMark;
        [SerializeField] private CHText _actionLabel;
        [SerializeField] private CHText _gradeLabel;
        [SerializeField] private GameObject _resultCaption;   //# "룰렛 결과" 고정 글자(프리팹 CHText)
        [SerializeField] private CHText _blockedLabel;

        public void OnClick(Action callback, CompositeDisposable disposable)
        {
            if (_button != null)
            {
                _button.OnClick(callback, disposable);
            }
        }

        public void Show(RunCardViewData data)
        {
            ERunRouletteState state = data.Roulette;
            bool blocked = state == ERunRouletteState.Blocked;
            bool revealed = state == ERunRouletteState.Revealed;
            bool targeted = state == ERunRouletteState.Targeted;
            bool unpicked = state == ERunRouletteState.Idle || state == ERunRouletteState.Locked;
            Color gradeColor = data.TargetColorHex != null && ColorUtility.TryParseHtmlString(data.TargetColorHex, out Color parsed) ? parsed : Color.white;

            SetActive(_selectFill, targeted);
            SetActive(_idleMark, unpicked);
            SetActive(_targetMark, targeted);
            SetActive(_resultCaption, revealed);
            SetLabel(_actionLabel, targeted || unpicked, data.TargetButtonText);
            SetLabel(_gradeLabel, revealed, data.TargetButtonText);
            SetLabel(_blockedLabel, blocked, data.TargetButtonText);
            if (revealed && _gradeLabel != null)
            {
                _gradeLabel.SetColor(gradeColor);
            }
            if (_frame != null)
            {
                _frame.color = blocked ? BlockedFrameColor : revealed ? gradeColor : targeted ? TargetedFrameColor : IdleFrameColor;
            }
            if (_group != null)
            {
                _group.alpha = blocked ? BlockedAlpha : state == ERunRouletteState.Locked ? LockedAlpha : 1f;
            }
            if (_button != null)
            {
                _button.Interactable = data.CanTarget;
            }
        }

        private static void SetActive(GameObject target, bool active)
        {
            if (target != null)
            {
                target.SetActive(active);
            }
        }

        private static void SetLabel(CHText label, bool visible, string text)
        {
            if (label == null)
                return;

            label.gameObject.SetActive(visible);
            if (visible)
            {
                label.SetText(text);
            }
        }
    }
}

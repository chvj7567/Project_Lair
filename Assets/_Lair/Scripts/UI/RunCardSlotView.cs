using System;
using ChvjUnityInfra;
using Lair.RunMode;
using UnityEngine;
using UnityEngine.UI;

namespace Lair.UI
{
    //# Run 카드 선택 패널의 카드 한 장 — 표시 + [룰렛 대상] [획득] 입력만 (Rule 02 §6). 값은 전부 RunCardSlotData 가 확정해 준다.
    public class RunCardSlotView : MonoBehaviour
    {
        [SerializeField] private Image _icon;
        [SerializeField] private CHText _nameText;
        [SerializeField] private CHText _descText;
        [SerializeField] private CHText _gradeText;        //# 이 카드를 획득하면 적용될 등급(슬롯이 켜진 선택에서만)
        [SerializeField] private CHText _valueText;        //# "등급 상급 · 효과 +75%"
        [SerializeField] private CHText _hintText;         //# "등급 영향 없음"
        [SerializeField] private Image _gradeFrame;        //# 등급색 테두리
        [SerializeField] private GameObject _targetMarker; //# 룰렛 대상 표시
        [SerializeField] private CHButton _targetButton;
        [SerializeField] private CHButton _acquireButton;

        //# 풀 재사용 리셋(Rule 03 §4) — 이전 선택의 등급색·대상 표시가 남지 않게 매 Bind 가 덮어쓴다.
        private void OnEnable()
        {
            if (_targetMarker != null)
            {
                _targetMarker.SetActive(false);
            }
        }

        public void Bind(int index, Action<int> onTarget, Action<int> onAcquire, CompositeDisposable disposable)
        {
            if (_targetButton != null)
            {
                _targetButton.OnClick(() => onTarget?.Invoke(index), disposable);
            }
            if (_acquireButton != null)
            {
                _acquireButton.OnClick(() => onAcquire?.Invoke(index), disposable);
            }
        }

        public void Show(RunCardSlotData data)
        {
            if (data == null)
                return;
            if (_icon != null)
            {
                _icon.sprite = data.Card != null ? data.Card.Icon : null;
                _icon.enabled = _icon.sprite != null;
            }
            SetText(_nameText, data.NameText);
            SetText(_descText, data.DescriptionText);
            Color gradeColor = ParseColor(data.GradeColorHex);
            if (_gradeText != null)
            {
                _gradeText.gameObject.SetActive(string.IsNullOrEmpty(data.GradeText) == false);
                _gradeText.SetText(data.GradeText);
                _gradeText.SetColor(gradeColor);
            }
            if (_valueText != null)
            {
                _valueText.gameObject.SetActive(string.IsNullOrEmpty(data.ValueText) == false);
                _valueText.SetText(data.ValueText);
                _valueText.SetColor(gradeColor);
            }
            if (_hintText != null)
            {
                _hintText.gameObject.SetActive(string.IsNullOrEmpty(data.TargetHintText) == false);
                _hintText.SetText(data.TargetHintText);
            }
            if (_gradeFrame != null)
            {
                _gradeFrame.color = gradeColor;
            }
            if (_targetMarker != null)
            {
                _targetMarker.SetActive(data.IsTarget);
            }
            if (_targetButton != null)
            {
                _targetButton.gameObject.SetActive(data.ShowTargetButton);
                _targetButton.Interactable = data.CanTarget;
            }
            if (_acquireButton != null)
            {
                _acquireButton.Interactable = data.CanAcquire;
            }
        }

        private static void SetText(CHText text, string value)
        {
            if (text != null)
            {
                text.SetText(value);
            }
        }

        private static Color ParseColor(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out Color color) ? color : Color.white;
        }
    }
}

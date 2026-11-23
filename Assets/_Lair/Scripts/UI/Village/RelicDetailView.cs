using System;
using ChvjUnityInfra;
using Lair.Data;
using Lair.Village;
using UnityEngine;
using UnityEngine.UI;

namespace Lair.UI
{
    //# 유물 도감 상세 패널 — 내부 위젯을 private 소유하고 의도 API(Show/Hide)만 노출 (Rule 02 §6.1).
    public class RelicDetailView : MonoBehaviour
    {
        private static readonly Color SilhouetteColor = new Color(0.15f, 0.15f, 0.15f, 1f);
        //# 주 버튼 글자색 — 활성은 프리팹 기본 남색, 비활성은 OffFace 위에서 묻히지 않는 밝은 회색(#9aa5bd).
        private static readonly Color PrimaryOnColor = new Color(0.0627f, 0.0784f, 0.1137f, 1f);
        private static readonly Color PrimaryOffColor = new Color32(0x9A, 0xA5, 0xBD, 0xFF);

        [SerializeField] private GameObject _content;         //# 선택이 있을 때만 켜지는 루트
        [SerializeField] private Image _icon;
        [SerializeField] private CHText _nameText;
        [SerializeField] private Image _rarityChip;
        [SerializeField] private CHText _rarityText;
        [SerializeField] private CHText _categoryText;
        [SerializeField] private CHText _stackText;
        [SerializeField] private CHText _currentLabel;
        [SerializeField] private CHText _currentEffectText;
        [SerializeField] private CHText _maxLabel;
        [SerializeField] private CHText _dropHeroText;
        [SerializeField] private CHText _lockedText;
        //# 주 버튼(제작/장착/장착 해제) — 비활성이면 OffFace 를 켠다. 입력은 OnPrimaryClick 으로 팝업에 위임.
        [SerializeField] private CHButton _primaryButton;
        [SerializeField] private CHText _primaryLabel;
        [SerializeField] private GameObject _primaryOffFace;
        [SerializeField] private CHText _hintText;       //# 비활성 사유 — 빈 문자열이면 오브젝트를 끈다

        private Action _onPrimaryClick;
        private bool _primaryWired;

        //# 주 버튼 입력 핸들러 — CHButton.OnClick 은 누적이라 1회만 등록하고 현재 핸들러로 위임한다.
        public void OnPrimaryClick(Action handler)
        {
            _onPrimaryClick = handler;
            if (_primaryWired || _primaryButton == null)
                return;
            _primaryWired = true;
            _primaryButton.OnClick(() => _onPrimaryClick?.Invoke());
        }

        public void Hide()
        {
            if (_content != null)
            {
                _content.SetActive(false);
            }
        }

        public void Show(RelicDetailData data)
        {
            if (data == null)
            {
                Hide();
                return;
            }
            if (_content != null)
            {
                _content.SetActive(true);
            }

            if (_icon != null)
            {
                _icon.sprite = data.Icon;
                _icon.enabled = data.Icon != null;
                _icon.color = data.IsOwned ? Color.white : SilhouetteColor;
            }
            SetText(_nameText, data.NameText);
            if (_nameText != null)
            {
                _nameText.SetColor(data.RarityColor);
            }
            if (_rarityChip != null)
            {
                _rarityChip.color = data.RarityColor;
            }
            SetText(_rarityText, data.RarityText);
            if (_rarityText != null)
            {
                _rarityText.SetColor(data.RarityColor);
            }
            SetText(_categoryText, data.CategoryText);
            SetText(_dropHeroText, data.DropHeroText);

            //# 슬라이스 C 전 임시 매핑 — 구 위젯을 개편 값으로 채운다: 중첩 글자=중복 시 조각, 최대 중첩 라벨=장착 중 표시, 다음 중첩 블록=숨김.
            //# 미보유도 이름·효과는 공개(U-2)하고, 안내 문구 위젯에는 제작 비용을 덧붙인다.
            SetActive(_stackText, true);
            SetText(_stackText, data.ShardGainText);
            SetActive(_currentLabel, true);
            SetText(_currentLabel, data.EffectLabelText);
            SetActive(_currentEffectText, true);
            SetText(_currentEffectText, data.EffectText);
            SetActive(_lockedText, data.IsOwned == false);
            if (data.IsOwned == false)
            {
                SetText(_lockedText, $"{data.LockedText}\n{data.CraftCostText}");
            }
            SetActive(_maxLabel, data.IsEquipped);
            SetText(_maxLabel, data.EquippedText);

            bool hasPrimary = data.PrimaryAction != ERelicPrimaryAction.None;
            if (_primaryButton != null)
            {
                _primaryButton.gameObject.SetActive(hasPrimary);
            }
            SetText(_primaryLabel, data.PrimaryLabelText);
            if (_primaryLabel != null)
            {
                _primaryLabel.SetColor(data.PrimaryInteractable ? PrimaryOnColor : PrimaryOffColor);
            }
            if (_primaryOffFace != null)
            {
                _primaryOffFace.SetActive(hasPrimary && data.PrimaryInteractable == false);
            }
            if (_hintText != null)
            {
                bool hasHint = string.IsNullOrEmpty(data.HintText) == false;
                _hintText.gameObject.SetActive(hasHint);
                SetText(_hintText, data.HintText);
            }
        }

        private static void SetText(CHText label, string text)
        {
            if (label != null)
            {
                label.SetText(text);
            }
        }

        private static void SetActive(CHText label, bool active)
        {
            if (label != null)
            {
                label.gameObject.SetActive(active);
            }
        }
    }
}

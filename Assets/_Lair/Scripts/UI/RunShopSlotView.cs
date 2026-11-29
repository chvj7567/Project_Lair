using System;
using ChvjUnityInfra;
using Lair.RunMode;
using UnityEngine;
using UnityEngine.UI;

namespace Lair.UI
{
    //# 런 상점 상품 칸 1개 — 일반 4칸과 유물 칸이 같은 컴포넌트를 쓴다(미사용 위젯은 프리팹에서 비워 둔다). 표시·입력만 한다(Rule 02 §6).
    public class RunShopSlotView : MonoBehaviour
    {
        [SerializeField] private CHText _nameText;
        [SerializeField] private CHText _descText;
        [SerializeField] private CHText _tagText;          //# 강화 카드 대상 / 유물 상인 표지 — 빈 문자열이면 숨김
        [SerializeField] private CHText _shortageText;     //# "엽전 N 부족" — 부족일 때만
        [SerializeField] private Image _icon;              //# 티어 칸 대상 몬스터 — 스프라이트가 없으면 숨김
        [SerializeField] private GameObject _tierBlock;    //# 티어 칸에서만 켜는 묶음(단계 칩 + 강타 문구)
        [SerializeField] private Image[] _tierStepChips = new Image[3];   //# T1~T3
        [SerializeField] private CHText _strikeText;
        [SerializeField] private GameObject _selectedFrame;   //# 둥지 선택 대기 중인 칸 강조
        [SerializeField] private GameObject _soldMask;        //# 구매함 어둡게
        [SerializeField] private CHButton _buyButton;
        [SerializeField] private Color _stepDoneColor = new Color(0.65f, 0.55f, 0.3f, 1f);
        [SerializeField] private Color _stepNextColor = new Color(0.953f, 0.753f, 0.545f, 1f);
        [SerializeField] private Color _stepFutureColor = new Color(0.3f, 0.26f, 0.36f, 1f);

        public void Configure(Action onBuy, CompositeDisposable disposable)
        {
            if (_buyButton != null)
            {
                _buyButton.OnClick(onBuy, disposable);
            }
        }

        public void Show(RunShopSlotViewData data, Sprite icon)
        {
            Set(_nameText, data.NameText);
            Set(_descText, data.DescText);
            ShowOptional(_tagText, data.TagText);
            ShowOptional(_shortageText, data.ShortageText);
            if (_icon != null)
            {
                _icon.sprite = icon;
                _icon.gameObject.SetActive(icon != null);
            }
            if (_tierBlock != null)
            {
                _tierBlock.SetActive(data.IsTier);
            }
            if (data.IsTier)
            {
                ShowTierSteps(data);
                Set(_strikeText, data.StrikeText);
            }
            if (_selectedFrame != null)
            {
                _selectedFrame.SetActive(data.IsSelected);
            }
            if (_soldMask != null)
            {
                _soldMask.SetActive(data.State == ERunShopSlotState.Sold);
            }
            if (_buyButton != null)
            {
                _buyButton.SetText(data.PriceText);
                _buyButton.Interactable = data.State == ERunShopSlotState.Buyable;
            }
        }

        private void ShowTierSteps(RunShopSlotViewData data)
        {
            for (int i = 0; i < _tierStepChips.Length; ++i)
            {
                if (_tierStepChips[i] == null || data.TierSteps == null || i >= data.TierSteps.Count)
                    continue;
                ERunTierStepState state = data.TierSteps[i];
                _tierStepChips[i].color = state == ERunTierStepState.Done ? _stepDoneColor : state == ERunTierStepState.Next ? _stepNextColor : _stepFutureColor;
            }
        }

        private static void Set(CHText label, string text)
        {
            if (label != null)
            {
                label.SetText(text);
            }
        }

        private static void ShowOptional(CHText label, string text)
        {
            if (label == null)
                return;
            bool has = string.IsNullOrEmpty(text) == false;
            label.gameObject.SetActive(has);
            if (has)
            {
                label.SetText(text);
            }
        }
    }
}

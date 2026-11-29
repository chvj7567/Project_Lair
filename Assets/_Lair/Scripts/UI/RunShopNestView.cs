using System;
using ChvjUnityInfra;
using Lair.RunMode;
using UnityEngine;
using UnityEngine.UI;

namespace Lair.UI
{
    //# 런 상점 둥지 1곳 — 선택한 증원·가속 상품을 쓸 둥지를 고른다. 표시·입력만 한다(Rule 02 §6).
    public class RunShopNestView : MonoBehaviour
    {
        [SerializeField] private CHText _noText;
        [SerializeField] private CHText _raceText;
        [SerializeField] private CHText _extraText;     //# "증원 +1 · 가속 2" — 빈 문자열이면 숨김
        [SerializeField] private Image _icon;           //# 둥지 몬스터 — 스프라이트가 없으면 숨김
        [SerializeField] private GameObject _pickFrame; //# 선택 가능 강조
        [SerializeField] private CHButton _button;

        public void Configure(Action onClick, CompositeDisposable disposable)
        {
            if (_button != null)
            {
                _button.OnClick(onClick, disposable);
            }
        }

        public void Show(RunShopNestViewData data, Sprite icon)
        {
            if (_noText != null)
            {
                _noText.SetText(data.NoText);
            }
            if (_raceText != null)
            {
                _raceText.SetText(data.RaceText);
            }
            if (_extraText != null)
            {
                bool has = string.IsNullOrEmpty(data.ExtraText) == false;
                _extraText.gameObject.SetActive(has);
                if (has)
                {
                    _extraText.SetText(data.ExtraText);
                }
            }
            if (_icon != null)
            {
                _icon.sprite = icon;
                _icon.gameObject.SetActive(icon != null);
            }
            if (_pickFrame != null)
            {
                _pickFrame.SetActive(data.Selectable);
            }
            if (_button != null)
            {
                _button.Interactable = data.Selectable;
            }
        }
    }
}

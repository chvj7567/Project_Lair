using System;
using ChvjUnityInfra;
using Lair.RunMode;
using UnityEngine;
using UnityEngine.UI;

namespace Lair.UI
{
    //# 런 상점 둥지 1곳 — 선택한 영입·증원·가속 상품을 쓸 둥지를 고른다. 표시·입력만 한다(Rule 02 §6). 번호는 쓰지 않는다(위치는 칸의 배치가 정한다).
    public class RunShopNestView : MonoBehaviour
    {
        [SerializeField] private CHText _raceText;
        [SerializeField] private CHText _extraText;     //# "증원 +1 · 가속 2" / "바꾸면 4종" / "이미 도깨비불" — 빈 문자열이면 숨김
        [SerializeField] private Image _icon;           //# 둥지 몬스터 — 스프라이트가 없으면 숨김
        [SerializeField] private GameObject _pickFrame; //# 선택 가능 강조
        [SerializeField] private CanvasGroup _dimGroup; //# 영입 중 이미 그 몬스터인 둥지 — 알파 0.45
        [SerializeField] private CHButton _button;
        [SerializeField] private float _dimAlpha = 0.45f;
        [SerializeField] private Color _plainColor = new Color(0.773f, 0.690f, 0.804f, 1f);   //# #C5B0CD
        [SerializeField] private Color _gainColor = new Color(0.498f, 0.714f, 0.949f, 1f);    //# #7FB6F2
        [SerializeField] private Color _loseColor = new Color(0.929f, 0.620f, 0.620f, 1f);    //# #ED9E9E

        public void Configure(Action onClick, CompositeDisposable disposable)
        {
            if (_button != null)
            {
                _button.OnClick(onClick, disposable);
            }
        }

        public void Show(RunShopNestViewData data, Sprite icon)
        {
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
                    _extraText.SetColor(ColorOf(data.Change));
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
            if (_dimGroup != null)
            {
                _dimGroup.alpha = data.Dimmed ? _dimAlpha : 1f;
            }
            if (_button != null)
            {
                _button.Interactable = data.Selectable;
            }
        }

        private Color ColorOf(ERunNestChange change)
        {
            switch (change)
            {
                case ERunNestChange.Increase:
                    return _gainColor;
                case ERunNestChange.Decrease:
                    return _loseColor;
                default:
                    return _plainColor;
            }
        }
    }
}

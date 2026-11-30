using System;
using ChvjUnityInfra;
using Lair.Village;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Lair.UI
{
    //# 런 시작 전장 미리보기의 둥지 1곳 (run-2b-ui-and-art §3.2) — 고리·몬스터·다음 자리 점선 고리. 표시·입력만 한다(Rule 02 §6). 매 Show 가 전체 상태를 덮어쓴다.
    //# 번호는 쓰지 않는다. 고른 몬스터를 누르면 해제하고, 호버하면 "{몬스터} 해제" 제목을 보인다.
    public class RunNestTile : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private const float GhostAlpha = 0.45f;
        private const float BlinkPeriod = 1.1f;

        [SerializeField] private Image _ring;           //# 종족 색(고름·미리보기) / 중립색(빈 자리) 고리
        [SerializeField] private Image _nextRing;       //# 금색 점선 고리 — 다음 자리일 때만 켜서 깜빡인다
        [SerializeField] private Image _icon;           //# 몬스터 — Filled 불투명, Ghost 알파 0.45, Empty 숨김
        [SerializeField] private GameObject _crystal;   //# 빈 자리 크리스털 — Empty 일 때만
        [SerializeField] private CHButton _button;      //# 몬스터 해제 — Filled 일 때만 누를 수 있다
        [SerializeField] private CHText _hoverText;     //# "{몬스터} 해제" — 호버 중 Filled 일 때만

        private bool _hovering;
        private string _hoverTitle = string.Empty;

        public void Configure(Action onClick, CompositeDisposable disposable)
        {
            if (_button != null)
            {
                _button.OnClick(onClick, disposable);
            }
        }

        public void Show(RunNestData data, Sprite icon)
        {
            if (data == null)
                return;
            if (_ring != null)
            {
                _ring.color = data.RingColor;
            }
            if (_nextRing != null)
            {
                _nextRing.enabled = data.IsNext;
            }
            if (_icon != null)
            {
                _icon.sprite = icon;
                _icon.enabled = data.IsEmpty == false && icon != null;
                Color color = _icon.color;
                color.a = data.Fill == ERunNestFill.Ghost ? GhostAlpha : 1f;
                _icon.color = color;
            }
            if (_crystal != null)
            {
                _crystal.SetActive(data.IsEmpty);
            }
            if (_button != null)
            {
                _button.Interactable = data.Fill == ERunNestFill.Filled;
            }
            _hoverTitle = data.HoverText;
            RefreshHover();
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            _hovering = true;
            RefreshHover();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _hovering = false;
            RefreshHover();
        }

        //# 다음 자리 점선 고리 깜빡임(1.1초 주기).
        private void Update()
        {
            if (_nextRing == null || _nextRing.enabled == false)
                return;
            Color color = _nextRing.color;
            color.a = Mathf.Lerp(0.35f, 1f, (Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f / BlinkPeriod) + 1f) * 0.5f);
            _nextRing.color = color;
        }

        private void RefreshHover()
        {
            if (_hoverText == null)
                return;
            bool show = _hovering && string.IsNullOrEmpty(_hoverTitle) == false;
            _hoverText.gameObject.SetActive(show);
            if (show)
            {
                _hoverText.SetText(_hoverTitle);
            }
        }

        private void OnDisable()
        {
            _hovering = false;
        }
    }
}

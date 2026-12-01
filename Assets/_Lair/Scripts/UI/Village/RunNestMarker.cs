using System;
using ChvjUnityInfra;
using Lair.Village;
using UnityEngine;
using UnityEngine.UI;

namespace Lair.UI
{
    //# 런 시작 전장 미리보기의 둥지 마커 1곳 (run-2b-ui-and-art §3.2) — 받침대·고리·크리스털·몬스터·다음 자리 점선 고리. 모양 표시와 클릭 수신만 한다(Rule 02 §6).
    //# 스프라이트(Altar2D_*)는 프리팹이 정하고, 코드는 색·표시 여부·몬스터 아이콘만 바꾼다.
    public class RunNestMarker : MonoBehaviour
    {
        private const float BlinkPeriod = 1.1f;

        [SerializeField] private Image _base;           //# 둥지 받침대 (Altar2D_Base)
        [SerializeField] private Image _ring;           //# 고리 (Altar2D_Ring) — 종족 색 / 중립색
        [SerializeField] private GameObject _crystal;   //# 빈 자리 크리스털 (Altar2D_Crystal) — Empty·Next 일 때만
        [SerializeField] private Image _monster;        //# 몬스터 아이콘 — Preview 는 알파 _previewAlpha, Empty·Next 는 숨김
        [SerializeField] private Image _nextRing;       //# 금색 점선 고리 — Next·Preview 일 때 깜빡인다
        [SerializeField] private CHButton _button;      //# 고른 몬스터 해제 — Filled 일 때만 누를 수 있다
        [SerializeField] private float _previewAlpha = 0.45f;
        [SerializeField] private float _emptyBaseAlpha = 0.85f;
        [SerializeField] private float _filledBaseAlpha = 0.5f;

        public void Configure(Action onClick, CompositeDisposable disposable)
        {
            if (_button != null)
            {
                _button.OnClick(onClick, disposable);
            }
        }

        //# icon 은 Preview·Filled 일 때만 쓴다(null 이면 몬스터를 숨긴다).
        public void Show(RunNestMarkerData data, Sprite icon)
        {
            if (data == null)
                return;
            bool hasMonster = data.State == ERunNestMarkerState.Filled || data.State == ERunNestMarkerState.Preview;
            if (_ring != null)
            {
                _ring.color = data.RingColor;
            }
            if (_base != null)
            {
                Color color = _base.color;
                color.a = hasMonster ? _filledBaseAlpha : _emptyBaseAlpha;
                _base.color = color;
            }
            if (_crystal != null)
            {
                _crystal.SetActive(hasMonster == false);
            }
            if (_monster != null)
            {
                _monster.sprite = hasMonster ? icon : null;
                _monster.enabled = hasMonster && icon != null;
                Color color = _monster.color;
                color.a = data.State == ERunNestMarkerState.Preview ? _previewAlpha : 1f;
                _monster.color = color;
            }
            if (_nextRing != null)
            {
                _nextRing.enabled = data.State == ERunNestMarkerState.Next || data.State == ERunNestMarkerState.Preview;
            }
            if (_button != null)
            {
                _button.Interactable = data.State == ERunNestMarkerState.Filled;
            }
        }

        //# 다음 자리 점선 고리 깜빡임(1.1초 주기, 알파만).
        private void Update()
        {
            if (_nextRing == null || _nextRing.enabled == false)
                return;
            Color color = _nextRing.color;
            color.a = Mathf.Lerp(0.35f, 1f, (Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f / BlinkPeriod) + 1f) * 0.5f);
            _nextRing.color = color;
        }
    }
}

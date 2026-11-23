using System;
using ChvjUnityInfra;
using Lair.Village;
using UnityEngine;
using UnityEngine.UI;

namespace Lair.UI
{
    //# 유물 도감 하단 장착 칸 한 개 — 표시·입력만 (Rule 02 §6.1). 고정 4칸이라 풀링하지 않는다.
    public class RelicEquipSlotView : MonoBehaviour
    {
        [SerializeField] private CHButton _button;
        [SerializeField] private Image _frame;          //# 등급 색 틴트
        [SerializeField] private Image _icon;           //# 빈 칸이면 enabled=false
        [SerializeField] private GameObject _highlight; //# 선택된 유물이 이 칸에 장착돼 있음

        private Action _onTap;
        private bool _wired;

        //# 탭 핸들러 — CHButton.OnClick 은 누적이라 1회만 등록하고 현재 핸들러로 위임한다.
        public void OnTap(Action handler)
        {
            _onTap = handler;
            if (_wired || _button == null)
                return;
            _wired = true;
            _button.OnClick(() => _onTap?.Invoke());
        }

        public void Bind(RelicSlotData data)
        {
            if (data == null)
                return;
            if (_frame != null)
            {
                _frame.color = data.RarityColor;
            }
            if (_icon != null)
            {
                _icon.sprite = data.Icon;
                _icon.enabled = data.IsEmpty == false && data.Icon != null;
            }
            if (_highlight != null)
            {
                _highlight.SetActive(data.IsHighlighted);
            }
        }
    }
}

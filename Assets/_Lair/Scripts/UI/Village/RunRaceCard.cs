using System;
using ChvjUnityInfra;
using Lair.Data;
using Lair.Village;
using UnityEngine;
using UnityEngine.UI;

namespace Lair.UI
{
    //# 런 시작 종족 카드 한 장 — 풋내기 아이콘·몬스터 이름·종족 이름·설명·선택 표시 + 클릭 수신만 (Rule 02 §6). 풀링 셀이라 클릭 리스너는 1회만 등록한다.
    public class RunRaceCard : MonoBehaviour
    {
        [SerializeField] private CHButton _button;
        [SerializeField] private Image _icon;
        [SerializeField] private CHText _monsterNameText;   //# "도깨비불"
        [SerializeField] private CHText _raceNameText;      //# "이그니스"(작은 글씨)
        [SerializeField] private CHText _descText;
        [SerializeField] private CHText _selectedText;      //# "선택됨"
        [SerializeField] private Image _selectedBorder;     //# 순서 색 테두리 — 선택일 때만 표시
        [SerializeField] private Image _orderBadge;         //# 순서 번호 배지 배경(순서 색) — 선택일 때만 표시
        [SerializeField] private CHText _orderBadgeText;    //# "1"·"2"·"3"

        private Action _onClick;

        //# 풀 재사용 — 매 Bind 가 핸들러·표시 전부를 덮어써 이전 상태가 남지 않는다.
        public void InitPooledClick()
        {
            _button?.OnClick(() => _onClick?.Invoke());
        }

        public void Bind(RunRaceCardData data, Sprite icon, Color orderColor, Action onClick)
        {
            if (data == null)
                return;
            _onClick = onClick;
            if (_icon != null)
            {
                _icon.sprite = icon;
                _icon.enabled = icon != null;
            }
            if (_monsterNameText != null)
            {
                _monsterNameText.SetText(data.MonsterName);
                _monsterNameText.SetColor(SpeciesVisual.SpeciesGlowColor(data.Monster));
            }
            if (_raceNameText != null)
            {
                _raceNameText.SetText(data.RaceName);
            }
            if (_descText != null)
            {
                _descText.SetText(data.DescText);
            }
            if (_selectedText != null)
            {
                _selectedText.gameObject.SetActive(data.Selected);
                _selectedText.SetText(data.SelectedText);
                _selectedText.SetColor(orderColor);
            }
            if (_selectedBorder != null)
            {
                _selectedBorder.enabled = data.Selected;
                _selectedBorder.color = orderColor;
            }
            if (_orderBadge != null)
            {
                _orderBadge.gameObject.SetActive(data.Selected);
                _orderBadge.color = orderColor;
            }
            if (_orderBadgeText != null)
            {
                _orderBadgeText.SetText(data.OrderBadgeText);
            }
        }
    }
}

using System;
using ChvjUnityInfra;
using Lair.Data;
using Lair.Village;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Lair.UI
{
    //# 런 시작 종족 카드 한 장 — 풋내기 아이콘·몬스터 이름·종족 이름·설명·선택 표시·위치 태그 + 클릭·호버 수신만 (Rule 02 §6).
    //# 고정 6장 — Configure 로 클릭·호버 핸들러를 건다(closeDisposable 로 해제).
    public class RunRaceCard : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField] private CHButton _button;
        [SerializeField] private Image _icon;
        [SerializeField] private CHText _monsterNameText;   //# "도깨비불"
        [SerializeField] private CHText _raceNameText;      //# "이그니스"(작은 글씨)
        [SerializeField] private CHText _descText;
        [SerializeField] private CHText _selectedText;      //# "선택됨"
        [SerializeField] private Image _selectedBorder;     //# 선택 틀 — 선택일 때만 표시
        [SerializeField] private GameObject _positionTagRoot;   //# 오른쪽 위 위치 태그 — 선택일 때만 표시
        [SerializeField] private Image _positionTagBg;          //# 태그 배경 = 종족 색
        [SerializeField] private CHText _positionTagText;       //# "위쪽/양옆/아래쪽"
        [SerializeField] private Image _speciesBand;            //# 하단 종족 색 띠

        private Action<bool> _onHover;

        //# 고정 카드 — 클릭·호버 핸들러를 한 번 건다(재사용 팝업은 매 InitUI 의 closeDisposable 로 해제된다).
        public void Configure(Action onClick, Action<bool> onHover, CompositeDisposable disposable)
        {
            _onHover = onHover;
            if (_button != null)
            {
                _button.OnClick(onClick, disposable);
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            _onHover?.Invoke(true);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _onHover?.Invoke(false);
        }

        public void Show(RunRaceCardData data, Sprite icon, Color selectedColor)
        {
            if (data == null)
                return;
            Color speciesColor = SpeciesVisual.SpeciesGlowColor(data.Monster);
            if (_icon != null)
            {
                _icon.sprite = icon;
                _icon.enabled = icon != null;
            }
            if (_monsterNameText != null)
            {
                _monsterNameText.SetText(data.MonsterName);
                _monsterNameText.SetColor(speciesColor);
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
                _selectedText.SetColor(selectedColor);
            }
            if (_selectedBorder != null)
            {
                _selectedBorder.enabled = data.Selected;
                _selectedBorder.color = selectedColor;
            }
            if (_positionTagRoot != null)
            {
                _positionTagRoot.SetActive(data.Selected);
            }
            if (_positionTagBg != null)
            {
                _positionTagBg.color = speciesColor;
            }
            if (_positionTagText != null)
            {
                _positionTagText.SetText(data.PositionText);
            }
            if (_speciesBand != null)
            {
                _speciesBand.color = speciesColor;
            }
        }
    }
}

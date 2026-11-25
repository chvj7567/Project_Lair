using ChvjUnityInfra;
using Lair.Data;
using Lair.Village;
using UnityEngine;
using UnityEngine.UI;

namespace Lair.UI
{
    //# 런 시작 팝업 둥지 미리보기 칸 1개 — 번호 + 배정 몬스터 아이콘/이름, 미배정은 "빈 둥지". 표시만 한다(Rule 02 §6). 매 Show 가 전체 상태를 덮어쓴다.
    public class RunNestTile : MonoBehaviour
    {
        [SerializeField] private CHText _numberText;   //# "3"
        [SerializeField] private Image _icon;
        [SerializeField] private CHText _nameText;
        [SerializeField] private Image _orderBorder;   //# 순서 색 테두리 — 배정된 둥지만 표시
        [SerializeField] private CHText _orderText;    //# "N번째 선택"

        public void Show(RunNestData data, Sprite icon, Color orderColor)
        {
            if (data == null)
                return;
            if (_numberText != null)
            {
                _numberText.SetText(data.Number.ToString());
            }
            if (_icon != null)
            {
                _icon.sprite = data.IsEmpty ? null : icon;
                _icon.enabled = data.IsEmpty == false && icon != null;
            }
            if (_nameText != null)
            {
                _nameText.SetText(data.NameText);
                _nameText.SetColor(data.IsEmpty ? new Color(0.6f, 0.6f, 0.6f, 1f) : SpeciesVisual.SpeciesGlowColor(data.Monster));
            }
            if (_orderBorder != null)
            {
                _orderBorder.enabled = data.IsEmpty == false;
                _orderBorder.color = orderColor;
            }
            if (_orderText != null)
            {
                _orderText.gameObject.SetActive(data.IsEmpty == false);
                _orderText.SetText(data.OrderText);
                _orderText.SetColor(orderColor);
            }
        }
    }
}

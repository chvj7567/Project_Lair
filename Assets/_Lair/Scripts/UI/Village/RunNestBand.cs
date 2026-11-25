using ChvjUnityInfra;
using Lair.Village;
using UnityEngine;
using UnityEngine.UI;

namespace Lair.UI
{
    //# 런 시작 미리보기의 줄 띠 1개(위/가운데/아래 줄 뒤) — 순서 색 얕은 띠 + "N번째 · 위쪽 둥지" 라벨. 표시만 한다(Rule 02 §6).
    public class RunNestBand : MonoBehaviour
    {
        [SerializeField] private Image _fill;
        [SerializeField] private CHText _labelText;

        //# 매 Show 가 전체 상태를 덮어쓴다 — 아직 안 고른 순서의 띠는 통째로 숨긴다.
        public void Show(RunNestBandData data, Color orderColor)
        {
            if (data == null)
                return;
            gameObject.SetActive(data.Visible);
            if (data.Visible == false)
                return;
            if (_fill != null)
            {
                _fill.color = new Color(orderColor.r, orderColor.g, orderColor.b, _fill.color.a);
            }
            if (_labelText != null)
            {
                _labelText.SetText(data.LabelText);
                _labelText.SetColor(orderColor);
            }
        }
    }
}

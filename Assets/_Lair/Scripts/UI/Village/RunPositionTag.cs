using ChvjUnityInfra;
using Lair.Village;
using UnityEngine;

namespace Lair.UI
{
    //# 전장 미리보기의 위치 그룹 태그 1개 ("위쪽 · 도깨비불" / "다음 자리 · 양옆" / "아래쪽") — 표시만 한다(Rule 02 §6).
    public class RunPositionTag : MonoBehaviour
    {
        [SerializeField] private CHText _text;          //# TMP 리치 텍스트(몬스터 이름 종족 색)
        [SerializeField] private GameObject _nextFrame; //# 다음 자리일 때만 켜는 금색 테두리

        public void Show(RunPositionTagData data)
        {
            if (data == null)
                return;
            _text.SetText(data.Text);
            if (_nextFrame != null)
            {
                _nextFrame.SetActive(data.IsNext);
            }
        }
    }
}

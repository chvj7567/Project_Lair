using UnityEngine;
using UnityEngine.UI;

namespace Lair.UI
{
    //# 런 카드 줄의 합성 아이콘 (run-card-icons §4) — 바탕색·분류색 테두리·그림·얼굴 칩, 채움은 기호만. 표시만 한다.
    //# 같은 줄에 다시 바인딩하므로 두 진입점 모두 모든 층의 켜짐을 다시 정한다.
    public class RunCardIconView : MonoBehaviour
    {
        [SerializeField] private Image _tileFill;
        [SerializeField] private Image _tileSplit;   //# 조합의 둘째 색 대각 절반
        [SerializeField] private Image _tileFrame;
        [SerializeField] private Image _art;
        [SerializeField] private Image _symbol;
        [SerializeField] private GameObject _face0Root;
        [SerializeField] private Image _face0Image;
        [SerializeField] private GameObject _face1Root;
        [SerializeField] private Image _face1Image;

        public void ShowCard(Sprite art, Color category, Color bg, Color? bg2, Sprite face, Sprite face2)
        {
            Paint(_tileFill, true, bg);
            Paint(_tileSplit, bg2.HasValue, bg2.GetValueOrDefault());
            Paint(_tileFrame, true, category);
            SetSprite(_art, art);
            SetSprite(_symbol, null);
            SetFace(_face0Root, _face0Image, face);
            SetFace(_face1Root, _face1Image, face2);
        }

        public void ShowSymbol(Sprite symbol)
        {
            Paint(_tileFill, false, Color.white);
            Paint(_tileSplit, false, Color.white);
            Paint(_tileFrame, false, Color.white);
            SetSprite(_art, null);
            SetSprite(_symbol, symbol);
            SetFace(_face0Root, _face0Image, null);
            SetFace(_face1Root, _face1Image, null);
        }

        private static void Paint(Image image, bool visible, Color color)
        {
            if (image == null)
                return;

            image.gameObject.SetActive(visible);
            image.color = color;
        }

        //# 스프라이트가 없으면 끈다(흰 사각형 방지).
        private static void SetSprite(Image image, Sprite sprite)
        {
            if (image == null)
                return;

            image.gameObject.SetActive(sprite != null);
            image.sprite = sprite;
        }

        private static void SetFace(GameObject root, Image image, Sprite sprite)
        {
            if (root != null)
            {
                root.SetActive(sprite != null);
            }
            if (image != null)
            {
                image.sprite = sprite;
            }
        }
    }
}

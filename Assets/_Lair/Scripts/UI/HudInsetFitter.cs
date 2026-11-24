using System.Collections.Generic;
using UnityEngine;

namespace Lair.UI
{
    //# Run 패널이 오른쪽을 덮을 때 HUD 루트(좁아진 폭)의 중앙 앵커 자식을 폭 안으로 맞춘다 — 위치·스케일만 바꾸고 복구 가능.
    //# 상단 중앙 그룹(종료·타이머·보스 HP·액티브)은 한 덩어리로 축소+이동, 하단 중앙 위젯(스포너 6칸)은 중앙 유지 축소.
    public sealed class HudInsetFitter
    {
        private const float Margin = 12f;

        private struct Saved
        {
            public RectTransform Rect;
            public Vector2 Position;
            public Vector3 Scale;
        }

        private readonly List<Saved> _saved = new List<Saved>();

        //# 가로 [minX, maxX](중앙 기준) 범위를 폭 insetWidth 안에 넣는 스케일과 중앙 기준 이동량. 이미 들어가면 스케일 1.
        public static void ComputeTopFit(float minX, float maxX, float insetWidth, out float scale, out float shift)
        {
            float span = maxX - minX;
            float avail = insetWidth - Margin * 2f;
            scale = span > avail && span > 0f ? avail / span : 1f;
            float left = minX * scale;
            float right = maxX * scale;
            float half = insetWidth * 0.5f;
            shift = 0f;
            if (left < -half + Margin)
            {
                shift = -half + Margin - left;
            }
            else if (right > half - Margin)
            {
                shift = half - Margin - right;
            }
        }

        //# 하단 등 중앙 앵커 위젯 한 개의 축소 배율 — 폭 안에 이미 들어가면 1.
        public static float ComputeCenterScale(float width, float insetWidth)
        {
            float avail = insetWidth - Margin * 2f;
            return width > avail && width > 0f ? avail / width : 1f;
        }

        public void Apply(RectTransform root, float insetWidth)
        {
            Restore();
            if (root == null || insetWidth <= 0f)
                return;

            List<RectTransform> top = new List<RectTransform>();
            float minX = float.MaxValue;
            float maxX = float.MinValue;
            for (int i = 0; i < root.childCount; ++i)
            {
                RectTransform child = root.GetChild(i) as RectTransform;
                if (child == null || child.gameObject.activeSelf == false)
                    continue;
                if (Mathf.Approximately(child.anchorMin.x, 0.5f) == false || Mathf.Approximately(child.anchorMax.x, 0.5f) == false)
                    continue;
                if (Mathf.Approximately(child.anchorMin.y, child.anchorMax.y) == false)
                    continue;
                if (child.anchorMin.y >= 0.99f)
                {
                    top.Add(child);
                    float left = child.anchoredPosition.x - child.pivot.x * child.rect.width;
                    minX = Mathf.Min(minX, left);
                    maxX = Mathf.Max(maxX, left + child.rect.width);
                }
                else
                {
                    ScaleAboutPivot(child, ComputeCenterScale(child.rect.width, insetWidth), 0f);
                }
            }

            if (top.Count == 0)
                return;
            ComputeTopFit(minX, maxX, insetWidth, out float scale, out float shift);
            foreach (RectTransform child in top)
            {
                ScaleAboutPivot(child, scale, shift);
            }
        }

        //# 피벗 기준 스케일 + 위치를 (pos × scale + shift) 로 — 그룹 전체가 중앙 기준으로 같은 비율 축소·이동한다.
        private void ScaleAboutPivot(RectTransform rect, float scale, float shift)
        {
            if (Mathf.Approximately(scale, 1f) && Mathf.Approximately(shift, 0f))
                return;
            _saved.Add(new Saved { Rect = rect, Position = rect.anchoredPosition, Scale = rect.localScale });
            Vector2 pos = rect.anchoredPosition;
            rect.anchoredPosition = new Vector2(pos.x * scale + shift, pos.y);
            rect.localScale = rect.localScale * scale;
        }

        public void Restore()
        {
            foreach (Saved saved in _saved)
            {
                if (saved.Rect == null)
                    continue;
                saved.Rect.anchoredPosition = saved.Position;
                saved.Rect.localScale = saved.Scale;
            }
            _saved.Clear();
        }
    }
}

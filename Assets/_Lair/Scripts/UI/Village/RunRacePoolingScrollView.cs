using System;
using System.Collections.Generic;
using ChvjUnityInfra;
using Lair.Data;
using Lair.Village;
using UnityEngine;

namespace Lair.UI
{
    //# 런 시작 종족 목록 — CHPoolingScrollView 3-class 구조 (Rule 03 §3). 후보가 늘어도 같은 코드로 스크롤된다(RS1).
    public class RunRacePoolingScrollView : CHPoolingScrollView<RunRaceCard, RunRaceCardData>
    {
        private Func<EMonster, Sprite> _iconOf;
        private Func<int, Color> _colorOf;
        private Action<ERace> _onToggle;

        public void Configure(Func<EMonster, Sprite> iconOf, Func<int, Color> colorOf, Action<ERace> onToggle)
        {
            _iconOf = iconOf;
            _colorOf = colorOf;
            _onToggle = onToggle;
        }

        //# 개수가 같으면 데이터만 갈아 끼워 스크롤 위치를 보존한다(선택 토글마다 맨 위로 튀지 않게).
        public void ShowCards(IReadOnlyList<RunRaceCardData> cards)
        {
            if (liData.Count != cards.Count)
            {
                SetItemList(new List<RunRaceCardData>(cards));
                return;
            }
            for (int i = 0; i < cards.Count; ++i)
            {
                liData[i] = cards[i];
            }
            foreach (PoolingScrollViewItem<RunRaceCard> visible in liPoolItem)
            {
                if (visible.item != null && visible.item.gameObject.activeSelf && visible.index >= 0 && visible.index < liData.Count)
                {
                    InitItem(visible.item, liData[visible.index], visible.index);
                }
            }
        }

        public override void InitItem(RunRaceCard item, RunRaceCardData data, int index)
        {
            if (item == null || data == null)
                return;
            item.Bind(data, _iconOf?.Invoke(data.Monster), _colorOf != null ? _colorOf(data.PickIndex) : Color.white, () => _onToggle?.Invoke(data.Race));
        }

        public override void InitPoolingObject(RunRaceCard item)
        {
            item.InitPooledClick();
        }
    }
}

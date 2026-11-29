using System;
using Lair.Data;

namespace Lair.RunMode
{
    //# 런 카드 표시 문구 — 카드 선택 팝업과 결과창이 함께 쓴다. Unity 비의존.
    public static class RunCardText
    {
        //# EachSpecies 카드는 대상 몬스터 이름을 치환한다.
        public static string Name(RunCard card, ERace? race, Func<int, string> text, Func<ERace, string> speciesName)
        {
            string name = text(card.NameKey);
            return card.Target == ERunTarget.EachSpecies && race.HasValue ? string.Format(name, speciesName(race.Value)) : name;
        }
    }
}

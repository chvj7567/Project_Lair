using Lair.Data;

namespace Lair.RunMode
{
    //# 런 카드 자격 판정 (run-roguelike-build §4.1). Unity 비의존 순수 함수 — 챕터·탑·데일리는 호출하지 않는다.
    public static class RunCardRules
    {
        //# race = 대상 몬스터(EachSpecies·단일 대상), null = 조합·Team. 획득 기록의 race 와 같은 규약.
        public static bool IsEligible(RunCard card, ERace? race, IRunSession session, RunCardDatabase db)
        {
            if (card == null || session == null || db == null)
                return false;
            if (card.Target == ERunTarget.Team)
                return true;
            int min = db.MinSpeciesCards(card.Category);
            if (race.HasValue)
            {
                if (IsTargetReady(race.Value, min, session) == false)
                    return false;
            }
            else
            {
                foreach (ERace target in card.Races)
                {
                    if (IsTargetReady(target, min, session) == false)
                        return false;
                }
            }
            if (card.MaxStack > 0 && session.PickCountOf(card.Id, race) >= card.MaxStack)
                return false;
            return card.Category != ERunCardCategory.Evolve || HasEvolved(race, session, db) == false;
        }

        //# 갈래 상호 배타 — 그 몬스터의 변신을 하나라도 얻었는가.
        private static bool HasEvolved(ERace? race, IRunSession session, RunCardDatabase db)
        {
            foreach (RunPick pick in session.Picks)
            {
                if (pick.Race == race && db.GetCard(pick.CardId)?.Category == ERunCardCategory.Evolve)
                    return true;
            }
            return false;
        }

        //# 출전(둥지 1곳 이상)이고 보유 카드 수가 분류 기준 이상.
        private static bool IsTargetReady(ERace race, int minCards, IRunSession session)
        {
            return session.NestCountOf(race) > 0 && session.CardCountOf(race) >= minCards;
        }
    }
}

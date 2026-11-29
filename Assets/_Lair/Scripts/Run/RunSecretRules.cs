using System.Collections.Generic;
using Lair.Data;

namespace Lair.RunMode
{
    //# 숨은 능력 판정 (run-roguelike-build §4.8). Unity 비의존 순수 함수.
    public static class RunSecretRules
    {
        //# 새로 충족한 secretId — 데이터 행 순서, 이미 깨어난 것·출전하지 않은 몬스터 제외.
        public static List<string> FindNew(RunCardDatabase db, IRunSession session)
        {
            List<string> found = new List<string>();
            foreach (RunSecret secret in db.Secrets)
            {
                if (IsAwakened(session, secret.Id) || session.NestCountOf(secret.Race) == 0 || IsMet(db, session, secret) == false)
                    continue;
                found.Add(secret.Id);
            }
            return found;
        }

        private static bool IsAwakened(IRunSession session, string secretId)
        {
            foreach (string id in session.AwakenedSecrets)
            {
                if (id == secretId)
                    return true;
            }
            return false;
        }

        private static bool IsMet(RunCardDatabase db, IRunSession session, RunSecret secret)
        {
            foreach (RunSecretCondition condition in secret.Conditions)
            {
                switch (condition.Kind)
                {
                    case ERunSecretCondition.CardPickAtLeast:
                        if (CountTargeted(db, session, condition.CardId, secret.Race) < condition.Value)
                            return false;
                        break;
                    case ERunSecretCondition.SpeciesCardsAtMost:
                        if (ActualCardCount(db, session, secret.Race) > condition.Value)
                            return false;
                        break;
                    case ERunSecretCondition.StageAtLeast:
                        if (session.StageLinear < condition.Value)
                            return false;
                        break;
                    case ERunSecretCondition.ShopSkipStreakAtLeast:
                        if (session.ShopSkipStreak < condition.Value)
                            return false;
                        break;
                    case ERunSecretCondition.NestCountAtLeast:
                        if (session.NestCountOf(secret.Race) < condition.Value)
                            return false;
                        break;
                    default:
                        return false;
                }
            }
            return true;
        }

        //# 그 몬스터의 실제 획득 카드 수 — 대상이 그 몬스터인 획득(조합은 두 몬스터 모두). 합류 보정은 세지 않는다.
        private static int ActualCardCount(RunCardDatabase db, IRunSession session, ERace race)
        {
            int count = 0;
            foreach (RunPick pick in session.Picks)
            {
                if (pick.Race == race || (pick.Race.HasValue == false && db.GetCard(pick.CardId)?.Races.Contains(race) == true))
                {
                    ++count;
                }
            }
            return count;
        }

        //# 그 카드 중 대상이 그 몬스터인 획득 수(조합은 두 몬스터 모두).
        private static int CountTargeted(RunCardDatabase db, IRunSession session, string cardId, ERace race)
        {
            int count = 0;
            foreach (RunPick pick in session.Picks)
            {
                if (pick.CardId != cardId)
                    continue;
                if (pick.Race == race || (pick.Race.HasValue == false && db.GetCard(cardId)?.Races.Contains(race) == true))
                {
                    ++count;
                }
            }
            return count;
        }
    }
}

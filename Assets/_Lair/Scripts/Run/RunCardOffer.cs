using System;
using System.Collections.Generic;
using Lair.Data;

namespace Lair.RunMode
{
    //# 제시된 카드 한 칸. Race null = 조합·Team.
    public readonly struct RunCardChoice
    {
        public readonly RunCard Card;
        public readonly ERace? Race;

        public RunCardChoice(RunCard card, ERace? race)
        {
            Card = card;
            Race = race;
        }
    }

    //# 카드 제시 결정 함수 (run-roguelike-build §4.5). 같은 상태면 같은 결과. Unity 비의존.
    public static class RunCardOffer
    {
        public static List<RunCardChoice> Draw(RunDatabase db, IRunSession session, int offerIndexInStage, int rerollCount)
        {
            RunCardDatabase cards = db.Cards;
            Random rng = new Random(session.RunSeed ^ (session.StageLinear * 10007) ^ (offerIndexInStage * 101) ^ (rerollCount * 7));
            List<RunCardChoice> pool = Candidates(cards, session);
            List<RunCardChoice> result = new List<RunCardChoice>();

            //# 합류 보장 — 소멸은 호출부가 획득 확정 뒤에 한다(다시 뽑기도 같은 보장을 다시 건다, §4.5-3·5).
            if (offerIndexInStage == 0)
            {
                TakeJoinGuarantees(rng, pool, result, db, session);
            }

            while (result.Count < db.Config.offerCount)
            {
                if (TryRollCategory(rng, pool, cards, out ERunCardCategory category) == false)
                    break;
                Take(rng, pool, result, choice => choice.Card.Category == category, session);
            }

            //# 남는 칸은 채움에서 중복 없이.
            while (result.Count < db.Config.offerCount)
            {
                if (Take(rng, pool, result, choice => choice.Card.Category == ERunCardCategory.Filler, session) == false)
                    break;
            }
            return result;
        }

        //# 새로 합류한 몬스터마다(영입 순) joinGuaranteeCount 칸을 그 몬스터의 강화·변신 카드로 채운다 — 분류는 제시 가중치로, 첫 칸부터, 칸이 모자라면 먼저 영입한 몬스터부터.
        private static void TakeJoinGuarantees(Random rng, List<RunCardChoice> pool, List<RunCardChoice> result, RunDatabase db, IRunSession session)
        {
            foreach (ERace race in session.PendingJoinRaces)
            {
                for (int n = 0; n < db.Config.joinGuaranteeCount && result.Count < db.Config.offerCount; ++n)
                {
                    List<RunCardChoice> forRace = pool.FindAll(choice => IsGuaranteeCard(choice, race));
                    if (TryRollCategory(rng, forRace, db.Cards, out ERunCardCategory category) == false)
                        break;
                    Take(rng, pool, result, choice => IsGuaranteeCard(choice, race) && choice.Card.Category == category, session);
                }
            }
        }

        private static bool IsGuaranteeCard(RunCardChoice choice, ERace race)
        {
            return choice.Race == race && (choice.Card.Category == ERunCardCategory.Boost || choice.Card.Category == ERunCardCategory.Evolve);
        }

        //# 자격 있는 후보 — 카드 행 순서, 공통 강화는 합류한 순서의 몬스터마다 한 장.
        private static List<RunCardChoice> Candidates(RunCardDatabase cards, IRunSession session)
        {
            List<RunCardChoice> list = new List<RunCardChoice>();
            foreach (RunCard card in cards.Cards)
            {
                if (card.Target == ERunTarget.EachSpecies)
                {
                    foreach (ERace race in session.JoinedRaces)
                    {
                        Add(list, card, race, session, cards);
                    }
                    continue;
                }
                Add(list, card, card.Races.Count == 1 ? card.Races[0] : (ERace?)null, session, cards);
            }
            return list;
        }

        private static void Add(List<RunCardChoice> list, RunCard card, ERace? race, IRunSession session, RunCardDatabase cards)
        {
            if (RunCardRules.IsEligible(card, race, session, cards))
            {
                list.Add(new RunCardChoice(card, race));
            }
        }

        //# 후보가 남은 분류들 중 제시 가중치로 하나. 가중치 0(채움)은 뽑지 않는다.
        private static bool TryRollCategory(Random rng, List<RunCardChoice> pool, RunCardDatabase cards, out ERunCardCategory category)
        {
            category = default;
            List<ERunCardCategory> present = new List<ERunCardCategory>();
            int total = 0;
            foreach (RunCardChoice choice in pool)
            {
                ERunCardCategory candidate = choice.Card.Category;
                if (present.Contains(candidate) || cards.OfferWeight(candidate) <= 0)
                    continue;
                present.Add(candidate);
                total += cards.OfferWeight(candidate);
            }
            if (total <= 0)
                return false;
            present.Sort();
            int roll = rng.Next(total);
            foreach (ERunCardCategory candidate in present)
            {
                roll -= cards.OfferWeight(candidate);
                if (roll < 0)
                {
                    category = candidate;
                    return true;
                }
            }
            return false;
        }

        //# 조건에 맞는 후보 하나를 대상 둥지 수 가중치로 뽑아 결과로 옮긴다.
        private static bool Take(Random rng, List<RunCardChoice> pool, List<RunCardChoice> result, Func<RunCardChoice, bool> match, IRunSession session)
        {
            double total = 0;
            foreach (RunCardChoice choice in pool)
            {
                if (match(choice))
                {
                    total += NestWeight(choice, session);
                }
            }
            if (total <= 0)
                return false;
            double roll = rng.NextDouble() * total;
            int picked = -1;
            for (int i = 0; i < pool.Count; ++i)
            {
                if (match(pool[i]) == false)
                    continue;
                picked = i;
                roll -= NestWeight(pool[i], session);
                if (roll < 0)
                    break;
            }
            result.Add(pool[picked]);
            pool.RemoveAt(picked);
            return true;
        }

        //# 대상 몬스터의 둥지 수(조합은 두 몬스터 평균), 채움은 균등.
        private static double NestWeight(RunCardChoice choice, IRunSession session)
        {
            if (choice.Race.HasValue)
                return session.NestCountOf(choice.Race.Value);
            if (choice.Card.Races.Count == 0)
                return 1;
            double sum = 0;
            foreach (ERace race in choice.Card.Races)
            {
                sum += session.NestCountOf(race);
            }
            return sum / choice.Card.Races.Count;
        }
    }
}

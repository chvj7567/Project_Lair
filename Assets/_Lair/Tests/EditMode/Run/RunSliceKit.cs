using System;
using System.Collections.Generic;
using System.Linq;
using Lair.Data;
using Lair.RunMode;

namespace Lair.Tests.EditMode
{
    //# 런 시험판 슬라이스 1(3종) 스위트 공용 — 기본 세션과 "원하는 구성의 제시가 나오는 시드" 탐색.
    public static class RunSliceKit
    {
        public static readonly ERace[] Races = { ERace.Lemur, ERace.Nox, ERace.Hexia };

        //# 2B 에서 더해진 반대편 삼각형(도깨비불·역병귀·환령).
        public static readonly ERace[] NewRaces = { ERace.Ignis, ERace.Miar, ERace.Phantas };

        //# 기획 §4 배치 — 첫째(레무르) 3·2, 둘째(눅스) 4·1, 셋째(헥시아) 5·6.
        public static RunSession Session(RunDatabase db, int seed = 1, int shards = 3)
        {
            ERace[] nests = { ERace.Nox, ERace.Lemur, ERace.Lemur, ERace.Nox, ERace.Hexia, ERace.Hexia };
            return new RunSession(Races, nests, shards, 1, db.Cards, seed);
        }

        //# 고른 순서(picks)대로 §4 배치(첫째 3·2, 둘째 4·1, 셋째 5·6)에 놓은 세션.
        public static RunSession SessionOf(RunDatabase db, ERace[] picks, int seed = 1, int shards = 3, int stage = 1)
        {
            ERace[] nests = { picks[1], picks[0], picks[0], picks[1], picks[2], picks[2] };
            return new RunSession(picks, nests, shards, stage, db.Cards, seed);
        }

        //# prepare 로 상태를 만든 세션 중 첫 제시가 조건에 맞는 첫 시드의 세션. 못 찾으면 예외.
        public static RunSession SessionWhere(RunDatabase db, Func<List<RunCardChoice>, bool> match, Action<RunSession> prepare = null, int shards = 3)
        {
            for (int seed = 1; seed <= 20000; ++seed)
            {
                RunSession session = Session(db, seed, shards);
                prepare?.Invoke(session);
                if (match(RunCardOffer.Draw(db, session, 0, 0)))
                    return session;
            }
            throw new InvalidOperationException("조건에 맞는 제시를 만드는 시드를 찾지 못함");
        }

        public static void PickBoostForEach(RunSession session)
        {
            foreach (ERace race in session.SelectedRaces)
            {
                session.RecordPick("Boost_Hp", race, 4);
            }
        }

        public static string[] Keys(IEnumerable<RunCardChoice> choices)
        {
            return choices.Select(c => c.Card.Id + "/" + c.Race).ToArray();
        }
    }
}

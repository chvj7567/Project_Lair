using System.Collections.Generic;
using Lair.Data;

namespace Lair.RunMode
{
    //# 획득한 런 카드 1장. Race null = Team·조합.
    public readonly struct RunPick
    {
        public readonly string CardId;
        public readonly ERace? Race;
        public readonly int Grade;

        public RunPick(string cardId, ERace? race, int grade)
        {
            CardId = cardId;
            Race = race;
            Grade = grade;
        }
    }

    //# 한 판의 런 상태 — 메모리 전용 (run-start-formation-soul-slot §5.1). MetaProfile·저장·클라우드 변경 없음.
    //# 정적 보유(MetaSession 방식)라 Battle 씬 재로드(다음 판)에서도 남고, 마을 진입(VillageController)이 지운다.
    public sealed class RunSession : IRunSession
    {
        //# 마을 "런 시작" 이 세우고 Battle 이 읽는다. null = 진행 중인 런 없음.
        public static RunSession Current { get; set; }

        private readonly List<ERace> _selected;
        private readonly ERace[] _nestRace;
        private readonly int[] _nestTiers;
        private readonly List<RunPick> _picks = new List<RunPick>();
        private readonly List<string> _awakened = new List<string>();
        //# 조합 카드(대상 둘)의 보유 수 계산용. null 이면 조합은 세지 않는다.
        private readonly RunCardDatabase _cards;

        public RunSession(IReadOnlyList<ERace> selectedInOrder, IReadOnlyList<ERace> nestRace, int startShards, int startStageLinear,
            RunCardDatabase cards = null, int runSeed = 0)
        {
            _selected = new List<ERace>(selectedInOrder);
            _nestRace = new ERace[nestRace.Count];
            for (int i = 0; i < nestRace.Count; ++i)
            {
                _nestRace[i] = nestRace[i];
            }
            _nestTiers = new int[nestRace.Count];
            SoulShards = startShards;
            StageLinear = startStageLinear;
            _cards = cards;
            RunSeed = runSeed;
        }

        public IReadOnlyList<ERace> SelectedRaces => _selected;
        public IReadOnlyList<ERace> NestRace => _nestRace;
        public IReadOnlyList<int> NestTiers => _nestTiers;
        public int SoulShards { get; private set; }
        public IReadOnlyList<RunPick> Picks => _picks;
        public int StageLinear { get; private set; }
        public int RunSeed { get; }
        public int Coins { get; private set; }
        public int Rerolls { get; private set; }
        public int OfferCount { get; private set; }
        public bool EvolveOffered { get; private set; }
        public IReadOnlyList<string> AwakenedSecrets => _awakened;

        //# 고른 순서 그대로의 종족으로 새 런을 만든다. 배정 실패(3종이 아님·후보 밖·중복)면 null.
        public static RunSession Start(IReadOnlyList<ERace> selected, RunDatabase db)
        {
            if (db == null)
                return null;
            ERace?[] nests = RunNestLayout.Assign(selected, db.Races, db.Config.pickCount, db.NestMap);
            if (nests == null)
                return null;
            List<ERace> nestRace = new List<ERace>();
            foreach (ERace? nest in nests)
            {
                nestRace.Add(nest.Value);
            }
            return new RunSession(selected, nestRace, db.Slot.startShards, db.Config.startStageLinear, db.Cards, new System.Random().Next(1, int.MaxValue));
        }

        public int CardCountOf(ERace race)
        {
            int count = 0;
            foreach (RunPick pick in _picks)
            {
                if (pick.Race == race)
                {
                    ++count;
                    continue;
                }
                if (pick.Race.HasValue)
                    continue;
                RunCard card = _cards?.GetCard(pick.CardId);
                if (card != null && card.Races.Contains(race))
                {
                    ++count;
                }
            }
            return count;
        }

        public int PickCountOf(string cardId, ERace? race)
        {
            int count = 0;
            foreach (RunPick pick in _picks)
            {
                if (pick.CardId == cardId && pick.Race == race)
                {
                    ++count;
                }
            }
            return count;
        }

        public int NestCountOf(ERace race)
        {
            int count = 0;
            foreach (ERace nest in _nestRace)
            {
                if (nest == race)
                {
                    ++count;
                }
            }
            return count;
        }

        public bool TrySpendShards(int amount)
        {
            if (amount < 0 || amount > SoulShards)
                return false;
            SoulShards -= amount;
            return true;
        }

        public void RecordPick(string cardId, ERace? race, int grade)
        {
            _picks.Add(new RunPick(cardId, race, grade));
        }

        public void CountOffer()
        {
            ++OfferCount;
        }

        public void MarkEvolveOffered()
        {
            EvolveOffered = true;
        }

        public void AddCoins(int amount)
        {
            if (amount > 0)
            {
                Coins += amount;
            }
        }

        public void AddRerolls(int amount)
        {
            if (amount > 0)
            {
                Rerolls += amount;
            }
        }

        public bool TryUseReroll()
        {
            if (Rerolls <= 0)
                return false;
            --Rerolls;
            return true;
        }

        public void MarkAwakened(string secretId)
        {
            if (_awakened.Contains(secretId) == false)
            {
                _awakened.Add(secretId);
            }
        }

        public void AdvanceStage()
        {
            ++StageLinear;
        }
    }
}

using System.Collections.Generic;
using Lair.Data;

namespace Lair.RunMode
{
    //# 한 판의 런 상태 — 메모리 전용 (run-start-formation-soul-slot §5.1). MetaProfile·저장·클라우드 변경 없음.
    //# 정적 보유(MetaSession 방식)라 Battle 씬 재로드(다음 판)에서도 남고, 마을 진입(VillageController)이 지운다.
    public sealed class RunSession : IRunSession
    {
        //# 마을 "런 시작" 이 세우고 Battle 이 읽는다. null = 진행 중인 런 없음.
        public static RunSession Current { get; set; }

        private readonly List<ERace> _selected;
        private readonly ERace[] _nestRace;
        private readonly int[] _nestTiers;
        private readonly List<(ECardId card, int grade)> _picks = new List<(ECardId card, int grade)>();

        public RunSession(IReadOnlyList<ERace> selectedSorted, IReadOnlyList<ERace> nestRace, int startShards, int startStageLinear)
        {
            _selected = new List<ERace>(selectedSorted);
            _nestRace = new ERace[nestRace.Count];
            for (int i = 0; i < nestRace.Count; ++i)
            {
                _nestRace[i] = nestRace[i];
            }
            _nestTiers = new int[nestRace.Count];
            SoulShards = startShards;
            StageLinear = startStageLinear;
        }

        public IReadOnlyList<ERace> SelectedRaces => _selected;
        public IReadOnlyList<ERace> NestRace => _nestRace;
        public IReadOnlyList<int> NestTiers => _nestTiers;
        public int SoulShards { get; private set; }
        public IReadOnlyList<(ECardId card, int grade)> PassivePicks => _picks;
        public int StageLinear { get; private set; }

        //# 선택한 종족으로 새 런을 만든다. 배정 실패(3종이 아님·후보 밖·중복)면 null.
        public static RunSession Start(IReadOnlyList<ERace> selected, RunDatabase db)
        {
            if (db == null)
                return null;
            ERace?[] nests = RunNestLayout.Assign(selected, db.Races, db.Config.pickCount, db.Config.nestsPerRace);
            if (nests == null)
                return null;
            List<ERace> sorted = new List<ERace>();
            foreach (ERace race in db.Races)
            {
                if (System.Array.IndexOf(nests, (ERace?)race) >= 0)
                {
                    sorted.Add(race);
                }
            }
            List<ERace> nestRace = new List<ERace>();
            foreach (ERace? nest in nests)
            {
                nestRace.Add(nest.Value);
            }
            return new RunSession(sorted, nestRace, db.Slot.startShards, db.Config.startStageLinear);
        }

        public bool TrySpendShards(int amount)
        {
            if (amount < 0 || amount > SoulShards)
                return false;
            SoulShards -= amount;
            return true;
        }

        public void RecordPick(ECardId card, int grade)
        {
            _picks.Add((card, grade));
        }

        public void AdvanceStage()
        {
            ++StageLinear;
        }
    }
}

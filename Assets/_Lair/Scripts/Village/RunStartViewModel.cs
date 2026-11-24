using System;
using System.Collections.Generic;
using Lair.Data;
using Lair.RunMode;

namespace Lair.Village
{
    //# 런 시작 팝업 종족 카드 한 장 표시 확정값 (run-start-formation-soul-slot §3.2).
    public sealed class RunRaceCardData
    {
        public ERace Race;
        public EMonster Monster;      //# 풋내기(1등급) 몬스터 — 아이콘 인덱스·종 색의 출처
        public string MonsterName;    //# "도깨비불"
        public string RaceName;       //# "이그니스"(작은 글씨)
        public string DescText;
        public bool Selected;
        public string SelectedText;   //# 선택됨이면 "선택됨", 아니면 빈 문자열
    }

    //# 런 시작 팝업 둥지 미리보기 한 칸 (§3.3).
    public sealed class RunNestData
    {
        public int Number;            //# 1~6
        public bool IsEmpty;
        public EMonster Monster;      //# IsEmpty 가 아닐 때만 유효
        public string NameText;       //# 몬스터 이름 / "빈 둥지"
    }

    //# 런 시작 팝업 ViewModel — 종족 선택(정확히 pickCount 종)과 둥지 미리보기. 배정은 RunNestLayout(전투와 같은 함수) 단일 소유.
    //# View 를 모른다(테스트 가능). 상태는 선택 목록 하나뿐이고 저장하지 않는다.
    public sealed class RunStartViewModel
    {
        private readonly RunDatabase _db;
        private readonly FormationDatabase _formation;
        private readonly Func<int, string> _text;
        private readonly List<ERace> _selected = new List<ERace>();

        public RunStartViewModel(RunDatabase db, FormationDatabase formation, Func<int, string> text)
        {
            _db = db;
            _formation = formation;
            _text = text;
        }

        public event Action Changed;

        //# 상한 초과 선택 시도 — 토스트 문구를 View 가 띄운다(미선택 카드는 선택되지 않는다).
        public event Action<string> ToastRequested;

        public int PickCount => _db.Config.pickCount;
        public int SelectedCount => _selected.Count;
        public IReadOnlyList<ERace> Selected => _selected;
        public IReadOnlyList<ERace> Candidates => _db.Races;

        //# 정확히 pickCount 일 때만 시작 가능 — 연타 가드는 View 가 첫 입력 후 버튼을 끈다.
        public bool CanStart => _selected.Count == PickCount;

        public string TitleText => _text(RunStrings.Title);
        public string StartButtonText => _text(RunStrings.StartButton);
        public string CounterText => string.Format(_text(RunStrings.Counter), _selected.Count, PickCount);
        public string GuideText => string.Format(_text(RunStrings.Guide), _db.Config.nestsPerRace);
        public string EmptyNestText => _text(RunStrings.EmptyNest);

        //# 3종 미만이면 "N종 더 골라주세요", 다 골랐으면 빈 문자열.
        public string NeedMoreText => CanStart ? string.Empty : string.Format(_text(RunStrings.NeedMore), PickCount - _selected.Count);

        public bool IsSelected(ERace race) => _selected.Contains(race);

        //# 카드 누름 = 토글. 해제는 항상 가능, 상한이면 선택하지 않고 토스트만. 후보 밖 종족은 무시.
        public void Toggle(ERace race)
        {
            if (_db.IsRunRace(race) == false)
                return;
            if (_selected.Remove(race))
            {
                Changed?.Invoke();
                return;
            }
            if (_selected.Count >= PickCount)
            {
                ToastRequested?.Invoke(string.Format(_text(RunStrings.CapToast), PickCount));
                return;
            }
            _selected.Add(race);
            Changed?.Invoke();
        }

        //# order 오름차순 후보 카드 목록 — 선택 여부 반영.
        public List<RunRaceCardData> BuildRaces()
        {
            List<RunRaceCardData> cards = new List<RunRaceCardData>();
            foreach (ERace race in _db.Races)
            {
                RaceRow row = _formation.RaceRowOf(race);
                IReadOnlyList<EMonster> members = _formation.MonstersOf(race);
                EMonster monster = members.Count > 0 ? members[0] : EMonster.Wisp;
                bool selected = IsSelected(race);
                cards.Add(new RunRaceCardData
                {
                    Race = race,
                    Monster = monster,
                    MonsterName = SpeciesVisual.SpeciesName(monster),
                    RaceName = row != null ? _text(row.nameKey) : race.ToString(),
                    DescText = row != null ? _text(row.descKey) : string.Empty,
                    Selected = selected,
                    SelectedText = selected ? _text(RunStrings.Selected) : string.Empty,
                });
            }
            return cards;
        }

        //# 둥지 미리보기 — 선택이 바뀔 때마다 같은 배정 함수로 즉시 계산. 3종 미만이면 지금까지 고른 종만 놓고 나머지는 빈 둥지.
        public RunNestData GetNest(int index)
        {
            ERace?[] nests = RunNestLayout.Preview(_selected, _db.Races, PickCount, _db.Config.nestsPerRace);
            if (index < 0 || index >= nests.Length || nests[index].HasValue == false)
            {
                return new RunNestData { Number = index + 1, IsEmpty = true, NameText = EmptyNestText };
            }
            IReadOnlyList<EMonster> members = _formation.MonstersOf(nests[index].Value);
            if (members.Count == 0)
            {
                return new RunNestData { Number = index + 1, IsEmpty = true, NameText = EmptyNestText };
            }
            return new RunNestData
            {
                Number = index + 1,
                IsEmpty = false,
                Monster = members[0],
                NameText = SpeciesVisual.SpeciesName(members[0]),
            };
        }

        //# 런 시작 — 정확히 pickCount 종일 때만 새 세션을 돌려주고, 아니면 null. 세션 등록·씬 이동은 호출부(컨트롤러) 몫.
        public RunSession TryBuildSession() => CanStart ? RunSession.Start(_selected, _db) : null;
    }
}

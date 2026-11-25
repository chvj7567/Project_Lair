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
        public string SelectedText;   //# 선택됨이면 "선택됨 · 위쪽", 아니면 빈 문자열
        public int PickIndex;         //# 고른 순서(0 기반), 미선택 -1 — 순서 색의 인덱스
        public string OrderBadgeText; //# 순서 번호 배지 "1"(PickIndex+1), 미선택이면 빈 문자열
    }

    //# 런 시작 팝업 둥지 미리보기 한 칸 (§3.3).
    public sealed class RunNestData
    {
        public int Number;            //# 1~6
        public bool IsEmpty;
        public EMonster Monster;      //# IsEmpty 가 아닐 때만 유효
        public string NameText;       //# 몬스터 이름 / "빈 둥지"
        public int PickIndex;         //# 이 둥지의 종족을 고른 순서(0 기반), 빈 둥지 -1
        public string OrderText;      //# "1번째 선택", 빈 둥지면 빈 문자열
    }

    //# 미리보기 줄 띠 1개(고른 순서 k = 위/가운데/아래 줄) — 아직 안 골랐으면 Visible=false.
    public sealed class RunNestBandData
    {
        public int PickIndex;
        public bool Visible;
        public string LabelText;      //# "1번째 · 위쪽 둥지"
    }

    //# 영웅 패널 스킬 카드 1장.
    public sealed class RunHeroSkillData
    {
        public string NameText;
        public string ConditionText;  //# "영웅 체력 85% 이하"
        public string DescText;       //# 설명 행이 없으면 빈 문자열(설명줄만 숨김)
    }

    //# 영웅 패널 표시 확정값 (§3.6). 영웅 데이터가 없으면 BuildHero 가 null 을 돌려 패널 전체를 숨긴다.
    public sealed class RunHeroInfo
    {
        public int StageLinear;       //# 초상 조회용 선형 스테이지
        public string NameText;       //# "영웅: 기사"
        public bool HasHint;          //# RunHint 행이 있을 때만 true — false 면 힌트 영역만 숨김
        public string StrongLabel;
        public string StrongText;
        public string WeakLabel;
        public string WeakText;
        public List<RunHeroSkillData> Skills = new List<RunHeroSkillData>();
    }

    //# 런 시작 팝업 ViewModel — 종족 선택(정확히 pickCount 종)과 둥지 미리보기. 배정은 RunNestLayout(전투와 같은 함수) 단일 소유.
    //# View 를 모른다(테스트 가능). 상태는 선택 목록 하나뿐이고 저장하지 않는다.
    public sealed class RunStartViewModel
    {
        private readonly RunDatabase _db;
        private readonly FormationDatabase _formation;
        private readonly Func<int, string> _text;
        private readonly ChapterDatabase _chapters;
        private readonly HeroSkillDatabase _heroSkills;
        //# 고른 순서 그대로 — 정렬하지 않는다(해제하면 뒤 순서가 당겨지고, 재선택은 맨 뒤).
        private readonly List<ERace> _selected = new List<ERace>();

        public RunStartViewModel(RunDatabase db, FormationDatabase formation, Func<int, string> text, ChapterDatabase chapters = null, HeroSkillDatabase heroSkills = null)
        {
            _db = db;
            _formation = formation;
            _text = text;
            _chapters = chapters;
            _heroSkills = heroSkills;
        }

        public event Action Changed;

        //# 상한 초과 선택 시도 — 토스트 문구를 View 가 띄운다(미선택 카드는 선택되지 않는다).
        public event Action<string> ToastRequested;

        public int PickCount => _db.Config.pickCount;
        public int SelectedCount => _selected.Count;
        public IReadOnlyList<ERace> Picks => _selected;
        public IReadOnlyList<ERace> Candidates => _db.Races;

        //# 정확히 pickCount 일 때만 시작 가능 — 연타 가드는 View 가 첫 입력 후 버튼을 끈다.
        public bool CanStart => _selected.Count == PickCount;

        public string TitleText => _text(RunStrings.Title);
        public string StartButtonText => _text(RunStrings.StartButton);
        public string CounterText => string.Format(_text(RunStrings.Counter), _selected.Count, PickCount);
        public string GuideText => _text(RunStrings.Guide);
        public string EmptyNestText => _text(RunStrings.EmptyNest);

        //# 3종 미만이면 "N종 더 골라주세요", 다 골랐으면 빈 문자열.
        public string NeedMoreText => CanStart ? string.Empty : string.Format(_text(RunStrings.NeedMore), PickCount - _selected.Count);

        public bool IsSelected(ERace race) => _selected.Contains(race);

        //# 영웅 패널의 초상 조회용 — 런 첫 전투의 선형 스테이지.
        public int HeroStageLinear => _db.Config.startStageLinear;

        //# 고른 순서(0 기반)의 줄 이름 "위쪽/가운데/아래쪽" — 문구 id 는 연속(RunStrings.PosTop..PosBottom).
        private string PosName(int pickIndex) => _text(RunStrings.PosTop + Math.Min(Math.Max(pickIndex, 0), 2));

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
                int pickIndex = _selected.IndexOf(race);
                bool selected = pickIndex >= 0;
                cards.Add(new RunRaceCardData
                {
                    Race = race,
                    Monster = monster,
                    MonsterName = SpeciesVisual.SpeciesName(monster),
                    RaceName = row != null ? _text(row.nameKey) : race.ToString(),
                    DescText = row != null ? _text(row.descKey) : string.Empty,
                    Selected = selected,
                    SelectedText = selected ? _text(RunStrings.Selected) + " · " + PosName(pickIndex) : string.Empty,
                    PickIndex = pickIndex,
                    OrderBadgeText = selected ? (pickIndex + 1).ToString() : string.Empty,
                });
            }
            return cards;
        }

        //# 둥지 미리보기 — 선택이 바뀔 때마다 같은 배정 함수로 즉시 계산. 3종 미만이면 지금까지 고른 종만 놓고 나머지는 빈 둥지.
        public RunNestData GetNest(int index)
        {
            ERace?[] nests = RunNestLayout.Preview(_selected, _db.Races, PickCount, _db.NestMap);
            int[] displayOrder = RunNestLayout.DisplayOrder(_db.NestMap);   //# 표시 번호만 읽기 순서로 — 내부 둥지 번호·배치는 그대로
            if (index < 0 || index >= nests.Length || nests[index].HasValue == false)
            {
                return new RunNestData { Number = RunNestLayout.DisplayNumber(index, displayOrder), IsEmpty = true, NameText = EmptyNestText, PickIndex = -1, OrderText = string.Empty };
            }
            IReadOnlyList<EMonster> members = _formation.MonstersOf(nests[index].Value);
            if (members.Count == 0)
            {
                return new RunNestData { Number = RunNestLayout.DisplayNumber(index, displayOrder), IsEmpty = true, NameText = EmptyNestText, PickIndex = -1, OrderText = string.Empty };
            }
            int pickIndex = _selected.IndexOf(nests[index].Value);
            return new RunNestData
            {
                Number = RunNestLayout.DisplayNumber(index, displayOrder),
                IsEmpty = false,
                Monster = members[0],
                NameText = SpeciesVisual.SpeciesName(members[0]),
                PickIndex = pickIndex,
                OrderText = string.Format(_text(RunStrings.OrderNth), pickIndex + 1),
            };
        }

        //# 미리보기 줄 띠 — 고른 순서 k 마다 1개(pickCount 개). 고른 만큼만 Visible.
        public List<RunNestBandData> BuildBands()
        {
            List<RunNestBandData> bands = new List<RunNestBandData>();
            for (int k = 0; k < PickCount; ++k)
            {
                bool visible = k < _selected.Count;
                bands.Add(new RunNestBandData
                {
                    PickIndex = k,
                    Visible = visible,
                    LabelText = visible ? string.Format(_text(RunStrings.BandLabel), k + 1, PosName(k)) : string.Empty,
                });
            }
            return bands;
        }

        //# 영웅 패널 — startStageLinear 의 영웅·스킬 3개·힌트. 영웅이 없으면 null(패널 숨김), 스킬 설명·힌트 행이 없으면 그 줄만 비운다.
        public RunHeroInfo BuildHero()
        {
            HeroArchetypeRow hero = _chapters != null ? _chapters.GetHeroOfLinear(HeroStageLinear) : null;
            if (hero == null)
                return null;
            RunHeroInfo info = new RunHeroInfo
            {
                StageLinear = HeroStageLinear,
                NameText = string.Format(_text(WorldMapViewModel.StrHeroName), _text(hero.nameKey)),
            };
            HeroArchetype_RunHintRow hint = _db.HintOf(hero.heroId);
            if (hint != null)
            {
                info.HasHint = true;
                info.StrongLabel = _text(RunStrings.StrongLabel);
                info.StrongText = _text(hint.strongKey);
                info.WeakLabel = _text(RunStrings.WeakLabel);
                info.WeakText = _text(hint.weakKey);
            }
            if (_heroSkills == null)
                return info;
            foreach (HeroSkillPhaseEntry phase in _heroSkills.GetPhases(hero.heroId))
            {
                HeroSkillEntry skill = _heroSkills.GetSkill(phase.Skill);
                if (skill == null)
                    continue;
                info.Skills.Add(new RunHeroSkillData
                {
                    NameText = skill.DisplayName,
                    ConditionText = string.Format(_text(RunStrings.SkillCondition), (int)Math.Round(phase.HpFraction * 100f)),
                    DescText = _db.TryGetSkillDescKey(phase.Skill.ToString(), out int descKey) ? _text(descKey) : string.Empty,
                });
            }
            return info;
        }

        //# 런 시작 — 정확히 pickCount 종일 때만 새 세션을 돌려주고, 아니면 null. 세션 등록·씬 이동은 호출부(컨트롤러) 몫.
        public RunSession TryBuildSession() => CanStart ? RunSession.Start(_selected, _db) : null;
    }
}

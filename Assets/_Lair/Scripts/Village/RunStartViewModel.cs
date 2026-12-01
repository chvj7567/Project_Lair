using System;
using System.Collections.Generic;
using Lair.Data;
using Lair.RunMode;
using UnityEngine;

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
        public string PositionText;   //# 선택됨이면 "위쪽/양옆/아래쪽", 아니면 빈 문자열 — 카드 오른쪽 위 위치 태그
    }

    //# 전장 미리보기 둥지 마커 상태 (run-2b-ui-and-art §3.2).
    public enum ERunNestMarkerState
    {
        Empty,    //# 빈 자리 — 중립 고리·크리스털
        Next,     //# 다음에 채울 그룹의 빈 자리 — 금색 점선 고리 깜빡임
        Preview,  //# 다음 자리에서 호버 중인 미선택 종족 — 알파 0.45 몬스터 + 점선 고리
        Filled,   //# 고른 몬스터 — 불투명, 누르면 해제
    }

    //# 둥지 마커 한 곳 표시 확정값. 마커 6개의 순서 = 위쪽 왼/오, 양옆 왼/오, 아래쪽 왼/오.
    public sealed class RunNestMarkerData
    {
        public ERunNestMarkerState State;
        public int Group;             //# 위치 그룹 = 고른 순서(0 위쪽, 1 양옆, 2 아래쪽)
        public ERace Race;            //# Preview·Filled 일 때만 유효
        public EMonster Monster;      //# Preview·Filled 일 때만 유효 — 아이콘 조회용 풋내기 몬스터
        public Color RingColor;       //# Preview·Filled = 종족 색(SpeciesVisual), 그 밖 중립색
    }

    //# 위치 그룹(위쪽/양옆/아래쪽) 태그 한 개 — 고른 순서 k 마다 1개 (§3.2).
    public sealed class RunPositionTagData
    {
        public int PickIndex;
        public bool IsNext;           //# 다음 자리 — 금색 테두리
        public string Text;           //# "위쪽 · {몬스터}"(몬스터 이름 종족 색 태그) / "다음 자리 · 위쪽" / "위쪽"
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
        public string SubtitleText;   //# "이번 런의 상대"
        public bool HasHint;         //# RunHint 행이 있을 때만 true — false 면 힌트 영역만 숨김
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
        //# 호버 중인 종족(터치 기기는 항상 null) — 설명 줄 우선순위·반투명 미리보기의 입력.
        private ERace? _hover;
        private string _alert = string.Empty;

        public RunStartViewModel(RunDatabase db, FormationDatabase formation, Func<int, string> text, ChapterDatabase chapters = null, HeroSkillDatabase heroSkills = null)
        {
            _db = db;
            _formation = formation;
            _text = text;
            _chapters = chapters;
            _heroSkills = heroSkills;
        }

        public event Action Changed;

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

        //# 선택 수 옆 항상 표시 안내 "상점에서 영입해 4종 이상이 되면 팀이 강해져요".
        public string NoteText => _text(RunStrings.StartNote);

        //# 상한 초과 선택 시도 알림 "{0}종을 모두 골랐어요. 하나를 해제하세요" — 다음 카드 입력에 지워진다. 없으면 빈 문자열.
        public string AlertText => _alert;

        //# 3종 미만이면 "N종 더 골라 주세요", 다 골랐으면 빈 문자열.
        public string NeedMoreText => CanStart ? string.Empty : string.Format(_text(RunStrings.NeedMore), PickCount - _selected.Count);

        //# [런 시작] 버튼 문구 — 다 골랐으면 "런 시작", 아니면 "N종 더 골라 주세요"(비활성).
        public string StartButtonLabel => CanStart ? StartButtonText : NeedMoreText;

        //# 설명 줄 — 호버 중인 카드 → 마지막으로 고른 카드 → 없으면 안내(1922). "{몬스터 이름(종족 색 굵게)} · {종족 설명}".
        public string DescLineText
        {
            get
            {
                ERace? shown = _hover.HasValue ? _hover : (_selected.Count > 0 ? _selected[_selected.Count - 1] : (ERace?)null);
                if (shown.HasValue == false)
                    return GuideText;
                IReadOnlyList<EMonster> members = _formation.MonstersOf(shown.Value);
                if (members.Count == 0)
                    return GuideText;
                RaceRow row = _formation.RaceRowOf(shown.Value);
                string desc = row != null ? _text(row.descKey) : string.Empty;
                return ColoredName(members[0]) + " · " + desc;
            }
        }

        public bool IsSelected(ERace race) => _selected.Contains(race);

        //# 영웅 패널의 초상 조회용 — 런 첫 전투의 선형 스테이지.
        public int HeroStageLinear => _db.Config.startStageLinear;

        //# 고른 순서(0 기반)의 줄 이름 "위쪽/가운데/아래쪽" — 문구 id 는 연속(RunStrings.PosTop..PosBottom).
        private string PosName(int pickIndex) => _text(RunStrings.PosTop + Math.Min(Math.Max(pickIndex, 0), 2));

        //# 카드 누름 = 토글. 해제는 항상 가능, 상한이면 선택하지 않고 알림만. 후보 밖 종족은 무시. 이전 알림은 매 입력에 지워진다.
        public void Toggle(ERace race)
        {
            if (_db.IsRunRace(race) == false)
                return;
            _alert = string.Empty;
            if (_selected.Remove(race))
            {
                Changed?.Invoke();
                return;
            }
            if (_selected.Count >= PickCount)
            {
                _alert = string.Format(_text(RunStrings.CapToast), PickCount);
                Changed?.Invoke();
                return;
            }
            _selected.Add(race);
            Changed?.Invoke();
        }

        //# 카드 위에 포인터가 올라옴 — 값이 바뀔 때만 Changed. 후보 밖 종족은 무시.
        public void SetHover(ERace race)
        {
            if (_db.IsRunRace(race) == false || _hover == race)
                return;
            _hover = race;
            Changed?.Invoke();
        }

        //# 포인터가 그 카드를 떠남 — 다른 카드로 이미 넘어갔으면(enter 가 exit 보다 먼저 온 경우) 그대로 둔다.
        public void ClearHover(ERace race)
        {
            if (_hover != race)
                return;
            _hover = null;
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
                    PositionText = selected ? PosName(pickIndex) : string.Empty,
                });
            }
            return cards;
        }

        //# 위치 그룹 태그 — 고른 순서 k 마다 pickCount 개. 고름 "{위치} · {몬스터}", 다음 자리 "다음 자리 · {위치}", 빈 자리 위치만(§3.2).
        public List<RunPositionTagData> BuildPositionTags()
        {
            List<RunPositionTagData> tags = new List<RunPositionTagData>();
            for (int k = 0; k < PickCount; ++k)
            {
                bool filled = k < _selected.Count;
                bool next = k == _selected.Count;
                string text = PosName(k);
                if (filled)
                {
                    IReadOnlyList<EMonster> members = _formation.MonstersOf(_selected[k]);
                    if (members.Count > 0)
                    {
                        text = string.Format(_text(RunStrings.SlotTag), PosName(k), ColoredName(members[0]));
                    }
                }
                else if (next)
                {
                    text = string.Format(_text(RunStrings.NextSlotTag), PosName(k));
                }
                tags.Add(new RunPositionTagData { PickIndex = k, IsNext = next, Text = text });
            }
            return tags;
        }

        //# 마커 6개 → 둥지 번호(슬롯). 위쪽 왼/오 = 3·2, 양옆 왼/오 = 4·1, 아래쪽 왼/오 = 5·6 (§2.1, Battle.unity 스포너 좌표).
        private static readonly int[] MarkerSlots = { 3, 2, 4, 1, 5, 6 };
        //# 미선택 고리 중립색 #8E98AD (§2.1)
        private static readonly Color NeutralRing = new Color(0.557f, 0.596f, 0.678f, 1f);

        public int MarkerCount => MarkerSlots.Length;

        //# 전장 미리보기 마커 6개 — 고른 종은 Filled, 다음 그룹(그룹 == 고른 수)은 Next, 그 그룹에서 호버 중인 미선택 종족은 Preview, 나머지 Empty.
        //# 그룹은 RunConfig_Nest 의 pickIndex 그대로이고 호버 종족은 SetHover 로 받는다(터치 기기는 호버 없음 → Preview 없음).
        public List<RunNestMarkerData> BuildNestMarkers()
        {
            ERace?[] nests = RunNestLayout.Preview(_selected, _db.Races, PickCount, _db.NestMap);
            ERace? ghost = _hover.HasValue && _selected.Contains(_hover.Value) == false && _selected.Count < PickCount ? _hover : null;
            List<RunNestMarkerData> markers = new List<RunNestMarkerData>();
            foreach (int slot in MarkerSlots)
            {
                int group = GroupOfSlot(slot);
                ERace? filled = slot - 1 < nests.Length ? nests[slot - 1] : null;
                bool isNext = group >= 0 && group == _selected.Count;
                RunNestMarkerData marker = new RunNestMarkerData { State = isNext ? ERunNestMarkerState.Next : ERunNestMarkerState.Empty, Group = group, RingColor = NeutralRing };
                if (filled.HasValue)
                {
                    ApplyMarker(marker, ERunNestMarkerState.Filled, filled.Value);
                }
                else if (isNext && ghost.HasValue)
                {
                    ApplyMarker(marker, ERunNestMarkerState.Preview, ghost.Value);
                }
                markers.Add(marker);
            }
            return markers;
        }

        //# 마커를 누르면 그 마커에 선 종족을 해제한다(기존 Toggle 경로). 빈 자리·Preview·범위 밖은 무시.
        public void UnpickMarker(int markerIndex)
        {
            List<RunNestMarkerData> markers = BuildNestMarkers();
            if (markerIndex < 0 || markerIndex >= markers.Count || markers[markerIndex].State != ERunNestMarkerState.Filled)
                return;
            Toggle(markers[markerIndex].Race);
        }

        private void ApplyMarker(RunNestMarkerData marker, ERunNestMarkerState state, ERace race)
        {
            IReadOnlyList<EMonster> members = _formation.MonstersOf(race);
            if (members.Count == 0)
                return;
            marker.State = state;
            marker.Race = race;
            marker.Monster = members[0];
            marker.RingColor = SpeciesVisual.SpeciesGlowColor(members[0]);
        }

        //# 둥지 번호(슬롯)의 위치 그룹(= RunConfig_Nest 의 pickIndex), 행이 없으면 -1.
        private int GroupOfSlot(int slot)
        {
            foreach (RunConfig_NestRow row in _db.NestMap)
            {
                if (row != null && row.slot == slot)
                    return row.pickIndex;
            }
            return -1;
        }

        //# TMP 리치 텍스트 — 몬스터 이름을 종족 색 굵게.
        private static string ColoredName(EMonster monster)
        {
            return "<b><color=#" + ColorUtility.ToHtmlStringRGB(SpeciesVisual.SpeciesGlowColor(monster)) + ">" + SpeciesVisual.SpeciesName(monster) + "</color></b>";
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
                SubtitleText = _text(RunStrings.HeroSubtitle),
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

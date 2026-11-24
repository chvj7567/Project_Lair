using System;

namespace Lair.Data
{
    //# 런 시작 종족 편성 + 영혼 슬롯 JSON row (run-start-formation-soul-slot §8). 순수 데이터 — 파일명 = EData 값명. 선택적 관계는 별도 row, sentinel 없음.

    //# RunConfig.json (단일 객체) — 핵심 엔티티: 런 시작 전역 규칙. startStageLinear 는 Stage 로 가는 필수 1:1 직접 필드.
    [Serializable]
    public class RunConfigRow
    {
        public int pickCount;          //# 고를 종족 수(3)
        public int nestsPerRace;       //# 종족당 둥지 수(2) — pickCount x nestsPerRace == 스포너 수
        public int startStageLinear;   //# 런 첫 전투의 선형 스테이지 번호(1 = 1-1)
    }

    //# Race_Run.json — Race 의 선택적 관계: 이 종족은 "런 시작 후보". 후보인 종족만 행 존재. PK race.
    [Serializable]
    public class Race_RunRow
    {
        public string race;   //# ERace 값명
        public int order;     //# 정렬 기준(유일, 오름차순)
    }

    //# SoulGrade.json — 핵심 엔티티: 영혼 등급 하나(1~7).
    [Serializable]
    public class SoulGradeRow
    {
        public int grade;
        public int nameKey;        //# Strings_Ko
        public int weight;         //# 추첨 가중치(합 100)
        public float effectMul;    //# 효과 배율(중립 등급 = 1.0)
        public string colorHex;    //# "#rrggbb"
    }

    //# SoulSlot.json (단일 객체) — 핵심 엔티티: 영혼 슬롯 전역 규칙. neutralGrade 는 SoulGrade 로 가는 필수 1:1 직접 필드.
    [Serializable]
    public class SoulSlotRow
    {
        public int startShards;
        public int neutralGrade;
        public float reelSeconds;
    }

    //# SoulSlot_Spin.json — SoulSlot 의 관계: 회전 횟수별 비용. 그룹이 하나뿐이라 단일 키 spinIndex.
    [Serializable]
    public class SoulSlot_SpinRow
    {
        public int spinIndex;   //# 1부터 연속
        public int cost;
    }

    //# Card_GradeScale.json — Card 의 선택적 관계: 등급이 바꾸는 수치(행이 있는 (카드, 수치)만 영향). 복합키 cardId + paramKey.
    [Serializable]
    public class Card_GradeScaleRow
    {
        public string cardId;
        public string paramKey;
        public string mode;   //# ECardGradeScaleMode 값명
    }

    //# Card_SpeciesAll.json — Card 의 선택적 관계(종 의존 카드만 행 존재). 복합키 cardId + monster. 의미는 all-of(Card_SpeciesRow 와 같은 모양).
    [Serializable]
    public class Card_SpeciesAllRow
    {
        public string cardId;
        public string monster;
    }

    //# RunDatabase.Build 입력 묶음.
    public class RunDataSet
    {
        public RunConfigRow Config;
        public Race_RunRow[] Races;
        public SoulGradeRow[] Grades;
        public SoulSlotRow Slot;
        public SoulSlot_SpinRow[] Spins;
        public Card_GradeScaleRow[] Scales;
        public Card_SpeciesAllRow[] SpeciesAll;
    }
}

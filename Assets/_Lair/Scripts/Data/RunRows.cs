using System;

namespace Lair.Data
{
    //# 런 시작 종족 편성 + 영혼 슬롯 JSON row (run-start-formation-soul-slot §8). 순수 데이터 — 파일명 = EData 값명. 선택적 관계는 별도 row, sentinel 없음.

    //# RunConfig.json (단일 객체) — 핵심 엔티티: 런 시작 전역 규칙. startStageLinear 는 Stage 로 가는 필수 1:1 직접 필드.
    [Serializable]
    public class RunConfigRow
    {
        public int pickCount;          //# 고를 종족 수(3)
        public int startStageLinear;   //# 런 첫 전투의 선형 스테이지 번호(1 = 1-1)
        public float battleSeconds;        //# 전투 제한 시간
        public float[] cardHpThresholds;   //# 1.0 이면 전투 시작 제시, 그 외는 그 영웅 HP 비율에서 제시(내림차순)
        public int offerCount;             //# 한 번에 제시하는 카드 수
        public int[] growthCardCounts;     //# 성장 등급 2~5 에 필요한 보유 카드 수
        public float heroHpBase;           //# 영웅 HP 배율 = base + step x (n-1)
        public float heroHpStep;
        public float heroPowerBase;
        public float heroPowerStep;
        public int relicMerchantChance;    //# 상점이 열릴 때 유물 상인이 나타날 확률(0~100 %). 보장 장치 없음
        public float bossHpMul;            //# 챕터 5번째 스테이지 HP 추가 배율
        public int joinCardsMin;           //# 영입으로 처음 합류한 몬스터에게 더하는 보유 카드 수(합류 보정)의 하한
        public int joinGuaranteeCount;     //# 새로 합류한 몬스터마다 다음 전투 첫 제시에 고정하는 카드 칸 수
    }

    //# RunSpeciesBonus.json — 핵심 엔티티: 출전 종류 수별 팀 강화(보너스가 있는 수만 행 존재). PK speciesCount.
    [Serializable]
    public class RunSpeciesBonusRow
    {
        public int speciesCount;   //# 출전 몬스터 종류 수(둥지 1곳 이상)
        public float hpMul;        //# 출전 몬스터 전부의 HP 배율(1 이상)
        public float powerMul;     //# 출전 몬스터 전부의 공격력 배율(1 이상)
    }

    //# RunConfig_Nest.json — RunConfig 의 관계: 고른 순서(pickIndex) -> 둥지 번호(slot). 복합키 pickIndex+slot. 종족당 둥지 수는 pickIndex 별 행 수로 파생.
    [Serializable]
    public class RunConfig_NestRow
    {
        public int pickIndex;   //# 0..pickCount-1 (고른 순서)
        public int slot;        //# 둥지 번호 1~6
    }

    //# RunConfig_StageCap.json (0~1행) — RunConfig 의 선택적 관계: 런이 끝나는 스테이지. 상한이 있을 때만 행 존재.
    [Serializable]
    public class RunConfig_StageCapRow
    {
        public int lastStageLinear;   //# 이 선형 번호를 이기면 런 클리어
    }

    //# HeroArchetype_RunHint.json — HeroArchetype 의 선택적 관계: 런 시작 화면의 강한/약한 조합 힌트. 힌트를 쓴 영웅만 행 존재. PK heroId.
    [Serializable]
    public class HeroArchetype_RunHintRow
    {
        public string heroId;
        public int strongKey;   //# Strings_Ko — 강한 조합
        public int weakKey;     //# Strings_Ko — 약한 조합
    }

    //# HeroSkill_Desc.json — HeroSkill 의 선택적 관계: 스킬 한두 줄 설명. 설명을 쓴 스킬만 행 존재. PK skillId.
    [Serializable]
    public class HeroSkill_DescRow
    {
        public string skillId;   //# EHeroSkill 값명
        public int descKey;      //# Strings_Ko
    }

    //# Race_Run.json — Race 의 선택적 관계: 이 종족은 "런 시작 후보". 후보인 종족만 행 존재. PK race.
    [Serializable]
    public class Race_RunRow
    {
        public string race;   //# ERace 값명
        public int order;     //# 정렬 기준(유일, 오름차순)
        public string iconBgHex;   //# 런 카드 아이콘 바탕색 "#RRGGBB"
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
        public RunConfig_NestRow[] Nests;
        //# null·빈 배열이면 상한 없음. 파일 누락은 로더가 거른다.
        public RunConfig_StageCapRow[] StageCap;
        public HeroArchetype_RunHintRow[] Hints;
        public HeroSkill_DescRow[] SkillDescs;
        public Race_RunRow[] Races;
        public SoulGradeRow[] Grades;
        public SoulSlotRow Slot;
        public SoulSlot_SpinRow[] Spins;
        public Card_GradeScaleRow[] Scales;
        public Card_SpeciesAllRow[] SpeciesAll;
        public RunCardDataSet Cards;
        //# null 이면 상점 없음(RunDatabase.Shop = null).
        public RunShopDataSet Shop;
        //# null·빈 배열이면 종류 보너스 없음.
        public RunSpeciesBonusRow[] SpeciesBonus;
    }
}

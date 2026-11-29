using System;

namespace Lair.Data
{
    //# 카드로 키우는 런 JSON row (run-roguelike-build §9). 순수 데이터 — 파일명 = EData 값명. 선택적 관계는 별도 row, sentinel 없음.

    //# RunCardCategory.json — 핵심 엔티티: 분류별 제시 규칙.
    [Serializable]
    public class RunCardCategoryRow
    {
        public string category;        //# ERunCardCategory 값명
        public int offerWeight;
        public int minSpeciesCards;    //# 대상 몬스터별 필요한 보유 카드 수
    }

    //# RunCard.json — 핵심 엔티티: 런 카드 1장. PK cardId.
    [Serializable]
    public class RunCardRow
    {
        public string cardId;
        public string category;     //# ERunCardCategory 값명
        public string targetKind;   //# ERunTarget 값명
        public int nameKey;         //# Strings_Ko
        public int descKey;         //# Strings_Ko — {n} = opIndex n 의 수치
    }

    //# RunCard_Species.json — 선택적 관계: 대상 몬스터가 정해진 카드(2행 = 조합). 복합키 cardId + race.
    [Serializable]
    public class RunCard_SpeciesRow
    {
        public string cardId;
        public string race;   //# ERace 값명
    }

    //# RunCard_Limit.json — 선택적 관계: 중복 상한이 있는 카드.
    [Serializable]
    public class RunCard_LimitRow
    {
        public string cardId;
        public int maxStack;
    }

    //# RunCard_Op.json — 관계: 효과 한 줄. 복합키 cardId + opIndex.
    [Serializable]
    public class RunCard_OpRow
    {
        public string cardId;
        public int opIndex;
        public string op;     //# ERunOp 값명
        public float value;
    }

    //# RunCard_Op_Race.json — 선택적 관계: 조합에서 한 몬스터에만 거는 효과 줄.
    [Serializable]
    public class RunCard_Op_RaceRow
    {
        public string cardId;
        public int opIndex;
        public string race;
    }

    //# RunCard_ShotFx.json — 선택적 관계: 발사 연출이 붙는 카드.
    [Serializable]
    public class RunCard_ShotFxRow
    {
        public string cardId;
        public string fx;   //# EVisual 값명
    }

    //# RunCard_Icon.json — 선택적 관계: 아이콘 그림이 있는 카드. PK cardId.
    [Serializable]
    public class RunCard_IconRow
    {
        public string cardId;
        public string icon;   //# ERunCardIcon 값명
    }

    //# RunCard_IconSymbol.json — 선택적 관계: 대상 몬스터가 없는 카드의 기호 아이콘.
    [Serializable]
    public class RunCard_IconSymbolRow
    {
        public string cardId;
        public string symbol;   //# ERunCardSymbol 값명
    }

    //# RunSecret.json — 핵심 엔티티: 숨은 능력 1개. PK secretId.
    [Serializable]
    public class RunSecretRow
    {
        public string secretId;
        public string race;    //# 조건 판정·보상 대상
        public int nameKey;
        public int descKey;
    }

    //# RunSecret_Condition.json — 관계: 조건 한 줄(모두 충족). 복합키 secretId + conditionIndex.
    [Serializable]
    public class RunSecret_ConditionRow
    {
        public string secretId;
        public int conditionIndex;
        public string kind;   //# ERunSecretCondition 값명
        public int value;
    }

    //# RunSecret_Condition_Card.json — 선택적 관계: 특정 카드를 가리키는 조건 줄.
    [Serializable]
    public class RunSecret_Condition_CardRow
    {
        public string secretId;
        public int conditionIndex;
        public string cardId;
    }

    //# RunSecret_Reward.json — 관계: 보상 효과 한 줄. 복합키 secretId + rewardIndex.
    [Serializable]
    public class RunSecret_RewardRow
    {
        public string secretId;
        public int rewardIndex;
        public string op;     //# ERunOp 값명
        public float value;
    }

    //# RunCardDatabase 입력 묶음.
    public class RunCardDataSet
    {
        public RunCardCategoryRow[] Categories;
        public RunCardRow[] Cards;
        public RunCard_SpeciesRow[] Species;
        public RunCard_LimitRow[] Limits;
        public RunCard_OpRow[] Ops;
        public RunCard_Op_RaceRow[] OpRaces;
        public RunCard_ShotFxRow[] ShotFx;
        public RunCard_IconRow[] Icons;
        public RunCard_IconSymbolRow[] IconSymbols;
        public RunSecretRow[] Secrets;
        public RunSecret_ConditionRow[] Conditions;
        public RunSecret_Condition_CardRow[] ConditionCards;
        public RunSecret_RewardRow[] Rewards;
    }
}

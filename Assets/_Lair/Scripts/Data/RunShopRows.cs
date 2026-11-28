using System;

namespace Lair.Data
{
    //# 런 상점·티어 강타·유물 상인 JSON row (run-roguelike-build §9). 순수 데이터 — 파일명 = EData 값명. 선택적 관계는 별도 row, sentinel 없음.

    //# RunShop.json (단일 객체) — 핵심 엔티티: 상점 전역 규칙.
    [Serializable]
    public class RunShopRow
    {
        public int generalSlotCount;     //# 일반 칸 수
        public int recruitSlotCount;     //# 영입 칸 수(0 = 영입 없음)
        public int recruitPrice;
        public int recruitNewWeight;     //# 출전하지 않은 몬스터 가중치
        public int recruitOwnedWeight;   //# 출전 중인 몬스터 가중치
        public int refreshBaseCost;      //# 첫 새로고침 비용
        public int refreshStepCost;      //# 같은 방문에서 새로고침마다 추가
        public int clearCoins;           //# 클리어 기본 엽전
        public int coinsPer10Sec;        //# 남은 10초당 추가 엽전
    }

    //# RunShopItem.json — 핵심 엔티티: 일반 칸 상품 1종. 가격은 Price·TierPrice 중 정확히 하나가 정한다.
    [Serializable]
    public class RunShopItemRow
    {
        public string itemId;
        public string kind;     //# ERunShopKind 값명
        public int weight;      //# 진열 가중치
        public int nameKey;     //# Strings_Ko
        public int descKey;     //# Strings_Ko
    }

    //# RunShopItem_Price.json — 선택적 관계: 단일 가격 상품.
    [Serializable]
    public class RunShopItem_PriceRow
    {
        public string itemId;
        public int price;
    }

    //# RunShopItem_TierPrice.json — 선택적 관계: 티어 단계별 가격(TierUp). 복합키 itemId + tier.
    [Serializable]
    public class RunShopItem_TierPriceRow
    {
        public string itemId;
        public int tier;    //# 1~3 연속
        public int price;
    }

    //# RunShopItem_TierEffect.json — 선택적 관계: 티어 단계별 강타 규칙(TierUp). 복합키 itemId + tier. 단계별 절댓값.
    [Serializable]
    public class RunShopItem_TierEffectRow
    {
        public string itemId;
        public int tier;
        public int baseHits;        //# 종별 hitsScale 을 곱해 반올림하기 전 기준 횟수
        public float extraRatio;    //# u — 강타 추가 배율 기준
    }

    //# RunShopItem_Value.json — 선택적 관계: 수치가 있는 상품.
    [Serializable]
    public class RunShopItem_ValueRow
    {
        public string itemId;
        public float value;
    }

    //# RunShopItem_NestLimit.json — 선택적 관계: 둥지당 구매 한도가 있는 상품.
    [Serializable]
    public class RunShopItem_NestLimitRow
    {
        public string itemId;
        public int maxPerNest;
    }

    //# Race_Run_Strike.json — Race_Run 의 필수 1:1 관계: 런에 나오는 종마다 정확히 1행. 강타 이름·보정. PK race.
    [Serializable]
    public class Race_Run_StrikeRow
    {
        public string race;         //# ERace 값명
        public float hitsScale;     //# 횟수 보정
        public float powerFactor;   //# 추가 배율 보정
        public int nameKey;         //# Strings_Ko — 강타 이름
    }

    //# RunRelic.json — 핵심 엔티티: 런 전용 유물 1개. 가격·가중치·효과 종류는 필수 1:1 이라 직접 필드. PK relicId.
    [Serializable]
    public class RunRelicRow
    {
        public string relicId;
        public string effectKind;   //# ERelicEffectKind 값명(HeroBurn·HeroAttackDown·MonsterStat·SpawnPrelude)
        public int price;
        public int weight;
        public int nameKey;
        public int descKey;
    }

    //# RunRelic_Param.json — 관계: 유물 효과 수치 한 줄. 복합키 relicId + paramKey.
    [Serializable]
    public class RunRelic_ParamRow
    {
        public string relicId;
        public string paramKey;
        public float value;
    }

    //# RunShopDatabase 입력 묶음.
    public class RunShopDataSet
    {
        public RunShopRow Shop;
        public RunShopItemRow[] Items;
        public RunShopItem_PriceRow[] Prices;
        public RunShopItem_TierPriceRow[] TierPrices;
        public RunShopItem_TierEffectRow[] TierEffects;
        public RunShopItem_ValueRow[] Values;
        public RunShopItem_NestLimitRow[] NestLimits;
        public Race_Run_StrikeRow[] Strikes;
        public RunRelicRow[] Relics;
        public RunRelic_ParamRow[] RelicParams;
    }
}

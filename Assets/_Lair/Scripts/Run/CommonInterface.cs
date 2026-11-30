using System;
using System.Collections.Generic;
using Lair.Data;

namespace Lair.RunMode
{
    //# Rule 02 §9 — Run 도메인의 공용 인터페이스 단일 파일 (run-roguelike-build §11.2).

    //# 영혼 슬롯 추첨 난수 — 0~99 정수 하나. 시드 고정 구현으로 테스트가 결과를 지정한다.
    public interface ISoulRandom
    {
        int NextPercent();
    }

    //# 한 판의 런 상태(메모리 전용). 전투·결과 소비자는 이 인터페이스만 본다. MetaProfile 과 무관 — 저장·클라우드 없음.
    public interface IRunSession
    {
        //# 출전 종족 — 고른 순서 그대로(정렬 안 함). 시작에 고른 3종만이며 영입으로 늘지 않는다.
        IReadOnlyList<ERace> SelectedRaces { get; }

        //# 이 런에 한 번이라도 합류한 몬스터 — 시작 3종 + 영입으로 처음 합류한 순서. 둥지가 0곳이 돼도 남는다(카드·성장 보존).
        IReadOnlyList<ERace> JoinedRaces { get; }

        //# 둥지가 1곳 이상인 몬스터 종류 수 — 종류 보너스·영입 칸 판정용.
        int ActiveRaceCount { get; }

        //# 다음 전투 첫 제시에서 카드 1장을 보장받을 새 합류 몬스터(영입한 순서).
        IReadOnlyList<ERace> PendingJoinRaces { get; }

        //# 둥지 1~6(인덱스 0~5)의 종족 — RunNestLayout.Assign 결과.
        IReadOnlyList<ERace> NestRace { get; }

        //# 둥지별 강화 티어. 이번 범위는 전부 0.
        IReadOnlyList<int> NestTiers { get; }

        int SoulShards { get; }

        //# 획득 카드(획득 순).
        IReadOnlyList<RunPick> Picks { get; }

        //# 현재 스테이지 선형 번호(시작 1 = 1-1).
        int StageLinear { get; }

        //# 카드 제시 난수의 런 시드.
        int RunSeed { get; }

        int Coins { get; }

        //# 다시 뽑기권.
        int Rerolls { get; }

        //# 깨어난 숨은 능력 ID(깨어난 순).
        IReadOnlyList<string> AwakenedSecrets { get; }

        //# 둥지 인덱스별 증원 상품으로 늘어난 동시 출력 수(합).
        IReadOnlyList<int> NestOutputBonus { get; }

        //# 둥지 인덱스별 가속 상품 구매 횟수.
        IReadOnlyList<int> NestHasteCount { get; }

        //# 보유한 런 유물 ID(산 순서).
        IReadOnlyList<string> OwnedRelicIds { get; }

        //# 이 런의 상점 방문 수(첫 방문 = 1).
        int ShopVisitCount { get; }

        //# 구매 0건으로 닫은 상점 방문의 연속 수(구매 1건이면 0, 숨은 능력 판정용).
        int ShopSkipStreak { get; }

        //# 몬스터 단위 강화 티어(0~RunShopDatabase.MaxTier, 기본 0).
        int TierOf(ERace race);

        //# 그 몬스터의 보유 카드 수 — 그 몬스터가 대상인 획득(조합은 두 몬스터 모두 +1, 채움 0).
        int CardCountOf(ERace race);

        //# 같은 (카드, 대상) 획득 수 — 중복 상한·중첩 배지.
        int PickCountOf(string cardId, ERace? race);

        int NestCountOf(ERace race);

        //# 잔액이 충분하면 차감하고 true, 부족하면 변경 없이 false. 같은 프레임 동기 처리(연타 이중 차감 방지).
        bool TrySpendShards(int amount);

        //# race null = Team·조합. rolled = 룰렛 결과가 적용된 획득.
        void RecordPick(string cardId, ERace? race, int grade, bool rolled = false);

        void AddCoins(int amount);
        void AddShards(int amount);

        //# 잔액이 충분하면 차감하고 true, 부족하면 변경 없이 false.
        bool TrySpendCoins(int amount);

        //# 둥지 한 곳의 동시 출력 증가분을 더한다(범위 밖 인덱스는 무시).
        void AddNestOutput(int nestIndex, int amount);
        void AddNestHaste(int nestIndex);

        //# 둥지 한 곳의 몬스터를 race 로 바꾼다(증원·가속은 둥지에 남는다). 범위 밖이거나 이미 그 몬스터면 거절.
        //# 그 몬스터가 이 런에 처음 합류하면 합류 보정(보유 카드 수 가산)을 계산하고 합류 보장을 대기에 올린다.
        bool RecruitNest(int nestIndex, ERace race);

        //# 합류 보장을 소멸시킨다 — 보장이 걸린 첫 제시를 마친 뒤 호출.
        void ConsumeJoinGuarantees();

        //# 티어 +1. 이미 최대면 거절(false).
        bool AdvanceTier(ERace race);

        //# 상점 방문을 연다 — 열린 방문이 있으면 새로 세지 않고 그 번호를 돌려준다. 첫 방문 = 1.
        int BeginShopVisit();

        //# 방문을 닫는다. boughtAnything 이 거짓이면 ShopSkipStreak +1, 참이면 0. 열린 방문이 없으면 무시.
        void CloseShopVisit(bool boughtAnything);

        //# 그 방문의 유물 상인 판정 기록 — 아직 판정하지 않았으면 null.
        RunMerchantRoll? MerchantRollOf(int visit);

        //# 방문마다 1회만 기록한다. 이미 있으면 거절(false).
        bool RecordMerchantRoll(int visit, bool appeared, string relicId);

        void AddRelic(string relicId);
        void AddRerolls(int amount);
        bool TryUseReroll();
        void MarkAwakened(string secretId);

        //# 다음 판 인계 — StageLinear++ 만 하고 나머지는 보존한다.
        void AdvanceStage();
    }

    //# 런 상점 한 번의 방문 (run-roguelike-build §5, §11.2). 구매·새로고침은 같은 프레임 동기 처리. 영입 칸은 슬라이스 2B.
    public interface IRunShop
    {
        //# 일반 칸(진열 순서). 칸마다 1회 구매.
        IReadOnlyList<RunShopSlot> Items { get; }

        //# 영입 칸(서로 다른 몬스터). recruitSlotCount 가 0 이거나 후보가 없으면 빈 목록. 새로고침마다 다시 뽑는다.
        IReadOnlyList<RunRecruitSlot> Recruits { get; }

        //# 유물 칸 — 상인이 오지 않은 방문은 null. 새로고침으로 바뀌지 않는다.
        RunShopRelicSlot MerchantRelic { get; }

        int RefreshCost { get; }

        //# TierUp 이 아닌 일반 칸 구매. nestIndex 는 둥지 인덱스(0~5) — 증원·가속만 쓰고 나머지는 무시.
        bool TryBuy(int index, int nestIndex);

        //# TierUp 칸 전용 — 둥지 선택 없음. 성공 시 티어 +1(다음 전투부터 적용).
        bool TryBuyTier(int index);

        bool TryBuyRelic();

        //# 영입 칸 구매 — nestIndex(0~5) 둥지의 몬스터를 그 칸의 몬스터로 바꾼다. 이미 그 몬스터인 둥지·부족한 엽전은 거절.
        bool TryRecruit(int index, int nestIndex);

        //# 영입 칸을 그 둥지에 쓸 수 있는가(범위·이미 같은 몬스터·구매 여부) — 엽전은 보지 않는다. 둥지 선택 UI 의 활성 판정용.
        bool CanRecruit(int index, int nestIndex);

        //# 일반 칸을 그 둥지에 적용할 수 있는가(둥지 한도·강화 카드 자격) — 엽전은 보지 않는다. 둥지 선택 UI 의 활성 판정용.
        bool CanBuy(int index, int nestIndex);

        //# 일반 칸을 다시 뽑는다(유물 칸 불변).
        bool TryRefresh();

        //# 방문을 닫는다(빈손 연속 기록). 여러 번 불러도 한 번만 반영.
        void Close();
    }

    //# 런 상점 화면 — UI 단계가 구현해 RunShopFlow.Presenter 에 등록한다. 등록이 없으면 전투 종료 흐름은 상점 없이 기존 그대로.
    public interface IRunShopPresenter
    {
        //# shop 을 화면에 연다. 구매·새로고침은 shop 으로 처리하고, [다음 전투] 를 누르면 onNextBattle 을 한 번 호출한다
        //# (방문 닫기·스테이지 진행·전투 씬 재로드는 onNextBattle 이 맡으므로 화면은 shop.Close() 를 부르지 않는다).
        void Open(IRunShop shop, IRunSession session, Action onNextBattle);
    }

    //# 영혼 슬롯 상태 머신 — View/VM 은 이것만 바라본다. 카드는 제시 칸 인덱스로 가리킨다(같은 템플릿이 몬스터별로 함께 제시될 수 있다).
    public interface ISoulSlotService
    {
        event Action Changed;

        //# 이번 선택이 슬롯을 쓸 수 있는가. false 면 전 입력이 거절된다.
        bool IsEnabled { get; }

        ESoulSlotState State { get; }
        int? Target { get; }
        int SpinCount { get; }
        int Shards { get; }

        //# 다음 회전 비용 — 더 못 돌리면 -1.
        int NextSpinCost { get; }

        //# 가장 최근 확정 결과 등급 — 아직 돌리지 않았으면 null.
        int? RevealedGrade { get; }

        //# 등급 영향이 있는 카드이고 슬롯이 켜져 있는가.
        bool IsTargetable(int index);

        //# 지금 돌릴 수 있는가(상태·대상·비용·잔액 모두 충족).
        bool CanSpin { get; }

        //# 이 카드를 획득하면 적용될 등급 — 대상 + 회전 결과가 있을 때만 그 결과, 아니면 중립 등급.
        int GradeOf(int index);

        bool TryTarget(int index);
        bool TrySpin();

        //# 릴 연출이 끝났음을 알린다(Spinning → Revealed). 결과는 TrySpin 시점에 이미 확정돼 있다.
        void CompleteSpin();

        //# 획득 확정(1회). 성공하면 grade 에 적용 등급을 돌려주고 슬롯이 켜져 있으면 RunSession 에 기록한다.
        bool TryCommit(int index, out int grade);
    }

    //# 런 카드·숨은 능력 효과가 전투에 닿는 표면 — BattleController 가 구현하고 RunCardApplier 만 쓴다.
    public interface IRunBattleEffects
    {
        void RegisterMonsterTypeBuff(EMonster type, EMonsterStatKind stat, float multiplier);
        void IncrementSpawnerOutput(EMonster type);
        void ScaleSpawnerPeriodForType(EMonster type, float mul);
        void ReplaceSpawnerOutput(EMonster from, EMonster to);
        //# 보이는 크기만 곱한다(콜라이더 불변).
        void ScaleRunMonsterSize(EMonster species, float mul);
        void SetRunShotFx(EMonster species, EVisual fx);
        void SetRunTraitTier(EMonster species, int tier);
        //# 영웅 독 최대 중첩 +bonus (필드 역병귀 소급 포함, PoisonStackAdd).
        void AddPlagueToxinMaxStack(int bonus);
    }
}

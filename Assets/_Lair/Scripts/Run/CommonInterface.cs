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
        //# 출전 종족 — 고른 순서 그대로(정렬 안 함).
        IReadOnlyList<ERace> SelectedRaces { get; }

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

        //# 런에서 끝난 카드 제시 수(§4.5 변신 보장 판정).
        int OfferCount { get; }

        //# 변신이 한 번이라도 제시됐는가.
        bool EvolveOffered { get; }

        //# 깨어난 숨은 능력 ID(깨어난 순).
        IReadOnlyList<string> AwakenedSecrets { get; }

        //# 그 몬스터의 보유 카드 수 — 그 몬스터가 대상인 획득(조합은 두 몬스터 모두 +1, 채움 0).
        int CardCountOf(ERace race);

        //# 같은 (카드, 대상) 획득 수 — 중복 상한·중첩 배지.
        int PickCountOf(string cardId, ERace? race);

        int NestCountOf(ERace race);

        //# 잔액이 충분하면 차감하고 true, 부족하면 변경 없이 false. 같은 프레임 동기 처리(연타 이중 차감 방지).
        bool TrySpendShards(int amount);

        //# race null = Team·조합.
        void RecordPick(string cardId, ERace? race, int grade);

        void CountOffer();
        void MarkEvolveOffered();
        void AddCoins(int amount);
        void AddRerolls(int amount);
        bool TryUseReroll();
        void MarkAwakened(string secretId);

        //# 다음 판 인계 — StageLinear++ 만 하고 나머지는 보존한다.
        void AdvanceStage();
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
    }
}

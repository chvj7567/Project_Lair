using System;
using System.Collections.Generic;
using Lair.Data;

namespace Lair.RunMode
{
    //# Rule 02 §9 — Run(런 시작 종족 편성 + 영혼 슬롯) 도메인의 공용 인터페이스 단일 파일 (run-start-formation-soul-slot §10).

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

        //# 획득 패시브와 획득 시 등급(획득 순).
        IReadOnlyList<(ECardId card, int grade)> PassivePicks { get; }

        //# 현재 스테이지 선형 번호(시작 1 = 1-1).
        int StageLinear { get; }

        //# 잔액이 충분하면 차감하고 true, 부족하면 변경 없이 false. 같은 프레임 동기 처리(연타 이중 차감 방지).
        bool TrySpendShards(int amount);

        void RecordPick(ECardId card, int grade);

        //# 다음 판 인계 — StageLinear++ 만 하고 조각·패시브·둥지 배정·티어는 보존한다 (§5.6).
        void AdvanceStage();
    }

    //# 영혼 슬롯 상태 머신 (§7.3). View/VM 은 이것만 바라본다 — 모든 입력은 가드가 내부에 있어 연타해도 차감·획득이 1회다.
    public interface ISoulSlotService
    {
        event Action Changed;

        //# 이번 선택이 슬롯을 쓸 수 있는가(패시브 선택). 액티브는 false — 전 입력이 거절된다.
        bool IsEnabled { get; }

        ESoulSlotState State { get; }
        ECardId? Target { get; }
        int SpinCount { get; }
        int Shards { get; }

        //# 다음 회전 비용 — 더 못 돌리면 -1.
        int NextSpinCost { get; }

        //# 가장 최근 확정 결과 등급 — 아직 돌리지 않았으면 null.
        int? RevealedGrade { get; }

        //# 등급 영향이 있는 카드이고 이번 선택에 포함돼 있는가.
        bool IsTargetable(ECardId card);

        //# 지금 돌릴 수 있는가(상태·대상·비용·잔액 모두 충족).
        bool CanSpin { get; }

        //# 이 카드를 획득하면 적용될 등급 — 대상 + 회전 결과가 있을 때만 그 결과, 아니면 중립 등급.
        int GradeOf(ECardId card);

        bool TryTarget(ECardId card);
        bool TrySpin();

        //# 릴 연출이 끝났음을 알린다(Spinning → Revealed). 결과는 TrySpin 시점에 이미 확정돼 있다.
        void CompleteSpin();

        //# 획득 확정(1회). 성공하면 grade 에 적용 등급을 돌려주고 패시브면 RunSession 에 기록한다.
        bool TryCommit(ECardId card, out int grade);
    }
}

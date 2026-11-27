# 카드로 키우는 런 로그라이크 (구현용 기획서)

2026-11-27 · game-designer · 사용자용 가이드: `run-roguelike-build.html` · 합의용 목업: `.mockups/run-roguelike-build.html` · 기반 문서: `run-start-formation-soul-slot.md`(런 시작·영혼 슬롯)

> **대체 (2026-11-27 승인 게이트 수정)**: 런 전투 화면은 챕터(방어하기) 전투 화면을 쓰고 카드 선택은 모달 팝업이다(§6.6). 이 문서는 `run-battle-ui-mockup.md`(사용자용 HTML 포함) **전체**와 `run-start-formation-soul-slot.md` 의 §6(PC 전투 화면)·게이트 RS18·RS24 를 대체한다. 두 파일은 고치지 않는다.

## 0. 헤더

- **목표**: 게임의 중심을 "매 판 풋내기에서 시작해 카드와 상점으로 몬스터를 키우는 런"으로 바꾼다.
- **검증 가설**
  - H1: 무작위 카드(변신·조합)와 우연한 숨은 능력 발견이 판마다 다른 몬스터를 만들고, 그 차이 때문에 한 런을 더 하고 싶어진다.
  - H2: "전투 중 카드 = 운, 상점 = 선택"의 역할 분리가 두 번의 서로 다른 결정으로 느껴진다.
  - H3: 영구 능력치 없이도 카드 누적만으로 스테이지가 이어지는 난이도 곡선을 넘을 수 있다.
- **현재 단계 범위 적합성**: **범위 밖(승격 필요)**. 사용자가 게임 방식 변경을 요청했고, 구현 착수에는 §13 의 CLAUDE.md §8 승격 승인이 필요하다. 이 문서의 상세 구현 명세는 **시험판(슬라이스 1·2)** 에 한정한다. 슬라이스 3~6 은 방향만 정의하며 각각 별도 기획서와 승인이 필요하다.
- **핵심 메커니즘**: 몬스터 3종을 골라 둥지 6곳에 두고 1-1 부터 진행한다. 전투(제한 150초)마다 카드 3택 1을 3번 받아 몬스터를 강화·변신시키고, 특이한 플레이가 숨은 조건을 맞추면 몬스터의 숨은 능력이 깨어난다. 스테이지를 깨면 상점에서 엽전으로 둥지와 자원을 산다. 지면 런이 끝난다.

## 1. 확정 요구와 대응

| # | 사용자 요구(확정) | 대응 절 |
|---|---|---|
| 1 | 한 판 한 판 재미, 매 판 처음부터 성장 | §2, §3 |
| 2 | 랜덤성 | §4.5 |
| 3 | 빌드 조합 | §4.3 조합 카드, §4.6 성장 등급 |
| 4 | 몬스터별 강화, 몸집 축소·근접의 원거리화 | §4.3 고유 강화·변신 |
| 5 | 히든 능력 개방(그 판만). 설명에 나오지 않고, 엉뚱하게 플레이하다 우연히 발견 | §4.8 |
| 6 | 몬스터를 계속 추가 | §9.4 |
| 7 | 스테이지 클리어마다 상점 | §5 |
| 8 | 1-1 부터 마지막까지, 스테이지가 늘면 코드 수정 없이 연장 | §6.1 |
| 9 | 해금은 선택지만, 새 런은 처음부터 | §3.3, §7 |

## 2. 루프와 시간

### 2.1 한 런

```
마을 [런 시작] → 몬스터 3종 선택(기존 RunStartPopup, 고른 순서 = 둥지 위치)
 → 전투(1-1) → 승리 → 상점 → 전투(1-2) → ... → 마지막 스테이지 승리 = 런 클리어
                └ 패배(제한 시간 초과) = 런 종료 → 결과창 → 마을
```

### 2.2 한 판(전투)

| 시점 | 일 |
|---|---|
| 시작(0초, 일시정지) | 카드 3택 1 (1번째) |
| 영웅 HP 60% 이하 | 카드 3택 1 (2번째) |
| 영웅 HP 25% 이하 | 카드 3택 1 (3번째) |
| 영웅 HP 0 | 승리 → 상점(마지막 스테이지면 런 클리어) |
| 150초 경과 | 패배 → 런 종료 |

- 목표 처치 시간: 중앙값 80~115초(게이트 RQ2).
- 런에서는 시간 트리거 액티브 카드가 없다. 시한 효과는 전투 사이에 이어지는 "성장"과 맞지 않는다.
- 겹침은 기존 `TriggerQueue` + 완전 정지(`PauseService`)를 그대로 쓴다. 카드 선택은 전장 위에 뜨는 모달 팝업이다(§6.6). 제한 시간·자동 선택은 없다.

트리거 대안 비교:

| 안 | 내용 | 장점 | 단점 |
|---|---|---|---|
| **A(채택)** | 시작 + HP 60% + HP 25% | 시작 전에 방향을 잡고, 첫 선택이 전투 전체에 영향 | 밀리는 판은 3번째를 못 받는다(그 판은 패배 = 런 종료라 누적 손해가 없다) |
| B | HP 75/50/25% | 기존 `PassiveTriggerService` 배열 교체만 | 시작 직후 화면에 변화가 없다 |
| C | 0·40·80초 | 지급 횟수 보장 | 빨리 잡을수록 카드를 덜 받아 잘한 판이 손해 |

### 2.3 플레이 시간 검산

가정: 전투 100초, 카드 선택 1회 12초, 전투 로딩 5초, 상점 1회 40초.

| 범위 | 산식 | 시간 |
|---|---|---|
| 시험판(전투 3, 상점 2) | 3×(100+3×12+5) + 2×40 = 423+80 = 503초 | 8분 23초 |
| 전체 25스테이지(전투 25, 상점 24) | 25×141 + 24×40 = 3525+960 = 4485초 | 74분 45초 |
| 참고: 전투를 60초로 줄인 경우 | 25×101 + 960 = 3485초 | 58분 5초 |

전체 런은 한 번에 앉아서 하기에 길다. 중간 저장(§6.4)이 전체 런 공개의 전제 조건이고, 전투 길이는 §14 질문 2 다.

## 3. 시험판 범위

### 3.1 구성

| 항목 | 값 |
|---|---|
| 몬스터 | 망령(탱커)·사신(근접 딜러)·저주술사(원거리) — `Race_Run.json` 행을 Lemur·Nox·Hexia 3개로 줄인다 |
| 고르기 | 후보 3 = 선택 3. 고르는 순서(위·가운데·아래 둥지)만 결정 |
| 스테이지 | 1-1, 1-2(성스러운 샘), 1-3(짙은 안개). 영웅은 기사 |
| 상점 | 2회(1-1 후, 1-2 후) |
| 카드 | 24장(§4.3) |
| 숨은 능력 | 3개, 몬스터마다 1개(§4.8) |
| 저장 | 없음(앱을 끄면 런 소멸) |
| 해금 | 없음 |
| 기존 모드 | 챕터·탑·데일리·마을 상점은 변경 없이 공존 |

3종을 이렇게 고른 이유: 탱커·근접·원거리라 역할이 한눈에 갈리고, 두 예시(몸집 축소, 근접↔원거리)를 모두 보여 주며, 숨은 능력의 보상으로 쓸 특성(원한·처형·저주 누적)이 `MonsterTrait.json` 에 있어 추가 컴포넌트가 필요 없다. 짙은 안개(몬스터 사거리 ×0.7, 하한 0.8)가 원거리 변신의 천적 역할을 해 1-3 에서 갈래 선택이 갈린다.

### 3.2 알려진 한계

시험판 영웅은 기사 하나라 "영웅에 따라 다른 갈래가 유리한가"는 검증하지 못한다. 슬라이스 3 에서 5개 영웅으로 확인한다.

### 3.3 새 런 초기화

새 런은 항상: 성장 등급 1(풋내기), 강화 티어 0, 카드 0, 엽전 0, 다시 뽑기권 0, 영혼 조각 3(`SoulSlot.startShards`), 둥지 증원·가속 0. 영구 강화·각성·숙련·특성·승급·유물은 적용하지 않는다(기존 Run 중립 규칙 유지).

## 4. 카드 체계

### 4.1 분류

| 분류(`ERunCardCategory`) | 하는 일 | 중복 | 제시 가중치 | 자격(대상 몬스터별 보유 카드 수) | 영혼 슬롯 |
|---|---|---|---:|---|---|
| 강화 `Boost` | 한 몬스터의 수치 상승 | 몬스터별 최대 3 | 60 | 0장 이상 | 가능 |
| 변신 `Evolve` | 겉모습·싸우는 방식 변경 + 대가 | 1, **몬스터당 한 갈래** | 20 | 1장 이상 | 불가 |
| 조합 `Combo` | 두 몬스터를 함께 강화 | 1 | 8 | 두 몬스터 모두 2장 이상 | 불가 |
| 채움 `Filler` | 전원 소폭 강화·엽전 | 무제한 | 0(빈칸 채움 전용) | 없음 | 불가 |

- **갈래 상호 배타**: 한 몬스터의 변신 카드를 하나 얻으면 같은 몬스터의 다른 변신 카드는 그 런에서 후보가 아니다. 별도 데이터 없이 "분류 = Evolve 이고 대상 몬스터가 같다"로 판정한다.
- **보유 카드 수**: 그 몬스터가 대상인 획득 카드 수(강화·변신·조합. 조합은 두 몬스터 모두 +1, 채움은 0). 상점 구매 카드도 센다. 숨은 능력(§4.8)은 카드가 아니므로 세지 않는다.
- 제시 가중치는 상대값이다. 후보가 있는 분류끼리 비율로 뽑는다(강화·변신·조합이 모두 가능하면 60:20:8 = 68%·23%·9%).
- **출전 몬스터**: 둥지가 1곳 이상인 몬스터만 대상이 된다. 교체로 둥지가 0곳이 되면 그 몬스터의 카드는 보존되지만 후보에서 빠진다.

### 4.2 기존 카드와의 관계

| 안 | 내용 | 판정 |
|---|---|---|
| **A(채택)** | 런 전용 `RunCard*` 데이터를 새로 만들고 `Card.json` 28장은 건드리지 않는다 | 기존 모드 회귀 0, "효과 + 대상" 구조를 깨끗하게 시작 |
| B | `Card.json` 과 효과 클래스 28개를 조합 구조로 개조 | 챕터·탑·데일리 밸런스까지 다시 검증해야 해 기각 |

런에서는 기존 28장, 4축 시너지(3/5/7), 카드 3픽 캡(`CardPickCounter`)을 쓰지 않는다. 중복 상한은 `RunCard_Limit` 이 맡는다.

### 4.3 시험판 카드 24장

수치 기준(`MonsterStat.json`): 망령 HP 500·공격 10·사거리 1.3·간격 1초·이동 0.8·주기 20초 / 사신 100·6·1·0.5초·1.5·12초 / 저주술사 60·9·5·1초·1.4·15초.
모든 배율은 곱연산 누적이다. 아래 수치는 첫 시험판 시작값이며 게이트 RQ1~RQ5 로 확정한다.

**공통 강화 3장(템플릿, 출전 몬스터마다 1장씩 생김 = 9종, 각 최대 3)**

| cardId | 이름({0} = 몬스터 이름) | 효과 | 3중첩 검산 |
|---|---|---|---|
| `Boost_Hp` | {0} 단련 | HpMul 1.3 | 1.3³ = 2.197 |
| `Boost_Power` | {0} 날 갈기 | PowerMul 1.25 | 1.25³ = 1.953 |
| `Boost_Period` | {0} 재촉 | PeriodMul 0.85 | 0.85³ = 0.614 |

**고유 강화 3장(몬스터 특징 강화, 분류 `Boost`, 대상 고정, 각 최대 3)**

| cardId | 이름 | 대상 | 효과 | 3중첩 검산 |
|---|---|---|---|---|
| `Boost_WraithShell` | 단단한 넋 | 망령(버티기) | DamageTakenMul 0.85 | 0.85³ = 0.614(받는 피해) |
| `Boost_ReaperSwing` | 빠른 낫 | 사신(공격 속도) | CooldownMul 0.88 | 0.88³ = 0.681(공격 간격) |
| `Boost_HexReach` | 긴 저주 | 저주술사(사거리) | RangeMul 1.12 | 1.12³ = 1.405(사거리 5 → 7.0, 먼 저주와 겹치면 9.8) |

**변신 6장**

| cardId | 이름 | 효과 | 마리당 검산(기본 대비) |
|---|---|---|---|
| `Evolve_WraithSplit` | 쪼갠 넋 | SizeMul 0.65 · OutputAdd 1 · HpMul 0.45 · MoveSpeedMul 1.6 | 둥지당 2마리, 주기당 HP 2×225 = 450(0.9배)·초당 피해 2×10 = 20(2배). 작고 빠른 무리 |
| `Evolve_WraithGiant` | 거대 원혼 | SizeMul 1.35 · HpMul 1.8 · PowerMul 1.3 · MoveSpeedMul 0.75 · PeriodMul 1.25 | HP 900, 공격 13. 시간당 HP (900/25) ÷ (500/20) = 1.44배 |
| `Evolve_ReaperThrow` | 낫 던지기 | **근접→원거리** RangeMul 4.5(사거리 4.5) · PowerMul 0.8 · HpMul 0.8 · 발사 연출 | HP 80, 공격 5(4.8 반올림), 초당 10(0.83배) |
| `Evolve_ReaperFrenzy` | 광란의 낫 | SizeMul 0.85 · CooldownMul 0.65 · MoveSpeedMul 1.3 · HpMul 0.7 | HP 70, 간격 0.325초, 초당 18.5(1.54배) |
| `Evolve_HexSnipe` | 먼 저주 | SizeMul 0.85 · RangeMul 1.4(사거리 7) · PowerMul 1.9 · CooldownMul 1.5 · 발사 연출 | 공격 17(17.1 반올림), 초당 11.3(1.26배) |
| `Evolve_HexBrawler` | 두른 저주 | **원거리→근접** SizeMul 1.3 · RangeMul 0.26(사거리 1.3) · HpMul 3 · PowerMul 1.4 | HP 180, 공격 13(12.6 반올림), 초당 13(1.44배) |

**조합 3장**

| cardId | 이름 | 대상 | 효과 |
|---|---|---|---|
| `Combo_WallCurse` | 방벽 뒤의 저주 | 망령 + 저주술사 | 망령 HpMul 1.3, 저주술사 PowerMul 1.35 |
| `Combo_DeathMarch` | 저승 행차 | 망령 + 사신 | 망령 MoveSpeedMul 1.3, 사신 HpMul 1.5 |
| `Combo_CursedBlade` | 저주받은 낫 | 사신 + 저주술사 | 두 몬스터 CooldownMul 0.8 |

**채움 3장**

| cardId | 이름 | 효과 |
|---|---|---|
| `Filler_Hp` | 다 함께 단련 | 출전 몬스터 전부 HpMul 1.06 |
| `Filler_Power` | 다 함께 날 갈기 | 출전 몬스터 전부 PowerMul 1.05 |
| `Filler_Coin` | 엽전 줍기 | 엽전 +40(획득 순간 1회, 재적용 없음) |

장수 검산: 공통 강화 3 + 고유 강화 3 + 변신 6 + 조합 3 + 채움 3 = 18 정의 행, 공통 강화 템플릿을 3몬스터로 펼치면 9+3+6+3+3 = **24장**.

### 4.4 카드 풀 바닥남

- 채움을 뺀 최대 획득 수 = 강화 12종(공통 9 + 고유 3)×3 + 변신 3(몬스터당 1) + 조합 3 = **42회**.
- 시험판 획득 수 = 전투 3×3 = 9 + 상점 구매(방문당 진열분) → 42 에 닿지 않는다.
- 전체 25스테이지는 전투만 75회라 15번째 스테이지부터 채움만 남는다. **시험판에서는 문제가 아니고, 전체 런 공개(슬라이스 3) 전에 몬스터당 카드를 늘리는 것이 필수 조건**이다(2차 변신·갈래 전용 강화).
- 자격 있는 비채움 후보가 제시 칸 수(3)보다 적으면 남는 칸을 채움 카드에서 중복 없이 뽑는다. 채움이 3장이므로 제시는 항상 3장이다.

### 4.5 제시 규칙(결정 함수)

1. 칸마다: 아직 이번 제시에 없는 자격 후보가 있는 분류들 중 §4.1 가중치로 분류를 뽑고, 그 분류 안에서 균등하게 1장을 뽑는다.
2. 3장은 서로 다르다(같은 템플릿의 다른 몬스터는 다른 카드다).
3. **변신 보장**: 런의 1~3번째 제시에 변신이 한 번도 없었으면 4번째 제시(`evolvePityOffer` 4)의 첫 칸을 자격 있는 변신 중 균등 추첨으로 고정한다. 어느 몬스터의 어느 갈래인지는 무작위다.
4. 난수 시드 = `runSeed ^ (stageLinear×10007) ^ (offerIndexInStage×101) ^ (rerollCount×7)`. 같은 상태면 같은 3장이 나온다.
5. **다시 뽑기**: 다시 뽑기권 1장을 써서 `rerollCount` 를 1 올리고 3장을 다시 뽑는다. 영혼 슬롯을 한 번이라도 돌린 제시에서는 쓸 수 없다. 변신 보장 칸도 다시 뽑힌다(보장은 해당 제시에 계속 적용).
6. 건너뛰기는 없다. 3장 중 1장을 반드시 획득한다.

### 4.6 성장 등급(눈에 보이는 성장)

| 보유 카드 수 | 0~1 | 2~3 | 4~5 | 6~7 | 8 이상 |
|---|---|---|---|---|---|
| 등급 | 1 풋내기 | 2 견습 | 3 숙련 | 4 정예 | 5 군주 |
| HP·공격 배율(`Grade.json`) | 1.00 | 1.10 | 1.22 | 1.36 | 1.52 |

- 등급이 오르면 그 몬스터 둥지의 출력을 기존 등급 몬스터(`Race_Monster`)로 바꾼다. 기존 프리팹·크기 배율·몸 밖 이펙트·`Grade.json` 배율이 그대로 따라온다. 새 아트 0.
- 새로 나오는 몬스터부터 새 등급이다. 필드의 기존 몬스터는 카드 수치·크기만 즉시 갱신한다.
- 최종 크기 = 등급 `sizeMul` × 변신 `SizeMul`. 검산: 쪼갠 넋 5등급 = 1.30×0.65 = 0.845(같은 5등급의 65%).
- 몸 색은 바꾸지 않는다(2026-11-27 원색 표시 결정). 변신 식별은 크기·사거리·발사 연출·둥지 마릿수로 한다.

### 4.7 영혼 슬롯 — 존치, 대상은 강화 카드만

| 안 | 내용 | 판정 |
|---|---|---|
| **A(추천·채택)** | 강화 카드에만 적용 | 구현돼 있는 릴·조각·등급을 그대로 쓰고, 상점 "조각" 상품의 소비처가 된다 |
| B | 제거 | 화면이 단순해지나 만든 것을 버리고 상점 상품이 하나 준다 |
| C | 전 카드 적용 | 변신의 대가 수치까지 배율이 걸려 갈래 정체성이 흐려진다 |

- 적용식: `scaled = 1 + (value − 1) × effectMul`(`SoulGrade.effectMul` 0.4~1.8). 검산: `Boost_Hp` 1.3 → 1.12~1.54, `Boost_Period`·`Boost_WraithShell` 0.85 → 0.94~0.73, `Boost_ReaperSwing` 0.88 → 0.952~0.784, `Boost_HexReach` 1.12 → 1.048~1.216. 모든 결과 > 0. 런 카드에는 `Card_GradeScale` 이 필요 없다.
- 회전 비용(1, 2)·확률·시작 조각 3·상태 머신은 `run-start-formation-soul-slot.md` §7 그대로다. 조각 수급은 상점 구매만이다.
- 획득 기록에 등급을 함께 저장한다. 강화 외 카드는 중립 등급(4)으로 기록한다.

### 4.8 숨은 능력(발견)

카드가 아니다. 특이한 플레이가 조건을 채우면 몬스터의 숨은 능력이 깨어난다. **이 절의 조건·효과는 구현용 문서에만 적고, 사용자용 가이드와 목업에는 쓰지 않는다.**

#### 노출 규칙

- 발견 전에는 카드 제시·상점·카드 설명·분류 라벨·런 시작 화면·결과창·도감·토스트 어디에도 이름·효과·조건이 나오지 않는다. 진행도, 힌트, 빈 칸, 잠금 칸, "N개 중 M개 발견" 표시를 만들지 않는다.
- 발견한 뒤에만: 깨어나는 순간의 연출, 그 런의 결과창 "발견한 숨은 능력"(발견이 0이면 그 구역 자체가 없음).
- 효과는 그 런에서만 유지한다. 런 밖에 발견 기록을 남기지 않는다(§14 질문 7).

#### 시험판 3개

| secretId | 몬스터 | 이름 | 조건(모두 충족) | 보상 |
|---|---|---|---|---|
| `Secret_Wraith` | 망령 | 성난 넋 | 망령에게 `Boost_Power`(날 갈기)를 2장 획득 — 버티는 몬스터에게 공격만 얹기 | 특성 원한 3단계: 쓰러지면 반경 3 안 몬스터 공격력 ×1.2, 5초 |
| `Secret_Reaper` | 사신 | 잊힌 낫 | 3번째 스테이지 이후의 전투 시작 시점에 사신 대상 카드 0장 — 한 몬스터를 내버려 두기 | 특성 처형 3단계: 영웅 HP 30% 이하에서 사신 피해 ×1.4 |
| `Secret_Hex` | 저주술사 | 빈손의 저주 | 상점을 2번 연속 아무것도 사지 않고 지나감 | 특성 저주 누적 3단계(적중마다 영웅 받는 피해 +3%, 최대 +15%, 4초) + 저주술사 PowerMul 1.25 |

- 대상 몬스터의 둥지가 0곳이면 깨어나지 않는다. 런당 각 1회.
- 특성 수치는 `MonsterTrait_Param` 의 3단계 값을 그대로 쓴다.
- 손해 보지 않는 설계: 세 보상 모두 대가 없는 강화다. 잊힌 낫은 사신에게 쓰지 않은 카드가 다른 몬스터에게 갔고, 빈손의 저주는 상점 2번(1-1 후·1-2 후 누적 270~310 엽전)을 포기한 몫을 3번째 전투의 팀 피해 증가로 돌려준다. 실제로 손해가 아닌지는 RQ8 로 확정한다.
- 정답 빌드 방지: 노려도 확정되지 않거나(성난 넋 55%), 다른 것을 포기해야 한다(사신 성장 0, 상점 0).

#### 판정 시점

| 시점 | 처리 |
|---|---|
| 전투 중 카드 획득 직후 | 팝업이 닫힌 뒤 **`Resume()` 전에** 판정하고 배너의 정지를 건 다음 카드 쪽 정지를 푼다(사이에 전투 프레임이 돌거나 대기 중인 다음 트리거가 끼어들지 않게) → 새로 충족하면 연출 → 보상을 필드 몬스터에 즉시 적용 |
| 전투 시작(§6.4 재적용 뒤, 1번째 제시 전) | 상점에서 채운 조건과 시작 시점 조건을 판정. 상점 행동으로 맞춘 조건은 다음 전투 시작에 깨어난다(몬스터가 눈앞에 있는 첫 순간) |

- 여러 개가 동시에 충족되면 데이터 행 순서로 차례로 보여 준다.
- 마지막 카드로 조건을 채운 직후 승리하는 경우에도 연출과 결과창 기록은 남는다.

#### 연출

기존 스킬 해금 컷인(`SkillUnlockBannerView` + `SkillUnlockCutsceneController`, 정지·화면 흔들림·`AcquireSkill` 효과음)을 재사용한다. 새 UI 0. 능력당 배너 2번: "숨은 능력 발견! {몬스터} - {이름}" → "{효과 한 줄}". 컨트롤러는 문구를 "영웅의 '…' 스킬 해제"로 감싸므로, 완성 문구를 그대로 넣는 `EnqueueMessage` 1개를 추가한다(기존 `Enqueue` 동작 불변). 배너가 끝나기 전에는 다음 카드 제시와 첫 소환을 열지 않는다.

#### 도달 확률 검산(시험판: 카드 제시 9회, 상점 2회)

가정: 특정 강화 카드 한 장이 한 번의 제시에 나올 확률 p 는 1번째 0.25(강화 12장 중 3칸), 2번째 이후 0.19(0.75×3/12, 변신 후보가 생긴 뒤). 다시 뽑기·상점 강화 카드는 계산에서 뺐다(있으면 확률이 오른다).

| 능력 | 일부러 쫓지 않는 플레이 | 그 방향으로 노는 플레이 | 산식 |
|---|---|---|---|
| 성난 넋 | 11% (3장 중 무작위 선택) | 55% (보이면 고름) | 2장 이상 = 1−P(0)−P(1). 노릴 때 P(0)=0.75×0.81⁸=0.139, P(1)=0.25×0.81⁸+0.75×8×0.19×0.81⁷=0.307. 무작위는 p 를 1/3 로 줄여 P(0)=0.543, P(1)=0.343 |
| 잊힌 낫 | 16% (무작위 선택) | 89% (사신 카드를 피함) | 1~2번째 전투의 6회 모두 사신 외 선택. 무작위: (2/3)×0.75⁵=0.158. 피할 때: 3장이 모두 사신일 확률(1번째 4/220=0.018) 때문에 0.98⁶=0.89 |
| 빈손의 저주 | 25% (상점마다 반반으로 지나감) | 100% (본인 선택) | 0.5² = 0.25. 증원을 모았다가 두 번째 상점에서 사는 플레이는 0% |

- 무작위 플레이에서 한 런에 하나 이상 발견할 확률 = 1 − 0.89×0.84×0.75 = 44%.
- 위 값은 산술 추정이며 RQ8 시뮬레이션으로 대체한다.
- 시험판에서 뺀 조건: "채움 카드만 반복"은 비채움 후보가 3장 미만일 때만 채움이 나와 시험판에서 불가능하다. "한 몬스터를 둥지 6곳에 몰기"는 교체 2장이 한계(엽전)라 6곳이 불가능하고, 4곳은 교체 상품 진열 운에 크게 좌우돼 후속 후보로 둔다.

#### 데이터로 늘리는 범위

| 하려는 것 | 필요한 작업 |
|---|---|
| 기존 조건 종류 + 기존 효과로 능력 추가(새 몬스터 포함) | `RunSecret*` 행 + `Strings_Ko` 만. 코드 0 |
| 새 조건 종류(예: 둥지 N곳, 룰렛 낮은 등급 N회 획득) | `ERunSecretCondition` 값 + 판정 분기 1개. 새 집계가 필요하면 `RunSession` 카운터와 저장 항목 |
| 새 능력 동작(기존 특성·수치 효과로 표현 불가) | 특성 동작 코드 |

## 5. 상점

### 5.1 역할 분리

| | 전투 중 카드 | 상점 |
|---|---|---|
| 비용 | 무료 | 엽전 |
| 성격 | 운(3장 무작위) | 선택(대상 둥지·구매 여부를 직접 결정) |
| 파는 것 | 강화·변신·조합 | 둥지 증원·가속·몬스터 교체·강화 카드·영혼 조각·다시 뽑기권 |

상점은 변신·조합을 팔지 않는다. 팔면 "원하는 빌드가 안 나올 수도 있다"가 무너진다.

### 5.2 재화: 엽전(런 전용, 메모리)

- 클리어 보상 = `120 + floor(남은 초 / 10) × 5`. 검산: 90초 처치 → 남은 60초 → 120+30 = 150. 149초 처치 → 120.
- 시작 0. 런이 끝나면 사라진다. 소울·각성석 등 메타 재화와 교환 없음.

### 5.3 상품

| itemId | 이름 | 효과 | 가격 | 진열 가중치 | 둥지당 한도 |
|---|---|---|---:|---:|---|
| `NestOutput` | 둥지 증원 | 고른 둥지 동시 출력 +1 | 220 | 20 | 1 |
| `NestHaste` | 둥지 가속 | 고른 둥지 주기 ×0.85 | 110 | 25 | 2 |
| `NestSwap` | 몬스터 교체 | 고른 둥지를 다른 출전 가능 몬스터로 | 100 | 15 | 없음 |
| `BoostCard` | 강화 카드 | 진열에 공개된 강화 카드 1장(중립 등급) | 90 | 20 | 없음 |
| `SoulShard` | 영혼 조각 | 조각 +1 | 50 | 10 | 없음 |
| `Reroll` | 다시 뽑기권 | 전투 카드 다시 뽑기 +1 | 40 | 10 | 없음 |

- 방문마다 6종 중 **4칸**을 중복 없이 가중 추첨한다. 칸마다 1회 구매.
- 새로고침: 첫 30, 같은 방문에서 한 번마다 +20(30 → 50 → 70). 다음 방문에 30 으로 초기화.
- 적용 가능한 대상이 없는 상품(모든 둥지가 한도, 자격 강화 카드 0)은 진열 추첨에서 뺀다.
- `NestSwap` 대상은 이번 런에서 고를 수 있는 모든 몬스터(시험판은 출전 3종 = 비율 조정 용도). 둥지의 증원·가속은 둥지에 남고, 몬스터 카드는 몬스터를 따라간다.
- 구매 없이 [다음 전투] 가능. 남은 엽전은 이월한다.
- 시험판 예산: 1-1 후 엽전은 목표 처치 시간대(80~115초)에서 135~155 다. "가속 110" 을 사거나, "강화 카드 90 + 다시 뽑기권 40 = 130" 으로 나누거나, 모아서 1-2 후(누적 270~310) "증원 220" 을 사는 갈림이 생긴다.

둥지별 강화 티어(기존 영혼 슬롯 기획의 "2번 사신 둥지 T1")는 넣지 않는다. 전투의 스탯 배율은 몬스터 단위(`_typeModifiers`)라 둥지별 수치는 새 코드가 필요하고, 증원·가속은 `Spawner.IncrementOutput`·`ScalePeriod` 로 둥지별 선택을 이미 만들 수 있다.

## 6. 런 진행

### 6.1 스테이지 연장

- 순서 = 선형 스테이지 번호 1, 2, 3, … 영웅·배경·외형·스테이지 규칙은 그 번호의 `Chapter.json`·`Stage.json`·`Stage_Rule*` 를 그대로 쓴다.
- **마지막 스테이지 = `ChapterDatabase.GetStageByLinear(다음 번호)` 가 없을 때의 직전 번호.** 챕터·스테이지 행을 추가하면 코드 수정 없이 런이 이어진다.
- 추가 단위는 챕터(스테이지 5행, 로더가 챕터당 정확히 5개를 요구)다. 기존 영웅·배경 키를 재사용하면 데이터만으로 되고, 새 영웅·배경은 enum 값과 에셋(영웅은 AI·스킬 코드 포함)이 필요하다.
- `ChapterGate.PlayableChapterCount`(상수 5)로 런 길이를 정하지 않는다. 현재 `ChapterGate` 참조는 마을·월드맵뿐이고 전투 경로에는 없다.
- 시험판 상한은 `RunConfig_StageCap.json` 1행(`lastStageLinear` 3)이다. 행을 지우면 데이터의 마지막까지 간다.

### 6.2 난이도 곡선

```
영웅 HP     = BalanceConfig.heroHp    × HeroArchetype.hpScale    × (0.55 + 0.10×(n−1)) × (챕터 5번째 스테이지면 1.2)
영웅 공격력 = BalanceConfig.heroPower × HeroArchetype.powerScale × (0.70 + 0.04×(n−1))
n = 선형 스테이지 번호, 반올림은 StageProgress.RoundHeroStat 로 1회
```

| n | 영웅 | HP | 공격력 |
|---:|---|---:|---:|
| 1 | 기사 | 2200 | 35 |
| 2 | 기사 | 2600 | 37 |
| 3 | 기사 | 3000 | 39 |
| 25 | 성기사 | 4000×1.1×2.95×1.2 = 15576 | 50×0.85×1.66 = 71 |

- `Stage.json` 의 HP·공격 배수는 런에서 쓰지 않는다. 메타 성장을 한 플레이어 기준이고, 직업 배율과 곱하면 번호 순으로 증가하지 않는다(1-5 = 1.0×1.92 = 1.92, 2-1 = 0.8×1.56 = 1.25).
- 도달 가능성(상한 검산): 25스테이지는 1스테이지의 15576/2200 = 7.1배 HP 다. 한 몬스터의 화력 상한은 날 갈기 1.953 × 재촉(생산량 1/0.614 = 1.628) × 변신 1.54 × 5등급 1.52 × 증원 2 × 가속 2회(1/0.7225 = 1.384) = **20.6배**. 몬스터 사망·영웅 광역을 뺀 상한이므로 실제 도달은 게이트 RQ7(슬라이스 3)로 확인한다.
- 새 챕터를 붙이면 공식이 자동으로 이어진다. 곡선이 가팔라지면 `RunConfig` 수치만 고친다.
- 대안(스테이지별 런 배율 표)은 구간 조정이 쉬우나 스테이지 추가 때마다 행을 늘려야 해 요구 8 과 어긋나 기각한다.

### 6.3 패배·클리어

| 상황 | 처리 |
|---|---|
| 150초 초과 | 런 종료. 결과창: 도달 스테이지, 획득 카드 목록, 발견한 숨은 능력(있을 때만), [마을로] |
| 승리, 다음 스테이지 있음 | 엽전 지급 → 상점 → `AdvanceStage()` → 전투 씬 재로드 |
| 승리, 마지막 스테이지 | 런 클리어 결과창, [마을로] |
| 전투 중 나가기(뒤로) | 기존 확인 팝업 → 런 포기 |
| 마을 진입 | `RunSession.Current = null`(기존 동작) |

### 6.4 전투 간 인계

전투 씬은 매번 새로 로드되고 `Spawner.OnEnable` 이 출력 몬스터·마릿수를 초기화한다. 전투 시작 순서를 고정한다. 2·3번은 반드시 둥지 배치와 기본 주기 바인딩(`ApplyFormation`, `Spawner.SetBasePeriod`) **뒤**에 실행한다. `SetBasePeriod` 는 절대 대입이라 뒤에 실행되면 `PeriodMul`·둥지 가속이 사라진다.

1. 둥지 몬스터 배치(`RunSession.NestRace` + 성장 등급)와 기본 주기 바인딩
2. 획득 카드를 획득 순서대로 재적용(등급 반영, `Coin` 은 제외, 대상 몬스터의 둥지가 0곳이면 수치만 보존), 이어서 이미 깨어난 숨은 능력의 보상 재적용
3. 둥지별 상점 강화(증원 → 가속)
4. 스테이지 규칙 활성
5. 숨은 능력 판정(§4.8). 새로 깨어나면 연출 후 보상 적용
6. 1번째 카드 제시

필드 몬스터·영웅 HP·시한 효과는 이어지지 않는다.

### 6.5 중간 저장(슬라이스 3, 시험판 제외)

| 항목 | 규칙 |
|---|---|
| 파일 | 로컬 별도 파일 `run_save.json`. `MetaProfile`·클라우드에 넣지 않는다 |
| 저장 시점 | 상점 진입, 상점 구매·새로고침마다, 전투 시작 직전 |
| 내용 | 버전, runSeed, stageLinear, phase(Shop/Battle), 선택 몬스터 순서, 둥지 6곳(몬스터·증원·가속), 획득 카드(cardId·몬스터·등급), 엽전, 조각, 다시 뽑기권, 상점 진열·구매 여부·새로고침 횟수, `EvolveOffered`, 깨어난 숨은 능력 ID, `ShopSkipStreak` |
| 이어하기 | 마을 [런 시작] 이 [이어하기]/[새 런] 을 보여 준다. 전투 중 종료는 **그 전투를 처음부터**, 카드 제시는 같은 시드라 같은 카드 |
| 삭제 | 패배·클리어·포기 |
| 손상 | 읽기 실패 시 파일을 `run_save.bad` 로 옮기고 새 런 안내 1회 |
| 한계 | 기기이전·클라우드 복원 시 진행 중인 런은 따라가지 않는다 |

### 6.6 전투 화면과 카드 선택 팝업

**결정**: 런 전투 화면 = 챕터 전투 화면(전장 전체 폭, 기존 `BattleHud`). 카드 선택 중 전투가 완전히 멈추므로 전장을 좁히는 상시 오른쪽 패널은 쓰지 않는다.

#### 전투 HUD

| 요소 | 런에서의 상태 |
|---|---|
| 전장 카메라·HUD 폭 | 전체 폭. 런은 카메라·HUD 인셋을 호출하지 않는다 |
| 타이머 | `battleSeconds` 150초에서 감소 |
| 영웅 HP 바 눈금 | `cardHpThresholds` 2개(60%·25%) |
| 액티브 카운트다운 | 숨김(런에 액티브 카드 없음) |
| 오른쪽 열(빌드·시너지 패널) | 숨김. 4축 시너지가 없고 빌드 패널은 `CardData` 기준이다. 런용 보유 카드 표시는 후속 |
| 2배속 토글 | 숨김(런은 유물 미적용, 현행 규칙) |
| 하단 스포너 6칸 | 챕터와 같은 칸. 런의 읽기 순서 정렬(`SpawnerDisplayOrder`)과 기본 티어 표시는 현행 유지 |

챕터·탑·데일리의 HUD 상태는 바뀌지 않는다. 숨김은 `BattleHudArg` 의 런 표시값이 참일 때만 적용한다.

#### 기존 팝업 조사 결과(근거)

| 확인한 곳 | 사실 |
|---|---|
| `CardSelectionPopup.cs` | `CardView` 3칸, 부제 1개, 시너지 칩 4개. 입력은 `CardSelectionArg`(`CardData` 기반). `CanCloseByEsc` 거짓. 카드를 누르면 `OnPicked` 후 `Close(reuse: false)` |
| 자동 선택·제한 시간 | **없다.** 팝업에 타이머 코드가 없고 `BattleController.TryProcessNext` 는 `PauseService.Pause()` 후 선택 완료를 무기한 기다렸다가 `Resume()` 한다. 런도 같다(새로 처리할 것 없음) |
| `CardView.cs` | `Bind`·`SetAxisIcon` 이 `CardData` 를 받는다. 줄 전체가 선택 버튼(`PickButton`)이다. 호버·눌림에서 줄이 오른쪽으로 6px 밀리고 눌림은 1.02배, 다른 줄은 어두워진다. 중첩 배지는 상한 3(`CardPickCounter.Cap`) 고정. `Bind` 는 `PickButton` 에 리스너를 해제 핸들 없이 추가한다 |
| `CardSelectionPopup.prefab`(커밋 e31626d9·bea3a695, 2026-11-22) | **가로 줄 3개**, 각 880x112(x 200~1080, y 174~286 / 298~410 / 422~534). 줄 안: 아이콘 64x64, 분류 라벨, 이름, 설명, 선택 버튼 200x56. 일러스트 `ArtSlot`·`CardArt`·`Scrim` 비활성. 제목 명패 y 80~128, 부제 칩 y 132~162, 하단 시너지 칩 4개 168x46(y 546~592), 캡션 비활성 |
| 시안 `card-selection-rows.html` 과의 차이 | 시안은 줄 880x124·간격 16, 프리팹은 112·12 이고 제목·부제 y 가 다르다. **프리팹 값을 따른다** |
| `card-selection-visual-polish.md` | 세로 카드(280x460) 시절 문서라 현행 배치의 근거로 쓰지 않는다 |
| `BattleController` 디버그 경로 | 에디터 시뮬레이션(`DebugAutoPicker`)은 팝업을 건너뛰며 `CardData` 를 받는다 → 런 시뮬레이션은 런 카드용 선택 함수가 필요 |
| `PlayDriver.Sweep` | 팝업을 이름 `CardSelectionPopup` 으로 찾는다 |

#### 재사용 방식

| 안 | 내용 | 판정 |
|---|---|---|
| **A(채택)** | `CardSelectionPopup.prefab` 의 Prefab Variant `RunCardSelectionPopup` + 전용 클래스 `RunCardSelectionPopup : UIBase`. Variant 에서 기존 팝업 컴포넌트를 제거하고 새 컴포넌트를 붙인다 | 겉모습 상속, `CardSelectionPopup.cs`·원본 프리팹 수정 0 → 챕터·탑·데일리 동작 불변 |
| B | 같은 클래스·프리팹에 런 전용 구역을 숨겨 둔다 | 공용 팝업에 런 분기가 섞여 기존 모드 회귀 위험 |
| C | 새 팝업을 처음부터 제작 | 카드 마감·연출을 두 벌 관리 |

| 대상 | 처리 |
|---|---|
| `Dim`·제목·부제 칩·장식·`CardView_0~2` | Variant 상속 |
| 4축 시너지 칩 `SynergyChip_0~3`·`SynergyCaption`·캡션 장식 | Variant 에서 비활성(런에 4축 시너지가 없다). 칩 자리에 영혼 슬롯 바를 둔다 |
| 4축 Tier 보석 3개 | 숨김 |
| `CardView` | 기존 메서드 시그니처·동작 불변. 추가만: `BindRun(RunCardViewData data, Sprite icon, Action onClick)`, `SetInteractable(bool)`. `BindRun` 은 이름·설명을 넣고, **대표 아이콘 1개**를 축 아이콘 자리(`AxisIcon`, 후광 포함)에 표시하며, 강화 카드의 "N/3" 배지를 채운다. 다시 뽑기로 같은 줄에 다시 바인딩하므로 **이전 클릭 리스너를 해제한 뒤** 새로 붙이고 호버·눌림 상태를 초기화한다 |
| 분류 표시 | 줄의 장식 색(`_kindTintImages`)과 짧은 라벨("강화"·"변신"·"조합"·"채움")만 분류 색으로 바꾼다. 줄 모양·크기는 모든 분류가 같다 |
| 선택 버튼 모양 | 기존 패시브 버튼 그대로(`SetKind(true)` 후 분류 색·라벨을 덮는다) |
| 일러스트 | 쓰지 않는다(`ArtSlot`·`CardArt` 비활성 유지) |
| `SoulSlotService` | 상태 머신·비용·확률 불변. 카드 식별자만 `ECardId` → 문자열 `cardId` |
| `RunCardPanelViewModel` | `RunCardPopupViewModel` 로 이름 변경, 입력을 `RunCardViewData` 로, 다시 뽑기 추가 |
| `RunCardPanel` 의 릴 연출 | `RunCardSelectionPopup` 으로 옮긴다(unscaled time 유지) |
| `RunCardPanel`·`RunCardSlotView`·대기 상태 표시(`RunIdleTexts`, `BuildRunIdleInfo`)·`BattleHud.SetRightInset`·`ApplyRunViewInset` | 런 호출 제거. 참조 0 확인 후 삭제 **제안**(사용자 승인). 단 챕터 HUD 가 쓰는 `RunCardPanel.ComputeDockFraction` 은 먼저 `BattleHud` 로 옮기고, `BattleCamera.SetRightInset` 은 챕터가 쓰므로 남긴다 |

#### 대표 아이콘(줄마다 1개, 신규 아트 0)

| 카드 | 아이콘 | 출처 |
|---|---|---|
| 공통 강화(`EachSpecies`)·고유 강화·변신 | 대상 몬스터 아이콘 | 카드 대상에서 자동 결정(데이터 행 없음). 이미지는 `MonsterIcons/{Wisp·Wraith·Reaper·Hex·Plague·Phantom}.png` |
| `Combo_WallCurse` | 저주술사 | `RunCard_IconRace` |
| `Combo_DeathMarch` | 망령 | `RunCard_IconRace` |
| `Combo_CursedBlade` | 사신 | `RunCard_IconRace` |
| `Filler_Hp` / `Filler_Power` / `Filler_Coin` | 방패 / 칼 / 동전 | `RunCard_IconSymbol` → `VillageIcons/Icon_Shield` / `UiDot/DiffIcon_Swords` / `ResultUI/ResultSoulCoin` |

- 조합은 아이콘이 하나이므로 설명에 두 몬스터 이름을 모두 쓴다. 대표 몬스터는 세 조합이 서로 다르게 잡았다.
- 동전은 소울 동전 그림을 빌려 쓴다. 소울과 헷갈리면 후속에서 엽전 아트를 만든다.
- 스프라이트는 팝업의 `[SerializeField]` 배열(몬스터 6·기호 3)에 꽂는다. 몬스터 배열은 기존 `RunStartPopup` 과 같은 방식이다.

#### 팝업 배치(1280x720, 원점 = 화면 왼쪽 위)

| 요소 | 좌표 | 글자(기본) |
|---|---|---|
| 제목 명패 / 부제 칩 | 상속. y 80~128 / y 132~162. 부제 "1-2 · 전투 시작" / "1-2 · 영웅 HP 60% 도달" | 22 / 14 |
| 카드 줄 `CardView_0~2` | 상속. x 200~1080, y 174~286 / 298~410 / 422~534 | - |
| 대표 아이콘(줄 기준) | x 30~94, y 16~80 | - |
| 분류 라벨 / "N/3" 배지(줄 기준) | x 124~208 / x 216~288, y 14~38 | 15 |
| 이름(줄 기준) | x 124~604, y 37~61 | 22(하한 16) |
| 설명(줄 기준) | x 128~638, y 64.5~107.5. Variant 에서 폭 694 → 510 과 함께 `anchoredPosition.x` 475 → 383(둘 다 바꿔야 x 128~638, 폭만 줄이면 선택 버튼 아래로 들어간다), 2줄 | 16(하한 11) |
| 선택 버튼(줄 기준) | x 650~850, y 28~84 | 22 |
| 룰렛 대상 버튼 x3(줄 밖 오른쪽) | x 1096~1232, y 208~252 / 332~376 / 456~500 | 14 |
| 영혼 슬롯 바(기존 칩 자리) | x 200~1080, y 548~620 | - |
| 조각 수 / 안내 | x 212~412, 조각 y 556~576, 안내 y 580~612(2줄) | 16 / 12 |
| 릴 | x 424~624, y 556~612 | 20 |
| [돌리기 · 조각 1개] / [한 번 더 · 조각 2개] | x 636~856, y 560~608 | 16 |
| [다시 뽑기 (남은 수)] | x 868~1068, y 560~608 | 16 |

검산: 눌린 줄(1.02배, 오른쪽 6px)의 오른쪽 끝 = 640+6+880×1.02/2 = 1094.8 < 1096. 3번째 줄의 눌림 아래 끝 = 534+112×0.01 = 535.1 < 548. 룰렛 버튼 세로 중심 = 줄 중심 230 / 354 / 478. 전투 캔버스는 Expand 방식(`Battle.unity` `m_ScreenMatchMode` 1, 팝업 루트 중앙 1280x720)이라 논리 화면이 항상 1280x720 이상이고, 줄 밖 버튼(x 1232 까지)은 어떤 화면 비율에서도 화면 안이다.

#### 동작

| 상황 | 동작 |
|---|---|
| 1번째 제시(전투 시작) | §6.4 의 1~5번 뒤에 트리거를 큐에 넣어 같은 팝업을 연다. **첫 소환은 이 선택이 끝난 뒤다.** 정지만으로는 막히지 않는다(`BattleController.Update` 는 정지 중에도 `Spawner.Tick(0)` 을 부르고, 첫 소환 지연이 0 인 둥지는 그 호출에서 소환한다). 런은 1번째 카드를 획득한 뒤에 첫 소환 지연 계산(`ApplyFirstSpawnDelays`)과 스포너 가동(`_spawnersActive`)을 실행한다 |
| 룰렛 대상 버튼 | 강화 카드 줄 옆에만 보인다. "룰렛 대상" → 지정하면 "대상" 강조 → 결과 공개 후 등급 이름(등급 색). 그 외 분류는 버튼이 없고, 안내에 "강화 카드에만 룰렛을 걸 수 있어요" |
| 회전 중 | 카드 선택·대상·다시 뽑기 입력 잠금 |
| 결과 공개 | 대상 줄의 설명 수치와 버튼의 등급 이름 갱신 |
| 다시 뽑기 | 팝업을 닫지 않고 3장을 교체. 회전 후이거나 남은 수 0 이면 비활성 |
| 카드 누름 | 획득 1회(`SoulSlotService` 확정 가드) → `Close(reuse: false)` → `Resume()` |
| ESC·뒤로 | 팝업은 닫히지 않고, 전투 나가기 버튼은 선택 중 비활성(현행) |
| 선택 중 승패 | 정지 상태라 발생하지 않는다. 기존 `EndBattle` 의 런 패널 강제 닫기는 필요 없어진다 |
| 팝업 로드 실패 | 오류 로그 후 재개(트리거만 소모, 현행과 같음) |

## 7. 마을 해금(슬라이스 4)

| 항목 | 규칙 |
|---|---|
| 대상 | 7번째 이후 몬스터, 몬스터별 3번째 변신 갈래, 추가 조합 카드. 기존 6종과 그 기본 카드는 처음부터 개방 |
| 조건 | 업적형 2종: 선형 스테이지 N 도달 / 특정 몬스터를 데리고 N 도달. 사람마다 많이 쓴 몬스터에 따라 해금 순서가 갈린다 |
| 재화 | 없음. 보유 소울로 살 수 있게 하면 오래 한 계정이 첫날 전부 연다 |
| 능력치 | 해금은 후보를 늘릴 뿐 수치 보너스가 없다 |
| 저장 | `MetaProfile` Version 16: 해금 ID 목록, 런 최고 도달 스테이지, 몬스터별 최고 도달. 클라우드 복원은 기존 전체 대체 |
| 판정 시점 | 런 종료 결과창 |
| 주의 | 후보가 늘면 원하는 카드가 덜 나온다. 해금 카드는 런 시작 화면에서 끄고 켤 수 있게 할지를 슬라이스 4 기획에서 정한다 |

## 8. 기존 시스템 처리표

**시험판에서는 아무것도 지우거나 바꾸지 않는다(기존 Run 모드만 대체).** 아래는 시험판 재미 확인 후 슬라이스 5 의 **제안**이며, 폐지·숨김·삭제는 모두 사용자 승인 대상이다.

| 시스템 | 제안 | 기존 플레이어 보유분 | 이유 |
|---|---|---|---|
| 챕터 모드·월드맵 | 폐지(런이 대체). 챕터·스테이지·규칙 데이터와 영웅·배경은 런이 재사용 | `ClearedStage`·스테이지 기록 보존, 기록 화면에 읽기 전용 | 같은 25스테이지를 두 방식으로 운영할 이유가 없다 |
| 난이도 Easy/Normal/Hard | 폐지. 런 난이도 단계는 후속 후보 | 클리어 난이도 기록 보존 | 런 곡선이 난이도를 대신한다 |
| 무한의 탑 | 폐지(스테이지 자동 연장과 역할이 겹침) | 층 기록·심연 결정 보존, 탑 순위 읽기 전용 | 영구 성장 전제의 콘텐츠 |
| 데일리 | 숨김 후 "날짜 시드 런(3스테이지)"으로 재설계(별도 기획) | 연속 일수·점수·달빛 인장 보존 | 시드 제시 함수(§4.5)를 그대로 쓸 수 있다 |
| 유물 16종·조각 | 전투 적용 중단 | 보유·장착·조각 보존, 도감 팝업은 읽기 전용 | 영구 능력치는 요구 9 위반 |
| 영구 육성(스탯·티어·각성·둥지·특성·승급) | 효과 적용 중단, 상점 비노출. **승급·티어 외형은 마을 쇼케이스에 남긴다(보기 전용)** | 구매 레벨·등급 보존, 환급 없음 | 요구 9 |
| 재화(소울·각성석·달빛 인장·심연 결정·유물 조각) | 신규 지급 중단, 화면 숨김 | 잔액 보존, 환전 없음 | 사용처가 없다. 삭제는 되돌릴 수 없어 하지 않는다 |
| 랭킹 | 기존 스테이지·탑·데일리 순위 읽기 전용. 런 순위(최고 도달 스테이지, 합산 시간)는 후속 | 기존 등록 유지 | 규칙이 달라 같은 표에 섞지 않는다 |
| 몬스터 도감 | 유지, 해금 기준을 "런에서 도달한 성장 등급"으로 변경. 강화 티어 축은 런에 공급원이 없어 재설계 필요 | 이미 열린 칸 유지 | 현재 기준(보유 등급·티어)은 육성 중단 후 더 열리지 않는다 |
| 도전과제·영주 레벨 | 조건을 런 기록 기준으로 교체 | 달성·XP 보존 | 챕터 조건이 달성 불가가 된다 |
| 던전 편성 팝업 | 폐지(런 시작이 대체) | 저장 편성 보존 | 런은 3종 선택 + 상점 교체를 쓴다 |
| 마을 쇼케이스 | 유지 | 영향 없음 | 비주얼 전용 |
| 기존 Run 모드(3종 → 1-1 단판) | **시험판에서 대체**. 영혼 슬롯 규칙·둥지 배치 재사용, 오른쪽 패널은 카드 선택 팝업으로 대체(§6.6). `Card_GradeScale`·`Card_SpeciesAll`·`HeroArchetype_RunHint` 중 앞 두 데이터는 참조 0 확인 후 삭제 제안 | 저장 없음 | 새 런의 뼈대 |
| 클라우드 세이브 | 슬라이스 4 까지 변경 없음 | - | - |

## 9. 데이터 구조(승인 대상, Rule 02 §11-1)

### 9.1 트리

```
RunConfig (기존 단일 객체, 필드 추가)
 ├─ RunConfig_Nest      (기존)
 └─ RunConfig_StageCap  (신규 선택적: 상한이 있을 때만 1행)

RunCardCategory (신규 엔티티: 분류별 제시 규칙)
RunCard (신규 엔티티: 런 카드 1장)
 ├─ RunCard_Species   (선택적: 대상 몬스터가 정해진 카드. 2행 = 조합)
 ├─ RunCard_Limit     (선택적: 중복 상한이 있는 카드)
 ├─ RunCard_Op        (cardId+opIndex: 효과 한 줄)
 │    └─ RunCard_Op_Race (선택적: 조합에서 한 몬스터에만 거는 효과 줄)
 ├─ RunCard_ShotFx    (선택적: 발사 연출이 붙는 카드)
 ├─ RunCard_IconRace    (선택적: 대상이 둘 이상이라 대표 몬스터를 지정하는 카드)
 └─ RunCard_IconSymbol  (선택적: 대상 몬스터가 없어 기호 아이콘을 쓰는 카드)

RunSecret (신규 엔티티: 숨은 능력 1개)
 ├─ RunSecret_Condition        (secretId+conditionIndex: 조건 한 줄, 모두 충족)
 │    └─ RunSecret_Condition_Card (선택적: 특정 카드를 가리키는 조건 줄)
 └─ RunSecret_Reward           (secretId+rewardIndex: 보상 효과 한 줄)

RunShop (신규 단일 객체: 상점 전역 규칙)
RunShopItem (신규 엔티티: 상품)
 ├─ RunShopItem_Value      (선택적: 수치가 있는 상품)
 └─ RunShopItem_NestLimit  (선택적: 둥지당 한도가 있는 상품)
```

### 9.2 스키마와 시험판 값

| JSON(= `EData` 값명) | 키 | 필드 | 시험판 값 |
|---|---|---|---|
| `RunConfig` | - | 기존 `pickCount`, `startStageLinear` + `battleSeconds`, `cardHpThresholds`(float[]), `offerCount`, `evolvePityOffer`, `growthCardCounts`(int[]), `heroHpBase`, `heroHpStep`, `heroPowerBase`, `heroPowerStep`, `bossHpMul` | 3, 1, 150, [0.6,0.25], 3, 4, [2,4,6,8], 0.55, 0.10, 0.70, 0.04, 1.2 |
| `RunConfig_StageCap` | - | `lastStageLinear` | 3 |
| `RunCardCategory` | `category` | `category`, `offerWeight`, `minSpeciesCards` | §4.1 표 4행 |
| `RunCard` | `cardId` | `cardId`(string), `category`, `targetKind`(`EachSpecies`/`Species`/`Team`), `nameKey`, `descKey` | 18행 |
| `RunCard_Species` | `cardId`+`race` | `cardId`, `race`(ERace) | 고유 강화 3 + 변신 6 + 조합 6 = 15행 |
| `RunCard_Limit` | `cardId` | `cardId`, `maxStack` | 강화 6행(3), 변신·조합 9행(1) |
| `RunCard_Op` | `cardId`+`opIndex` | `cardId`, `opIndex`, `op`(ERunOp), `value` | §4.3 의 효과 한 항목 = 1행 |
| `RunCard_Op_Race` | `cardId`+`opIndex` | `cardId`, `opIndex`, `race` | `Combo_WallCurse` 2행, `Combo_DeathMarch` 2행 |
| `RunCard_ShotFx` | `cardId` | `cardId`, `fx`(EVisual 값명) | `Evolve_ReaperThrow`·`Evolve_HexSnipe` = `ArcherArrowFx` |
| `RunCard_IconRace` | `cardId` | `cardId`, `race`(ERace, 그 카드의 `RunCard_Species` 중 하나) | `Combo_WallCurse` = Hexia, `Combo_DeathMarch` = Lemur, `Combo_CursedBlade` = Nox |
| `RunCard_IconSymbol` | `cardId` | `cardId`, `symbol`(ERunCardSymbol 값명) | `Filler_Hp` = Shield, `Filler_Power` = Swords, `Filler_Coin` = Coin |
| `RunSecret` | `secretId` | `secretId`(string), `race`(ERace, 보상 대상·출전 필요), `nameKey`, `descKey` | `Secret_Wraith`(Lemur), `Secret_Reaper`(Nox), `Secret_Hex`(Hexia) |
| `RunSecret_Condition` | `secretId`+`conditionIndex` | `secretId`, `conditionIndex`, `kind`(ERunSecretCondition), `value`(int) | Wraith: `CardPickAtLeast` 2 / Reaper: `SpeciesCardsAtMost` 0, `StageAtLeast` 3 / Hex: `ShopSkipStreakAtLeast` 2 |
| `RunSecret_Condition_Card` | `secretId`+`conditionIndex` | `secretId`, `conditionIndex`, `cardId`(FK RunCard) | `Secret_Wraith` 0번 = `Boost_Power` |
| `RunSecret_Reward` | `secretId`+`rewardIndex` | `secretId`, `rewardIndex`, `op`(ERunOp), `value` | Wraith: `TraitTier` 3 / Reaper: `TraitTier` 3 / Hex: `TraitTier` 3, `PowerMul` 1.25 |
| `RunShop` | - | `slotCount`, `refreshBaseCost`, `refreshStepCost`, `clearCoins`, `coinsPer10Sec` | 4, 30, 20, 120, 5 |
| `RunShopItem` | `itemId` | `itemId`(string), `kind`(ERunShopKind), `price`, `weight`, `nameKey`, `descKey` | §5.3 표 6행 |
| `RunShopItem_Value` | `itemId` | `itemId`, `value` | NestOutput 1, NestHaste 0.85, SoulShard 1, Reroll 1 |
| `RunShopItem_NestLimit` | `itemId` | `itemId`, `maxPerNest` | NestOutput 1, NestHaste 2 |

- `cardId`·`itemId` 는 문자열이다. 에셋 로드 키가 아니므로 카드를 늘려도 enum 을 고치지 않는다.
- `targetKind`: `EachSpecies` = 출전 몬스터마다 한 장씩 생김(`{0}` 이름 치환, 중복 상한은 몬스터별), `Species` = `RunCard_Species` 행의 몬스터(전부 출전해야 후보), `Team` = 출전 전원.
- `RunCard_Op_Race` 행이 없는 효과 줄은 그 카드의 대상 전원에 적용한다.
- 숨은 능력의 모든 조건은 그 행의 `RunSecret.race` 기준으로 판정한다. `CardPickAtLeast` 는 그 카드 중 **대상이 그 몬스터인 획득만** 센다(`Boost_Power` 같은 템플릿도 다른 몬스터 것은 제외). `SpeciesCardsAtMost` 는 그 몬스터의 보유 카드 수다. `StageAtLeast`·`ShopSkipStreakAtLeast` 는 런 전체 값이다.
- 대표 아이콘은 카드마다 **정확히 1개**다(§6.6). 대상 몬스터가 하나면 그 몬스터 아이콘(행 없음), 둘 이상이면 `RunCard_IconRace`, 대상이 없으면(`Team`) `RunCard_IconSymbol`. 새 아트는 없다.
- `Strings_Ko` 신규 ID 는 기존 최대 ID + 1 부터.

### 9.3 로드 검증(위반을 모아 한 번에 예외, 기존 `ChapterDataException` 방식)

- `cardId` 유일, 모든 카드에 `RunCard_Op` 1행 이상, `opIndex` 0부터 연속.
- `Species` 카드는 `RunCard_Species` 1행 이상, `EachSpecies`·`Team` 은 0행. `Combo` 는 2행, `Evolve` 는 1행.
- `Evolve`·`Combo`·`Boost` 는 `RunCard_Limit` 존재, `Filler` 는 없음. `Filler` 행 수 ≥ `offerCount`.
- 배율 효과 값 > 0, `OutputAdd`·`TraitTier`·`Coin` 은 양의 정수. `TraitTier` 는 `RunSecret_Reward` 에서만 쓰고(카드 효과 줄에 있으면 예외) ≤ 3, 대상 몬스터에 `MonsterTrait` 행 존재.
- 숨은 능력: `secretId` 유일, 조건·보상 각각 1행 이상(index 0부터 연속), `CardPickAtLeast` 줄은 `RunSecret_Condition_Card` 필수·그 외 종류는 행 없음, 가리킨 카드가 그 몬스터를 대상으로 할 수 있어야 함, `SpeciesCardsAtMost` 값 ≥ 0·그 외 ≥ 1, 보상에 `Coin` 불가.
- `Boost` 카드의 효과 줄은 배율 종류만(영혼 슬롯 적용식 전제).
- `cardHpThresholds` 내림차순 0~1, `growthCardCounts` 4개 오름차순.
- `cardHpThresholds` 는 영웅 스킬 해금 비율(`HeroArchetype_Skill`: 0.85·0.65·0.45)·`Stage_Rule_Trigger.hpFraction`(0.75·0.55·0.35)과 겹치면 예외(허용 오차 0.0001, 기존 `ChapterDatabase` 검증과 같음). 기존 검증은 `BalanceConfig.passiveThresholds` 만 보므로 런 값은 런 로더가 검사한다. 0.6·0.25 는 통과한다. 1-4 봉인 해제값(`unlockHpFraction` 0.6, 규칙 수치)은 2번째 카드와 같은 시점이며, 해제 후 `TriggerQueue` 가 카드를 여는 동작을 그대로 둔다(시험판에는 1-4 없음).
- `RunShop.slotCount` ≤ `RunShopItem` 행 수.
- 대표 아이콘이 정확히 하나로 정해져야 한다: `Species` 대상 2행 이상 = `RunCard_IconRace` 필수(값은 그 카드의 대상 중 하나), `Team` = `RunCard_IconSymbol` 필수, 그 외 카드는 두 표에 행이 없어야 한다.

### 9.4 몬스터 추가 비용

| 구분 | 필요한 것 |
|---|---|
| 데이터 | `Race`, `Race_Monster`(등급 1~5), `Race_Run`, `MonsterStat`, `Grade_Fx` 계열, `RunCard`+하위 행(고유 강화 1, 변신 2, 조합), `RunSecret`+하위 행(선택), `Strings_Ko` |
| 에셋 | 등급 프리팹 5, 시트, 아이콘, 등급 이펙트. 몬스터 아이콘은 `RunCardSelectionPopup`·`RunStartPopup` 프리팹의 아이콘 배열에도 꽂는다 |
| enum 한 줄씩(로직 없음) | `ERace` 1값, `EMonster` 5값 |
| 새 코드 | **새 능력 동작**을 쓰는 변신·숨은 능력(능력별 1회), 새 조건 종류(§4.8) |
| **선행 코드 정리(1회, 슬라이스 6)** | `MonsterGrades` 는 "기준 몬스터 6종" 산술로 등급을 해석해 7번째 몬스터를 뒤에 붙이면 오해석한다 → `Race_Monster` 표 조회로 교체. `MonsterGrades.BaseMonsters` 목록, `BattleController.MonsterDisplayScale` 의 몬스터별 분기, `MonsterTraitService` 의 몬스터 지정 분기를 데이터 조회로 교체 |

새 몬스터의 공통 강화 카드 3장은 템플릿이라 추가 행이 0이다. 위 선행 정리 전에는 "데이터만으로 추가"가 성립하지 않는다.

## 10. 구현 슬라이스

| # | 내용 | 플레이 가능한 결과 | 문서·승인 |
|---|---|---|---|
| 1 | **카드로 키우는 전투 1판**: `RunCard*` 데이터, 제시 함수, 효과 적용기, 3종, 카드 3회, `RunCardSelectionPopup`(영혼 슬롯 포함)과 챕터 전투 화면, 성장 등급, 크기·발사 연출, 숨은 능력 판정·연출(전투 중 조건), 런 난이도 공식(1-1) | 1-1 한 판에서 변신을 보고 이기고 진다 | 이 문서 |
| 2 | **3판 + 상점(시험판 완성)**: 연속 진행, 인계 재적용, `RunShopPopup`, 엽전, 상점·3번째 전투 조건의 숨은 능력, 런 종료·클리어 결과창, 상한 3 | 8분 23초짜리 런 | 이 문서 → **재미 판정 게이트** |
| 3 | 전체 길이: 상한 해제, 중간 저장, 몬스터당 카드 확장, 6종 개방, 25스테이지 곡선 | 1-1~5-5 런 | 별도 기획서 |
| 4 | 마을 해금, `MetaProfile` v16, 클라우드 | 런 사이 선택지 확장 | 별도 기획서 |
| 5 | 기존 모드 전환·정리(§8) | 런 중심 마을 | 별도 기획서 + 폐지 항목별 승인 |
| 6 | 7번째 몬스터(선행 코드 정리 포함) | 첫 추가 몬스터 | 별도 기획서 |

**재미 판정(슬라이스 2 후, 사용자가 5런 플레이)**: ① 5런 중 3런 이상에서 변신 구성이 서로 달랐다 ② 상점에서 무엇을 살지 망설인 순간이 있었다 ③ 6번째 런을 하고 싶다. 셋 다 "예"면 슬라이스 3 착수, 하나라도 "아니오"면 카드·상점을 고쳐 다시 판정한다.

## 11. 구현 요청사항(gameplay-programmer, 슬라이스 1·2)

### 11.1 Enum(`CommonEnum.cs`)

- 신규: `ERunSecretCondition { CardPickAtLeast, SpeciesCardsAtMost, StageAtLeast, ShopSkipStreakAtLeast }`, `ERunCardCategory { Boost, Evolve, Combo, Filler }`, `ERunTarget { EachSpecies, Species, Team }`, `ERunOp { HpMul, PowerMul, CooldownMul, RangeMul, MoveSpeedMul, DamageTakenMul, PeriodMul, OutputAdd, SizeMul, TraitTier, Coin }`, `ERunShopKind { NestOutput, NestHaste, NestSwap, BoostCard, SoulShard, Reroll }`, `ERunCardSymbol { Shield, Swords, Coin }`
- append: `EData` 에 `RunConfig_StageCap`, `RunCardCategory`, `RunCard`, `RunCard_Species`, `RunCard_Limit`, `RunCard_Op`, `RunCard_Op_Race`, `RunCard_ShotFx`, `RunCard_IconRace`, `RunCard_IconSymbol`, `RunSecret`, `RunSecret_Condition`, `RunSecret_Condition_Card`, `RunSecret_Reward`, `RunShop`, `RunShopItem`, `RunShopItem_Value`, `RunShopItem_NestLimit` / `EUI` 에 `RunShopPopup`, `RunCardSelectionPopup`(기존 `RunCardPanel` 값은 삭제 승인 전까지 자리 유지)

### 11.2 Interface(`Run/CommonInterface.cs`)

- `IRunSession` 확장: 읽기 `RunSeed`, `Coins`, `Rerolls`, `NestOutputBonus`, `NestHasteCount`, `Picks`(cardId·race·grade), `EvolveOffered`(변신이 한 번이라도 제시됐는가, §4.5 보장 판정) / 쓰기 `MarkEvolveOffered()`, `RecordPick(string cardId, ERace? race, int grade)`(`race` null = `Team`·조합), `TrySpendCoins(int)`, `AddCoins(int)`, `TryUseReroll()`, `SwapNest(int slot, ERace race)`, `AdvanceStage()`; 숨은 능력용 읽기 `AwakenedSecrets`, `ShopSkipStreak` / 쓰기 `MarkAwakened(string secretId)`, `CloseShopVisit(bool boughtAnything)`(구매 0건이면 `ShopSkipStreak` +1, 아니면 0. 새로고침은 구매가 아니다)
- `IRunShop`: `Items`, `TryBuy(int index, int nestSlot, ERace? race)`, `TryRefresh()`, `RefreshCost`, `Close()`(`CloseShopVisit` 호출)

### 11.3 순수 로직(Unity 비의존, EditMode 대상)

- `RunCardOffer.Draw(db, session, offerIndexInStage, rerollCount)` (§4.5)
- `RunCardRules.IsEligible(card, race, session)` — 기존 `RunCardRules.IsCandidate` 를 대체
- `RunGrowth.GradeOf(speciesCardCount)` (§4.6)
- `RunDifficulty.HeroHpMul(n, isBoss)`, `HeroPowerMul(n)` (§6.2)
- `RunCardScale.Apply(value, effectMul)` (§4.7)
- `RunSecretRules.FindNew(db, session)` — 새로 충족한 `secretId` 목록(데이터 행 순서, 이미 깨어난 것·출전하지 않은 몬스터 제외, §4.8)
- `RunShop`(§5)
- `RunCardPopupViewModel`(§6.6): 제시 3장·영혼 슬롯 상태·다시 뽑기·획득 확정. 카드 한 장의 표시값은 `RunCardViewData`(cardId, 이름, 설명, 분류, 분류 색, 대상 몬스터, 보유 중첩, 중첩 상한, 등급 이름·색, 대상 지정 가능·지정됨, 대표 아이콘 = 몬스터 `ERace` 이거나 `ERunCardSymbol`)

### 11.4 기존 코드 연결점

| 위치 | 할 일 |
|---|---|
| `BattleSpecResolver.ResolveRun` / `BattleSpec.ComputeHeroStats` | 런은 §6.2 공식 사용. 다음 번호가 없거나 상한 초과면 런 클리어 |
| `BattleController`(Run) | 제한 `battleSeconds`, 액티브 트리거 없음, 카드 트리거 = 시작 1회 + `cardHpThresholds`, §6.4 시작 순서, 4축 시너지·`CardPickCounter` 미사용 |
| 효과 적용기(신규 `RunCardApplier`) | 수치 6종(`HpMul`·`PowerMul`·`CooldownMul`·`RangeMul`·`MoveSpeedMul`·`DamageTakenMul`) → `RegisterMonsterTypeBuff`(필드 소급 포함), `PeriodMul` → 대상 둥지 `Spawner.ScalePeriod`, `OutputAdd` → `IncrementSpawnerOutput`, 성장 등급 → `ReplaceSpawnerOutput` |
| `SizeMul` | `ApplyMonsterStatsCore` 가 넘기는 `displayScale` 에 런 크기 배율을 곱한다. `MonsterGradeVisual` 이 1 미만 값과 필드 재적용을 그대로 처리하는지 확인. 시험판의 크기 변화는 **보이는 것만** 바꾼다. 콜라이더·`CollisionDistanceOf` 는 그대로이며 대가는 수치로 표현한다 |
| 발사 연출 | 사신·저주술사 프리팹(등급 Variant 상속)에 `RangedHitFx` 를 비활성으로 두고 `fx` 키를 설정하는 메서드 추가. 몬스터 구성 때마다 켜짐/꺼짐을 절대 대입(풀 재사용 누수 방지). `RangedHitFx` 는 영웅용으로 작성돼 있어 몬스터 적용을 먼저 확인 |
| `MonsterTraitService` | 런은 단계 표를 `RunSession.AwakenedSecrets` 의 `TraitTier` 보상에서 만든다. 전투 중 발견을 위해 `SetTier(species, tier)` + 필드 몬스터 재구성 추가. 단계가 0 에서 양수가 될 때는 지금 생성자에서만 하는 구독(도깨비불 가시 껍질의 영웅 `OnDamageDealt`)도 `SetTier` 가 수행한다(빠지면 데이터로 추가한 그 능력이 조용히 동작하지 않는다) |
| 숨은 능력 | `BattleController`(Run)가 §4.8 판정 시점에 `RunSecretRules.FindNew` 호출 → `MarkAwakened` → 배너 → 보상을 `RunCardApplier` 와 같은 경로로 적용. 성장 등급·카드 수에는 넣지 않는다 |
| `SkillUnlockCutsceneController` | 완성 문구를 그대로 재생하는 `EnqueueMessage(string)` 추가(기존 `Enqueue` 불변)와 재생 종료를 기다릴 수단 추가. 런 전투에서 배너 핸들을 영웅 스킬 컷인과 한 큐로 공유 |
| 영혼 슬롯 | `SoulSlotService` 의 카드 식별자를 `ECardId` → 문자열 `cardId` 로, `RunCardPanelViewModel` 을 `RunCardPopupViewModel`(입력 `RunCardViewData`)로 교체 |
| 카드 선택 호출 | 런은 `_isRun` 분기에서 `EUI.RunCardSelectionPopup` 을 띄우고 완료를 기다린 뒤 `Resume()`. `RunCardPanel` 상주 열기, `ApplyRunViewInset`, `_runPickTcs` 강제 해제 호출 제거. 챕터·탑·데일리 분기는 수정하지 않는다 |
| 첫 소환 순서(런) | 1번째 카드 획득 후에 `ApplyFirstSpawnDelays` 와 `_spawnersActive` 가동(§6.6). 다른 모드의 시작 순서는 불변 |
| `BattleHud` | `BattleHudArg` 에 런 표시값 1개 추가: 참이면 액티브 카운트다운·빌드 패널·시너지 패널 숨김. 거짓(기본)이면 현행. 런은 `OnRightColumnChanged` 를 넘기지 않는다(현행 코드와 같음) |
| `BattleViewModel` | 런은 `BindTriggerThresholds` 에 빈 액티브 배열과 `cardHpThresholds` 를 넘긴다. 런 카드는 `AddPick(CardData)` 를 부르지 않는다 |
| `CardView` | §6.6 의 추가 메서드 2개(`BindRun`, `SetInteractable`). 기존 `Bind`·`SetKind`·`SetAxisIcon` 은 불변 |
| 디버그·도구 | 런 시뮬레이션용 선택 함수(`RunCardViewData` 3장 → 1장) 추가. `PlayDriver.Sweep` 이 런을 순회할 때는 `RunCardSelectionPopup` 의 `PickButton` 을 처리하고, 다시 뽑기·룰렛 버튼은 누르지 않는다 |
| 기존 테스트 | `RunPcLayoutTests`·`RunCardPanelViewModelTests` 등 오른쪽 패널을 단언하는 테스트는 새 구성에 맞춰 교체 |
| 결과창 | 런 변형: 도달 스테이지, 획득 카드, 발견한 숨은 능력(있을 때만 구역 생성), 승리 시 [상점으로], 패배·클리어 시 [마을로] |
| 비오염 | 런은 `MetaProfile` 을 쓰지 않는다(기존 Run 규칙 유지) |
| `Race_Run` 3행 | 실데이터 6행을 단언하는 기존 테스트가 있으면 함께 갱신 |

### 11.5 에셋 키

- `RunShopPopup.prefab`, 셀 `RunShopItemCell.prefab`(둥지 선택은 기존 `RunNestTile.prefab` 재사용) → `Assets/_Lair/Art/UI/`, Addressable. 팝업 크기 1136×640.
- JSON 18개 = `EData` 값명. SO 신규 0. 신규 아트 0.
- `RunCardSelectionPopup.prefab`: `CardSelectionPopup.prefab`(가로 3줄)의 Prefab Variant, Addressable. 배치는 §6.6 좌표. 줄 구조는 상속하고 설명 폭만 줄인다. 추가 위젯은 줄 밖 오른쪽의 룰렛 대상 버튼 3, 영혼 슬롯 바(조각 수·안내·릴·돌리기), 다시 뽑기 버튼. 아이콘 배열(몬스터 6·기호 3) 배선. 스프라이트는 기존 `CardSelect*`·`CommonUI*` 재사용.
- 전투 HUD 프리팹은 수정하지 않는다.

## 12. 검증 게이트

### 12.1 test-engineer

| ID | 항목 | 통과 기준 |
|---|---|---|
| RB1 | 데이터 검증 | §9.3 위반 각각 예외 |
| RB2 | 제시 규칙 | 시드 10,000런 × 9제시에서 자격 없는 카드 0, 중복 0, 항상 3장 |
| RB3 | 갈래 배타 | 변신 획득 후 같은 몬스터의 다른 변신 제시 0 |
| RB4 | 변신 보장 | 10,000런 전부 4번째 제시까지 변신 1회 이상 |
| RB5 | 시드 결정성 | 같은 상태 두 번 호출 = 같은 3장·같은 상점 진열 |
| RB6 | 인계 | 2번째 전투 시작의 몬스터 배율·둥지 마릿수·주기·등급 = 1번째 종료 + 상점 구매분. 엽전 재지급 0 |
| RB7 | 등급 슬롯 | 강화만 배율 적용, 7등급 모두 결과 > 0 |
| RB8 | 상점 | 음수 잔액 0, 연속 클릭 1회 처리, 둥지 한도, 새로고침 30·50·70 |
| RB9 | 연장 | `RunConfig_StageCap` 없는 테스트 데이터에 챕터 1행 + 스테이지 5행을 더하면 런이 이어짐 |
| RB10 | 비오염·회귀 | 런 전후 `MetaProfile` 동일, 챕터·탑·데일리 카드 흐름 불변 |
| RB11 | 기존 팝업 불변 | `CardSelectionPopup.cs`·`CardSelectionPopup.prefab` 변경 0, 챕터·탑·데일리는 `EUI.CardSelectionPopup` 을 띄우고 HUD 의 카운트다운·빌드·시너지 패널이 보인다. 기존 카드 선택 테스트 통과 |
| RB12 | 런 팝업 흐름 | 선택 중 `timeScale` 0·시계 정지, 30초를 기다려도 자동 선택 없음, ESC 로 안 닫힘, 같은 프레임 연타에도 획득 1회·조각 차감 1회, 회전 중 선택·다시 뽑기 거절, 획득 후 `timeScale` 복구. 다시 뽑기로 줄을 다시 바인딩한 뒤 한 번 누르면 새 카드 1장만 획득(옛 리스너 호출 0). 룰렛 대상 버튼을 눌러도 카드가 획득되지 않음. 1번째 카드를 획득하기 전에는 필드 몬스터 0(10초 대기 후 확인), 획득 후 첫 소환에 그 카드 효과 반영 |
| RB13 | 숨은 능력 판정 | 3개 각각 조건 경계 직전 0회·충족 시 1회, 두 번 깨어나지 않음, 출전하지 않은 몬스터는 0. 날 갈기 1장→2장, 3번째 전투 시작의 사신 카드 0장/1장, 상점 연속 지나감 1회/2회(중간 구매 시 초기화, 새로고침만 한 방문은 지나감). 보상은 즉시 적용·다음 전투 재적용 1회, 보유 카드 수·성장 등급·조합 자격 불변 |
| RB14 | 미발견 흔적 0·연출 순서 | 숨은 능력이 하나도 깨어나지 않은 런에서 런 시작·카드 팝업·상점·HUD·결과창의 모든 글자에 `RunSecret.nameKey`·`descKey` 문구 0건, 잠금 칸·진행도·"발견" 구역 0, 카드 제시·상점 상품에 숨은 능력 0. 발견 시 배너 2번이 끝난 뒤에 다음 카드 창·첫 소환 |

### 12.2 qa-simulator(기존 `BalanceSimulationTest` 에 런 모드·카드 강제 선택·상점 정책을 넣는 작업이 선행)

| ID | 항목 | 통과 기준(1,000런, 무작위 선택) |
|---|---|---|
| RQ1 | 스테이지 승률 | 1-1 70~90%, 1-2 55~80%, 1-3 45~75% |
| RQ2 | 처치 시간 | 승리 판 중앙값 80~115초 |
| RQ3 | 갈래 균형 | 몬스터별로 A 강제와 B 강제의 3스테이지 클리어율 차 15%p 이하 |
| RQ4 | 구성 균형 | 변신 8조합(2×2×2)의 클리어율 최대−최소 25%p 이하 |
| RQ5 | 독주 카드 | 어떤 카드도 보유/미보유 클리어율 차 20%p 이하 |
| RQ6 | 부하 | 전 둥지 증원 + 쪼갠 넋 최악 구성의 동시 몬스터 수와 프레임 기록, 30fps 이상 |
| RQ7 | 25스테이지 곡선(슬라이스 3) | 슬라이스 3 기획서에서 목표 구간 확정 |
| RQ8 | 숨은 능력 도달·효과 | 무작위 선택 + 상점 반반 지나감 정책에서 발견율: 성난 넋 5~20%, 잊힌 낫 10~25%, 빈손의 저주 20~30%, 하나 이상 30~55%. 그 방향 정책(보이면 날 갈기 / 사신 카드 회피 / 항상 지나감)의 발견율: 45% 이상 / 80% 이상 / 100%. 각 방향 정책의 3스테이지 클리어율이 기준 정책(같은 선택, 보상 끔·상점 정상 이용) 대비 0%p 이상 +15%p 이하(발견한 쪽이 손해 보지 않음. 1,000런 표본에서 0 아래 3%p 이내면 다시 측정). 앞의 두 능력은 대가 없는 강화라 보상 끔과의 차이를 보고, 빈손의 저주는 상점을 버린 비용까지 비교하므로 미달이면 그 보상의 `PowerMul` 을 올린다 |

### 12.3 ui-visual-reviewer

1280×720·1920×1080 에서 다음을 캡처로 확인한다.
- 런 카드 선택 팝업(1280×800 도 추가 확인): 가로 3줄(분류·대상 식별, 줄마다 대표 아이콘 1개)·줄 밖 룰렛 대상 버튼·영혼 슬롯 바가 겹치지 않고 화면 안, 글자 11 이상, 설명이 선택 버튼 아래로 들어가지 않음, 호버·눌림에서 줄이 룰렛 버튼을 가리지 않음, 일러스트·시너지 칩 잔재 없음.
- 런 전투 화면: 전장이 전체 폭이고 숨긴 패널의 장식 잔재가 없음. 챕터 팝업·HUD 캡처는 변경 전과 같음.
- 상점 팝업·결과창의 글자 넘침 0. 변신 6종이 전투 화면에서 구별됨.
- 숨은 능력 배너 2종이 한 줄로 잘리지 않고, 발견 전 화면에 관련 장식·빈 칸이 없음.

## 13. CLAUDE.md §8 충돌과 승격 문구 초안(CLAUDE.md 는 수정하지 않음)

### 13.1 충돌표

| 현행 규칙 | 이 기획 | 처리 |
|---|---|---|
| 런 승격: "첫 전투(1판)에 한정" | 3판 연속 | 시험판 3판으로 개정 |
| 런 승격: 연속 진행·랜덤 상점·조각 수급 금지 | 모두 도입 | 해제 |
| 런 승격: 둥지별 티어 구매 금지 | 넣지 않음(증원·가속은 둥지 단위) | 티어 금지 유지, 증원·가속 허용 명시 |
| 런 승격: 보상·기록 반영·유물 금지 | 유지 | 유지 |
| 런 승격: 카드 후보 = 출전+공용, 허용 JSON 목록 | 런 전용 카드로 교체 | 목록 교체 |
| "신규 몬스터" 금지 | 시험판은 기존 3종 | 유지 |
| 몬스터 등급: "등급 몬스터 전용 스킬·AI·공격 방식" 금지, 등급은 상점 승급 | 런 카드가 등급 프리팹의 사거리·공격 연출을 바꿈, 런 안 임시 성장 등급 | "카드에 의한 변화이며 등급 전용이 아님, 런 메모리 한정" 명시 |
| 2026-11-27 몸 색 불변 | 크기·연출만 | 준수 |
| 런 승격: 전투 HUD 는 PC 가로 레이아웃(왼쪽 전장, 오른쪽 영혼 슬롯·`RunCardPanel`) | 챕터 전투 화면 + 모달 카드 선택 팝업 | 해당 문구 삭제·교체 |
| 신규 UI 화면 금지, 공통 UI 의 구조 변경 금지 | `RunShopPopup`, `RunCardSelectionPopup`(Variant), 런 결과창 변형, 런에서 HUD 일부 숨김 | 런 한정 예외(기존 카드 선택 팝업·HUD 프리팹 구조는 불변) |
| 별도 메인 메뉴/세팅 화면 금지 | 상점은 런 중 팝업 | 유지 |
| 특성은 상점 영구 구매(심연 결정) | 런에서 숨은 조건 달성 시 임시 개방 | 런 한정 예외 |
| 스킬 해금 컷인은 영웅 스킬 전용 | 숨은 능력 발견 알림에 재사용 | 런 한정 재사용 허용 |
| 시너지 4축·카드 28장 구성 | 런은 미사용, 다른 모드 불변 | 런 한정 예외 |
| 컨셉서 §1·§4(5분 런, 30초·HP 10% 트리거), §7(메타 성장), §8(2~4분 처치), §11 | 런 150초·카드 3회 | 컨셉서 개정은 슬라이스 5 승인 때(시험판은 별도 모드) |

### 13.2 승격 문구 초안(기존 "런 시작 종족 편성·영혼 슬롯 허용" 항목을 대체)

> - **런 로그라이크 시험판 허용 (2026-11-27 v0.3 승격, 사용자 승인 후) - 단 새 런 모드의 3스테이지(1-1~1-3)·기존 몬스터 3종(망령·사신·저주술사)에 한정** - 마을 "런 시작"에서 몬스터 3종을 골라 둥지 6곳에 배정하고, 전투(제한 150초)마다 런 전용 카드(강화·변신·조합·채움)를 3번 3택 1로 얻으며, 특정 플레이 조건을 채우면 몬스터의 숨은 능력이 깨어나고(발견 전에는 어디에도 표시하지 않음, 발견 알림은 기존 스킬 해금 컷인 재사용, 기록은 그 런에서만), 스테이지를 깨면 상점(`RunShopPopup`)에서 런 전용 엽전으로 둥지 증원·가속·몬스터 교체·강화 카드·영혼 조각·다시 뽑기권을 산다. 패배하면 런이 끝난다. 이 모드에서만 카드로 몬스터의 크기·사거리(근접/원거리 전환)·공격 연출·마릿수·성장 등급(기존 등급 몬스터 프리팹 재사용)·고유 특성이 런 안에서 바뀌며, 이는 등급 전용 공격 방식이 아니다. 몸 색은 바꾸지 않는다. 메타 성장·유물은 적용하지 않고 `MetaProfile`·클라우드·랭킹·도감·도전과제에 쓰지 않는다. 허용 범위는 ① JSON(`RunConfig` 필드 추가·`RunConfig_StageCap`·`RunCardCategory`·`RunCard*`·`RunSecret*`·`RunShop`·`RunShopItem*`, 기존 `RunConfig_Nest`·`Race_Run`·`Soul*`) ② 메모리 전용 `RunSession` ③ `RunShopPopup`·`RunCardSelectionPopup`(가로 3줄 `CardSelectionPopup` 의 Prefab Variant, 줄마다 대표 아이콘 1개, 영혼 슬롯·다시 뽑기 포함) 신규 UI, 런 결과창 변형, 기존 `RunStartPopup` ④ 런 전투 화면은 챕터 전투 화면을 그대로 쓰고(전장 전체 폭) 런에 없는 액티브 카운트다운·빌드·시너지 패널만 숨긴다. 이전의 PC 가로 레이아웃(오른쪽 `RunCardPanel`)은 폐지한다. 챕터·탑·데일리의 카드 선택 팝업과 HUD 는 바꾸지 않는다. **4스테이지 이상, 중간 저장, 마을 해금, 둥지별 티어, 신규 몬스터, 신규 스테이지 규칙, 신규 아트, 보상·기록 반영, 기존 챕터·탑·데일리·유물·영구 육성의 변경·폐지, ★ 목표는 계속 금지.** 별도 메인 메뉴/세팅 화면 금지는 유지. 세부는 `docs/design/run-roguelike-build.md`.

## 14. 결정 필요(사용자 선택, 중요도 순)

| # | 질문 | 추천 | 대안 |
|---|---|---|---|
| 1 | 시험판 동안 기존 모드를 남기나 | 남긴다. 재미 확인 후 §8 처리표를 항목별 승인 | 지금 런으로 전면 교체(회귀·보유분 처리를 먼저 해야 함) |
| 2 | 전체 런 길이(25스테이지 74분 45초) | 전투 길이 유지 + 중간 저장 | 전투 60초(58분 5초, 카드 선택 비중 증가) |
| 3 | 패배하면 | 런 종료, 다음 런은 1-1 | 목숨 2개(런이 길어 좌절이 크면 슬라이스 3 에서 재검토) |
| 4 | 전환 때 기존 보유분 | 데이터 보존, 능력치 적용 중단, 외형만 마을에서 감상 | 보유량에 따라 해금 일부 선지급(요구 9 의 "해금은 선택지만" 안에서 가능) |
| 5 | 시험판 3종 | 망령·사신·저주술사 | 망령·사신·역병귀(독 빌드를 보지만 숨은 능력 보상이 독 컴포넌트에 의존) |
| 6 | 영혼 슬롯 | 강화 카드에만 남김 | 제거 |
| 7 | 발견한 숨은 능력을 런 밖(도감)에 기록하나 | 시험판은 남기지 않는다(저장 0, 발견의 놀라움부터 검증). 기록은 슬라이스 4 에서 "발견한 것만" 보여 주고 빈 칸·총개수 없이 검토 | 시험판부터 기록(저장·화면 추가) |

위 선택과 별개로 §13.2 승격 문구 승인이 구현 착수 조건이다. 해금 방식(추천: 도달 업적, 재화 없음)은 슬라이스 4 기획서에서 확정한다.

## 15. 위험

| 위험 | 영향 | 대응 |
|---|---|---|
| 원거리 변신이 몬스터에서 안 통함(영웅 추격·연출·`SpawnTravelCompensation`) | 핵심 예시 실패 | 슬라이스 1 첫 작업으로 낫 던지기 1장만 spike |
| 영웅 광역에 작은 몬스터가 쓸려 한 갈래가 항상 정답/오답 | H1 실패 | RQ3, 수치는 `RunCard_Op` 만 수정 |
| 영웅 1명(기사)이라 갈래 상성 검증 부족 | 슬라이스 3 에서 균형 붕괴 | 5영웅 헤드리스 비교를 슬라이스 3 선행 |
| 난이도 시작값이 측정 없는 추정 | 첫 판이 너무 쉽거나 어려움 | `RunConfig` 수치만 조정, RQ1·RQ2 |
| 카드 42회 상한 | 전체 런 후반이 채움 반복 | 슬라이스 3 진입 조건: 비채움 획득 상한 75회 이상 |
| 증원·변신으로 동시 몬스터 증가(전역 캡 없음) | 프레임 저하 | 증원 둥지당 1, RQ6 |
| 작업 트리의 미커밋 수정(`RunCardPanel.cs`·`RunCardPanelViewModel.cs`·`BattleController.cs`·`RunStrings.cs`·`BattleHud.cs`·`Strings_Ko.json`, 이 기획 세션이 만들지 않음) | 오른쪽 패널 방식의 변경일 수 있어 이 기획과 충돌한다. §6.6 의 코드 조사도 이 작업 트리 기준이라 커밋된 코드와 다를 수 있다 | 슬라이스 1 착수 전에 메인이 사용자와 보존·커밋·되돌리기를 정하고, gameplay-programmer 가 §6.6 근거를 다시 대조한다 |
| `RunCardSelectionPopup` Variant 의 컴포넌트 교체 | 참조 재연결 누락 | RB11·RB12, §12.3 캡처 |
| `CardView` 에 런용 메서드 추가·같은 줄 재바인딩 | 공용 셀이라 챕터 표시에 영향 가능, 클릭 리스너 중복 | 기존 메서드 불변, 입력 잠금은 `OnEnable` 에서 초기화, `BindRun` 은 이전 리스너 해제, RB11·RB12 |
| 숨은 능력을 아무도 발견하지 못하거나 너무 흔함 | 놀라움 소실 | RQ8, 조건·보상은 `RunSecret*` 행만 수정 |
| 빈손의 저주 조건이 일부러 하면 100% 이고 3번째 전투에만 효과 | 상점을 버리는 것이 손해이거나 반대로 정답이 됨 | RQ8 의 클리어율 비교로 `PowerMul` 값 조정 |
| 컷인 컨트롤러·카드 큐의 순서(배너 중 다음 카드 창) | 배너와 팝업이 겹침 | 배너 종료를 기다린 뒤 제시, RB14 |
| 오른쪽 패널 코드 삭제 시 연쇄 참조 | 챕터 HUD 컴파일 실패·카메라 배치 깨짐 | `ComputeDockFraction` 이전 먼저, `BattleCamera.SetRightInset` 유지(§6.6) |
| 효과 적용 경로가 전투 컨트롤러에 집중 | 회귀 | 적용기를 별도 클래스로, RB10 |
| 기존 투자(챕터·육성·탑·데일리·유물) 폐지 반발 | 플레이어 이탈 | 시험판은 공존, 폐지는 항목별 승인 |
| v0.3 검증 가설(서버 연동 → 재방문)과 어긋남 | 단계 목표 흐림 | 전환 승인 때 `project.md` 의 단계·목표 갱신을 함께 결정 |

## 16. Self-Review

- 미확정 마커 0. 시작값은 값과 확정 게이트(RQ1~RQ8)를 함께 적었다.
- 카드 수 24(정의 행 18), 비채움 상한 42, `RunCard_Species` 15행, `RunCard_Limit` 15행, 시간 503초·4485초 검산 일치.
- 숨은 능력: 카드 분류에서 제거, §4.8·§6.4·§9·§11·§12·§13 표기 일치. 조건·효과는 이 문서에만 있다.
- 식별자 `RunCard*`·`RunShop*`·`ERunOp`·`RunCardApplier`·`RunShopPopup`·`RunCardSelectionPopup`·`RunCardPopupViewModel`·`RunCardViewData` 본문·데이터·요청사항 표기 일치.
- 전투 화면: §6.6·§11·§12·§13·§15 와 사용자용 HTML·목업이 챕터 화면 + 가로 3줄 모달 팝업으로 일치. 줄 좌표는 현행 프리팹 실측값.
- JSON 18개, `RunCard_IconRace` 3행·`RunCard_IconSymbol` 3행이 §6.6·§9·§11 에서 일치.
- UI 목업: `.mockups/run-roguelike-build.html`.

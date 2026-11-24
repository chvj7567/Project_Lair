# 런 시작 종족 편성 + 영혼 슬롯 (구현용 기획서)

2026-11-24 · game-designer · 사용자용 가이드: `run-start-formation-soul-slot.html` · 합의용 목업: `.mockups/run-start-formation-soul-slot.html` · 영혼 슬롯 기준 문서: `project-lair-soul-slot-design.md` (이 문서가 수치·규칙의 SoT, 충돌 시 이 문서)

## 0. 헤더

- **목표**: 새 런을 시작할 때 서로 다른 3종을 골라 종족당 둥지 2개(총 6)에 자동 배정하고, 첫 전투의 패시브 카드 선택에서 영혼 조각으로 카드 한 장의 등급을 돌려(1회, 재회전 1회) 효과 강도를 바꿔 획득한다.
- **검증 가설**: (H1) "3종 선택"이 판마다 다른 빌드(카드 후보 구성)를 만든다. (H2) 영혼 슬롯의 "한 장 지정 → 돌리기 → 재회전/획득" 결정이 카드 선택을 더 재미있게 하되 전투 흐름을 끊지 않는다.
- **현재 단계 범위 적합성**: **범위 밖(승격 필요)**. CLAUDE.md §8 의 "던전 자유 편성"(슬롯 수 변경 금지·신규 UI 화면 금지·카드 추첨 독립 규칙·동일 몬스터 한 곳)과 "공통 UI 아트"(전투 HUD 구조 변경 금지)와 충돌한다. §9 의 승격 문구 초안이 승인되기 전에는 구현에 착수하지 않는다. 별도 메인 메뉴/세팅 화면 금지는 건드리지 않는다(런 시작은 마을 팝업).
- **핵심 메커니즘**: 마을 → 런 시작 팝업에서 풋내기 종족 3종 선택(정확히 3) → 종족 목록 순서로 정렬해 1·4 / 2·5 / 3·6번 둥지에 자동 배정 → 출전 종족 + 공용 카드가 그 런의 카드 후보. 패시브 선택은 PC 전투 오른쪽 패널에서 진행하고 영혼 슬롯(조각 3개 시작)은 7등급 룰렛으로 지정한 한 장의 효과 배율을 바꾼다.

## 1. 범위와 후속 작업

| 구분 | 이번 기획 범위 | 후속(이 문서에서 설계하지 않음) |
|---|---|---|
| 런 시작 | 종족 선택 팝업·자동 배정·미리보기·런 시작 | 런 중도 이탈/재개 저장, 클라우드 동기 |
| 전투 | 첫 스테이지 1판: 6둥지 스폰, 카드 후보 필터, PC 패널, 영혼 슬롯 | 스테이지 연속 진행(§5.6 인계 계약만 정의) |
| 둥지 티어 | 전부 기본 티어(0). 둥지별 티어 보관 자리(`NestTiers`)만 마련 | 스테이지 사이 랜덤 상점·둥지별 티어 구매 |
| 영혼 조각 | 시작 3개 고정 | 전투 중 수급·상점 |
| 기타 | - | 유물 적용, 보상·기록·랭킹 반영 |

랜덤 상점·유물·전체 스테이지 진행·조각 수급은 후속이다.

## 2. 현재 코드 조사 결과 (근거)

- 둥지 6개는 씬 스포너 6개(`FormationDatabase.SlotCount = 6`)이고 `FormationSlot.json` 이 슬롯 1~6 → 종족을 고정한다(1 Ignis, 2 Nox, 3 Hexia, 4 Lemur, 5 Miar, 6 Phantas). 전투 시작 시 `ApplyFormation()` 이 편성(`EMonster?[6]`)을 스포너 `i` 에 절대 대입한다. 이 경로를 재사용한다(편성만 런 편성으로 대체).
- 종족 후보는 `Race.json` 행 순서 = Ignis, Lemur, Nox, Hexia, Miar, Phantas(몬스터 이름 도깨비불, 망령, 사신, 저주술사, 역병귀, 환령). 1등급 몬스터는 `Race_Monster.json`(grade 1).
- 카드 효과(종 부스트·`SpawnX`)는 `MonsterGrades.SameSpecies` 로 **스포너 전체를 순회**하므로 같은 종의 두 둥지에 이미 함께 적용된다. 종 카드 후보 필터는 `Card_Species.json` + `FormationCardSpecies.IsAvailable`(any-of)가 이미 있으나, 2026-11-22 규칙으로 전투 추첨에서 쓰이지 않는다(`IsCardExcluded` 는 픽 상한만 본다).
- 패시브/액티브 덱은 `CardPool_Passive` / `CardPool_Active` 에서 각각 `CardDeck.Draw(3, isExcluded)`, 카드 선택은 모달 `CardSelectionPopup` + `PauseService.Pause()` (완전 정지). 카드 3픽 캡(`CardPickCounter`) 유지.
- 카드 수치는 `Card.json` + `Card_Param.json`(예: 사신 `cdMul` 0.7, 도깨비불 `hpMul` 1.5). **현재 "중급" 개념이 없다** → 이 기획에서 현재 수치를 "중급" 기준값으로 정의한다.
- 스테이지는 챕터 선택 후 Battle 씬 1판이고 결과창에서 재도전/마을뿐이다. **런 내 스테이지 연속 진행은 없다**(→ §5.6).
- 모드는 `EBattleMode { Chapter, Tower, Daily }` + `MetaSession.BattleMode`(메모리). 일일 도전이 "챕터 진행·기록을 바꾸지 않는" 선례다.
- 영속 데이터 `MetaProfile` Version 15. **이 기능은 저장 필드를 만들지 않는다**(런 상태는 메모리).

## 3. 런 시작 화면 (`RunStartPopup`)

### 3.1 진입·종료

| 항목 | 규칙 |
|---|---|
| 진입점 | 마을 HUD 의 "런 시작" 버튼(신규 1개, §9 승격 항목). 해금 조건 없음(첫 런부터 사용). 기존 "방어하기"(편성 팝업)·월드맵 출격은 그대로. |
| 초기 상태 | 선택 0종, 런 시작 비활성, 미리보기 6둥지 모두 "빈 둥지". |
| 뒤로/Esc/바깥 | 선택을 버리고 마을 복귀. 저장 없음. |
| 런 시작 | 정확히 3종일 때만 활성. 누르면 `RunSession` 생성(§5.1) → `MetaSession.BattleMode = Run` → Battle 씬 로드. 연타 가드: 첫 입력 후 버튼 즉시 비활성(`ResultPopup.TryBeginSceneLoad` 와 같은 방식). |

### 3.2 종족 선택(왼쪽)

- 후보는 `Race_Run.json` 행(§7) 을 `order` 오름차순으로 표시. 종족당 카드: 풋내기 몬스터 아이콘(기존 `MonsterIcons/{Name}.png`), 몬스터 이름(풋내기 = `Race_Monster` grade 1 의 표시 이름, 예 "도깨비불"), 종족 이름 작은 글씨(예 "이그니스"), 한 줄 설명(`Race.descKey`).
- 2열 목록, 영역 초과 시 세로 스크롤(기존 `CHPoolingScrollView` 패턴, Rule 03 §3). 6종에서는 3행이라 스크롤 없음, 7종은 4행.
- 카드 누름 = 토글. 선택됨: 금 테두리 + "선택됨" 텍스트. **이미 3종이면 미선택 카드는 눌려도 선택되지 않고**(상한 `RunConfig.pickCount`) 토스트 "3종을 모두 골랐어요. 하나를 해제하세요" 를 1회 표시. 선택 해제는 항상 가능.
- 상단 카운터 `선택 N / 3`(3 = `pickCount`, 문구에 하드코딩 금지).

### 3.3 둥지 미리보기(오른쪽)

- 실제 전장 상대 위치: 위 줄 `3 · 2`, 가운데 `4 · 영웅 · 1`, 아래 줄 `5 · 6`(= dungeon-formation-free 와 동일 배치). 둥지 타일은 번호 + 배정 몬스터 아이콘/이름, 미배정은 "빈 둥지".
- 선택이 바뀔 때마다 §4 의 배정 함수 결과로 즉시 갱신. 3종 미만일 때는 지금까지 고른 종을 목록 순서로 정렬해 k=0,1 순서로 §4 규칙대로 놓은 임시 배치를 보여 주고, 나머지 둥지는 "빈 둥지"로 둔다(3종 확정 시의 최종 배치도 같은 함수 — 종을 더 고르면 앞 종의 둥지 번호가 바뀔 수 있다).
- 하단: "선택한 종족은 둥지 2개씩에 자동 배치돼요" + 3종 미만이면 "N종 더 골라주세요" + [런 시작].

## 4. 배정 규칙 (핵심 · 단일 순수 함수)

`RunNestLayout.Assign(selectedRaces, candidates, pickCount, nestsPerRace) -> ERace?[6]` — 미리보기와 전투 스포너가 **같은 함수**를 호출한다(Unity 비의존 정적 클래스).

1. 입력 검증: `selectedRaces` 는 서로 다르고 모두 `Race_Run` 에 있으며 개수가 정확히 `pickCount`(3). 위반하면 배정하지 않고 실패(`null`) — 런 시작 버튼이 비활성이므로 정상 흐름에서 발생하지 않으며 방어 가드다.
2. `selectedRaces` 를 `Race_Run.order` 오름차순 정렬 → `sorted[0..2]`.
3. 슬롯(1~6) 배정: `slot(k, j) = k + 1 + j × pickCount` (k = 정렬 순번 0~2, j = 0..nestsPerRace−1). 따라서 `sorted[0]`→1·4, `sorted[1]`→2·5, `sorted[2]`→3·6.
4. 각 둥지 몬스터 = 그 종족 `Race_Monster` grade 1(풋내기), 티어 0.
5. 선택 순서는 입력에 영향을 주지 않는다(정렬이 정규화).

예시(order: Ignis 1, Lemur 2, Nox 3, Hexia 4, Miar 5, Phantas 6):

| 고른 순서 | 정렬 결과 | 1 | 2 | 3 | 4 | 5 | 6 |
|---|---|---|---|---|---|---|---|
| 사신 → 역병귀 → 도깨비불 | 도깨비불(1) · 사신(3) · 역병귀(5) | 도깨비불 | 사신 | 역병귀 | 도깨비불 | 사신 | 역병귀 |
| 역병귀 → 도깨비불 → 사신 | 동일 | 동일 | 동일 | 동일 | 동일 | 동일 | 동일 |
| 환령 · 망령 · 저주술사 | 망령(2) · 저주술사(4) · 환령(6) | 망령 | 저주술사 | 환령 | 망령 | 저주술사 | 환령 |

**N 일반화**: `Race_Run` 행이 7개여도 `pickCount` 는 3 이고 슬롯 수(6)는 `pickCount × nestsPerRace` 로 고정이므로 "정확히 3종" 이 유지된다. 로드 검증: `pickCount × nestsPerRace == 씬 스포너 수(6)`, `Race_Run` 행 수 ≥ `pickCount`. 새 종족 추가 작업(콘텐츠 측): `ERace` 값 append(정수 직렬화) + `Race`·`Race_Monster`(grade 1~5)·`Race_Run` 행 + 몬스터 프리팹/아이콘. 그 외 코드 변경 없이 목록에 나타나야 한다(게이트 RS1).

주의: 기존 `FormationDatabase.LoadRaces` 는 모든 `ERace` 값에 `Race` 행을, `LoadSlots` 는 6슬롯=6종 1:1 을 요구한다. 7종을 추가하면 `FormationSlot` 불변식(6슬롯이 6종 정확히 1회)과 충돌하므로 **`FormationSlot` 검증을 "모든 슬롯 종이 Race 에 있고 중복 없음"으로 완화**해야 한다(챕터 모드 기본 편성은 6종만 사용, 7번째 종은 기본 슬롯에 없음). → 구현 요청사항 §10.

## 5. 전투 연동

### 5.1 `RunSession` (메모리 전용)

| 필드 | 형식 | 의미 |
|---|---|---|
| `SelectedRaces` | `ERace[3]` | 정렬된 출전 종족 |
| `NestRace` | `ERace[6]` | `Assign` 결과(슬롯 1~6) |
| `NestTiers` | `int[6]` | 둥지별 강화 티어. 이번 범위는 전부 0 |
| `SoulShards` | int | 남은 영혼 조각(시작 `SoulSlot.startShards` = 3) |
| `PassivePicks` | `List<(ECardId card, int grade)>` | 획득 패시브와 획득 시 등급 |
| `StageLinear` | int | 현재 스테이지 번호(시작 1 = 1-1) |

생성: 런 시작 버튼. 파기: 런 종료(전투 종료 결과창에서 "마을로"), 앱 종료. 저장·클라우드 없음(MetaProfile 변경 없음, Version 15 유지).

### 5.2 스포너·HUD

- `BattleController.ApplyFormation` 의 입력 편성을 Run 모드일 때 `RunSession.NestRace → grade 1 몬스터` 로 대체(6칸 모두 채움, 빈칸 없음). 전투 HUD 스포너 칸 번호·아이콘은 기존 `SpawnerStatusPanel` 이 스포너 인덱스 기준이므로 미리보기와 같은 번호가 된다. 게이트 RS3 이 미리보기 배정 == 실제 `Spawner.CurrentType` 6칸 일치를 검증한다.
- 둥지 티어는 전부 0 이므로 티어 시트 로드(`LoadMonsterTierSheets`)는 빈 요구로 통과(풋내기 시트는 항상 로드).

### 5.3 카드 후보 (Run 모드 한정)

- 패시브·액티브 모두 `CardDeck.Draw` 의 제외 조건에 "런 후보 아님" 을 추가한다. 후보 판정 `RunCardRules.IsCandidate(cardId, runSpecies)`:
  1. `Card_Species` 행이 있으면 **any-of**: 행의 몬스터 중 하나라도 출전 종(`SameSpecies`, 출전 6둥지의 기준 몬스터)이면 후보.
  2. `Card_SpeciesAll` 행이 있으면 **all-of**: 행의 몬스터가 전부 출전 종이어야 후보(두 종족이 함께 있어야 발동하는 카드).
  3. 두 표 모두 행이 없으면 공용 카드 → 항상 후보.
- `ReplaceWispsToWraith`(도깨비불+망령), `ReplaceReapersToHex`(사신+저주술사)는 현재 `Card_Species` 에서 any-of 지만 Run 에서는 all-of 가 맞다 → 이 4행을 `Card_Species` 에서 `Card_SpeciesAll` 로 **이동**한다. 챕터/탑/데일리는 후보 필터를 쓰지 않으므로 이동은 그 모드에 영향 없음(단 Run 외 사용처가 없는지 gameplay-programmer 가 grep 확인).
- 카드 3픽 캡 유지. 한 판 패시브 트리거 9회·액티브 5회(`BalanceConfig`)에서 후보가 3장 미만이면 기존처럼 가능한 만큼만 제시한다(0장이면 스킵). 3종 조합별 후보 수는 게이트 RS5 로 확인한다.
- 챕터/탑/데일리의 "편성은 카드 추첨에 영향 없음" 규칙은 그대로다.

### 5.4 메타 성장·보상 처리 (Run 모드)

권장안 A(채택): **중립 런** — 메타 성장은 적용하지 않는다. 풋내기·기본 티어 시작 요구와 일치하고 종족 선택 효과를 깨끗하게 검증한다.

| 항목 | Run |
|---|---|
| 상점 스탯 강화·티어 강화·각성·둥지 숙련·특성·등급 승급 | 적용 안 함(`ApplyMetaBonuses` 스킵) |
| 장착 유물 | 적용 안 함(`ApplyRelicBonuses` 스킵) |
| 영웅 | 스테이지 1-1 정의(`StageLinear = 1`)의 영웅·규칙 사용 |
| ClearedStage·스테이지 최단 기록·랭킹·탑·데일리·도전과제·도감 픽 기록·소울/XP/재화/유물 드랍 | 변경 없음(결과창은 승패·시간만 표시) |
| 클라우드/로컬 세이브 | 쓰지 않음 |

대안 B(메타 성장 적용): 장기 성장 체감은 유지되나 종족·카드 효과가 상점 수치에 묻혀 H1 판독이 어렵다. 대안 C(상점 스탯만 적용): 절충이나 규칙이 복잡. §11 질문 3.

### 5.5 결과창
Run 모드 결과창: 승/패·소요 시간, 버튼은 "마을로" 만(재도전 숨김 — 새 런은 마을 팝업에서). 기존 `ResultPopup` 의 데일리 변형 처럼 분기 1개.

### 5.6 스테이지 연속 진행 인계 계약
현재 연속 진행이 없으므로 이번에 UI·흐름은 만들지 않고, 인계 계약만 둔다: (1) `RunSession` 은 정적 보유(`MetaSession` 방식)라 `SceneManager.LoadScene(Battle)` 다음 판에서도 남는다. (2) `RunSession.AdvanceStage()` 는 `StageLinear++`, `SoulShards`·`PassivePicks`·`NestTiers`·`NestRace` 를 보존한다. (3) 다음 판 전투 시작 시 `PassivePicks` 의 (카드, 등급) 효과를 재적용하는 `RunPickReplay` 규약만 문서화(구현은 후속). EditMode 테스트로 `AdvanceStage` 의 보존만 검증(RS15).

## 6. PC 전투 화면 (Run 모드 한정)

| 영역 | 내용 |
|---|---|
| 전체 | 16:9, 기준 해상도 1280×720(`project.md ui.reference_resolution`)의 가로 레이아웃, 1920×1080 시안과 같은 비율. 왼쪽 약 66%(`1.96 : 1`) 전장, 오른쪽 약 34% 패널. 검산: 1.96/(1.96+1) = 0.662 → 1280 기준 전장 847px, 패널 433px |
| 왼쪽 | 기존 전장 + 기존 HUD(타이머·영웅 HP·스포너 6칸). 전투 카메라 뷰포트를 왼쪽 영역으로 제한(`BattleCamera`/`LetterboxFramer` 영향 — 구현 위험 §12, 게이트 RS18) |
| 오른쪽 위 | **영혼 슬롯**: 조각 잔액, 대상 카드명, 한 칸 릴(7등급이 세로로 흐름), 버튼 [돌리기 · 조각 1개] / [한 번 더 · 조각 2개] |
| 오른쪽 아래 | **카드 선택 영역**(`RunCardPanel`): 카드 3장 + 각 카드의 [룰렛 대상] [획득] 조작. 액티브 선택 때도 같은 영역을 쓰되 룰렛 대상 조작 없이 [획득]만, 슬롯은 비활성 표시 |

Run 모드에서는 모달 `CardSelectionPopup` 대신 `RunCardPanel` 을 쓴다(기존 모드는 모달 유지). 일시정지는 현행 완전 정지(`PauseService`) 유지(권장, §11 질문 5) — 릴·버튼 연출은 unscaled time 으로 동작해야 한다.

## 7. 영혼 슬롯 규칙

### 7.1 등급·확률·효과(테스트 기본값, 전부 JSON)

| grade | 이름 | 확률(weight) | effectMul |
|---:|---|---:|---:|
| 1 | 잔재 | 2 | 0.4 |
| 2 | 최하급 | 6 | 0.6 |
| 3 | 하급 | 17 | 0.8 |
| 4 | 중급 | 50 | 1.0 |
| 5 | 상급 | 17 | 1.2 |
| 6 | 최상급 | 6 | 1.5 |
| 7 | 초월 | 2 | 1.8 |

검산: weight 합 = 2+6+17+50+17+6+2 = 100 ✓. 기댓값 = 0.02×0.4 + 0.06×0.6 + 0.17×0.8 + 0.50×1.0 + 0.17×1.2 + 0.06×1.5 + 0.02×1.8 = 0.008+0.036+0.136+0.5+0.204+0.09+0.036 = 1.010 ✓. 재회전 가치: 첫 결과 effectMul 이 1.01 보다 낮은 등급(잔재~하급, 누적 25%)이면 재회전이 기대상 이득, 중급(1.0)은 사실상 동률(비용 2만 손해), 상급 이상은 손해다 → "첫 결과가 하급 이하일 때 고민이 생기는" 구조. 재회전은 첫 결과를 덮어쓰므로 상급에서 하락 위험이 의도된 딜레마다.

### 7.2 효과 배율 적용(`Card_GradeScale`)

- 카드 한 장의 중급 수치는 현행 `Card_Param.json` 값이다(= grade 4, effectMul 1.0).
- `Card_GradeScale` 행이 있는 (카드, paramKey)만 등급 영향을 받는다. `mode`:
  - `Delta`: `scaled = 1 + (v − 1) × effectMul` (배율형 값. 예 `cdMul` 0.7 → 초월 `1 + (−0.3)×1.8 = 0.46`, 잔재 `1 + (−0.3)×0.4 = 0.88`)
  - `Linear`: `scaled = v × effectMul` (양 자체가 수치인 값)
- 적용 행(초기값): `WispHpBoost.hpMul` Delta · `WraithDamageBoost.hpMul` Delta · `ReaperAtkSpeed.cdMul` Delta · `HexRangeBoost.rangeMul` Delta · `PlagueSlowBoost.toxinMul` Delta · `PhantomMoveSpeedBoost.speedMul` Delta · `ReplaceWispsToWraith.powerMul` Delta · `ReplaceReapersToHex.powerMul` Delta · `Multiply.periodMul` Delta · `SpawnerHaste.periodMul` Delta · `LingeringCurse.durationBonusPerPick` Linear.
- 행이 없는 카드(`SpawnX`, `HeroAttackDown`, 액티브 카드 등)는 **룰렛 대상 지정 불가**(버튼 비활성 + "등급 영향 없음" 표기). 액티브는 애초에 슬롯 비활성.
- 로드 검증: 모든 `scaled` 결과가 > 0, `Delta` 에서 effectMul 증가 시 효과가 단조(강해지는 방향)임을 `v ≠ 1` 로 검사, 모든 (cardId, paramKey) 가 `Card_Param` 에 존재.
- 표시: 카드 설명의 수치는 현재 등급 값으로 즉시 갱신. 정수로 표시되는 값은 반올림해도 등급 순서가 뒤집히지 않아야 한다(게이트 RS12).

### 7.3 상태 머신

`Idle`(카드 3장 중급, 대상 없음) → `Targeted`(대상 지정, 변경 가능) → `Spinning`(비용 차감 완료, 입력 잠금) → `Revealed1`(결과 1) → [한 번 더] `Spinning` → `Revealed2`(최종, 더 못 돌림) → `Committed`(획득 1회 확정).
어느 상태에서든 [획득]은 `Targeted` 이상이 아니어도 가능(`Idle` 에서 바로 획득 = 회전 없이 획득). `Committed` 로 가면 패널이 닫히고 다음 선택은 새 상태로 시작.

| 규칙 | 값 |
|---|---|
| 회전 비용 | 1번째 `SoulSlot_Spin` spinIndex 1 = 1개, 2번째 spinIndex 2 = 2개 (한 번 제시당 최대 2회, 합계 3) |
| 차감 시점 | 회전 시작 입력을 받는 **같은 프레임 동기 처리**에서 잔액 확인 → 차감 → `Spinning` 전환 → 결과 추첨(릴 연출 전에 결과 확정). 연출 중 입력 무시 |
| 대상 | 첫 회전 시 고정. `Targeted` 에서만 변경 가능. 대상 변경은 비용 없음 |
| 재회전 | 같은 카드에 대해서만. 두 번째 결과가 첫 결과를 **덮어씀**(하락·동일 허용). 나머지 두 장은 중급 유지 |
| 조각 부족 | 버튼 비활성 + 필요/보유 표시("조각 2개 필요 · 보유 1"). 카드 3장은 그대로 획득 가능 |
| 획득 | 현재 표시된 등급 값을 `RunSession.PassivePicks` 에 기록하고 효과를 **한 번만** 적용(`Committed` 가드). 다른 중급 카드를 골라도 허용(이미 쓴 조각은 소멸) |
| 난수 | 주입 가능한 `ISoulRandom`(시드 지정 가능). 가중 추첨: 0~99 정수 하나를 뽑아 누적 weight 구간으로 grade 결정 |
| 새 선택 | 새 카드 3장·`spinCount` 0·대상 없음으로 시작. 조각 잔액은 런 단위로 유지 |

### 7.4 엣지 케이스

| 상황 | 동작 |
|---|---|
| 연속 클릭(돌리기/획득) | 첫 입력만 처리, 나머지 무시. 차감 중복 0 |
| 회전 중 다른 패시브 트리거 도착 | 기존 `TriggerQueue` 가 현재 선택 종료 후 처리(기존 동작 그대로) |
| 회전 중 전투 종료(승패) | 선택 패널 즉시 닫고 효과 미적용, 조각은 이미 소비된 상태로 둠(런이 끝나므로 영향 없음) |
| 대상 카드가 등급 영향 없음 카드 | 대상 지정 불가 안내만, 조각 소비 없음 |
| 후보가 3장 미만 | 있는 만큼만 표시. 룰렛은 대상 카드가 있으면 가능 |
| 조각 3개 중 첫 회전만 사용 후 획득 | 남은 2개는 다음 선택(후속 스테이지)용으로 보존 |

## 8. 데이터 구조표 (사용자 승인 대상 · Rule 02 §11-1)

### 8.1 엔티티와 관계 트리

```
Race (기존, 핵심 엔티티: 종족)
 ├─ Race_Monster  (기존 관계: race+grade → monster, 복합키)
 └─ Race_Run      (신규 선택적 관계: 이 종족은 "런 시작 후보" — 후보인 종족만 행 존재)

RunConfig (신규 단일 객체, 핵심 엔티티: 런 시작 전역 규칙)

Card (기존, 핵심 엔티티: 카드)
 ├─ Card_Param        (기존 관계: cardId+paramKey → value)
 ├─ Card_Species      (기존 선택적 관계: any-of 종 의존)
 ├─ Card_SpeciesAll   (신규 선택적 관계: all-of 종 의존, 복합키 cardId+monster)
 └─ Card_GradeScale   (신규 선택적 관계: 등급이 바꾸는 파라미터, 복합키 cardId+paramKey)

SoulGrade (신규 핵심 엔티티: 영혼 등급 1~7)

SoulSlot (신규 단일 객체, 핵심 엔티티: 영혼 슬롯 전역 규칙)
 └─ SoulSlot_Spin     (신규 관계: 회전 횟수별 비용, 복합키 spinIndex — 그룹이 1개라 spinIndex 단일 키)
```

선택적 관계에 sentinel(-1/0/null) 을 쓰지 않는다: 후보 아닌 종족은 `Race_Run` 행이 없고, 등급 영향 없는 카드는 `Card_GradeScale` 행이 없다.

### 8.2 스키마

| JSON (= `EData` 값명) | Row 클래스 | 키 | 필드 |
|---|---|---|---|
| `RunConfig.json` (단일 객체) | `RunConfigRow` | - | `pickCount`(3), `nestsPerRace`(2), `startStageLinear`(1, 필수 1:1 → Stage) |
| `Race_Run.json` | `Race_RunRow` | `race` | `race`(ERace 값명, FK Race), `order`(int, 유일, 오름차순 정렬 기준) |
| `SoulGrade.json` | `SoulGradeRow` | `grade` | `grade`(1~7), `nameKey`(Strings_Ko), `weight`(int), `effectMul`(float), `colorHex`(string `#rrggbb`) |
| `SoulSlot.json` (단일 객체) | `SoulSlotRow` | - | `startShards`(3), `neutralGrade`(4, FK SoulGrade), `reelSeconds`(float, 릴 연출 길이 기본 1.2) |
| `SoulSlot_Spin.json` | `SoulSlot_SpinRow` | `spinIndex` | `spinIndex`(1,2), `cost`(1,2) |
| `Card_GradeScale.json` | `Card_GradeScaleRow` | `cardId`+`paramKey` | `cardId`(ECardId), `paramKey`, `mode`(`Delta`/`Linear`, ECardGradeScaleMode 값명) |
| `Card_SpeciesAll.json` | `Card_SpeciesAllRow` | `cardId`+`monster` | `cardId`, `monster`(EMonster 기준 값명) — `Card_SpeciesRow` 와 동일 모양 |

초기 행:

- `RunConfig`: `{"pickCount":3,"nestsPerRace":2,"startStageLinear":1}`
- `Race_Run`: Ignis 1, Lemur 2, Nox 3, Hexia 4, Miar 5, Phantas 6 (= 현 `Race.json` 순서)
- `SoulSlot`: `{"startShards":3,"neutralGrade":4,"reelSeconds":1.2}`
- `SoulSlot_Spin`: `{1,1}`, `{2,2}`
- `SoulGrade`: §7.1 표 + 색: 잔재 `#8a8f98`, 최하급 `#9d7f6b`, 하급 `#7fb08a`, 중급 `#e9e2d4`, 상급 `#7fb6f2`, 최상급 `#c590f0`, 초월 `#f6c15a`
- `Card_SpeciesAll`: ReplaceWispsToWraith×Wisp·Wraith, ReplaceReapersToHex×Reaper·Hex (4행, `Card_Species` 에서 이동)
- `Card_GradeScale`: §7.2 의 11행

검증(로더, 위반 시 한꺼번에 예외, 기존 `ChapterDataException` 패턴): 가중치 합 100, grade 1~7 모두 존재, `neutralGrade` 의 effectMul = 1.0, `SoulSlot_Spin.spinIndex` 가 1..n 연속, `Race_Run.race` ∈ Race 및 `order` 중복 없음 및 행 수 ≥ `pickCount`, `pickCount × nestsPerRace == 6`, `Card_GradeScale` FK(Card, Card_Param), `Card_SpeciesAll` FK(Card, Race_Monster).

Strings_Ko 신규 id(기존 최대 id 다음부터 부여): 등급 7개 이름, 화면 문구(§13).

## 9. §8 충돌·공존 정리 및 승격 문구 초안

### 9.1 충돌/공존 표

| # | 기존 규칙(출처) | 이 기능 | 판정 | 처리 |
|---|---|---|---|---|
| 1 | 던전 자유 편성: 슬롯 수 변경 금지 | 스포너 6개 유지(3종×2) | 공존 | 슬롯 수 6 불변 |
| 2 | 신규 UI 화면·팝업 금지(여러 항목), 별도 메인 메뉴 금지 | `RunStartPopup` 신규 + 마을 HUD 버튼 + 전투 오른쪽 패널 | **충돌** | 승격 필요(마을 팝업, 메인 메뉴 아님) |
| 3 | 공통 UI 아트: 전투 HUD 프리팹/씬 구조 변경 금지 | Run 모드 PC 패널(`RunCardPanel`, 영혼 슬롯) | **충돌** | 승격 필요, 기존 모드는 구조 불변 |
| 4 | 동일 몬스터·동일 등급 한 곳만 사용 | 같은 종 2둥지 | **충돌(Run 한정 예외)** | 승격에 명시 |
| 5 | 0~6곳 채우기·빈 둥지·교환 | 항상 6곳 자동 배정 | 공존(Run 은 편집 없음) | 기존 팝업 불변 |
| 6 | 기본 편성 = 종족별 보유 최고 등급 | 풋내기 고정 | 공존(Run 한정) | Run 은 보유 등급·승급 무시 |
| 7 | 챕터/탑 저장 편성, 데일리 기본 편성 | 변경 없음 | 공존 | `MetaProfile` v14 `HasCustomFormation`/`Formation` 불변 |
| 8 | **편성·빈칸·봉인은 카드 추첨에 영향 없음** | Run 은 출전 종으로 후보 필터 | **충돌(Run 한정 번복)** | 승격에 명시, 그 외 모드 불변 |
| 9 | 봉인 규칙(`PickSealedSlot`, 최저 번호 1곳) | 그대로 사용 가능(Run 1-1 은 봉인 없음) | 공존 | 연속 진행 시 6칸 채움이라 알고리즘 그대로 동작 |
| 10 | 상점 티어 강화: 종 단위, 모든 등급 공유 | Run 은 둥지별 티어(이번엔 0) | 공존(Run 한정 중립) | 메타 티어 무시 |
| 11 | 몬스터 등급 2~5·각성·숙련·특성·유물 | Run 중립(미적용) | 공존 | 5.4 표 |
| 12 | `EBattleMode` 3종 | `Run` append | 신규 모드 | append-only(정수 직렬화) |
| 13 | 랭킹/최단/도전과제/도감/세이브 | Run 은 쓰기 없음 | 공존 | 5.4 표 |
| 14 | MetaProfile Version 15·클라우드 | 변경 없음 | 공존 | 저장 필드 0 |
| 15 | 카드 3픽 캡·`TriggerQueue` | 유지 | 공존 | - |
| 16 | 용어: 문서는 "몬스터"(구 종족) 표기(dungeon-formation §0.9) | 이 화면은 사용자 요구대로 "종족" | 표기 충돌 | 화면 라벨은 "종족", 안에 풋내기 몬스터 이름 표시(§11 질문 8) |
| 17 | 마을 쇼케이스는 유효 편성 사용 | 변경 없음(Run 은 마을 밖) | 공존 | - |
| 18 | `FormationSlot` 불변식 6슬롯=6종 1:1 | 7종 후보 추가 시 위반 | **충돌(데이터 검증)** | 불변식 완화(§4 주의) |

### 9.2 기존 모드와의 관계 — 권장안
- **권장 A: 병존(새 런 모드)**. 챕터/탑/데일리 흐름·편성·메타 성장은 그대로, 새 런은 별도 모드로 시험. 장점: 회귀 위험·§8 개정 범위 최소, H1/H2 를 독립 검증. 단점: 두 편성 체계가 한동안 공존.
- B: 챕터를 대체(런이 챕터 진행을 대신함). 효과는 크나 메타(상점·유물·진행 저장·랭킹)와 25스테이지 구조를 전부 재설계해야 해 범위 폭발.
- C: 챕터 스테이지를 런 규칙으로 플레이(챕터 진행에 반영). 기록·랭킹이 중립 규칙과 섞여 공정성 문제.
- 이유: 검증 목적이 "선택 종족과 슬롯 룰렛의 재미" 이므로 A 로 격리하는 것이 데이터 오염과 롤백 비용이 가장 낮다. 후속에서 H1/H2 가 입증되면 B/C 를 별도 승격으로 논의.

### 9.3 CLAUDE.md §8 승격 문구 초안 (CLAUDE.md 는 수정하지 않음 — 승인 후 메인이 반영)

> - **런 시작 종족 편성·영혼 슬롯 허용 (2026-11-24 v0.3 승격, 사용자 승인 후) - 단 새 "런" 모드의 첫 전투(1판)에 한정** - 마을 HUD 의 "런 시작" 버튼이 여는 `RunStartPopup`(마을 팝업)에서 풋내기 종족 후보 N종(종족 데이터에서 읽음, 현재 6종) 중 서로 다른 정확히 3종을 고르면, 종족 목록 순서로 정렬해 1·4 / 2·5 / 3·6번 둥지에 자동 배정한다(선택 순서 무관, 같은 종은 2둥지, 슬롯 수 6 불변, 모두 풋내기·기본 티어). 이 모드(`EBattleMode.Run`)에서만 **같은 몬스터가 두 둥지에 놓일 수 있고, 카드 후보가 출전 종족+공용 카드로 제한되며**(기존 "편성은 카드 추첨에 영향 없음" 규칙의 Run 한정 예외), 메타 성장(상점 강화·각성·숙련·특성·승급·유물)은 적용하지 않고 결과(소울·XP·재화·유물·최단 기록·랭킹·도전과제·도감·저장)는 쓰지 않는다. Run 전투의 전투 HUD 는 PC 가로 레이아웃(왼쪽 전장, 오른쪽 위 영혼 슬롯, 오른쪽 아래 카드 선택 영역 `RunCardPanel`)을 쓰고 패시브 카드 선택에 영혼 슬롯(조각 3개 시작, 7등급 단일 카드 룰렛, 재회전 1회)을 제공한다. 허용 범위는 ① JSON(`RunConfig`·`Race_Run`·`SoulGrade`·`SoulSlot`·`SoulSlot_Spin`·`Card_GradeScale`·`Card_SpeciesAll`) ② 메모리 전용 `RunSession`(**`MetaProfile` 변경·클라우드 동기 없음**) ③ `RunStartPopup`·`RunCardPanel` 신규 UI 와 마을 HUD 버튼 1개, Run 결과창 변형 ④ `FormationSlot` 검증 완화. **스테이지 연속 진행·랜덤 상점·둥지별 티어 구매·영혼 조각 수급·유물·보상/기록 반영·기존 챕터/탑/데일리 흐름 대체, 신규 몬스터, 신규 스테이지 규칙, ★ 목표는 계속 금지.** 별도 메인 메뉴/세팅 화면 금지는 유지. 세부는 `docs/design/run-start-formation-soul-slot.md`.

## 10. 구현 요청사항 (gameplay-programmer)

- **Enum**
  - `CommonEnum.cs`: `EBattleMode.Run` append(맨 끝), `EUI` 에 `RunStartPopup`·`RunCardPanel` append, `EData` 에 `RunConfig`·`Race_Run`·`SoulGrade`·`SoulSlot`·`SoulSlot_Spin`·`Card_GradeScale`·`Card_SpeciesAll` append(값명 = JSON 파일명), `ECardGradeScaleMode { Delta, Linear }` 신규. `ERace` 는 7종 추가 시에만 append.
- **Interface** (`CommonInterface.cs`): `IRunSession`(읽기: SelectedRaces·NestRace·NestTiers·SoulShards·PassivePicks·StageLinear, 쓰기: `TrySpendShards(int)`·`RecordPick(ECardId, int)`·`AdvanceStage()`), `ISoulRandom`(`int NextPercent()` 0~99), `ISoulSlotService`(Targeted/Spin/Commit 상태·입력 가드 노출, View 는 이것만 바라봄).
- **순수 로직(Unity 비의존, EditMode 테스트 대상)**: `RunNestLayout.Assign`, `RunCardRules.IsCandidate`, `SoulGradeRules`(가중 추첨·`ScaleParam(mode, v, effectMul)`), `SoulSlotService`(상태 머신).
- **기존 코드 연결점**: `BattleController` — Run 일 때 ① `_formation` 을 `RunSession` 으로 대체(`ApplyFormation` 재사용) ② `ApplyMetaBonuses`/`ApplyRelicBonuses` 스킵 ③ `CardDeck.Draw` 제외 조건에 `RunCardRules` 추가(`IsCardExcluded` 확장) ④ `CardSelectionPopup` 대신 `RunCardPanel` ⑤ 획득 카드의 등급 스케일을 적용한 `CardParams` 로 효과 생성(`CardData.CreateEffect` 에 스케일된 파라미터 전달 경로) ⑥ 도감 픽 기록·결과 정산·기록 쓰기 스킵. `BattleSpec.Resolve`·`ResultPopup` 에 Run 분기. `FormationDatabase.LoadSlots` 검증 완화.
- **에셋 키**: 프리팹 `RunStartPopup.prefab`, `RunCardPanel.prefab`(+ 셀 프리팹 `RunRaceCard.prefab`, `RunNestTile.prefab`)을 `Assets/_Lair/Art/UI/` 에 Addressable 로. 이름 = Enum 값명(`RunStartPopup`, `RunCardPanel`). 둥지·종족 아이콘은 기존 `Art/Sprites/MonsterIcons/` 재사용(신규 아트 없음). 목업 승인 후 ui-layout-engineer 가 배선.
- **SO 스키마**: 신규 SO 없음(수치 전부 JSON).
- **Strings_Ko 신규**: 아래 §13 문구 표.

## 11. 결정 필요 (사용자 선택)

1. 이 기능을 새 런 모드로 병존(권장 A) vs 챕터 대체(B).
2. 런 첫 스테이지: 1-1 고정(권장) vs 현재 선택 스테이지.
3. 메타 성장: 중립(권장 A) vs 적용(B) vs 상점 스탯만(C).
4. 런 시작 버튼 위치: 마을 HUD 신규 버튼(권장) vs 월드맵 팝업 안 모드 전환.
5. 카드 선택 중 전투: 현행 완전 정지(권장, 안전) vs 슬로모션(영혼 슬롯 기획서 원안).
6. 등급 영향 없는 카드(`SpawnX` 등)를 룰렛 대상에서 막기(권장) vs 허용하고 "효과 없음" 표기.
7. 두 종 조합 카드(`Replace*`)는 all-of(권장, 요구사항) — `Berserk` 등 일반 종 카드는 any-of 유지.
8. 화면 라벨 "종족"(요구사항, 권장) vs 기존 문서의 "몬스터" 표기.

## 12. 위험·검증 필요

- **PC 전투 레이아웃**: 카메라 뷰포트를 66% 로 줄이면 영웅 앵커·스포너·이펙트가 잘리거나 `LetterboxFramer` 와 충돌할 수 있다. 구현 초기에 spike 로 확인(RS18).
- **카드 후보 풀 부족**: 3종 조합에서 종 카드가 적고 공용 카드가 적으면 패시브 9회·액티브 5회 제시에서 3장 미만이 된다. 게이트 RS5 에서 20개 조합(6C3) 전부 측정.
- **룰렛이 의미 없는 카드**: 등급 영향 없는 카드가 많으면 슬롯 사용처가 적다. RS6 에서 후보 중 대상 가능 카드 비율 측정(통과 기준 아래).
- 수치(확률·배율·시작 조각)는 첫 플레이테스트용이며 qa-simulator 검증 후 확정.

## 13. 화면 문구 (Strings_Ko 신규 키 목적)

| 용도 | 문구 |
|---|---|
| 팝업 제목 | 런 시작 편성 |
| 카운터 | 선택 {0} / {1} |
| 선택 표시 | 선택됨 |
| 상한 토스트 | 3종을 모두 골랐어요. 하나를 해제하세요 |
| 안내 | 선택한 종족은 둥지 2개씩에 자동 배치돼요 |
| 부족 안내 | {0}종 더 골라주세요 |
| 빈 둥지 | 빈 둥지 |
| 버튼 | 런 시작 / 돌리기 · 조각 {0}개 / 한 번 더 · 조각 {0}개 / 룰렛 대상 / 획득 |
| 조각 부족 | 조각 {0}개 필요 · 보유 {1} |
| 대상 불가 | 등급 영향 없음 |
| 재회전 경고 | 결과가 새 등급으로 바뀌어요 |

## 14. 검증 게이트 (test-engineer / qa-simulator)

| ID | 항목 | 통과 기준 |
|---|---|---|
| RS1 | 후보 7종에서도 정확히 3종 | `Race_Run` 7행 데이터로 선택 로직: 3종 선택 후 4번째는 거부, 해제 후 교체 가능, 런 시작은 정확히 3일 때만 활성. 목록에 7번째 종 표시(코드 변경 0) |
| RS2 | 선택 순서 무관 동일 배치 | 6C3=20조합 × 6순열(3!)에서 `Assign` 결과가 모두 동일 |
| RS3 | 미리보기 = 실제 스포너 | 20조합에 대해 미리보기 모델 6칸 == 전투 `Spawner[i].CurrentType`(기준 몬스터 일치) |
| RS4 | 풋내기·기본 티어 | 6둥지 모두 grade 1, `NestTiers` 전부 0, 메타 승급·강화 보유 프로필에서도 동일 |
| RS5 | 카드 후보 충분성 | 20조합 × 패시브 9·액티브 5 제시에서 3장 미만 제시 비율 기록(통과 기준: 0%, 위반 시 기획 보강 보고). `Replace*` 는 쌍 보유 조합에서만 등장 |
| RS6 | 룰렛 대상 가능 카드 | 조합별 패시브 후보 중 등급 영향 있는 카드 비율 ≥ 40%(미달 시 보고) |
| RS7 | 회전 없이 획득 | 중급 3장 중 1장 획득 시 조각 3 유지, 효과 값 = `Card_Param` 원값 |
| RS8 | 조각 부족 | 조각 0·1 에서 첫 회전 불가(0), 조각 1 에서 재회전 불가(비용 2), 카드 획득은 가능 |
| RS9 | 재회전 등급 하락 | 시드 고정으로 첫 결과 상급 → 두 번째 하급이 나오는 케이스에서 최종 효과 = 하급 값, 소비 조각 = 3 |
| RS10 | 다른 중급 카드 획득 | 대상이 하급이어도 다른 카드 획득 시 그 카드 중급 값, 이미 쓴 조각 반환 없음 |
| RS11 | 연속 클릭 중복 차감 방지 | 돌리기/한 번 더/획득을 같은 프레임에 N회 호출해도 차감 1회·적용 1회 (PlayDriver `Click` 스위프 + EditMode) |
| RS12 | 등급별 효과 단조 | 11개 `Card_GradeScale` 행 × 7등급에서 표시 수치가 등급 순서와 어긋나지 않음, 결과 > 0 |
| RS13 | 확률 분포 | 시드 고정 100,000회 추첨의 등급별 빈도가 §7.1 ±1.5%p |
| RS14 | 종족 효과 두 둥지 적용 | 사신 효과 카드 획득 후 사신 두 둥지 몬스터 모두 변화, 다른 종 불변 |
| RS15 | 인계 계약 | `RunSession.AdvanceStage()` 후 조각·패시브·둥지 배정·티어 보존 |
| RS16 | 비오염 | Run 전투 종료 후 `MetaProfile`(ClearedStage·기록·재화·편성·픽 기록) 변경 0, 클라우드 쓰기 0 |
| RS17 | 기존 모드 회귀 | 챕터/탑/데일리 카드 추첨 후보가 종 필터 없이 기존과 동일, 편성 팝업 동작 불변 |
| RS18 | PC 레이아웃 시각 | 1280×720·1920×1080 캡처에서 전장 영웅·스포너 6칸이 왼쪽 영역 안에 전부 보이고 오른쪽 패널과 겹치지 않음(ui-visual-reviewer) |

## 15. Self-Review

- Placeholder/애매 표현 점검 완료. 수치 미확정 항목은 "첫 플레이테스트 기본값, qa-simulator 검증 후 확정" 으로 §12 에 명시. 열린 선택은 §11 에 한 곳으로 모음.
- 시그니처 일관성: `RunSession`·`RunNestLayout.Assign`·`RunCardRules.IsCandidate`·`SoulSlotService`·`Race_Run`·`Card_SpeciesAll`·`Card_GradeScale`·`SoulSlot_Spin`·`RunStartPopup`·`RunCardPanel` 본문 전체 동일.
- 알려진 한계: 카드 중 패시브/액티브 풀 소속은 에셋(SO)에 있어 이 문서에서 전수 표로 못 박지 못했다. `Card_GradeScale` 11행은 이름·파라미터로 선정했고 액티브 카드가 섞여 있어도 룰렛이 패시브에서만 열리므로 안전하다(gameplay-programmer 가 풀 소속 확인).
- 코드(.cs)·CLAUDE.md 수정 없음.

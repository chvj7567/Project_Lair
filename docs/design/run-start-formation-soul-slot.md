# 런 시작 종족 편성 + 영혼 슬롯 (구현용 기획서)

2026-11-24 · game-designer · 사용자용 가이드: `run-start-formation-soul-slot.html` · 합의용 목업: `.mockups/run-start-formation-soul-slot.html` · 영혼 슬롯 기준 문서: `project-lair-soul-slot-design.md` (이 문서가 수치·규칙의 SoT, 충돌 시 이 문서)

## 0. 헤더

- **목표**: 새 런을 시작할 때 서로 다른 3종을 골라 종족당 둥지 2개(총 6)에 자동 배정하고, 첫 전투의 패시브 카드 선택에서 영혼 조각으로 카드 한 장의 등급을 돌려(1회, 재회전 1회) 효과 강도를 바꿔 획득한다.
- **검증 가설**: (H1) "3종 선택"이 판마다 다른 빌드(카드 후보 구성)를 만든다. (H2) 영혼 슬롯의 "한 장 지정 → 돌리기 → 재회전/획득" 결정이 카드 선택을 더 재미있게 하되 전투 흐름을 끊지 않는다.
- **현재 단계 범위 적합성**: **범위 밖(승격 필요)**. CLAUDE.md §8 의 "던전 자유 편성"(슬롯 수 변경 금지·신규 UI 화면 금지·카드 추첨 독립 규칙·동일 몬스터 한 곳)과 "공통 UI 아트"(전투 HUD 구조 변경 금지)와 충돌한다. §9 의 승격 문구 초안이 승인되기 전에는 구현에 착수하지 않는다. 별도 메인 메뉴/세팅 화면 금지는 건드리지 않는다(런 시작은 마을 팝업).
- **개정 (2026-11-25)**: 배치 규칙을 "목록 순서 정렬 1·4/2·5/3·6" 에서 **"선택한 순서대로 첫 종족=위쪽 두 둥지, 두 번째=가운데 두 둥지, 세 번째=아래 두 둥지"** 로 변경. **3차 개정: 사용자에게 보이는 둥지 번호는 읽기 순서 1·2 / 3·4 / 5·6** (내부 slot 3·2 / 4·1 / 5·6 은 그대로, 관계표 §4.1). UI 시안 2안(A/B)·마을 "런 시작" 버튼 재설계는 §3.4~3.7, **첫 전투 영웅 정보 패널(스킬·강약 조합 힌트) 추가는 §3.6 (2026-11-25 2차)**, 시안 `.mockups/run-start-formation-order-ui.html`.
- **핵심 메커니즘**: 마을 → 런 시작 팝업에서 풋내기 종족 3종 선택(정확히 3) → **고른 순서대로 위·가운데·아래 둥지 쌍**에 자동 배정 → 출전 종족 + 공용 카드가 그 런의 카드 후보. 패시브 선택은 PC 전투 오른쪽 패널에서 진행하고 영혼 슬롯(조각 3개 시작)은 7등급 룰렛으로 지정한 한 장의 효과 배율을 바꾼다.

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

- 후보는 `Race_Run.json` 행(§8) 을 `order` 오름차순으로 표시(**`order` 는 이제 목록 표시 순서에만 쓰이며 배치에는 영향 없음**). 종족당 카드: 풋내기 몬스터 아이콘(기존 `MonsterIcons/{Name}.png`), 몬스터 이름(풋내기 = `Race_Monster` grade 1 의 표시 이름, 예 "도깨비불"), 종족 이름 작은 글씨(예 "이그니스"), 한 줄 설명(`Race.descKey`).
- 2열 목록, 영역 초과 시 세로 스크롤(기존 `CHPoolingScrollView` 패턴, Rule 03 §3). 6종에서는 3행이라 스크롤 없음, 7종은 4행.
- 카드 누름 = 토글. 선택됨: **선택 순서 색 테두리 + 순서 번호 배지(1·2·3) + "선택됨 · 위쪽/가운데/아래쪽" 텍스트**(색: 1번째 `#f3c08b` · 2번째 `#d4b2f3` · 3번째 `#8fd0c8`, 색만으로 구분하지 않고 번호를 항상 함께 표시).
- **순서 규칙**: 선택 순서는 `RunStartViewModel.Picks`(고른 순서 리스트)에 보관한다. ① 새로 고르면 리스트 맨 뒤에 붙는다. ② 선택한 카드를 다시 누르면 리스트에서 빠지고 **뒤 순서가 한 칸씩 앞으로 당겨진다**(예: 1·2·3 중 1 해제 → 2→1번째, 3→2번째). ③ 해제했다가 다시 고르면 **맨 뒤**로 들어간다(앞자리 복귀 없음). ④ 순서만 바꾸는 별도 조작(드래그·화살표)은 이번 범위에 없다 — 순서를 바꾸려면 해제 후 원하는 순서로 다시 고른다. **이미 3종이면 미선택 카드는 눌려도 선택되지 않고**(상한 `RunConfig.pickCount`) 토스트 "3종을 모두 골랐어요. 하나를 해제하세요" 를 1회 표시. 선택 해제는 항상 가능.
- 상단 카운터 `선택 N / 3`(3 = `pickCount`, 문구에 하드코딩 금지).

### 3.3 둥지 미리보기(오른쪽)

- 실제 전장 상대 위치. **화면에 보이는 둥지 번호는 읽기 순서**(2026-11-25 3차 개정, 구현 076cc97e·b1d9eb18): 위 줄 `1 · 2`, 가운데 `3 · 영웅 · 4`, 아래 줄 `5 · 6`. 내부 스포너/`RunConfig_Nest.slot` 번호(위 `3·2`, 가운데 `4·영웅·1`, 아래 `5·6`, dungeon-formation-free 와 동일 배치)는 그대로이며 사용자에게 노출하지 않는다(§4.1 관계표). 둥지 타일은 표시 번호 + 배정 몬스터 아이콘/이름, 미배정은 "빈 둥지".
- 선택이 바뀔 때마다 §4 의 `Preview` 결과로 즉시 갱신. 둥지 타일은 **선택 순서 색 테두리 + "N번째 선택" 문구**를 달고, 세 줄(위/가운데/아래) 뒤에 같은 색의 얕은 띠와 "N번째 · 위쪽 둥지" 라벨을 깐다. 3종 미만이면 고른 만큼만 채우고 나머지는 "빈 둥지". **종을 더 골라도 앞서 고른 종의 둥지는 움직이지 않는다**(해제 시 당겨짐만 예외).
- 하단: 3종 미만 "N종 더 골라주세요 · 먼저 고른 종족이 위쪽 둥지예요", 3종 "선택한 순서대로 위쪽 · 가운데 · 아래쪽 둥지에 자리 잡아요" + [런 시작].

### 3.4 새 레이아웃 (1136x640 큰 규격, 시안 A/B — 사용자 선택 필요, 추천 A)

공통: 팝업 안쪽 여백 24, 머리줄 56, 하단줄 72, 본문 높이 `640 − 24 − 56 − 12 − 12 − 72 − 24 = 440`. 박스 안쪽 여백 12. 글자 최소 12(설명·보조), 본문 14~18, 제목 24. 모든 글자·아이콘은 소속 틀의 안쪽 여백 안에 있고, 한 줄 문구는 줄바꿈 없음+말줄임, 설명·힌트는 지정 줄 수(2~3줄) 말줄임으로 틀 밖 출력을 막는다. [런 시작]·[뒤로] 버튼 높이 48(하단줄 72 안, 위아래 여유 12). 영웅 정보는 §3.6. 둘 다 본문 폭 1088(= 1136−48), 좌우 열 간격 16.

| 항목 | A안 · 영웅 상시 띠 + 순서 배지 목록 | B안 · 영웅 접이식 막대 + 순서 트레이 |
|---|---|---|
| 본문 세로 분할 | 영웅 띠 120 + 간격 12 + 아래 308 (= 440) | 영웅 막대 56 + 간격 12 + 아래 372 (= 440). 펼침 패널은 막대 아래 4 띄워 높이 176 으로 아래 영역을 덮음(스킬 볼 때만) |
| 아래 영역 열 폭 | 종족 목록 600 / 미리보기 472 (600+16+472 = 1088) | 종족 640 / 미리보기 432 (640+16+432 = 1088) |
| 종족 카드 | 2열×3행, 282×88 (2×282+8 = 572 ≤ 600−24 ; 3×88+2×8 = 280 ≤ 308−24 = 284). 안쪽: 아이콘 56 + 글자열 이름 18(22)·보조 12(16)·설명 12(16) = 54 ≤ 88−20 = 68, 한 줄 말줄임 | 3열×2행 세로형, 196×113 (3×196+2×10 = 608 ≤ 640−24 ; 2×113+10 = 236 = 260−24). 아이콘 48+이름 18+보조 12 = 8+48+2+22+16+8 = 104 ≤ 113. 설명 문구 생략 |
| 순서 표시 | 카드 우상단 32 원형 번호 배지 + 선택 색 테두리 | 카드 좌상단 번호 배지 + 하단 **순서 트레이**(3칸 198×100, 높이 합 = 260+12+100 = 372 ✓: "N번째 · 위쪽 둥지" 라벨 12 + 종족 칩 아이콘 40·이름 16). 트레이 칸을 눌러도 해제 |
| 영웅 정보 | 항상 보임(스킬 3개·강약 힌트 전부) | 막대에는 강/약 힌트 한 줄씩만, 스킬은 [스킬 보기] 로 펼침(기본 접힘) |
| 장점 | 영웅 정보와 선택을 동시에 봄(조합 짜기에 직접 도움), 구현 단순 | 종족 카드·트레이가 커서 순서가 명확, 정보 과밀 없음 |
| 단점 | 종족 카드가 작아지고(설명 한 줄) 화면이 꽉 참 | 스킬 확인에 한 번 더 누름, 펼침 패널·트레이 위젯 추가 |
| 권장 | **A(요청 취지 "영웅 보고 조합 짠다"에 직접 부합)** | 화면 여유·가독성이 더 중요하면 B |

오른쪽 미리보기(두 안 공통): 필드 안쪽 폭 A 448 = 472−24 / B 408 = 432−24, 오른쪽 열 x = 폭−24−150. 띠 3개 — A: 높이 88, 세로 간격 96 → 2×96+88 = 280 ≤ 284 ; B: 높이 104, 간격 116 → 2×116+104 = 336 ≤ 348(= 372−24). 둥지 타일 150×(띠 높이−24)(A 64 / B 80)을 띠 안 위에서 20 아래에 배치(A 20+64 = 84 ≤ 88). 타일 내용은 "둥지 N" 12 + 종족 칩(아이콘 24·이름 14) 두 줄: 16+24+패딩 8 = 48 ≤ 64. 좌우 위치(표시 번호): 위 줄 1(왼)·2(오), 가운데 3(왼)·영웅·4(오), 아래 5(왼)·6(오). 타일 라벨 "둥지 N" 의 N 은 `RunNestLayout.DisplayNumber`.

### 3.5 마을 HUD "런 시작" 버튼 새 모양 (1안)

문제: 현행 아이콘·글자가 100×72 틀 밖으로 삐져나옴. 새 규칙: **안전 영역 = 틀 100×72 에서 상하좌우 8 안쪽 = 84×56**, 모든 요소는 안전 영역 안에 배치한다.

| 요소 | 값 | 검산 |
|---|---|---|
| 아이콘 | 28×28, 비율 유지(`preserveAspect`) | - |
| 간격 | 4 | - |
| 글자 | "런 시작" 14 굵게, 높이 18, 줄바꿈 없음·말줄임, 폭 ≤ 84 | 세로 묶음 28+4+18 = 50 ≤ 56(위아래 여유 각 3). 글자 폭 ≈ 14×3글자+공백 = 46 ≤ 84 |
| 정렬 | 묶음을 안전 영역 가운데 정렬(세로·가로) | - |
| 터치 영역 | 100×72 전체(≥ 44) | - |
| 틀 | 기존 공통 버튼 프레임 재사용(신규 아트 없음, 교체는 스프라이트 참조·RectTransform 값만) | - |

### 3.6 첫 전투 영웅 정보 패널 (신규)

종족 조합을 짜는 근거로 **이번 런 첫 전투의 상대 영웅** 정보를 선택 화면에 보여 준다.

- **어떤 영웅**: `RunConfig.startStageLinear`(1) → 기존 `ChapterDatabase.GetHeroOfLinear(1)` = 챕터 1 영웅 **기사(Knight)**. 코드·데이터에 영웅을 하드코딩하지 않는다(질문 2 가 "현재 선택 스테이지"로 바뀌어도 같은 경로).
- **표시 항목**

| 항목 | 출처(재사용) | 표시 |
|---|---|---|
| 초상화 | 기존 영웅 초상 제공 경로(`FormationPopup`/`DailyPopup` 의 `PortraitOf`, `HeroStageVariantConfig.Portrait`) | A 96×96 / B 막대 40×40·펼침 96×96 |
| 이름·직업 | `HeroArchetype.nameKey` + 기존 `Strings_Ko` "영웅: {0}" 형식(`WorldMapViewModel.StrHeroName`, `FormationViewModel.HeroText` 와 같은 방식) → "영웅: 기사" | 20 굵게 한 줄, 말줄임 |
| 스킬 3개 | `HeroArchetype_Skill`(heroId·phaseIndex·hpFraction·skillId) → `HeroSkill.nameKey` | 카드 3개: 이름 14 굵게 + "영웅 체력 {N}% 이하"(`hpFraction`×100 = 85·65·45) 12 + 설명 12 최대 3줄 |
| 스킬 설명 | **신규** `HeroSkill_Desc` (§8) | 카드 폭 A 201 − 패딩 16 = 185 → 한 줄 약 15자, 3줄 = 45자 이내로 작성 |
| 강한/약한 조합 힌트 | **신규** `HeroArchetype_RunHint` (§8). 기존 `Chapter_FormationHint`(`FormationPopup.HintText`, 성향 설명)는 건드리지 않고 합치지 않음 | 라벨 "강한 조합"/"약한 조합" + 한 줄(12, 최대 2줄 말줄임) |

- 스킬이 없는 영웅(데이터 누락)이면 해당 카드를 숨기고 영웅 이름만 표시(런 시작은 막지 않음). `HeroSkill_Desc` 행이 없는 스킬은 설명줄만 숨긴다.
- 영웅 패널은 읽기 전용(클릭 동작 없음, B안의 접기/펼치기 제외). 영웅은 선택에 따라 바뀌지 않는다.
- **레이아웃 치수 — A안**: 영웅 띠 1088×120(박스 안쪽 96) = 초상 96 + 정보열 316 + 스킬 3카드(합 `1064−96−12−316−12 = 628`, 카드폭 (628−2×12)/3 = 201.3 → 201). 정보열: 이름 22 + 강한 힌트 2줄 32 + 약한 힌트 2줄 32 + 간격 2×4 = 94 ≤ 96. 스킬 카드 안(높이 96): 패딩 8 + 이름 18 + 조건줄 16 + 설명 3줄 48 + 패딩 8 = 98 > 96 으로 넘치므로 **A안 스킬 설명은 최대 2줄**: 8+18+16+2×16+8 = 82 ≤ 96 ✓. 한 줄 약 15자라 A안 설명 길이 **30자 이내**(초안 3개는 25~27자).
- **B안**: 막대 1088×56(박스 안쪽 40) = 초상 40 + 이름 130 + 힌트(강한 1줄 + 약한 1줄, 각 16 → 32 ≤ 40) 가변 + 버튼 128×36. 힌트는 한 줄 말줄임이라 문구가 길면 잘리므로 **힌트 문구는 30자 이내**(B 막대 폭 약 700 ÷ 12 ≈ 58자 ≥ 라벨 3자+30자, A 정보열 316 → 26자×2줄 = 52자 ≥ 라벨 6자+30자). 초안은 29자·21자. 펼침 패널 1088×176(안쪽 152) = 초상 96 + 정보열 276 + 스킬 3카드(폭 (1064−96−12−276−12−24)/3 ≈ 215, 설명 3줄 가능: 8+18+16+48+8 = 98 ≤ 152 ✓).
- **문구 초안(1-1 기사, 신규 Strings_Ko, qa-simulator 승률·조합별 클리어율 측정 후 확정 — 결정 메트릭: 조합별 1-1 승률. 초안은 방향 안내용)**:
  - 강한 조합: "앞에서 버티는 종족과 먼저 쏘는 딜러를 함께 두면 강해요"
  - 약한 조합: "얇은 종족만 모으면 노바에 한꺼번에 쓸려요"
  - 분쇄의 파동: "앞으로 돌진하며 주변을 쓸고 몬스터를 밀어냅니다."
  - 파멸의 노바: "주변 넓게 큰 피해를 주고 강하게 밀쳐냅니다."
  - 수호의 칼날: "칼날 3개가 곁을 돌며 닿는 몬스터를 계속 벱니다."
  - "영웅 체력 {0}% 이하"

### 3.8 인게임 하단 스포너 칸 둥지 번호 배지 (시안 1안 — 사용자 결정 대상)

> **배치 대체 (2026-11-26)**: 배지의 위치·크기는 `run-battle-ui-mockup.md` §1.3 을 따른다. 색·표시 조건·번호 규칙만 이 절이 유효하다.

목적: 런 시작 팝업의 번호(읽기 순서)와 전투 하단 칸을 1:1 로 이어 준다. 정렬 규칙은 §4.1(구현 완료), 배지는 아직 없음.

- **표시 조건**: Run 모드(`EBattleMode.Run`)에서만. 비런 모드는 번호 없음(위젯 비활성).
- **칸 기준 치수**(현행 `SpawnerStatusCell.prefab` RectTransform 값): 188×102. 기존 위젯 점유(칸 좌상단 원점, 아래로 +y) — 아이콘 56×56 `x24~80, y12~68` · 몸통 줄(종명) `x88~176, y12~50` · 진행 바 `x88~174, y52~60` · 타이머 `x88~176, y61~88` · ×N 우상단(30×22, 칸 오른쪽 위 -13,-13) · Lv 배지 `x5~43, y78~98`(좌하단) · 자물쇠는 아이콘 위. 위젯 이름·위치·크기는 바꾸지 않는다.
- **배지**: 원형 20×20, 칸 좌상단 안쪽 `x3~23, y3~23`(= 아이콘 왼쪽 24 미만, 아이콘 `x24~` 와 겹침 0, 몸통 줄 `x88~` 과 거리 65, Lv 배지 `y78~` 와 거리 55, ×N 과 반대편). 글자 12 굵게 숫자 1자(폭 약 8 ≤ 20 − 패딩 4). 배경색 = 런 시작 팝업의 선택 순서 색(첫 종족 금 `#f3c08b` / 둘째 보라 `#d4b2f3` / 셋째 청록 `#8fd0c8`, 글자 `#14101b`), 테두리 1 `#14101b`. 칸 Z 순서에서 기존 위젯보다 위(겹침 0이지만 테두리 장식 `DecoCellGloss` 위에 얹힘).
- **봉인·티어·등급 상태**: 영향 없음(배지는 항상 같은 위치·표시).
- 신규 아트 없음(기존 원형 프레임 스프라이트 또는 단색 Image + CHText). 위 `x/y` 값은 프리팹 값에서 읽은 근사치(앵커·피벗 실측은 ui-layout-engineer 가 확정, 겹침 0·글자 12 이상은 유지).

### 3.7 UI 구현 가이드 (ui-layout-engineer 용 요약)
- 위젯 이름·구조는 기존 `RunStartPopup`/`RunRaceCard`/`RunNestTile` 에 순서 배지 Image+CHText 1쌍, 타일 순서 색 Image 1개, 미리보기 줄 띠 3개, 영웅 패널(`RunHeroPanel` — 초상·이름·강/약 힌트 CHText 2·스킬 카드 3, 신규 프리팹 아님 팝업 자식 + 스킬 카드는 `RunHeroSkillCell` 1개 프리팹 3회 사용)을 추가하는 수준(B안은 트레이 3칸 + 접이식 막대·펼침 패널·토글 버튼 추가). 순서 색은 JSON 이 아닌 팝업의 `[SerializeField] Color[3]` — 3개 고정이라 데이터화 불필요.
- 모든 CHText 는 `overflowMode = Ellipsis`·`enableWordWrapping = false`(설명만 2줄), 위 표의 크기 이내.

## 4. 배정 규칙 (핵심 · 단일 순수 함수)

`RunNestLayout.Assign(picksInOrder, pickCount, nestMap) -> ERace?[6]` 와 `RunNestLayout.Preview(picksInOrder, pickCount, nestMap) -> ERace?[6]` — 미리보기와 전투 스포너가 **같은 로직**을 호출한다(Unity 비의존 정적 클래스). `picksInOrder` 는 **고른 순서 그대로의 리스트**, `nestMap` 은 `RunConfig_Nest` 행(§8). 결과 배열 인덱스 = 둥지 번호−1.

1. `Assign` 입력 검증: `picksInOrder` 는 서로 다르고 모두 `Race_Run` 에 있으며 개수가 정확히 `pickCount`(3). 위반하면 `null` 반환(방어 가드, 정상 흐름에선 버튼이 비활성).
2. **정렬하지 않는다.** k번째로 고른 종족(k = 0~2)은 `RunConfig_Nest` 에서 `pickIndex == k` 인 모든 행의 둥지에 놓인다.
3. 초기 데이터: 첫 번째(pickIndex 0) → 내부 slot 3·2(위 줄), 두 번째(1) → 4·1(가운데 줄), 세 번째(2) → 5·6(아래 줄). **내부 slot 은 코드·데이터 전용이고 사용자에게 보이는 번호는 아래 §4.1 의 표시 번호(읽기 순서)다.**
4. 각 둥지 몬스터 = 그 종족 `Race_Monster` grade 1(풋내기), 티어 0.
5. `Preview` 는 `Assign` 과 같지만 개수 < `pickCount` 를 허용한다: 고른 k 개만 위 규칙대로 놓고 나머지 둥지는 `null`(빈 둥지). 길이가 `pickCount` 면 `Assign` 과 결과가 같다(게이트 RS3).
6. **선택 해제**는 호출부(`RunStartViewModel`)가 리스트에서 항목을 제거하는 것으로 끝난다. 뒤 항목은 리스트 인덱스가 하나씩 줄어 자동으로 앞 순서의 둥지로 이동한다(함수는 순서만 해석).

예시(Ignis 도깨비불, Lemur 망령, Nox 사신, Hexia 저주술사, Miar 역병귀, Phantas 환령):

| 고른 순서(1→2→3) | 위(내부 slot 3·2 = 표시 1·2) | 가운데(내부 4·1 = 표시 3·4) | 아래(내부 5·6 = 표시 5·6) | 표시 번호 1~6 |
|---|---|---|---|---|
| 사신 → 역병귀 → 도깨비불 | 사신 | 역병귀 | 도깨비불 | 1 사신 · 2 사신 · 3 역병귀 · 4 역병귀 · 5 도깨비불 · 6 도깨비불 |
| 역병귀 → 도깨비불 → 사신 | 역병귀 | 도깨비불 | 사신 | 1 역병귀 · 2 역병귀 · 3 도깨비불 · 4 도깨비불 · 5 사신 · 6 사신 |
| 사신 → 역병귀 → 도깨비불 에서 사신 해제 | 역병귀 | 도깨비불 | (빈) | 1 역병귀 · 2 역병귀 · 3 도깨비불 · 4 도깨비불 · 5·6 빈 둥지 |
| 위에서 사신 다시 선택 | 역병귀 | 도깨비불 | 사신 | 사신이 맨 뒤(3번째) |

### 4.1 내부 slot 과 표시 번호 (2026-11-25 3차 개정 — 구현 076cc97e·b1d9eb18)

사용자에게 보이는 둥지 번호는 **읽기 순서**(왼쪽 위=1, 오른쪽 위=2, 왼쪽 가운데=3, 오른쪽 가운데=4, 왼쪽 아래=5, 오른쪽 아래=6)다. 내부 스포너 인덱스(= `slot`−1)·`RunConfig_Nest.slot` 값·`FormationSlot` 은 바꾸지 않는다. 표시 변환은 순수 함수 두 개가 맡는다.

| 위치 | 내부 slot | 표시 번호 | 소속(고른 순서) |
|---|---:|---:|---|
| 위 줄 왼쪽 | 3 | 1 | 첫 번째 종족 |
| 위 줄 오른쪽 | 2 | 2 | 첫 번째 종족 |
| 가운데 줄 왼쪽 | 4 | 3 | 두 번째 종족 |
| 가운데 줄 오른쪽 | 1 | 4 | 두 번째 종족 |
| 아래 줄 왼쪽 | 5 | 5 | 세 번째 종족 |
| 아래 줄 오른쪽 | 6 | 6 | 세 번째 종족 |

- `RunNestLayout.DisplayOrder(nestMap) -> int[]`: 표시 위치(0~5) → 스포너 인덱스(slot−1). `nestMap` 행을 `pickIndex` 오름차순(안정 정렬, 같으면 원래 행 순서)으로 늘어놓은 결과. 초기 데이터에서 `[2,1,3,0,4,5]`. 행이 비었거나 `slot` 이 1..행 수 밖이거나 중복이면 `null`(기본 순서).
- `RunNestLayout.DisplayNumber(spawnerIndex, displayOrder) -> int`: 스포너 인덱스가 `displayOrder` 에서 놓인 위치 + 1. `displayOrder` 가 `null` 이거나 찾지 못하면 `spawnerIndex + 1`. 초기 데이터에서 인덱스 2→1, 1→2, 3→3, 0→4, 4→5, 5→6.
- **적용처**: 런 시작 팝업 미리보기 타일 번호(`RunStartViewModel`), 런 전투 하단 스포너 상태 칸 정렬·번호, 안내·토스트 문구 중 둥지 번호를 부르는 모든 곳. 내부 slot 은 로그·테스트에서만 쓴다.
- **하단 스포너 상태 칸 정렬(Run 모드 한정)**: `SpawnerStatusPanel` 이 `displayOrder` 순서로 칸을 배치한다(첫 종족 2칸 → 둘째 2칸 → 셋째 2칸, 왼쪽→오른쪽 = 표시 번호 1→6). `displayOrder` 가 `null`(비런 모드)이면 기존 순서 그대로. 칸의 클릭·봉인·툴팁 동작은 스포너 인덱스 기준을 유지한다.
- **하단 칸 둥지 번호 배지(시안 1안, 사용자 결정 대상 §11 질문 14)**: Run 모드에서만 각 칸 왼쪽 위에 표시 번호 원형 배지(§3.8). 비런 모드는 번호 없음.

**N 일반화**: `Race_Run` 행이 7개여도 `pickCount` 는 3 이고 둥지 수는 `RunConfig_Nest` 행 수(6)로 고정이라 "정확히 3종" 이 유지된다. 로드 검증: `RunConfig_Nest` 의 `pickIndex` 는 0..pickCount−1 을 모두 포함하고 pickIndex 별 행 수가 같으며(= 종족당 둥지 수 2), `slot` 은 1~6 을 정확히 한 번씩 덮고 총 6행 == 씬 스포너 수(6), `Race_Run` 행 수 ≥ `pickCount`. 새 종족 추가 작업(콘텐츠 측): `ERace` 값 append(정수 직렬화) + `Race`·`Race_Monster`(grade 1~5)·`Race_Run` 행 + 몬스터 프리팹/아이콘. 그 외 코드 변경 없이 목록에 나타나야 한다(게이트 RS1).

주의: 기존 `FormationDatabase.LoadRaces` 는 모든 `ERace` 값에 `Race` 행을, `LoadSlots` 는 6슬롯=6종 1:1 을 요구한다. 7종을 추가하면 `FormationSlot` 불변식(6슬롯이 6종 정확히 1회)과 충돌하므로 **`FormationSlot` 검증을 "모든 슬롯 종이 Race 에 있고 중복 없음"으로 완화**해야 한다(챕터 모드 기본 편성은 6종만 사용, 7번째 종은 기본 슬롯에 없음). → 구현 요청사항 §10.

## 5. 전투 연동

### 5.1 `RunSession` (메모리 전용)

| 필드 | 형식 | 의미 |
|---|---|---|
| `SelectedRaces` | `ERace[3]` | 출전 종족, **고른 순서 그대로**(정렬 안 함) |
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

> **대체됨 (2026-11-26)**: 화면 배치·크기·표시 규칙, §3.8 둥지 번호 배지의 위치·크기, 게이트 RS18·RS24 는 `run-battle-ui-mockup.md` 가 대체한다(승인 후 적용). 아래 표와 §3.8 의 좌표(패널 433, 칸 188x102)는 옛 값이다.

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
 └─ Race_Run      (신규 선택적 관계: 이 종족은 "런 시작 후보" — 후보인 종족만 행 존재, order = 목록 표시 순서 전용)

RunConfig (신규 단일 객체, 핵심 엔티티: 런 시작 전역 규칙)
 └─ RunConfig_Nest    (신규 관계: 고른 순서(pickIndex) → 둥지 번호(slot), 복합키 pickIndex+slot)

HeroArchetype (기존, 핵심 엔티티: 영웅 직업 — 이름 nameKey 재사용)
 ├─ HeroArchetype_Skill   (기존 관계: heroId+phaseIndex → skillId, hpFraction — 변경 없음)
 └─ HeroArchetype_RunHint (신규 선택적 관계 ※승인 대상: 런 시작 화면의 강한/약한 종족 조합 힌트, 힌트를 쓴 영웅만 행 존재)

HeroSkill (기존, 핵심 엔티티: 영웅 스킬 — nameKey 재사용)
 └─ HeroSkill_Desc        (신규 선택적 관계 ※승인 대상: 스킬 한두 줄 설명, 설명을 쓴 스킬만 행 존재)

Chapter_FormationHint (기존, 변경 없음 — 편성 팝업 성향 설명 전용, 새 힌트와 합치지 않음)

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
| `RunConfig.json` (단일 객체) | `RunConfigRow` | - | `pickCount`(3), `startStageLinear`(1, 필수 1:1 → Stage). **`nestsPerRace` 는 삭제**(종족당 둥지 수는 `RunConfig_Nest` 의 pickIndex 별 행 수로 파생) |
| `RunConfig_Nest.json` | `RunConfig_NestRow` | `pickIndex`+`slot` | `pickIndex`(0..pickCount−1, 고른 순서), `slot`(둥지 번호 1~6) |
| `HeroArchetype_RunHint.json` ※승인 대상 | `HeroArchetype_RunHintRow` | `heroId` | `heroId`(FK HeroArchetype), `strongKey`(int, Strings_Ko id — 강한 조합), `weakKey`(int, Strings_Ko id — 약한 조합). 두 문구 모두 필수라 한 행에 함께 둠(선택 관계의 sentinel 없음) |
| `HeroSkill_Desc.json` ※승인 대상 | `HeroSkill_DescRow` | `skillId` | `skillId`(FK HeroSkill), `descKey`(int, Strings_Ko id) |
| `Race_Run.json` | `Race_RunRow` | `race` | `race`(ERace 값명, FK Race), `order`(int, 유일, **종족 목록 표시 순서에만 사용 — 배치 무관**) |
| `SoulGrade.json` | `SoulGradeRow` | `grade` | `grade`(1~7), `nameKey`(Strings_Ko), `weight`(int), `effectMul`(float), `colorHex`(string `#rrggbb`) |
| `SoulSlot.json` (단일 객체) | `SoulSlotRow` | - | `startShards`(3), `neutralGrade`(4, FK SoulGrade), `reelSeconds`(float, 릴 연출 길이 기본 1.2) |
| `SoulSlot_Spin.json` | `SoulSlot_SpinRow` | `spinIndex` | `spinIndex`(1,2), `cost`(1,2) |
| `Card_GradeScale.json` | `Card_GradeScaleRow` | `cardId`+`paramKey` | `cardId`(ECardId), `paramKey`, `mode`(`Delta`/`Linear`, ECardGradeScaleMode 값명) |
| `Card_SpeciesAll.json` | `Card_SpeciesAllRow` | `cardId`+`monster` | `cardId`, `monster`(EMonster 기준 값명) — `Card_SpeciesRow` 와 동일 모양 |

초기 행:

- `RunConfig`: `{"pickCount":3,"startStageLinear":1}`
- `RunConfig_Nest`: `{0,3}` `{0,2}` `{1,4}` `{1,1}` `{2,5}` `{2,6}` (`slot` 은 내부 값. 순서 = 첫째 위 줄 3·2, 둘째 가운데 4·1, 셋째 아래 5·6 — 사용자에게는 §4.1 표시 번호 1·2 / 3·4 / 5·6 으로 보임. 값 변경 없음)
- `HeroArchetype_RunHint`: `{"heroId":"Knight","strongKey":<신규 id>,"weakKey":<신규 id>}` 1행(현재 런 첫 영웅이 Knight 뿐. 다른 영웅은 연속 진행 후속에서 추가). 영웅은 Chapter 1 의 `Knight` 이므로 이 행 하나로 충분
- `HeroSkill_Desc`: DashStrike·AoeNova·OrbitingBlade 3행(Knight 의 `HeroArchetype_Skill` 3행에 대응)
- `Race_Run`: Ignis 1, Lemur 2, Nox 3, Hexia 4, Miar 5, Phantas 6 (= 현 `Race.json` 순서)
- `SoulSlot`: `{"startShards":3,"neutralGrade":4,"reelSeconds":1.2}`
- `SoulSlot_Spin`: `{1,1}`, `{2,2}`
- `SoulGrade`: §7.1 표 + 색: 잔재 `#8a8f98`, 최하급 `#9d7f6b`, 하급 `#7fb08a`, 중급 `#e9e2d4`, 상급 `#7fb6f2`, 최상급 `#c590f0`, 초월 `#f6c15a`
- `Card_SpeciesAll`: ReplaceWispsToWraith×Wisp·Wraith, ReplaceReapersToHex×Reaper·Hex (4행, `Card_Species` 에서 이동)
- `Card_GradeScale`: §7.2 의 11행

검증(로더, 위반 시 한꺼번에 예외, 기존 `ChapterDataException` 패턴): 가중치 합 100, grade 1~7 모두 존재, `neutralGrade` 의 effectMul = 1.0, `SoulSlot_Spin.spinIndex` 가 1..n 연속, `Race_Run.race` ∈ Race 및 `order` 중복 없음 및 행 수 ≥ `pickCount`, `RunConfig_Nest` 규칙(§4 N 일반화: 6행, slot 1~6 각 1회, pickIndex 0..pickCount−1 별 동수), `Card_GradeScale` FK(Card, Card_Param), `Card_SpeciesAll` FK(Card, Race_Monster), `HeroArchetype_RunHint.heroId` ∈ HeroArchetype 및 `strongKey`·`weakKey` ∈ Strings_Ko, `HeroSkill_Desc.skillId` ∈ HeroSkill 및 `descKey` ∈ Strings_Ko, `RunConfig.startStageLinear` 의 영웅이 `HeroArchetype_RunHint` 행을 가지는지(없으면 힌트 영역만 숨김 — 로더 오류 아님, 경고 로그).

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

> - **런 시작 종족 편성·영혼 슬롯 허용 (2026-11-24 v0.3 승격, 사용자 승인 후) - 단 새 "런" 모드의 첫 전투(1판)에 한정** - 마을 HUD 의 "런 시작" 버튼이 여는 `RunStartPopup`(마을 팝업)에서 풋내기 종족 후보 N종(종족 데이터에서 읽음, 현재 6종) 중 서로 다른 정확히 3종을 고르면, **고른 순서대로** 첫 번째는 위쪽 두 둥지, 두 번째는 가운데 두 둥지, 세 번째는 아래 두 둥지에 자동 배정한다(화면의 둥지 번호는 읽기 순서 1·2 / 3·4 / 5·6 이고 내부 스포너 번호와 `RunConfig_Nest` 값은 그대로이며, 런 전투 하단 스포너 칸은 같은 읽기 순서로 정렬된다. 선택 해제 시 뒤 순서가 앞으로 당겨짐, 같은 종은 2둥지, 슬롯 수 6 불변, 모두 풋내기·기본 티어). 이 모드(`EBattleMode.Run`)에서만 **같은 몬스터가 두 둥지에 놓일 수 있고, 카드 후보가 출전 종족+공용 카드로 제한되며**(기존 "편성은 카드 추첨에 영향 없음" 규칙의 Run 한정 예외), 메타 성장(상점 강화·각성·숙련·특성·승급·유물)은 적용하지 않고 결과(소울·XP·재화·유물·최단 기록·랭킹·도전과제·도감·저장)는 쓰지 않는다. Run 전투의 전투 HUD 는 PC 가로 레이아웃(왼쪽 전장, 오른쪽 위 영혼 슬롯, 오른쪽 아래 카드 선택 영역 `RunCardPanel`)을 쓰고 패시브 카드 선택에 영혼 슬롯(조각 3개 시작, 7등급 단일 카드 룰렛, 재회전 1회)을 제공한다. 허용 범위는 ① JSON(`RunConfig`·`RunConfig_Nest`·`Race_Run`·`SoulGrade`·`SoulSlot`·`SoulSlot_Spin`·`Card_GradeScale`·`Card_SpeciesAll`) ② 메모리 전용 `RunSession`(**`MetaProfile` 변경·클라우드 동기 없음**) ③ `RunStartPopup`(첫 전투 영웅 스킬·조합 힌트 표시 포함, 기존 영웅 JSON 재사용 + `HeroArchetype_RunHint`·`HeroSkill_Desc`)·`RunCardPanel` 신규 UI 와 마을 HUD 버튼 1개, Run 결과창 변형, 전투 하단 스포너 칸의 읽기 순서 정렬(Run 한정, 칸 둥지 번호 배지는 사용자 승인 시 포함 — 기존 칸 위젯 위치·크기 불변) ④ `FormationSlot` 검증 완화. **스테이지 연속 진행·랜덤 상점·둥지별 티어 구매·영혼 조각 수급·유물·보상/기록 반영·기존 챕터/탑/데일리 흐름 대체, 신규 몬스터, 신규 스테이지 규칙, ★ 목표는 계속 금지.** 별도 메인 메뉴/세팅 화면 금지는 유지. 세부는 `docs/design/run-start-formation-soul-slot.md`.

## 10. 구현 요청사항 (gameplay-programmer)

- **Enum**
  - `CommonEnum.cs`: `EBattleMode.Run` append(맨 끝), `EUI` 에 `RunStartPopup`·`RunCardPanel` append, `EData` 에 `RunConfig`·`RunConfig_Nest`·`HeroArchetype_RunHint`·`HeroSkill_Desc`·`Race_Run`·`SoulGrade`·`SoulSlot`·`SoulSlot_Spin`·`Card_GradeScale`·`Card_SpeciesAll` append(값명 = JSON 파일명), `ECardGradeScaleMode { Delta, Linear }` 신규. `ERace` 는 7종 추가 시에만 append.
- **Interface** (`CommonInterface.cs`): `IRunSession`(읽기: SelectedRaces·NestRace·NestTiers·SoulShards·PassivePicks·StageLinear, 쓰기: `TrySpendShards(int)`·`RecordPick(ECardId, int)`·`AdvanceStage()`), `ISoulRandom`(`int NextPercent()` 0~99), `ISoulSlotService`(Targeted/Spin/Commit 상태·입력 가드 노출, View 는 이것만 바라봄).
- **순수 로직(Unity 비의존, EditMode 테스트 대상)**: `RunNestLayout.DisplayOrder`·`RunNestLayout.DisplayNumber`(§4.1, 구현 완료), `RunNestLayout.Assign`·`RunNestLayout.Preview`(§4, 입력 = 고른 순서 리스트, 정렬 금지), `RunStartViewModel.Picks`(추가=뒤에 붙임, 해제=제거 후 당김, 재선택=맨 뒤), `RunCardRules.IsCandidate`, `SoulGradeRules`(가중 추첨·`ScaleParam(mode, v, effectMul)`), `SoulSlotService`(상태 머신).
- **기존 코드 연결점**: `BattleController` — Run 일 때 ① `_formation` 을 `RunSession` 으로 대체(`ApplyFormation` 재사용) ② `ApplyMetaBonuses`/`ApplyRelicBonuses` 스킵 ③ `CardDeck.Draw` 제외 조건에 `RunCardRules` 추가(`IsCardExcluded` 확장) ④ `CardSelectionPopup` 대신 `RunCardPanel` ⑤ 획득 카드의 등급 스케일을 적용한 `CardParams` 로 효과 생성(`CardData.CreateEffect` 에 스케일된 파라미터 전달 경로) ⑥ 도감 픽 기록·결과 정산·기록 쓰기 스킵. `BattleSpec.Resolve`·`ResultPopup` 에 Run 분기. `FormationDatabase.LoadSlots` 검증 완화.
- **에셋 키**: 프리팹 `RunStartPopup.prefab`, `RunCardPanel.prefab`(+ 셀 프리팹 `RunRaceCard.prefab`, `RunNestTile.prefab`; 순서 배지·순서 색·마을 버튼 치수는 §3.4~3.6, 신규 아트 없음)을 `Assets/_Lair/Art/UI/` 에 Addressable 로. 이름 = Enum 값명(`RunStartPopup`, `RunCardPanel`). 둥지·종족 아이콘은 기존 `Art/Sprites/MonsterIcons/` 재사용(신규 아트 없음). 목업 승인 후 ui-layout-engineer 가 배선.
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
9. 종족 선택 화면: A안 순서 배지 목록(권장) vs B안 순서 트레이(§3.4).
10. 순서 변경 방식: 해제 후 재선택(권장, 이번 범위) vs 드래그·화살표 재정렬(후속).
11. 마을 "런 시작" 버튼 새 모양(§3.5) 승인 여부.
12. 영웅 정보 표시 방식: A안 상시 띠(권장) vs B안 접이식 막대(§3.4, §3.6).
14. 인게임 하단 스포너 칸에 둥지 번호(1~6) 작은 배지를 Run 모드 한정으로 넣을지(§3.8, 시안 `.mockups/run-start-spawner-number-badge.html`). 권장: 넣는다(런 시작 팝업 번호와 인게임 칸을 1:1로 연결).
13. 신규 데이터 `HeroArchetype_RunHint`·`HeroSkill_Desc`(§8) 구조 승인 및 강/약 힌트·스킬 설명 문구 초안(§3.6) 승인 — 힌트는 qa-simulator 승률 측정 후 최종 확정.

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
| 안내 | 선택한 순서대로 위쪽 · 가운데 · 아래쪽 둥지에 자리 잡아요 |
| 부족 안내 | {0}종 더 골라주세요 · 먼저 고른 종족이 위쪽 둥지예요 |
| 영웅 패널 | 강한 조합 · 약한 조합 · 영웅 체력 {0}% 이하 · 스킬 보기 · 스킬 접기 + §3.6 문구 초안 5건(강/약 힌트 2, 스킬 설명 3). "영웅: {0}" 은 기존 문구 재사용 |
| 순서 라벨 | {0}번째 · 위쪽 둥지 / 가운데 둥지 / 아래쪽 둥지 · 선택됨 · 위쪽/가운데/아래쪽 · {0}번째 선택 |
| 빈 둥지 | 빈 둥지 |
| 버튼 | 런 시작 / 돌리기 · 조각 {0}개 / 한 번 더 · 조각 {0}개 / 룰렛 대상 / 획득 |
| 조각 부족 | 조각 {0}개 필요 · 보유 {1} |
| 대상 불가 | 등급 영향 없음 |
| 재회전 경고 | 결과가 새 등급으로 바뀌어요 |

## 14. 검증 게이트 (test-engineer / qa-simulator)

| ID | 항목 | 통과 기준 |
|---|---|---|
| RS1 | 후보 7종에서도 정확히 3종 | `Race_Run` 7행 데이터로 선택 로직: 3종 선택 후 4번째는 거부, 해제 후 교체 가능, 런 시작은 정확히 3일 때만 활성. 목록에 7번째 종 표시(코드 변경 0) |
| RS2 | 선택 순서 반영 배치 | 6P3 = 120 순서열 전부에서 `Assign` 결과 규칙 일치(k번째 → `RunConfig_Nest` pickIndex k 의 둥지), 같은 3종 6순열은 서로 다른 6가지 배치(내부 slot 3·2 = 표시 1·2 의 종이 첫 선택 종), 같은 순서열 재호출은 항상 동일 |
| RS3 | 미리보기 = 실제 스포너 | 120 순서열에 대해 `Preview`(길이 3) == `Assign` == 전투 `Spawner[i].CurrentType`(기준 몬스터 일치). 길이 1·2 의 `Preview` 는 고른 종만 해당 둥지에 놓고 나머지 빈 둥지 |
| RS3b | 해제·재선택 순서 | [A,B,C] 에서 A 해제 → [B,C](B 가 위 둥지 = 표시 1·2 로 이동), 다시 A 선택 → [B,C,A](A 가 아래 둥지 = 표시 5·6). 4번째 선택 거부 후 리스트 불변. 번호 배지 값 == 리스트 인덱스+1 |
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
| RS15 | 인계 계약 | `RunSession.AdvanceStage()` 후 조각·패시브·둥지 배정·티어와 **`SelectedRaces` 의 선택 순서(정렬되지 않은 원본 순서)** 보존 |
| RS16 | 비오염 | Run 전투 종료 후 `MetaProfile`(ClearedStage·기록·재화·편성·픽 기록) 변경 0, 클라우드 쓰기 0 |
| RS17 | 기존 모드 회귀 | 챕터/탑/데일리 카드 추첨 후보가 종 필터 없이 기존과 동일, 편성 팝업 동작 불변 |
| RS18 | PC 레이아웃 시각 | 1280×720·1920×1080 캡처에서 전장 영웅·스포너 6칸이 왼쪽 영역 안에 전부 보이고 오른쪽 패널과 겹치지 않음(ui-visual-reviewer) |

## 14b. 신규 검증 게이트 (UI)

| ID | 항목 | 통과 기준 |
|---|---|---|
| RS21 | 영웅 정보 | `startStageLinear` 영웅의 스킬 3개(이름·체력%·설명)·힌트가 `HeroArchetype_Skill`·`HeroSkill`·`HeroSkill_Desc`·`HeroArchetype_RunHint` 에서 읽혀 표시되고, 설명 누락 스킬은 설명줄만 숨겨짐. 강한 조합 힌트의 방향성(1-1 기사에서 앞줄+딜러 조합 승률 > 얇은 종족만 조합 승률)은 qa-simulator 가 20조합 승률로 확인(위반 시 문구 수정) |
| RS22 | 표시 번호 = 읽기 순서 | `DisplayOrder(초기 NestMap)` == `[2,1,3,0,4,5]`, `DisplayNumber` 가 스포너 인덱스 2·1·3·0·4·5 에 1·2·3·4·5·6 을 반환. 미리보기 타일의 "둥지 N" 번호가 위 줄 1·2 / 가운데 3·4 / 아래 5·6(왼→오). 비정상 NestMap(빈·범위 밖·중복)은 `null` 이고 `DisplayNumber` 는 인덱스+1 로 폴백. 내부 `RunConfig_Nest.slot` 값(3·2/4·1/5·6)과 `Assign` 결과는 불변 |
| RS23 | 하단 칸 = 묶음 순서 | Run 전투의 스포너 상태 칸 6개가 왼쪽→오른쪽으로 첫 종족 2칸 → 둘째 2칸 → 셋째 2칸이고 각 칸이 같은 위치의 미리보기 표시 번호와 일치. 비런 모드 칸 순서·클릭·봉인 동작은 변경 전과 동일 |
| RS24 | 칸 번호 배지(질문 14 승인 시) | Run 모드 칸 6개에 표시 번호 1~6 배지, 비런 모드 0개. 배지가 아이콘·이름·타이머·티어 칩·×N·잠금과 겹치지 않고 글자 12 이상, 셀 188×102 밖으로 나오지 않음(ui-visual-reviewer) |
| RS19 | 런 시작 팝업 레이아웃 | 1136×640 캡처에서 종족 카드·순서 배지·미리보기 타일·버튼의 글자·아이콘이 소속 틀 밖으로 나오지 않음, 최소 글자 12 (ui-visual-reviewer) |
| RS20 | 마을 "런 시작" 버튼 | 100×72 에서 아이콘 28·글자 14 가 안전 영역 84×56 안에 들어가고 잘림·삐져나옴 0 (ui-visual-reviewer, 1280×720·1920×1080) |

## 15. Self-Review

- Placeholder/애매 표현 점검 완료. 수치 미확정 항목은 "첫 플레이테스트 기본값, qa-simulator 검증 후 확정" 으로 §12 에 명시. 열린 선택은 §11 에 한 곳으로 모음.
- 시그니처 일관성: `RunSession`·`RunNestLayout.Assign`·`RunCardRules.IsCandidate`·`SoulSlotService`·`Race_Run`·`Card_SpeciesAll`·`Card_GradeScale`·`SoulSlot_Spin`·`RunStartPopup`·`RunCardPanel` 본문 전체 동일.
- 알려진 한계: 카드 중 패시브/액티브 풀 소속은 에셋(SO)에 있어 이 문서에서 전수 표로 못 박지 못했다. `Card_GradeScale` 11행은 이름·파라미터로 선정했고 액티브 카드가 섞여 있어도 룰렛이 패시브에서만 열리므로 안전하다(gameplay-programmer 가 풀 소속 확인).
- 코드(.cs)·CLAUDE.md 수정 없음.

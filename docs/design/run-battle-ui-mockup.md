# 런 전투 화면 시안 맞춤 (구현용 기획서)

2026-11-26 · game-designer · 사용자용: `run-battle-ui-mockup.html` · 시안: `.mockups/run-battle-ui-target.webp` (1672x941, 1280x720 환산 배율 0.7656)

이 문서는 `run-start-formation-soul-slot.md` 의 **§6 PC 전투 화면**, **§3.8 둥지 번호 배지**, 검증 게이트 **RS18·RS24** 를 대체한다. 영혼 슬롯 규칙(§7)·데이터(§8)·카드 후보 규칙은 그대로다.

## 0. 헤더

- **목표**: Run 전투(`EBattleMode.Run`) 화면의 배치·틀·크기·글자 구성을 시안과 같게 다시 짠다.
- **검증 가설**: 카드 설명·안내 글을 덜어낸 화면에서도 카드 28장과 모든 슬롯 상태를 플레이어가 구분하고 선택할 수 있는가.
- **현재 단계 범위 적합성**: **승격 문구 개정 필요** (§8). 승인 전 구현 착수 금지.
- **핵심 방식**: 챕터·데일리·탑이 쓰는 프리팹은 한 바이트도 바꾸지 않는다. Run 은 Prefab Variant 2개(`RunBattleHud`, `RunSpawnerStatusCell`)와 `RunCardPanel`/`RunCardSlotView` 배치 변경, Run 전용 배경 1장으로 만든다.
- **신규 JSON 스키마 없음.** `Strings_Ko` 문구만 바뀐다(§7).

### 0.1 범위 (사용자에게 안내한 그대로)

- 맞춘다: 오른쪽 영혼 슬롯, 카드 3장, 상단 바, 하단 6칸, 전장 위쪽 검은 띠 제거.
- 유지: 캐릭터·몬스터 아트, 카드 일러스트, 폰트. 시안의 전장 구도(사람 영웅 여럿 대 보스)는 재현하지 않는다.
- 제거: `3 / 3`, 하단 칸 ◆. 상단 뒤로 버튼은 남긴다.
- **안내와 달라지는 점 1건**: "검은 띠 제거(카메라 코드)" 는 카메라 코드만으로 불가능하다(§5). 사용자 선택 필요(§11 질문 1).

## 1. 구역별 좌표 (1280x720, 원점 = 화면 왼쪽 위, x 오른쪽·y 아래)

글자 크기는 "기본 / 자동 축소 하한" 이다. 하한 11 미만 없음. 시안 열은 1672x941 원본 좌표다.

### 1.1 큰 구역

| 구역 | 시안 | 1280x720 | 앵커 |
|---|---|---|---|
| 전장(왼쪽) | x 0~1035 | x 0~794 (HUD 폭 = 캔버스 폭 − 486) | HUD 루트 stretch, 오른쪽 인셋(기존 `BattleHud.SetRightInset`) |
| 오른쪽 패널 | x 1035~1672 | x 794~1280, 폭 486 (현행 `_panelWidth` 유지) | 오른쪽, 세로 stretch (기존 `RunCardPanel.UpdateDock`) |
| 상단 바 | 5,5 ~ 1027,66 | x 4~786, y 4~51 | 위, 가로 stretch (left 4, right 8) |
| 하단 칸 받침 | 5,817 ~ 1027,935 | x 4~786, y 625~716 | 아래, 가로 stretch (left 4, right 8, bottom 4, h 91) |
| 보이는 전장 | y 66~817 | y 51~625 | - |

### 1.2 상단 바 (`RunBattleHud`)

| 위젯 (기존 이름) | 시안 | 1280x720 (x / y) | 앵커 | 글자 |
|---|---|---|---|---|
| `DecoBattleHeader` | 틀 전체 | 4~786 / 4~51 | 위 stretch | - |
| `ExitButton` | 없음(유지) | 10~42 / 11~43 (32x32) | 왼쪽 위 | - |
| 영웅 초상 (`BossHpBar` 자식) | 45~95 | 46~80 / 10~44 (34x34) | 왼쪽 위 | - |
| 영웅 이름 (`BossHpBar` 제목) | 108~265 | 84~204 / 16~40 | 왼쪽 위 | 20 / 13, 한 줄 말줄임. 영웅 이름만("침입자"·"런 ·" 없음) |
| HP 바 + 눈금 9개 | 277~709, 24~48 | 212~546 / 18~37 (h 19) | `BossHpBar` 루트 위 stretch(left 46, right 248) 안에서 바가 stretch | - |
| HP 숫자 | 없음 | 비활성 | - | - |
| 상태 아이콘 행 | 없음(유지) | x 212~ / y 54~81, 발동 중에만 | HP 바 왼쪽 아래 | 중첩 수 11 / 11 |
| `TimerPlate` | 728~865, 14~58 | 557~662 / 11~44 (105x33) | 오른쪽 위(오른쪽 여백 132) | - |
| 모래시계 아이콘(신규 Image) | 750~772 | 566~586 / 17~39 (20x22) | `TimerPlate` 위치 기준 | - |
| `TimerText` | 782~850 | 590~656 / 15~41 | 오른쪽 위 | 20 / 16, 형식 `m:ss` 현행 |
| `TimerCaption` | 없음 | 비활성 | - | - |
| `ActiveCountdown` (`3 / 3` 자리) | 880~1012 | 674~776 / 11~44 (102x33) | 오른쪽 위(오른쪽 여백 18) | - |
| 칼 아이콘(기존 `DiffIcon_Swords`) | 900~925 | 682~702 / 17~37 (20x20) | 상자 왼쪽 | - |
| 카운트다운 숫자 | 940~995 | 708~770 / 15~41 | 상자 오른쪽 | 20 / 16 |
| 카운트다운 캡션·미니 바 | 없음 | 비활성 | - | - |
| 경고 글로우 2개 | 없음(유지) | 각 상자와 같은 중심, 상자 + 8 | 상자와 동일 | - |
| `SpeedToggle` | 없음 | 비활성 유지(Run 은 유물 없음) | - | - |
| `BuildPanel`·`BuildSynergyPanel` | 없음 | 기존대로 인셋 중 숨김 | - | - |

`RunBattleHud` 루트의 직계 자식에는 `anchorMin.x == anchorMax.x == 0.5` 인 것을 두지 않는다. 그래야 `HudInsetFitter` 가 아무것도 `localScale` 로 줄이지 않는다(현행 화면은 약 0.85~0.88배 축소돼 11~12 글자가 11 아래로 내려간다).

### 1.3 하단 6칸 (`RunSpawnerStatusCell`)

`SpawnerStatusPanel` 인스턴스: 앵커 (0,0)-(1,0), offsetMin (4, 21), offsetMax (−8, 83), 가로 배치 가운데 정렬, 간격 12, `_cellPrefab` = `RunSpawnerStatusCell`. 칸 6개: x = 17 + 128 x i (i = 0~5), y 637~699. 검산: 6x116 + 5x12 = 756 <= 782, 좌우 여백 13.

| 칸 안 위젯 (기존 이름) | 칸 로컬 x / y (116x62) | 글자 | 비고 |
|---|---|---|---|
| `DecoCellFrame`·테두리 | 0~116 / 0~62 | - | 테두리 종 색 현행 |
| `IconSlot` | 5~57 / 5~57 (52x52) | - | 시안의 큰 초상 자리 |
| `Icon`·`GlowOverlay`·`MaxLevelRing`·`SealLockIcon` | 6~56 / 6~56 (50x50) | - | 기존 몬스터 아이콘 |
| `CountText` (xN, 2 이상일 때) | 62~92 / 6~24 | 15 / 12 | ◆ 자리 |
| `txtSpawnTime` | 62~110 / 26~44 | 13 / 11 | 남은 초 `Ns`. 봉인 문구도 이 자리 |
| `ProgressBackground` | 62~110 / 48~54 (h 6) | - | ◆ 자리 |
| `BodyRow`(종 이름) | 비활성 | - | 아이콘으로 식별 |
| `ColorChip` | Variant 에서 `_colorChip` 참조 해제 + 비활성 | - | 코드가 바인드 때 켜므로 참조를 끊는다 |
| `LevelBadge` | 현행 유지(Run 은 Lv0 이라 안 보임) | - | - |
| 둥지 번호 배지(질문 4 승인 시) | 94~112 / 4~22 (18x18 원) | 12 / 11 굵게 | `CountText` 오른쪽 끝 92 와 간격 2, 타이머 y 26 과 간격 4, 아이콘 x 57 과 거리 37 = 겹침 0 |

배지 색·표시 규칙은 `run-start-formation-soul-slot.md` §3.8(선택 순서 색 `#f3c08b`·`#d4b2f3`·`#8fd0c8`, 글자 `#14101b`, 번호 = `RunNestLayout.DisplayNumber`)을 쓰되 **위치와 크기는 이 표**를 따른다. 구 위치(x3~23, y3~23)는 현행 188x102 가정이라 틀렸다. 실제 현행 칸은 132x74 이고 구 위치는 `IconSlot` 과 겹친다. 배지는 현재 **미구현·승인 대기**다(필드 없음, 커밋 e68cc3d6 은 문서만). 칸 읽기 순서 정렬(b1d9eb18)은 구현돼 있고 그대로 쓴다.

### 1.4 오른쪽 패널 (`RunCardPanel`, 486x720)

x 는 화면 좌표(패널 로컬 = 화면 x − 794).

| 위젯 | 시안 | 1280x720 (x / y) | 앵커 | 글자 |
|---|---|---|---|---|
| `Background` | 패널 틀 | 794~1280 / 0~720 | stretch | - |
| `SlotTitle` "영혼 슬롯" | 중심 (1362,38) | 927~1147 / 10~50 (중심 1037, 30) | 위 | 30 / 24 |
| 제목 장식 마름모 2개(신규 Image) | 좌우 | 907~921, 1153~1167 / 23~37 | 위 | - |
| `WalletFrame` | 1533~1645, 18~62 | 1174~1260 / 14~47 (86x33) | 오른쪽 위 | - |
| `WalletGem` | 보석 | 1184~1202 / 21~40 | 오른쪽 위 | - |
| `ShardText` (숫자만) | "2" | 1208~1250 / 17~44 | 오른쪽 위 | 20 / 16 |
| `CrystalDecoration` (`BattleSoulCrystal`, 비율 유지) | 1050~1655, 62~285 | 805~1269 / 52~213 (464x161) | 위 | - |
| `ReelText` | 중심 (1357,205) | 937~1137 / 131~179 (중심 1037, 155) | 위 | 36 / 24 |
| `ReelFrame` | 없음 | 비활성, `_reelFrame` 참조 해제(결정 틀을 등급색으로 물들이지 않음) | - | - |
| `SpinButton` (`CommonUIBtnGold`) | 1172~1540, 292~355 | 896~1178 / 224~272 (282x48) | 위 | 20 / 14, 한 줄 |
| 카드 영역 `ChoiceRows` | 1055~1653, 385~875 | 808~1266 / 288.5~676.5 | 세로 stretch: left 14, right 14, top 288.5, bottom 43.5 | - |
| 카드 3장 | 295~407 / 425~540 / 557~670 | y 296.5~409.5 / 425.8~538.8 / 555.2~668.2 (458x113) | 영역을 3등분(앵커 y 1/3씩), sizeDelta y −16 | - |
| 빈 카드 틀 3개(신규 정적 Image, alpha 0.35) | 없음 | 카드와 같은 사각형 | 같은 앵커, 카드보다 뒤 | - |
| `Subtitle`·`TargetText`·`SpinHint`·`ChoicePauseNotice`·`WaitText` | 없음 | 프리팹에서 삭제 | - | - |

검산: 영역 높이 720 − 288.5 − 43.5 = 388, 3등분 129.33, 카드 129.33 − 16 = 113.33.

### 1.5 카드 한 장 (`RunCardSlotView`, 458x113)

x 는 카드 왼쪽 기준, y 는 **카드 세로 중심 기준(위가 +)**. 좁은 높이(§4)에서도 겹치지 않도록 중심 앵커로 둔다.

| 위젯 | x | 중심 y / 높이 | 글자 | 규칙 |
|---|---|---|---|---|
| 카드 틀 (`BuildModalCardRow`) | 0~458 | stretch | - | 중립 금색, 등급색 틴트 없음(`_gradeFrame` 참조 해제) |
| `IconFrame` (`CardSelectArtFrame`, 금색 틴트) | 19~97 | 0 / 78 | - | - |
| `Icon` (카드 `_icon`) | 24~92 | 0 / 68 | - | 비율 유지. §6 |
| `Name` | 118~347 | +25 / 28 | 22 / 15 | 한 줄 말줄임 |
| `GradeChip` (신규 Image, `BattleHudUIBossPlate`) | 118~178 | −8 / 26 | - | `Grade` 글자 뒤 배경. 글자와 함께 켜고 끔(`_gradeChip`) |
| `Grade` (기존 글자) | 118~178 | −8 / 26 | 15 / 12 | 등급 영향 카드 + 패시브 선택에서만 |
| `Value` (효과 수치) | 186~347 | −8 / 26 | 16 / 12 | 칩이 있을 때만 |
| `Desc` (효과 설명) | 118~347 | −6 / 32 | 15 / 12, 최대 2줄 | 칩이 없을 때 |
| `SubLine` (신규 글자, 대상 보조 줄) | 118~347 | −31 / 16 | 12 / 11 | 칩이 있는 카드 중 3장(§3.1) |
| `Hint` (대상 없음 경고, `#ffb347`) | 118~347 | −31 / 16 | 12 / 11 | 대상 부족 카드에서만 |
| `TargetButton` "룰렛 대상" (`BattleHudUIBossPlate`) | 353~445 | +22 / 28 | 15 / 11 | 등급 영향 카드에서만. 회전 후 비활성(흐리게) |
| `AcquireButton` "획득" (`CommonUIBtnBlood`) | 353~445 | −23 / 32 | 17 / 13 | 항상 |
| `TargetMarker` (대상 강조) | stretch, 바깥 −4 | - | - | `BattleHudUISpawnerCellFrame` 보라 `#c590f0`. 안의 "지정 완료" 글자·`TargetBadge` 삭제 |
| `GradeEmblem` | - | 삭제 | - | §6 |

한 줄 글자 수 검산: 글자 열 폭 229. 12 크기에서 한글 1자 약 12 → 19자, 2줄 38자 >= 가장 긴 설명 37자("영웅 -50% 이동속도, 모든 몬스터 +30% 이동속도 (10초)"). 이름 22 크기 약 10자 >= 가장 긴 이름 9자("끈질긴 도깨비불"). `Value` 폭 161 >= "소환 주기 -29%" 10자 x 16 = 160.

## 2. 상태별 표시 규칙

| 상태 | 지갑 | 릴 글자 | 회전 버튼 | 카드 영역 |
|---|---|---|---|---|
| 대기(전투 중) | 보유 조각 | "대기 중" | 숨김 | 빈 틀 3개만 |
| 패시브 선택, 대상 없음 | 보유 | "룰렛 대기" | 비활성 "룰렛 대상을 고르세요" (1942) | 카드. 등급 카드는 중급 칩 + 룰렛 대상 |
| 패시브 선택, 3장 모두 등급 영향 없음 | 보유 | "룰렛 대기" | 비활성 "등급 영향 없음" (1931) | 설명 + 획득만 |
| 대상 지정 | 보유 | "룰렛 대기" | 활성 "돌리기 · 조각 1개" | 대상 카드 보라 강조(룰렛 대상 표시 유지) |
| 회전 중 | 차감 후 | 등급이 흐름(현행 연출) | 비활성(현재 라벨) | 룰렛 대상·획득 비활성 |
| 1차 결과 | 보유 | 결과 등급(등급색) | 활성 "한 번 더 · 조각 2개" | 대상 카드 칩·수치 갱신. 룰렛 대상 비활성 |
| 2차 결과 | 보유 | 결과 등급 | 비활성 "회전 완료" (1955) | 동일 |
| 조각 부족(다음 비용 > 보유) | 보유 | 현재 상태 값 | 비활성 "조각 N개 필요 · 보유 M" (1930) | 획득 가능 |
| 획득 직후 | 보유 | "대기 중" | 숨김 | 대기와 동일 |
| 액티브 선택 | 보유 | "카드 선택" | 숨김 | 칩·룰렛 대상 없음, 설명 + 획득 |
| 후보 3장 미만 | 상태별 | 상태별 | 상태별 | 남는 자리는 빈 틀 |
| 후보 0장 | - | "대기 중" | 숨김 | 선택 자체를 건너뜀(현행) |
| 전투 종료 | 패널 닫힘(현행) | - | - | - |

회전 버튼 라벨 우선순위(위가 먼저): ⓪ 제시된 카드 중 `IsTargetable` 이 하나도 없음 → "등급 영향 없음" ① 남은 회전 0 → "회전 완료" ② 회전 중이 아니고 보유 < 다음 비용 → "조각 N개 필요 · 보유 M" ③ 대상 없음 → "룰렛 대상을 고르세요" ④ 1회 이상 돌림 → "한 번 더 · 조각 N개" ⑤ "돌리기 · 조각 N개". 활성 조건은 현행 `SpinInteractable` 그대로. 폭 검산: "조각 2개 필요 · 보유 1" 13자 x 20 = 260 <= 282.

대기 상태에서 다음 선택 시점은 HP 바 눈금(패시브)과 상단 카운트다운(액티브)이 알려 준다.

## 3. 카드 28장 전수 (시안 문법)

풀 소속은 `CardPool_Passive.asset`(16장)·`CardPool_Active.asset`(12장)의 GUID 로 확인했다.

### 3.1 패시브 16장

| 카드 ID | 이름 | 칩·룰렛 대상 | 효과 줄(중급) | 보조 줄 |
|---|---|---|---|---|
| WispHpBoost | 끈질긴 도깨비불 | 있음 | HP +50% | - |
| WraithDamageBoost | 망령의 압박 | 있음 | HP +50% | - |
| ReaperAtkSpeed | 신속한 사신 | 있음 | 쿨다운 -30% | - |
| HexRangeBoost | 저주의 시야 | 있음 | 사거리 +40% | - |
| PlagueSlowBoost | 역병의 손길 | 있음 | 독 피해 +40% | - |
| PhantomMoveSpeedBoost | 환령의 발걸음 | 있음 | 이동속도 +50% | - |
| ReplaceWispsToWraith | 공포의 군세 | 있음 | 공격력 +30% | 도깨비불·망령 · 영구 (1986) |
| ReplaceReapersToHex | 처형 명령 | 있음 | 공격력 +30% | 사신·저주술사 · 영구 (1987) |
| SpawnerHaste | 던전의 박동 | 있음 | 소환 주기 -20% | - |
| LingeringCurse | 끈질긴 저주 | 있음 | 지속시간 +25% | 영웅에게 건 시한 디버프 (1990) |
| SpawnWisps | 도깨비불 떼 | 없음 | 도깨비불 스포너 출력 +1 | - |
| SpawnWraith | 더 많은 망령 | 없음 | 망령 스포너 출력 +1 | - |
| SpawnReapers | 사신 떼거리 | 없음 | 사신 스포너 출력 +1 | - |
| SpawnPlagues | 역병 증식 | 없음 | 역병귀 스포너 출력 +1 | - |
| SpawnPhantoms | 환령 떼 | 없음 | 환령 스포너 출력 +1 | - |
| HeroAttackDown | 약화의 저주 | 없음 | 영웅 공격력 영구 -25% | - |

### 3.2 액티브 12장 (칩·룰렛 대상 없음, 효과 줄 = 기존 `Card.Description`)

| 카드 ID | 이름 | 효과 줄 | 대상 부족 경고 가능 |
|---|---|---|---|
| Fear | 공포 | 영웅 3초간 도망 | - |
| Bleed | 출혈 | HP 지속 감소 (10초) | - |
| Weaken | 무력화 | 영웅 데미지 -50% (10초) | - |
| Slow | 던전의 점성 | 영웅 -50% 이동속도, 모든 몬스터 +30% 이동속도 (10초) | - |
| Frenzy | 광폭화 | 모든 몬스터 공속 +50% (10초) | - |
| Multiply | 빠른 번식 | 환령 스포너 주기 -40% (영구) | - (환령 미출전이면 후보에서 빠짐) |
| BloodThirst | 피의 갈증 | 처치 시 주변 몬스터 회복 (30초) | - |
| IronWill | 강철 의지 | 모든 몬스터 받는 데미지 -30% (15초) | - |
| TimeStop | 시간 정지 | 영웅 5초 멈춤 | - |
| Berserk | 수호자의 분노 | 도깨비불·망령 받는 데미지 -50% (15초) | 둘 중 한 종만 출전 → "대상 없음: {빠진 종}" |
| WallOfWisps | 단단한 살갗 | 도깨비불·망령 받는 데미지 -25% (영구) | 한 종 또는 두 종 미출전 → "대상 없음: {빠진 종}" |
| MarkOfDeath | 죽음의 표식 | 다음 5초간 영웅이 받는 데미지 +50% | - |

- `Multiply` 는 액티브 풀이라 `Card_GradeScale` 행과 보조 문구 1988 은 화면에 닿지 않는다(데이터는 그대로 둔다).
- 보조 줄(§3.1 표)은 이름만으로 대상을 알 수 없는 3장(1986·1987·1990)에만 쓴다. `RunStrings.ScaledCardContext` 는 이 3장만 반환하게 줄인다.
- Run 에서 둥지 6곳이 항상 차 있으므로 대상 부족 경고는 `Berserk`·`WallOfWisps` 에서만 난다. Run 전용 짧은 문구 "대상 없음: {0}"(1992, 14자 이내)을 쓴다. 챕터 문구 1852~1855 는 그대로다.
- 시안의 "환령 떼 · 중급 · 룰렛 대상" 은 재현하지 않는다. `SpawnX` 는 규칙상 룰렛 대상이 아니라 칩과 버튼을 함께 숨긴다(질문 7).

## 4. 해상도·비율

CanvasScaler 1280x720, match 0.5, `LetterboxFramer` 16:9~7:3.

| 화면 | 캔버스 | 동작 |
|---|---|---|
| 1920x1080, 1280x720 (16:9) | 1280x720 | §1 좌표 그대로(1.5배 / 1배) |
| 16:10, 4:3 등 더 좁음 | 1280x720 | 위아래 검은 띠(레터박스), 내부 배치 동일 |
| 20:9 (2400x1080) | 1431x644 (배율 √(1.875 x 1.5) = 1.677) | HUD 폭 1431−486 = 945 로 상단 바·받침 늘어남, 칸 가운데. 카드 높이 (644−288.5−43.5)/3−16 = 88 |
| 21:9 (7:3) | 약 1466x628.5 | HUD 폭 980. 카드 높이 (628.5−288.5−43.5)/3−16 = 82.8 |
| 7:3 초과 | 21:9 와 같음 | 좌우 띠(현행) |

카드 높이 82.8 검산(중심 ±41.4): 이름 +11~+39, 칩 줄 −21~+5, 설명 −22~+10, 보조·경고 −39~−23, 룰렛 대상 +8~+36, 획득 −39~−7, 아이콘 틀 ±39. 모두 안쪽. 이름 하단(+11)과 설명 상단(+10) 겹침 없음.

## 5. 전장 위쪽 검은 띠

### 5.1 원인 (코드·씬 확인)

- `BattleCamera.ComputeInsetView` 가 원래 가로 시야를 왼쪽 영역에 넣으려고 직교 크기를 7 / (1 − 486/1280) = 11.285 로 키운다. 보이는 세로 = **22.57u**.
- `Battle_Backdrop.png` 는 2128x941, PPU 64 = **33.25u x 14.70u**. (씬 `SpriteRenderer.m_Size` 25.58x14.67 은 Simple 모드라 쓰이지 않는 옛 값.)
- 차이 7.87u 가 위·아래 약 126px 씩 카메라 배경색으로 보인다. 상단 바(51)·받침(95)을 빼고 위 약 75px, 아래 약 31px 이 노출된다. HUD 높이 문제가 아니라 **세로 배경 부족**이다.

### 5.2 카메라 코드만으로 안 되는 이유

둥지 6곳은 배경 도트 x 64.88~1163.12 에 있고 제단 폭(±22)·흔들림(14.4)을 더하면 약 24.4u 가 보여야 한다. 왼쪽 영역(794x720)에서 가로 24.4u 면 세로는 22u 이상이다. 띠가 없으려면 세로 <= 14.7u, 즉 가로 <= 16.2u 여야 해서 바깥 둥지 4곳이 잘린다. 카메라를 위아래로 옮기면 띠가 위에서 아래로 옮겨 갈 뿐이다.

### 5.3 해결 (권장 A, 질문 1)

| 안 | 내용 | 평가 |
|---|---|---|
| **A (권장)** | Run 전용 배경 `Battle_Backdrop_Run` 1장: 기존 그림을 위·아래로 이어 그린 확장판 | 띠 완전 제거, 기하·챕터 화면 불변, 아트 1장 |
| B | 아트 없이 띠 유지 | 안내한 "띠 제거" 미충족 |
| C | Run 에서 둥지를 안으로 모으고 확대 | 둥지 배치 잠금·방금 넣은 등간격 배치·첫 스폰 시간 변경. 비권장 |

기존 `Battle_Backdrop.png` 를 큰 그림으로 덮어쓰지 않는 이유: 챕터 전투도 오른쪽 열 인셋으로 세로 16.26u 가 보여 가장자리 모습이 바뀐다. 챕터 2~5 배경은 Run(1-1 고정)이 쓰지 않으므로 만들지 않는다.

A 구현:
- 코드: `EBackdrop.Battle_Backdrop_Run` 추가, `BattleController.ApplyChapterBackdrop` 에서 Run 이면 키를 이 값으로 바꾼다. 로드 실패 시 현행 오류 로그 + 기본 배경(띠 보임, 전투 계속).
- `BattleCamera`·`ComputeInsetView`·패널 폭 486 은 **변경 없음**. 씬 오브젝트 추가·이동 없음.
- 16:9 화면 위치 검산(31.9px/u, 0.6646px/도트): 둥지 x 32~762(제단 포함 17~777 <= 794), y 230~509, 영웅 (397, 369). 보이는 전장 y 51~625 안.
- 21:9: 보이는 세로 14 / (1 − 486/1466) = 20.95u <= 23.30u, 왼쪽 영역 가로 약 32.7u <= 33.25u. 띠 없음.

- 흔들림 여유: 16:9 에서 위·아래 남는 배경이 (23.30 − 22.57) / 2 = 0.37u 로, `BattleSceneLayoutTests` 가 쓰는 흔들림 허용치 14.4도트(0.3u)보다 크다. RB10 의 근거다.
- 알려진 한계: Run 에 스테이지 연속 진행(`run-start-formation-soul-slot.md` §5.6)이 붙어 챕터 2~5 배경을 쓰면 띠가 다시 보인다. 그 작업에서 챕터별 확장본을 추가한다.

`scene-backgrounds.md` 의 잠금 기하(타원·림·리벳·화로 받침·둥지 링)는 원본 픽셀을 그대로 두므로 깨지지 않는다.

## 6. 카드 아이콘이 보라색 점인 원인

- **프리팹 버그**다. `RunCardSlotView.prefab` 의 `_icon` 이 `{fileID: 0}` 으로 비어 있고 `Icon` 오브젝트가 비활성(`m_IsActive: 0`)이다.
- 보이는 점은 `IconFrame` 안의 장식 `GradeEmblem`(30x30, `SynergyModalGem`, 보라 틴트)이다.
- 카드 SO 28장은 모두 `_icon` 이 `Art/Sprites/CardIcons/*.png`(256x256, Point 필터)를 가리킨다. 에셋 문제 아님.
- `_cardImage` 는 `CardData.cs` 에도 SO 에도 **없다**(`project.md` `card_data_folder` 설명이 낡음). 큰 그림 칸에는 `_icon` 을 쓴다.
- 수정: `Icon` 활성화 + `_icon` 배선, `GradeEmblem` 삭제. 임포트 설정은 바꾸지 않는다.

## 7. 데이터 · 문구

**신규 JSON 스키마·필드 없음.** 카드별 짧은 문구를 새로 만들지 않고 기존 `Description`(1660~1687)·수치 문구(1947~1954, 1991)·보조 문구(1986·1987·1990)로 충분하다(§1.5 검산).

| Strings_Ko id | 현재 | 변경 | 이유 |
|---|---|---|---|
| 1940 | 영혼 조각 {0} | {0} | 지갑은 보석 + 숫자 |
| 1944 | 런 · {0} | {0} | 상단 바는 영웅 이름만 |
| 1992 (신규) | - | 대상 없음: {0} | Run 대상 부족 경고 |

`BossHpBarView.SetTitle` 의 "침입자" 접두어는 직렬화 필드 `_titleFormat`(기본값 = 현행 `<color=#FF6B5A>침입자</color> {0}`, `RunBattleHud` 에서 `{0}`)로 뺀다.

## 8. CLAUDE.md §8 범위 판정

- "런 시작" 항목은 Run 의 PC 가로 HUD 와 `RunCardPanel` 신규 UI 까지는 허용한다. **HUD·스포너 칸 Prefab Variant, 신규 UI 스프라이트, Run 전용 배경은 적혀 있지 않다.**
- "공통 UI 아트" 는 프리팹 구조 변경 금지, "씬 배경 HD" 는 기존 배경 교체만 적혀 있다.
- 판정: **개정 문구 필요.** 아래를 "런 시작 종족 편성·영혼 슬롯 허용" 항목의 마지막 "세부는" 문장 앞에 넣는다(메인이 승인 후 반영).

> **Run 전투 화면 재구성(2026-11-26 개정, 사용자 승인 후):** ⑤ Run 전용 `RunBattleHud`·`RunSpawnerStatusCell`(기존 프리팹의 Prefab Variant, `EUI`·Addressable)와 `RunCardPanel`·`RunCardSlotView` 배치·위젯 변경, 전투 하단 칸 둥지 번호 배지(승인 시) ⑥ Run 전용 전장 배경 `Battle_Backdrop_Run` 1장(`Battle_Backdrop` 세로 확장, 원본 영역 픽셀 불변, `EBackdrop`·Addressable·`Backdrop2D_SheetSpec` 추가, 씬 오브젝트·레이어 추가 없음) ⑦ Run 전투 화면 전용 UI 스프라이트 `RunBattleUI*`. 위 항목에 한해 "공통 UI 아트" 의 프리팹 구조 변경 금지와 "씬 배경 HD" 의 교체 한정을 적용하지 않는다. `BattleHud.prefab`·`SpawnerStatusCell.prefab`·챕터/데일리/탑 화면은 불변이며 몬스터·영웅 아트, 카드 일러스트, 폰트, 콘텐츠 아이콘 교체 금지는 유지한다. 세부는 `docs/design/run-battle-ui-mockup.md`.

## 9. 현재와의 차이표

담당: **P** gameplay-programmer(코드) · **U** ui-layout-engineer(프리팹) · **A** 아트.

| 대상 | 처리 | 담당 |
|---|---|---|
| `RunBattleHud.prefab` (`BattleHud` Variant) | 신규. §1.2 이동·비활성, 모래시계·칼 아이콘 추가, 받침 위치 | U |
| `RunSpawnerStatusCell.prefab` (`SpawnerStatusCell` Variant) | 신규. §1.3 | U |
| `BattleHud.prefab`·`SpawnerStatusCell.prefab`·`SpawnerStatusPanel.prefab` | 변경 없음. ui-layout-engineer 는 이 3개를 열어 저장하지 않는다(Variant 파일만 작성) | - |
| `BattleController` HUD 열기 | Run 이면 `EUI.RunBattleHud`, 아니면 `EUI.BattleHud` (한 줄) | P |
| 배지(승인 시) | `SpawnerStatusCell` 에 선택 필드 `_nestBadge`·`_nestBadgeText`(미배선이면 무시), `SpawnerStatusPanel.ApplyDisplayOrder` 가 번호·색 전달. 기존 프리팹은 미배선이라 불변 | P, U(Variant 에 추가) |
| `RunCardPanel.prefab` | 안내 글 5개 삭제, 지갑·결정·릴·버튼·카드 영역 이동, 마름모·빈 틀 추가, `ReelFrame` 비활성 | U |
| `RunCardSlotView.prefab` | §1.5. `Icon` 배선, `SubLine` 추가, `GradeEmblem`·`TargetBadge`·마커 글자 삭제, `_gradeFrame` 해제 | U |
| `RunCardSlotView.cs` | `SubLine` 필드 추가, 빈 문자열 글자 위젯 숨김, `Grade` 칩 배경 on/off(`_gradeChip`) | P |
| `RunCardPanel.cs` | 대기 안내(`_waitText`·`_subtitleText`·`_choicePauseNotice`·`_targetText`·`_spinHintText`) 경로 삭제. 대기 중 갱신은 조각 숫자만 | P |
| `RunCardPanelViewModel` | `GradeText` = 슬롯 켜짐 AND 등급 영향. `ShowTargetButton` = 같은 조건(대상 카드도 표시). `DescriptionText` = 수치가 있으면 빈 문자열, 없으면 `card.Description`. 신규 `SubLineText` = 수치가 있는 3장의 보조 문구. `TargetHintText` = 대상 부족 경고(카드별 "등급 영향 없음" 1931 은 카드에서 빼고 회전 버튼 ⓪ 에만 사용). `SpinButtonText` 우선순위 §2(⓪ 은 `_choices` 에 `IsTargetable` 카드가 없을 때 1931, `SpinInteractable` 은 현행대로 false). `TargetText`·`SpinHintText` 삭제 | P |
| `RunIdleTexts`·`BuildRunIdleInfo` | 대기 문구 조립 삭제, `IdleProvider` 는 조각 수만 공급(질문 5 에서 유지 선택 시 변경 안 함) | P |
| `BattleController` 대상 경고 | Run 이면 1992 "대상 없음: {0}" | P |
| `BossHpBarView` | `_titleFormat` | P |
| 배경 | §5.3 | A(그림), P(키 교체), U(SheetSpec·Addressable 설치는 메인) |
| `CommonEnum` | `EUI.RunBattleHud`, `EBackdrop.Battle_Backdrop_Run` append | P |
| `Strings_Ko.json` | §7 | P |

## 10. 아트

### 10.1 재사용 (신규 불필요)

| 시안 요소 | 기존 스프라이트 |
|---|---|
| 결정 틀(릴) | `BattleSoulCrystal` |
| 패널 틀 | `BattleHudUI/BattleHudUISidePanel` |
| 카드 틀 / 대상 강조 | `BuildSynergyUI/BuildModalCardRow` / `BattleHudUI/BattleHudUISpawnerCellFrame` 보라 틴트 |
| 카드 그림 틀 | `CardSelectUI/CardSelectArtFrame` 금색 틴트 |
| 지갑·등급 칩·룰렛 대상 | `BattleHudUI/BattleHudUIBossPlate` |
| 지갑 보석·제목 마름모 | `BuildSynergyUI/SynergyModalGem`(마름모는 금색 틴트) |
| 회전 / 획득 버튼 | `CommonUI/CommonUIBtnGold` / `CommonUIBtnBlood`(비활성은 버튼 색 전환) |
| 칼 아이콘 | `UiDot/DiffIcon_Swords` |
| 상단 바·받침·칸·타이머 상자·뒤로·HP 바 | `RunBattleHud` 가 상속하는 현행 스프라이트 |

### 10.2 신규

모두 `.art-incoming/run-battle-ui/` 후보(Codex 생성 + 키잉) → 사용자 확인 → 설치.

| 구분 | 이름 | 화면 크기 | 파일(px) / PPU | 9-slice(px) | 안전 영역 |
|---|---|---|---|---|---|
| **필수** | `Battle_Backdrop_Run` | 월드 33.25u x 23.30u | 2128x1491 / 64 (월드 배경이라 x3 규칙 대상 아님) | 없음 | 원본 941행을 y 275~1215(위에서)에 픽셀 그대로. 16:9 에서 새로 보이는 곳(새 파일 기준 행·열): 위 행 126~274, 아래 행 1216~1277, 가로 열 267~1860. 21:9 는 전체 폭. 위는 코니스 위 벽·기둥·깃발, 아래는 어두워지는 돌바닥 |
| **권장** | `RunBattleUIHourglass` | 20x22 | 60x66 / 300 | 없음 | 사방 3px 여백, 마젠타 키잉 |
| 선택 | `RunBattleUIPanelFrame` | 9-slice | 480x480 / 300 | 90 | 바깥 30(화면 px) 안에 장식, 가운데 단색 |
| 선택 | `RunBattleUICardFrame` | 458x113 | 480x330 / 300 | 60 | 바깥 20 안에 장식 |
| 선택 | `RunBattleUICardFrameSelected` | 458x113 | 480x330 / 300 | 60 | 위와 같은 윤곽 + 보라 발광 |
| 선택 | `RunBattleUIBarFrame` (상단 바·받침 공용) | 782x47, 782x91 | 480x150 / 300 | 48 | 바깥 16 안에 장식 |
| 선택 | `RunBattleUIChipFrame` (지갑·타이머·칩·룰렛 대상) | 60x26~105x33 | 192x78 / 300 | 24 | 바깥 8 안에 장식 |

권장 구성 = **필수 1 + 권장 1 = 2장**. 선택 5장은 캡처를 본 뒤 결정(질문 8). 모래시계를 설치하기 전에는 타이머 상자에 숫자만 둔다.

## 11. 결정 필요 (사용자 선택)

1. 검은 띠: A 확장 배경 1장(권장) / B 띠 유지 / C 둥지 모으기(§5.3).
2. §8 개정 문구 승인(§8).
3. 하단 칸 오른쪽(◆ 자리): xN·남은 초·게이지(권장, 소환 카드 결과를 보여 줄 유일한 곳) / 비움.
4. 칸 둥지 번호 배지: 오른쪽 위에 넣기(권장) / 넣지 않기.
5. 대기 안내 글: 삭제하고 빈 틀(권장) / 다음 선택·직전 획득 글 유지.
6. `3 / 3` 자리: 액티브 카운트다운(권장, 대기 글을 지우면 액티브 시점을 알 유일한 표시) / 제거.
7. 소환·약화 카드(룰렛 불가): 칩·룰렛 대상 숨김(권장) / 시안처럼 흐린 칩 표시.
8. 틀 아트: 기존 틀로 먼저 적용 후 캡처 비교(권장) / 시안풍 틀 5장 바로 제작.

권장안에서 함께 사라지는 표시: HP 숫자, "침입자", 재회전 경고 문구, "전투 일시정지", 종 이름(하단 칸).

## 12. 엣지 케이스

| 상황 | 동작 |
|---|---|
| 후보 1~2장 | 남는 자리 빈 틀 |
| 회전 중 전투 종료 | 패널 닫힘, 릴 코루틴 정지(현행) |
| 연타 | 서비스 상태 가드(현행) |
| 배경 로드 실패 | 기본 배경 + 오류 로그, 전투 계속 |
| `_icon` 없는 카드 | `Icon` 숨김, 틀만 |
| Run 을 끝내고 챕터 전투 | HUD·칸·배경이 모드별 키라 잔상 없음. 칸 풀은 프리팹별 분리 |
| 화면 크기 변경 | `UpdateDock` 이 패널·인셋 재계산(현행), 카드 3등분 유지 |
| 봉인 칸(후속 스테이지) | `txtSpawnTime` 자리 "탭하여 확인"(11까지 축소), 자물쇠 아이콘 중앙 |

## 13. 검증 게이트

| ID | 항목 | 통과 기준 |
|---|---|---|
| RB1 | 비 Run 불변 | `BattleHud.prefab`·`SpawnerStatusCell.prefab`·`SpawnerStatusPanel.prefab` 은 의미 변경 0(재직렬화로 생기는 신규 필드 `_titleFormat`·`_nestBadge`·`_nestBadgeText` 의 기본값만 허용), `Battle_Backdrop.png` diff 0, 챕터 화면 레이아웃 테스트·캡처 불변, 챕터·데일리·탑이 `EUI.BattleHud` 를 연다 |
| RB2 | 인셋 축소 없음 | `RunBattleHud` 루트 직계 자식에 중앙 x 앵커 0개, 인셋 적용 후 모든 `localScale` == 1 |
| RB3 | 상단 바 | 1280x720 에서 §1.2 사각형 오차 2px 이내, 서로 겹침 0 |
| RB4 | 하단 칸 | 6칸 x = 17+128i, y 637~699, 읽기 순서 정렬 유지 |
| RB5 | 패널·카드 | §1.4·§1.5 좌표 오차 2px 이내. 1280x720, 1466x628.5 캔버스에서 카드 내부 겹침 0 |
| RB6 | 글자 | Run 화면 모든 글자 자동 축소 하한 >= 11, 카드 28장 이름·효과 줄 말줄임 0 (`TMP isTextOverflowing` false) |
| RB7 | 카드 전수 | §3 표대로 칩·룰렛 대상·효과·보조 줄이 나온다(ViewModel EditMode 28장) |
| RB8 | 상태 | §2 의 각 상태에서 회전 버튼 라벨·활성이 표와 일치. 3장 모두 등급 영향 없는 패시브 제시에서 비활성 "등급 영향 없음" |
| RB9 | 아이콘 | 28장 모두 `Icon` 에 해당 `_icon` 표시, `GradeEmblem` 없음 |
| RB10 | 검은 띠 | 16:9·20:9·21:9 캡처에서 왼쪽 영역에 카메라 배경색 띠 0 (질문 1 = A) |
| RB11 | 배경 기하 | 확장본의 원본 영역 픽셀 diff 0, 둥지 6곳·영웅이 x 0~794 · y 51~625 안 |
| RB12 | 비율 | 1920x1080 = 1280x720 의 1.5배와 같은 배치, 16:10 은 레터박스 |
| RB13 | 시각 | ui-visual-reviewer 가 시안과 비교: 틀 밖 삐져나옴·옛 장식 잔재 0 |
| RB14 | 스위프 | PlayDriver 스위프에서 Run 전투의 룰렛 대상·획득 버튼 FAIL 0 |

## 14. 영향받는 기존 테스트

| 테스트 | 영향 |
|---|---|
| `RunPcLayoutTests` | 패널 폭·인셋·카메라·HUD fitter 테스트는 통과 유지. `대기_안내는...` 1건 삭제(질문 5 = 삭제) |
| `Run/RunCardPanelViewModelTests` | 수정: 초기 표시(버튼 라벨·칩), 카드별 표시, 11장 수치(`DescriptionText` 대신 `SubLineText` 3장), `TargetText`·`SpinHintText` 단정 제거, 조각 부족·액티브 |
| `UI/ResolutionAdaptationTests` | 인벤토리에 `RunBattleHud`·`RunSpawnerStatusCell` 추가, 개수 51 → 53 |
| `Run/RunDatabaseTests` | Addressable 확인 목록에 `EUI.RunBattleHud` 추가 |
| `Stage/Backdrop2DImportTests`·`Chapter/Chapter3ArtIntegrityTests` | SheetSpec 에 `Battle_Backdrop_Run.png`(2128x1491, ppu 64) 추가 후 통과 확인 |
| `Battle/BattleSceneLayoutTests`·`UI/BattleHudPrefabLayoutTests`·`UI/SealedNestLockTests`·`UI/BattleHudVisualPolishTests` | 대상 파일 불변, 회귀 확인만 |
| 신규 | RB1·RB2·RB4·RB7 EditMode |

## 15. Self-Review

- Placeholder·애매 표현 0. 열린 선택은 §11 한 곳.
- 식별자 통일: `RunBattleHud`·`RunSpawnerStatusCell`·`Battle_Backdrop_Run`·`SubLineText`/`SubLine`·`_titleFormat`.
- 좌표 검산 §1.3~§1.5·§4·§5. 좌표는 시안 환산값을 정수로 다듬은 설계값이며 프리팹 실측 확정은 RB3~RB5.
- 코드·프리팹·CLAUDE.md 수정 없음. 신규 데이터 스키마 없음.

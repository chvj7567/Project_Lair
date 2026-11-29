# 런 카드 선택창: 카드 아이콘 27장 + 줄 안 룰렛 칸 (구현용 기획서)

2026-11-29 · game-designer · 사용자용: `run-card-icons.html` · 승인 시안: `.mockups/run-2b-cards.html` · 기반 문서: `run-roguelike-build.md` §6.6

> **상태: 승인됨(전부 A, 2026-11-29)**. §11 의 6개 질문을 사용자가 모두 추천안으로 승인했다. CLAUDE.md §8 은 §10.1 대로 반영·커밋됐고(1f0d0751), `run-roguelike-build.md` 는 §10.2 대로 보정했다.

## 0. 헤더

- **목표**: 런 카드 선택창에서 카드마다 다른 아이콘이 보이고, 룰렛 걸기를 카드 줄 안에서 하게 만든다.
- **검증 가설**: 카드를 글을 읽기 전에 그림과 몬스터 얼굴로 구별하고, 룰렛 칸을 "카드 획득"과 다른 조작으로 알아본다. 확인 방법은 §9 의 IC7(오획득 0)과 IC9(시각 확인)이다.
- **현재 단계 범위 적합성**: 범위 안. CLAUDE.md §8 "런 로그라이크 시험판 허용" 의 2026-11-29 개정(§10.1, 커밋 1f0d0751)이 런 카드 아이콘 27장을 허용한다. 그 밖의 신규 아트는 계속 금지다.
- **핵심 메커니즘**: 게임이 종족 바탕색 + 분류색 테두리 + 아이콘 그림 + 몬스터 얼굴을 겹쳐 80x80 아이콘을 그린다(조합은 두 색 대각 분할, 얼굴 2개). 카드 줄 안 108x92 칸에서 "룰렛 걸기 → 룰렛 걸림"을 하며, 이 칸을 눌러도 카드는 획득되지 않는다.

### 0.1 확정(사용자)과 범위

| 항목 | 값 |
|---|---|
| 아이콘 | GPT 후보 27장 승인, 런 카드 선택창까지 적용 |
| 시안 조합 | 안1-합성 · 80px · 룰렛 배치 A(줄 안 룰렛 칸) · 문구 "룰렛 걸기 → 룰렛 걸림" |
| 룰렛 칸 | 눌러도 획득 없음. 줄이 밀리고 커질 때 함께 움직이며 다른 요소와 겹치지 않음 |
| 범위 밖 | 런 상점·런 시작 화면, 2B(6종·영입·종류 보너스) 구현, 챕터·탑·데일리 카드 선택창, 틀·버튼의 새 GPT 아트, 결과창, 룰렛 규칙·확률·비용 |

상점 강화 카드 칸에 같은 아이콘을 넣는 것은 이번 범위 밖이며 나중 일이다.

## 1. 현재 구현 요약(확인한 사실)

| 곳 | 사실 |
|---|---|
| `Scripts/Run/RunCardPopupViewModel.cs` | `IconRace` 또는 `IconSymbol` 하나를 준다. `ShowTargetButton` 은 강화 줄만 참. 문구는 `TargetButtonText` |
| `Scripts/UI/RunCardSelectionPopup.cs` | `_raceIcons[6]`·`_symbolIcons[3]` 으로 아이콘 1개를 `CardView.BindRun` 에 넘긴다. `_targetButtons/_targetLabels/_targetMarkers` 3칸 |
| `Scripts/UI/CardView.cs` `BindRun` | `icon` 이 null 이면 `AxisIcon` 루트와 `_axisTintImages` 를 끈다 |
| `RunCardSelectionPopup.prefab` | `CardSelectionPopup` 의 Variant. `TargetButton_0..2` 는 Variant 가 추가한 오브젝트이며 팝업 루트의 x 524(중심 기준)에 있다. `TargetMarker`(줄 금색 틀, `CardSelectFrame`)는 각 `CardView_N` 의 자식 |
| `CardView_N` | 880x112. `PickButton` 은 줄 전체 stretch 이고 `Button`·`CHButton`·`CardPointerRelay` 를 가진다. 그 자식은 `DecoPickGlow`(x 634~866)·`PickVisual`(x 650~850, y 28~84)·`DecoHoverGuard`. 줄의 마지막 자식은 `DecoDimOverlay`(raycast 꺼짐) |
| `Scenes/Battle.unity` | 입력 모듈 `m_SendPointerHoverToParent: 1` → 자식 위에 포인터가 있어도 부모 `PickButton` 의 hover 가 끊기지 않는다 |
| `RunCard.json` | 18장(강화 6·변신 6·조합 3·채움 3). 출전 종족 데이터 `Race_Run.json` 은 Lemur·Nox·Hexia 3행 |

## 2. 아이콘 27장 대응표

후보: `.art-incoming/rc-set/out/<후보 id>.png`. 설치 이름 = `ERunCardIcon` 값명 = `RunCardIcon` + cardId 에서 `_` 제거. 아래 "연결"은 지금 `RunCard.json` 에 카드가 있어 `RunCard_Icon` 행을 넣는 것, "설치만"은 PNG·Enum·팝업 배열만 넣고 행은 2B 에서 카드와 함께 넣는 것이다.

| # | 후보 id | 설치 파일명 = Enum 값 | cardId | 카드 이름 | 바탕 종족 | 상태 |
|---:|---|---|---|---|---|---|
| 0 | hp | `RunCardIconBoostHp` | `Boost_Hp` | {몬스터} 단련 | 카드의 대상 | 연결 |
| 1 | pow | `RunCardIconBoostPower` | `Boost_Power` | {몬스터} 날 갈기 | 카드의 대상 | 연결 |
| 2 | per | `RunCardIconBoostPeriod` | `Boost_Period` | {몬스터} 재촉 | 카드의 대상 | 연결 |
| 3 | cluster | `RunCardIconBoostWispCluster` | `Boost_WispCluster` | 뭉친 불씨 | Ignis | 설치만 |
| 4 | shell | `RunCardIconBoostWraithShell` | `Boost_WraithShell` | 단단한 넋 | Lemur | 연결 |
| 5 | swing | `RunCardIconBoostReaperSwing` | `Boost_ReaperSwing` | 빠른 낫 | Nox | 연결 |
| 6 | reach | `RunCardIconBoostHexReach` | `Boost_HexReach` | 긴 저주 | Hexia | 연결 |
| 7 | venom | `RunCardIconBoostPlagueVenom` | `Boost_PlagueVenom` | 짙은 독 | Miar | 설치만 |
| 8 | pstep | `RunCardIconBoostPhantomStep` | `Boost_PhantomStep` | 그림자 걸음 | Phantas | 설치만 |
| 9 | shot | `RunCardIconEvolveWispShot` | `Evolve_WispShot` | 불화살 | Ignis | 설치만 |
| 10 | blaze | `RunCardIconEvolveWispBlaze` | `Evolve_WispBlaze` | 활활 타는 불 | Ignis | 설치만 |
| 11 | split | `RunCardIconEvolveWraithSplit` | `Evolve_WraithSplit` | 쪼갠 넋 | Lemur | 연결 |
| 12 | giant | `RunCardIconEvolveWraithGiant` | `Evolve_WraithGiant` | 거대 원혼 | Lemur | 연결 |
| 13 | thr | `RunCardIconEvolveReaperThrow` | `Evolve_ReaperThrow` | 낫 던지기 | Nox | 연결 |
| 14 | frenzy | `RunCardIconEvolveReaperFrenzy` | `Evolve_ReaperFrenzy` | 광란의 낫 | Nox | 연결 |
| 15 | snipe | `RunCardIconEvolveHexSnipe` | `Evolve_HexSnipe` | 먼 저주 | Hexia | 연결 |
| 16 | brawl | `RunCardIconEvolveHexBrawler` | `Evolve_HexBrawler` | 두른 저주 | Hexia | 연결 |
| 17 | spit | `RunCardIconEvolvePlagueSpit` | `Evolve_PlagueSpit` | 독 뱉기 | Miar | 설치만 |
| 18 | bloat | `RunCardIconEvolvePlagueBloat` | `Evolve_PlagueBloat` | 부푼 역병 | Miar | 설치만 |
| 19 | legion | `RunCardIconEvolvePhantomLegion` | `Evolve_PhantomLegion` | 백귀 행렬 | Phantas | 설치만 |
| 20 | stalk | `RunCardIconEvolvePhantomStalker` | `Evolve_PhantomStalker` | 그림자 자객 | Phantas | 설치만 |
| 21 | wall | `RunCardIconComboWallCurse` | `Combo_WallCurse` | 방벽 뒤의 저주 | Lemur + Hexia | 연결 |
| 22 | march | `RunCardIconComboDeathMarch` | `Combo_DeathMarch` | 저승 행차 | Lemur + Nox | 연결 |
| 23 | cursed | `RunCardIconComboCursedBlade` | `Combo_CursedBlade` | 저주받은 낫 | Nox + Hexia | 연결 |
| 24 | rotten | `RunCardIconComboRottenLight` | `Combo_RottenLight` | 썩은 불씨 | Ignis + Miar | 설치만 |
| 25 | fox | `RunCardIconComboFoxFire` | `Combo_FoxFire` | 도깨비 장난 | Ignis + Phantas | 설치만 |
| 26 | epi | `RunCardIconComboEpidemic` | `Combo_Epidemic` | 역병 떼 | Miar + Phantas | 설치만 |

검산: 27 = 공통 강화 3 + 고유 강화 6 + 변신 12 + 조합 6. 연결 15 = 3 + 3 + 6 + 3. 설치만 12 = 고유 강화 3(cluster·venom·pstep) + 변신 6(shot·blaze·spit·bloat·legion·stalk) + 조합 3(rotten·fox·epi). 지금 18장 = 연결 15 + 채움 3.

### 2.1 설치 규격

| 항목 | 값 |
|---|---|
| 폴더 | `Assets/_Lair/Art/Sprites/RunCardIconUI/`(새 폴더, 이 27장만) |
| 크기 | 222x222 = 화면 74x74 x 3 (`ui-art-refresh.md` §2) |
| 임포트 | Sprite Single, PPU 300, Bilinear, 밉맵 끔, alphaIsTransparency 켬, 압축 없음, 보더 0. 메모리 27 x 222 x 222 x 4 = 5,322,672 바이트(5.08 MiB) |
| 만드는 법 | 새 GPT 생성 0. `rc_post.py` 에서 `SIZE = 222` 로 바꾸고, 상단에 `OUT` 상수(`rc-set/out_install`)를 두어 `/out` 이 박힌 곳을 모두 치환하며, 끝의 `preview()` 호출은 뺀다(미리보기 격자가 160px 고정이다). 시트 A~E 를 다시 뽑아 위 표의 이름으로 복사한다. 승인본 `out/` 은 덮어쓰지 않는다. 원본 요소는 사용자 확인값 360~460px 이라 축소만 일어난다 |
| 승인본 대조 | `out_install/` 27장을 열어 `out/_preview.png` 의 같은 id 와 모양이 같은지 확인한다 |
| `.meta` | `CardSelectUI/CardSelectAxisRing.png.meta`(PPU 300·보더 0·압축 없음)를 본으로 새 GUID 로 만든다. 재설치 때 GUID 를 유지한다 |

로드 방식: Addressables 등록 없이 팝업의 `[SerializeField] Sprite[] _cardIcons`(27칸, 순서 = `ERunCardIcon`)에 꽂는다. 기존 `_raceIcons` 와 같은 방식이며 파일명 = Enum 값명(Rule 03 §2)을 테스트로 고정한다.

## 3. 데이터 구조(Rule 02 §11-1, 승인됨: §11 질문 1 = A)

```
RunCard (엔티티: 런 카드)
 ├─ RunCard_Species      (기존, 대상 몬스터. 행 순서 = 아이콘의 색·얼굴 순서)
 ├─ RunCard_Icon         (신규, 선택적 관계: 아이콘 그림이 있는 카드)
 └─ RunCard_IconSymbol   (유지, 선택적 관계: 기호 아이콘을 쓰는 채움 카드)
    RunCard_IconRace     (삭제)
Race (엔티티)
 └─ Race_Run             (기존 관계. 필드 iconBgHex 추가: 런 종족마다 정확히 1개)
```

| 파일 | 클래스 | 필드 | 키·관계 | 예시 행 |
|---|---|---|---|---|
| `RunCard_Icon.json`(신규, `EData.RunCard_Icon`) | `RunCard_IconRow` | `cardId`(string), `icon`(`ERunCardIcon` 값명) | PK `cardId` → `RunCard` | `{ "cardId": "Combo_WallCurse", "icon": "RunCardIconComboWallCurse" }` |
| `Race_Run.json`(필드 추가) | `Race_RunRow` | 기존 `race`, `order` + `iconBgHex`(string `#RRGGBB`) | PK `race` | `{ "race": "Lemur", "order": 2, "iconBgHex": "#2F7D8C" }` |
| `RunCard_IconSymbol.json`(불변) | 기존 | `cardId`, `symbol` | 채움 3행 | `{ "cardId": "Filler_Hp", "symbol": "Shield" }` |
| `RunCard_IconRace.json`(삭제) | 삭제 | - | - | - |

- `RunCard_Icon` 은 15행으로 시작한다(§2 "연결"). 2B 는 카드 12장을 넣을 때 행 12개를 함께 넣는다.
- JSON 에는 `_필드명` 주석을 첫 행에 쓴다(Rule 02 §11-2).
- `RunCard_IconRace` 삭제 이유: 대표 몬스터 하나를 고르던 데이터이고, 합성 방식은 조합의 두 몬스터를 모두 보여 준다.

### 3.1 종족 바탕색(시안 값, 후보 그림 모음과 동일)

| `ERace` | 몬스터 | `iconBgHex` | `Race_Run` 행 |
|---|---|---|---|
| Ignis | 도깨비불 | `#C2551F` | 2B 에서 추가 |
| Lemur | 망령 | `#2F7D8C` | 지금 |
| Nox | 사신 | `#6D4A9E` | 지금 |
| Hexia | 저주술사 | `#9C3F74` | 지금 |
| Miar | 역병귀 | `#4D7D2C` | 2B 에서 추가 |
| Phantas | 환령 | `#9A8A35` | 2B 에서 추가 |

`SpeciesVisual.SpeciesGlowColor`·`SpawnerStatusCell.SpeciesColor` 는 **쓰지 않는다**(값이 다르고 승인 화면이 나오지 않는다). 그 두 곳의 값은 바꾸지 않는다.

### 3.2 로드 검증(기존 방식대로 오류를 모아 한 번에 예외)

| 조건 | 결과 |
|---|---|
| 채움이 아닌 카드에 `RunCard_Icon` 행이 없음 | 오류 |
| 채움 카드에 `RunCard_IconSymbol` 행이 없음 | 오류 |
| 한 카드가 두 관계를 모두 가짐, 채움이 `RunCard_Icon` 을 가짐, 채움이 아닌 카드가 기호를 가짐 | 오류 |
| `cardId` 가 `RunCard` 에 없음, `icon` 이 알 수 없는 값, `cardId` 중복 | 오류 |
| `Race_Run` 의 `iconBgHex` 가 `^#[0-9A-Fa-f]{6}$` 가 아님 | 오류 |
| `RunCard_Species` 의 종족이 `Race_Run` 에 없음 | 오류(바탕색이 없다) |

`iconBgHex` 검사는 `RunDatabase.LoadRaces` 에, 종족 존재 대조는 `RunDatabase.Load` 에서 `LoadRaces` 다음에 둔다(지금 순서는 카드 로드가 종족 로드보다 앞이다).

## 4. 아이콘 합성

### 4.1 카드 종류별 표시

| 카드 | 바탕 | 테두리 | 그림 | 얼굴 칩 |
|---|---|---|---|---|
| 공통 강화·고유 강화·변신 | 대상 종족 1색 | 분류색 | `RunCard_Icon` | 대상 1개(왼쪽 아래) |
| 조합 | 대각 2색: 첫 종족 = 왼쪽 위, 둘째 = 오른쪽 아래 | 분류색 | `RunCard_Icon` | 2개(첫 = 왼쪽 아래, 둘째 = 오른쪽 아래) |
| 채움 | 없음 | 없음 | 기존 기호 67x67(방패·칼·동전) | 없음 |

- 대상 종족 = 제시의 `choice.Race` 가 있으면 그것 1개, 없으면 `card.Races`(조합 2개).
- 조합의 첫·둘째 = `RunCard_Species` 행 순서. **행 순서 = 표시 순서**이며 테스트로 고정한다(§2 표의 "바탕 종족" 순서).
- 분류색은 기존 VM 상수: 강화 `#7FB08A`, 변신 `#F6C15A`, 조합 `#7FB6F2`, 채움 `#C9C2B4`.

### 4.2 레이어(줄 기준 좌표, 원점 = 줄 왼쪽 위, 아래로 +)

새 컴포넌트 `RunCardIconView`, 오브젝트 `RunCardIcon` 80x80, 위치 x 20~100, y 14~94. 아래 순서로 그리고 모든 Image 는 raycast 를 끈다.

| 순서 | 오브젝트 | 크기·위치(아이콘 기준) | 스프라이트 | 색·설정 |
|---:|---|---|---|---|
| 1 | `TileFill` | 72x72, x 4~76, y 4~76 | `UiDot/Px_Solid` | 첫 종족 색 |
| 2 | `TileSplit` | `TileFill` 과 같음 | `UiDot/Px_Solid` | 둘째 종족 색, Filled · Radial90 · Origin BottomLeft · fillAmount 0.5 · fillClockwise 끔(Unity Image 정점 순서상 이 값에서 오른쪽 아래 삼각형이 덮인다. 경계 = 왼쪽 아래에서 오른쪽 위 대각선). 조합이 아니면 오브젝트를 끔 |
| 3 | `TileFrame` | 80x80 | `CardSelectUI/CardSelectArtFrame` | Sliced, fillCenter 끔, pixelsPerUnitMultiplier 2, 분류색 |
| 4 | `Art` | 74x74, x 3~77, y 2~76 | `_cardIcons[icon]` | 흰색(원화 색) |
| 5 | `Symbol` | 67x67, 아이콘 중앙 | `_symbolIcons[symbol]` | 채움만 켬. preserveAspect |
| 6 | `Face0` | 37x37, x -4~33, y 47~84 | 아래 3층 | 대상이 있을 때 |
| 7 | `Face1` | 37x37, x 47~84, y 47~84 | 아래 3층 | 조합만 |

내장 Knob 의 YAML 참조는 `{fileID: 10913, guid: 0000000000000000f000000000000000, type: 0}` 이다(같은 형식의 내장 스프라이트 10905·10907 은 프로젝트 프리팹에서 쓰고 있고, 10913 은 사용 예가 없어 캡처에서 원 모양을 확인한다).

얼굴 칩 3층(중앙 정렬): 바탕 = Unity 내장 `UI/Skin/Knob.psd` 33x33 `#E9DFD0` → 얼굴 = `_raceIcons[race]` 33x33 preserveAspect → 링 = `CardSelectUI/CardSelectAxisRing` 37x37 `#F3C08B`. 마스크는 쓰지 않는다(몬스터 아이콘 배경이 투명).

- 줄 기준 얼굴 범위: x 16~53 / 67~104, y 61~98. 줄(112) 안이고 글자 시작 x 124 까지 간격 20.
- 새 색 레이어는 `CardView` 의 `_axisTintImages`·`_kindTintImages` 에 넣지 않는다(분류색으로 덮인다).
- `RunCardIcon` 은 각 `CardView_N` 의 자식이며 순서는 `PickButton` 뒤, `DecoDimOverlay` 앞이다(줄과 함께 어두워진다. 사이에 비활성 축 장식이 낄 수 있다).
- 기존 `AxisIcon` 은 `BindRun` 에 `icon = null` 을 넘겨 끈다. **`CardView.cs` 변경 0.**

## 5. 배치 좌표(1280x720)

팝업·줄·바의 위치는 `run-roguelike-build.md` §6.6 그대로다. 줄 안만 바꾼다.

| 요소(줄 기준) | 지금 | 변경 후 |
|---|---|---|
| 아이콘 | x 30~94, y 16~80 (64) | x 20~100, y 14~94 (80) |
| 분류 라벨 / "N/3" 배지 | x 124~208 / 216~288, y 15~39 | 불변 |
| 이름 | x 124~604 (480) | x 124~494 (370), 자동 16~22 |
| 구분 띠 `DecoBand` | x 124~604 | x 124~494 (370) |
| 설명 | x 128~638 (510x35) | x 128~494 (366x35), 자동 11~14 |
| 룰렛 칸 | 줄 밖 136x44 | x 506~614, y 8~100 (108x92) |
| 선택 버튼 `PickVisual` | x 650~850, y 28~84 | 불변 |

Variant 값(왼쪽 위 앵커, 중앙 pivot): 이름·띠 `sizeDelta.x 370`, `anchoredPosition.x 309`. 설명 `sizeDelta.x 366`, `anchoredPosition.x 311`. 세 줄 모두 적용한다.

검산:
- 가로: 글자 끝 494 → 칸 506 (간격 12) → 칸 끝 614 → 선택 버튼 광택 634 (간격 20) → 버튼 650 (간격 36).
- 칸은 줄 높이 112 안(8~100). 줄의 자식이라 hover(+6px)·눌림(1.02배)에도 줄 안 상대 위치가 같아 겹침이 늘지 않는다. 줄 밖으로 나가는 것이 없으므로 다음 줄·하단 바와의 간격은 기존 값(눌린 3번째 줄 아래 끝 535.1 < 548) 그대로다.
- 설명 366 폭(14pt, 폭 가정: 한글 14, 숫자·기호 9, 공백 5): 두 줄 설명 중 가장 넓게 계산되는 문구 2025 둘째 줄 "사거리 -74% · 체력 +200% · 공격력 +40%" = 한글 8x14 + 숫자·기호 15x9 + 공백 7x5 = 282 ≤ 366. 높이 35 와 자동 크기 11~14 는 불변. 글꼴 실측은 IC9.

줄 장식 보정(Variant, 세 줄 모두, 좌표 불변):

| 오브젝트 | 값 | 이유 |
|---|---|---|
| `DecoFrameGold`·`TargetMarker` | `m_PixelsPerUnitMultiplier` 2 | 룰렛 칸·아이콘·얼굴 칩이 줄 틀과 겹쳐서 틀을 얇게 한다 |
| `CountBadgeBg` | 색 `#0B0F18` | 기존 "N/3" 배지 가독 결함 수정 |
| `DecoCountGlow` | 끔 | 위와 같음 |

안내 글: 위치 불변(바 안 x 212~412), 자동 크기를 11~12 로 바꾼다. 검산(12pt, 한글 12, 공백 4): "저주술사 날 갈기에 룰렛을 걸었어요" = 15x12 + 4x4 = 196 ≤ 200.

## 6. 룰렛 칸

### 6.1 구조

- 기존 `TargetButton_0..2` 를 각 `CardView_N/PickButton` 의 **마지막 자식**으로 옮긴다. `PickButton` 의 자식이어야 hover 가 끊기지 않고(§1 `m_SendPointerHoverToParent`), 눌렀을 때는 칸의 `Button` 이 pointer down·click 을 받아 줄이 눌림 상태가 되지 않고 획득도 일어나지 않는다.
- 새 컴포넌트 `RunRouletteSlotView` 를 붙인다. 위젯은 `[SerializeField] private`.
- 자식: `Back`(루트 Image 를 겸함) · `SelectFill` · `Frame` · `IdleMark` · `TargetMark` · `ActionLabel` · `GradeLabel` · `ResultCaption` · `BlockedLabel`.

| 위젯(칸 108x92 기준) | 크기·중심 | 스프라이트·글자 |
|---|---|---|
| `Back`(루트, raycast 켬) | 108x92 | `CommonUIPanelSunk`(아래 바의 룰렛 창과 같은 어두운 칸), Sliced |
| `SelectFill` | 96x80, 중앙 | `Px_Solid` `#5A4326` |
| `Frame` | 108x92 | `CardSelectFrame`, Sliced, fillCenter 끔, pixelsPerUnitMultiplier 3 |
| `IdleMark` | 26x26, (54, 35) | `CardSelectAxisRing` 26 + 내장 Knob 8, `#EDE1CF` |
| `TargetMark` | 26x26, (54, 35) | `CardSelectAxisRing` 26 + 내장 Knob 16, `#FFF0A8` |
| `ActionLabel` | 100x20, (54, 62) | 14(자동 11~14) 굵게 `#EDE1CF` |
| `GradeLabel` | 100x28, (54, 35) | 22(자동 14~22) 굵게, 등급 색 |
| `ResultCaption` | 100x18, (54, 61) | 12 `#EDE1CF`, "룰렛 결과" |
| `BlockedLabel` | 100x40, (54, 46) | 12 두 줄 `#A99FBB` |

- 루트 `Button` 의 Transition 은 None(상태 표시는 View 가 한다). 루트 `Button` 컴포넌트는 어떤 상태에서도 `enabled` 를 유지하고 `interactable` 만 바꾼다.
- 잠김·흐림의 투명도는 루트 `CanvasGroup.alpha` 로 준다. `blocksRaycasts` 는 항상 켠다. 끄면 클릭이 `PickButton` 으로 내려가 **카드가 획득된다.**
- 칸을 숨기거나 raycast 를 끈 Image 만 두는 상태는 없다(같은 이유).

### 6.2 상태 5종

`ERunRouletteState { Idle, Targeted, Revealed, Locked, Blocked }`. 판정은 ViewModel 이 위에서부터 첫 번째로 맞는 것을 고른다.

| 순서 | 상태 | 조건 | 켜는 위젯 | `Frame` 색 | alpha | 누를 수 있음 |
|---:|---|---|---|---|---:|---|
| 1 | Blocked(강화 카드 아님) | 대상이 될 수 없는 줄 | `BlockedLabel` "강화 / 카드만" | `#6B5A82` | 0.75 | 아니오 |
| 2 | Revealed(등급 공개 후) | 대상 줄이고 공개된 등급이 있음 | `GradeLabel`·`ResultCaption` | 등급 색 | 1 | 아니오 |
| 3 | Targeted(룰렛 걸림) | 대상 줄 | `SelectFill`·`TargetMark`·`ActionLabel` "룰렛 걸림" | `#FFF0A8` | 1 | `CanTarget` 값(회전 전 참, 회전 중 거짓. 눌러도 변화 없음) |
| 4 | Idle(지정 전) | `CanTarget` 참 | `IdleMark`·`ActionLabel` "룰렛 걸기" | `#B58F4E` | 1 | 예 |
| 5 | Locked(돌린 뒤 다른 강화) | 그 밖 | `IdleMark`·`ActionLabel` "룰렛 걸기" | `#B58F4E` | 0.4 | 아니오 |

- 줄 금색 틀(`TargetMarker`)은 대상 줄에만 켠다. 색은 공개 전 `(1, 0.97, 0.75)`, 공개 후 등급 색이다.
- 두 번째 회전 중에는 직전 등급이 남아 있어 Revealed 로 보인다(기존 동작 유지). 릴·돌리기·다시 뽑기·설명 수치 갱신은 바꾸지 않는다.
- 회전 중에는 지금처럼 카드 줄 전체가 어두워지며 칸도 함께 어두워진다.

### 6.3 문구(`Strings_Ko`)

| ID | `RunStrings` | 지금 | 변경 후 |
|---:|---|---|---|
| 1928 | `TargetButton` | 룰렛 대상 | 룰렛 걸기 |
| 1998 | `TargetOn` | 대상 | 룰렛 걸림 |
| 1942 | `PickTarget` | 룰렛 대상을 고르세요 | 룰렛을 걸 강화 카드를 고르세요 |
| 1941 | `TargetLabel` | 룰렛 대상: {0} | {0}에 룰렛을 걸었어요 |
| 1999 | `BoostOnly` | 강화 카드에만 룰렛을 걸 수 있어요 | 불변 |
| 2101 | `RouletteBlocked`(신규) | - | `강화\n카드만` |
| 2102 | `RouletteResult`(신규) | - | 룰렛 결과 |

현재 최대 ID 는 2100 이다. 1941·1942 는 참조가 남은 옛 `RunCardPanelViewModel` 도 읽지만 런이 그 패널을 띄우지 않는다. 프리팹 기본 글자("룰렛 대상", "룰렛 대상을 고르세요")도 새 문구로 바꾼다.

## 7. 구현 요청사항(gameplay-programmer)

- **Enum**(`CommonEnum.cs`): `ERunCardIcon`(27값, §2 표의 # 순서), `ERunRouletteState`(§6.2), `EData.RunCard_IconRace` 는 같은 자리에서 이름만 `EData.RunCard_Icon` 으로 바꾼다(정수 값 유지). JSON 파일명과 Addressables 주소도 함께 바꾼다.
- **Interface**: 신규 없음.
- **데이터**: §3·§3.2. `RunCard_IconRow` 추가, `RunCard_IconRaceRow` 삭제, `Race_RunRow.iconBgHex` 추가. `RunCard.IconRace` → `ERunCardIcon? Icon`. `ValidateCards` 의 `needsRaceIcon` 규칙을 §3.2 로 교체. `ChapterDatabaseLoader` 의 로드 목록 갱신.
- **`RunCardViewData`**: `IconRace`·`ShowTargetButton` 삭제. 추가 `ERunCardIcon? Icon`, `FaceRaces`(0~2개), `BgColorHex`, `BgColor2Hex`(조합만 값, 아니면 null), `ERunRouletteState Roulette`. `IconSymbol` 유지. `TargetButtonText` 는 Blocked 면 2101, Revealed 면 등급 이름, Targeted 면 1998, 그 밖 1928.
- **`RunCardIconView`**(신규, `Scripts/UI/`): `ShowCard(Sprite art, Color category, Color bg, Color? bg2, Sprite face, Sprite face2)`, `ShowSymbol(Sprite symbol)`. 풀 재바인딩 때 안 쓰는 층을 모두 끈다.
- **`RunRouletteSlotView`**(신규): `Show(RunCardViewData data)`, `OnClick(Action, CompositeDisposable)`. 글자는 `CHText`.
- **`RunCardSelectionPopup`**: `_targetButtons`·`_targetLabels`·라벨 색 캐싱·`IconOf`·`ShowTarget` 의 라벨 처리를 지우고 `_iconViews[3]`·`_rouletteSlots[3]`·`_cardIcons[27]` 을 쓴다. `_targetMarkers` 는 `Image[]` 로 바꿔 색을 준다. `BindRun(data, null, …)` 은 줄마다 바인딩 키(`CardId`·`Race`·`Stack`·`DescriptionText`)가 직전과 같으면 건너뛴다(`BindRun` 이 hover·눌림을 지우므로, 칸을 눌러도 줄의 hover 가 유지되게 한다). 아이콘·룰렛 칸·줄 틀 갱신은 건너뛰지 않는다.
- **불변**: `CardSelectionPopup.cs`·`CardSelectionPopup.prefab`·`CardView.cs`·`SoulSlotService`·PlayDriver(스위프는 이름 `PickButton` 만 눌러 칸을 건드리지 않는다. 새 파괴적 버튼이 없어 제외 목록 변경 없음).
- 스프라이트는 팝업 배열, 에셋 파일명 = `ERunCardIcon` 값명. SO 신규 0.

## 8. 작업 분담

| 순서 | 담당 | 일 |
|---:|---|---|
| 0 | 사용자·메인 | 완료: §11 승인, CLAUDE.md §8 반영(1f0d0751) |
| 1 | gameplay-programmer | §7 전부, 기존 테스트가 컴파일되게 맞춤(§9.1) |
| 2 | ui-layout-engineer | §2.1 설치(PNG·`.meta`), Variant 편집(`RunCardIcon` 3개 §4.2, `TargetButton` 이동·자식 §6.1, 글자 폭·줄 장식 보정 §5, 안내 자동 크기, 기본 문구), 배선(`_cardIcons`·`_iconViews`·`_rouletteSlots`·`_targetMarkers`). **프리팹 변경은 Variant 안에서만** |
| 3 | 메인 → code-reviewer, ui-visual-reviewer | 컴파일·캡처 후 검토 |
| 4 | test-engineer | §9 |
| 5 | 메인 → qa-simulator | PlayDriver 스위프 리포트 분석 |

목업 승인 게이트(Rule 00)는 승인 시안으로 충족한다. §11 질문 6 의 모양 차이는 승인됐다. qa-simulator 밸런스 시뮬레이션은 대상이 아니다(수치 변화 0).

## 9. 검증

### 9.1 설계상 깨지는 기존 테스트(함께 개정)

| 파일 | 개정 |
|---|---|
| `RunCardPopupPrefabTests` "입력 위젯은 … 겹치지 않으며 대상 버튼은 …" | `PickButton` 이 줄 전체라 "칸이 줄 밖"·"버튼끼리 안 겹침"은 성립하지 않는다. 새 기준: 칸은 자기 줄 사각형 안, 칸이 `PickVisual`·이름·설명·분류 라벨·배지·아이콘(얼굴 칩 포함)과 안 겹침, 칸의 부모가 `PickButton` |
| 같은 파일의 직렬화 슬롯·VM 바인딩 테스트 | 새 배열 이름·길이, "강화 줄만 칸 활성" → "모든 줄에 칸, 강화 줄만 누를 수 있음" |
| `RunCardPopupViewModelTests` | `ShowTargetButton` → `Roulette`, 아이콘 단언 → `Icon` 과 `IconSymbol` 중 정확히 하나 |
| `RunCardDataValidationTests` | IconRace 사례 → §3.2 사례 |
| `RunDatabaseTests`·`RunTestKit` | JSON 목록·데이터 묶음에서 IconRace → Icon. `RunTestKit.UseSixRaces` 처럼 `Race_RunRow` 를 코드로 만드는 곳에 `iconBgHex` 추가 |

`CardSelectUiArtTests` 는 `CardSelectUI` 폴더를 13장으로 고정하므로 아이콘은 새 폴더에 둔다(이 테스트는 불변).

### 9.2 게이트

EditMode·PlayMode 게이트의 통과 기준은 새 항목 통과와 직전 기준선 대비 신규 실패 0 이다(PlayMode 직후 EditMode 를 돌리면 생기는 오탐과 기존 실패는 기준선에서 제외).

| ID | 종류 | 통과 조건 |
|---|---|---|
| IC1 | EditMode 에셋 | `RunCardIconUI` PNG 가 정확히 27장, 이름 = `ERunCardIcon` 값명, 222x222, §2.1 임포트 값 |
| IC2 | EditMode 배선 | `_cardIcons` 27칸 null 0, `_cardIcons[i].name == ((ERunCardIcon)i).ToString()` |
| IC3 | EditMode 데이터 | `RunCard_Icon` 15행이 §2 "연결"과 일치, 채움 3장은 기호만, §3.2 위반 각각 오류 |
| IC4 | EditMode 데이터 | `Race_Run` 색 3개 = §3.1, 조합 3장의 종족 순서 = §2 표 |
| IC5 | EditMode VM | 강화·변신 1색 1얼굴, 조합 2색 2얼굴, 채움 0. 상태 5종 각각의 조건·문구·누를 수 있음 |
| IC6 | EditMode 프리팹 | §9.1 새 겹침 기준, `CardSelectionPopup.prefab` 변경 0(RB11) |
| IC7 | PlayMode 실제 입력 경로 | 칸 중심의 화면 좌표로 `EventSystem.RaycastAll` → 최상위 히트에 `ExecuteEvents.ExecuteHierarchy(…, pointerClickHandler)`. Idle·Targeted·Revealed·Locked·Blocked 5상태 모두에서 `session.Picks` 수 불변이고 팝업 유지. 칸에 pointer down 을 같은 방식으로 보내면 줄 `IsPressed` 거짓. 같은 방식으로 `PickVisual` 중심을 누르면 획득 정확히 1회 |
| IC8 | PlayDriver 스위프(Rule 05) | 직전 기준선 대비 신규 FAIL 0(챕터 카드 선택 겹침으로 전투가 멈추는 기존 의심 결함은 커밋 859096f2 의 기록과 대조해 분리) |
| IC9 | 시각 확인(1280x720, 1920x1080) | 아래 목록 |

`onClick.Invoke()`·PlayDriver 클릭은 부모로 올라가는 클릭을 재현하지 못하므로 IC7 을 대신할 수 없다.

IC9 목록: ① 80px 그림이 흐리거나 깨지지 않음(밉맵 없이 1280x720 에서 1/3 축소) ② 조합 대각선 방향(`TileSplit` fillClockwise 끔: 왼쪽 위 = 첫 종족, 오른쪽 아래 = 둘째 종족) ③ 타일 색이 틀 밖으로 새지 않고 타일 틀이 보이는 두께가 화면 2~8px(시안 2px, 픽셀 틀 계산값 6.5px) ④ 얼굴 칩이 원으로 보이고 얼굴이 링 밖으로 튀지 않음 ⑤ 채움 기호 크기 ⑥ 칸 5상태 구별, 선택 버튼과 헷갈리지 않음 ⑦ 줄 hover·눌림에서 칸이 함께 움직이고 깜박임 없음, 칸을 눌러도 hover 유지(등급 공개 순간의 1회 해제는 §12 의 남은 한계) ⑧ 긴 이름·두 줄 설명·안내 두 줄이 넘치지 않음 ⑨ 챕터 카드 선택창이 이전과 같음 ⑩ 왼쪽 얼굴 칩(줄 기준 x 16, y 98 까지)이 줄의 금색 틀 안쪽 선과 겹치지 않음. Lemur·Nox·Hexia 외 12장은 카드가 없어 게임 화면에서 볼 수 없으므로 후보 모음 대조로 갈음한다.

## 10. 다른 문서 개정(반영 완료)

### 10.1 CLAUDE.md §8 "런 로그라이크 시험판 허용" (반영 완료, 커밋 1f0d0751)

1. 머리 괄호 끝에 추가: `; 2026-11-29 개정: 런 카드 아이콘 27장`
2. "④ … 줄마다 대표 아이콘 1개, 영혼 슬롯·다시 뽑기 포함" 의 "줄마다 대표 아이콘 1개" 를 교체: `줄마다 합성 아이콘 1개(종족 바탕색 + 카드 아이콘 그림 + 몬스터 얼굴, 조합은 두 색·얼굴 2개, 채움은 기존 기호), 강화 카드 줄 안의 룰렛 칸(다른 줄은 흐린 "강화 카드만" 칸)`
3. 허용 범위에 추가: `⑤ 런 카드 아이콘 27장(GPT 생성 승인본, Assets/_Lair/Art/Sprites/RunCardIconUI/, 런 카드 선택창 전용)과 RunCard_Icon JSON·Race_Run 의 아이콘 바탕색 필드. 이 27장은 이 항목의 "신규 아트" 금지와 "공통 UI 아트 교체 허용" 항목의 "카드 일러스트·콘텐츠 아이콘 교체" 금지에 대한 예외다.`
4. 금지 목록의 `신규 아트` 를 교체: `런 카드 아이콘 27장 밖의 신규 아트(틀·버튼·상점·런 시작 화면 포함)`

### 10.2 `run-roguelike-build.md` (반영 완료)

| 위치 | 반영한 내용 |
|---|---|
| §6.6 재사용 방식 `CardView` 행 | "대표 아이콘 1개를 축 아이콘 자리에 표시" → "축 아이콘은 끄고 `RunCardIconView` 가 합성 아이콘을 그린다(`run-card-icons.md` §4)" |
| §6.6 "대표 아이콘(줄마다 1개, 신규 아트 0)" 절 전체 | "카드 아이콘: `run-card-icons.md` §2~§4. 채움 3장은 `RunCard_IconSymbol` 기호를 유지한다" |
| §6.6 팝업 배치 표 | 대표 아이콘·이름·설명 행을 `run-card-icons.md` §5 값으로, "룰렛 대상 버튼 x3(줄 밖 오른쪽)" 행을 "룰렛 칸(줄 기준) x 506~614, y 8~100" 으로 |
| §6.6 버튼 모양 | 룰렛 대상 버튼의 `CommonUIBtn`·136x44 서술 삭제 → "룰렛 칸은 `run-card-icons.md` §6" |
| §6.6 검산 문단 | 줄 밖 버튼(x 1096·1232) 검산 삭제. 눌린 3번째 줄 아래 끝 535.1 < 548 은 유지 |
| §6.6 동작 "룰렛 대상 버튼" 행 | "모든 줄에 룰렛 칸이 있고 강화 줄만 누를 수 있다. 문구는 '룰렛 걸기 → 룰렛 걸림' → 등급 이름, 그 외 줄은 흐린 '강화 카드만'. 칸을 눌러도 획득하지 않는다" |
| §9 데이터 트리·스키마 | `RunCard_IconRace` → `RunCard_Icon`, `Race_Run` 에 `iconBgHex` |
| §12.1 RB12 | "룰렛 대상 버튼" → "줄 안 룰렛 칸(5상태, 실제 입력 경로)" |

## 11. 결정 결과: 승인됨(전부 A, 2026-11-29)

| # | 질문 | 확정(A) | 채택하지 않은 대안과 trade-off |
|---:|---|---|---|
| 1 | 아이콘 데이터 구조(§3, 바탕색 위치 포함) | **A**: `RunCard_Icon` 신설 + `Race_Run.iconBgHex` + `RunCard_IconRace` 삭제 | B: 데이터 없이 파일명 = cardId 로 연결(파일 적음, 그림 공유 불가, Enum 키 규약과 어긋남). C: 색을 팝업 인스펙터 6칸에 둠(데이터 변경 적음, 조정에 프리팹 수정 필요) |
| 2 | 강화가 아닌 줄 | **A**: 흐린 "강화 카드만" 칸, 눌러도 아무 일 없음 | B: 칸 숨김(깔끔하지만 같은 자리를 누르면 카드가 획득돼 실수 위험) |
| 3 | 채움 3장 아이콘 | **A**: 지금 기호 유지(추가 생성 0) | B: 새 그림 3장(통일감, GPT 생성·승인 1회 추가, 별도 작업) |
| 4 | CLAUDE.md §8 개정(§10.1) | **A**: 초안대로 승인·반영 | 반려(구현 불가) |
| 5 | 바탕색이 하단 몬스터 칸·편성의 종족색과 다름 | **A**: 시안 색 사용(후보 그림이 이 색 위에서 승인됨) | B: 기존 종족색 재사용(화면 간 통일, 환령의 거의 검은 바탕에서 남색 그림이 묻히고 시안과 달라짐) |
| 6 | 새 틀 그림 없이 만들 때의 시안 차이 | **A**: 수용하고 캡처로 확인 — 타일 둥근 모서리 → 픽셀 틀, 점선 칸 → 흐린 실선 틀, 체크 표시 → 속 찬 원 고리 | B: 틀 그림 새로 제작(이번 범위 밖, 별도 승인) |

## 12. 위험·확인하지 못한 것

| 항목 | 처리 |
|---|---|
| `CardSelectArtFrame`·`CardSelectFrame`·`CommonUIPanelSunk` 를 작은 크기로 늘렸을 때의 틀 두께 | pixelsPerUnitMultiplier 시작값 2·3·1, IC9 ③⑥ 으로 확정 |
| Radial90 대각선 방향(fillClockwise 끔) | IC9 ② |
| 남은 한계: 등급 공개 순간 대상 줄의 hover 가 한 번 풀린다 | 설명 수치가 바뀌어 다시 바인딩하며 `BindRun` 이 hover 를 지운다. `CardView.cs` 변경 0 을 지키기 위해 그대로 둔다 |
| 내장 Knob 의 `#E9DFD0` 틴트 밝기와 가장자리 | IC9 ④ |
| 설명 366 폭(글자 실측 전) | IC9 ⑧, 넘치면 자동 크기 하한 11 안에서 확인 |
| `rc_post.py` 실행 환경 | UI 아트 제작 절차의 `python`(PIL·numpy·scipy)을 쓴다. `project.md` 는 이 환경의 `python` 이 스토어 스텁이라고 적고 있어 실행 전 확인 |
| 파란 계열 그림(legion·stalk·pstep)의 80px 가독성 | 후보 모음에서 승인. 2B 에서 게임 화면 확인 |

## 13. Self-Review

Placeholder 0 · 수치 일치(아이콘 x 20~100 / y 14~94, 칸 x 506~614 / y 8~100, 글자 끝 494, 연결 15·설치만 12, 문구 2101·2102) · 식별자 표기 일치(`RunCard_Icon`, `iconBgHex`, `ERunCardIcon`, `ERunRouletteState`, `RunCardIconView`, `RunRouletteSlotView`) · 스코프: 단일 구현 단위(런 카드 선택창) · 구현 요청사항: Enum·Interface(없음)·에셋 이름·데이터 스키마 포함 · UI 목업: 승인 시안 사용.

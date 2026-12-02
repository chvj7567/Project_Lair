# 챕터 6~10 "동방 5장" + 조선풍 신규 영웅 5명 - 기능 기획서

> 작성: game-designer · 날짜: 2026-12-02 · 단계: v0.3
> 입력: `CLAUDE.md` §8(챕터 구조 허용 ⑦까지, 난이도·유물 2차·데일리·탑·몬스터 등급·공통 UI 아트 항목) · `chapter-5.md`(도출식·톱니 곡선·규칙 배치 선례) · `chapter-4.md` · `chapter-3-hero.md` · `chapter-system.md` §0.4(`M_ref`·도출식) · `hero-sheets.md`(영웅 시트 규격·클립 시각표) · `monster-grades.md`(등급 배율) · `relic-rework.md` · 실제 코드/데이터(아래 §0.1 의 파일들)
> **사용자용 가이드**: `docs/design/chapters-6-10.html` · **UI 목업**: `.mockups/chapters-6-10-worldmap.html`(메인이 `node .mockups/server.js` 로 제공, `http://localhost:8777/chapters-6-10-worldmap.html`)
> **수치의 단일 진실(SoT)은 이 md** 이며 HTML 은 쉬운 요약이다. 어긋나면 md 를 따른다.
> **상태**: 승인 전 초안. 아래 §11 의 CLAUDE.md §8 개정안은 승인 뒤 메인이 반영한다(이 문서는 CLAUDE.md 를 고치지 않는다).

---

## § 헤더

- **목표**: 챕터 5(서양 성기사)로 끝난 5챕터 x 5스테이지(선형 1~25) 구조를 **챕터 6~10(선형 26~50)** 으로 연장한다. 신규 영웅 5명(조선풍: 별군관·신궁·자객·장사·퇴마승)이 챕터 6~10 의 영웅이며 AI 직업은 기존 5직업과 1:1 로 재사용한다. 월드맵은 "서방 1~5 / 동방 6~10" 두 페이지가 된다.
- **검증 가설**: (1) 직업이 같아도 영웅마다 스킬 3종·AI 튜닝·규칙 배치가 달라 "능력치만 센 같은 판"이 아니라 "동방에서 다시 만나는 낯익지만 다른 적"으로 느껴지는가. (2) 서방 곡선(eq 1.00→2.70)의 끝에서 상점 만렙 위의 확장 육성(등급·각성·둥지·특성·유물)을 쓰는 플레이어에게 동방 곡선(eq 1.88→3.26)이 25판 더 진행 동기를 유지하는가. (3) 톱니형(챕터 S1 하강, 골 상승)이 6~10 에서도 성립하는가.
- **현재 단계 범위 적합성**: **범위 밖(승격 필요).** CLAUDE.md §8 "챕터 구조 허용" 은 "1단계(Ch1+Ch2)에 챕터 3·4·5 를 더한 범위에 한정" 이라 챕터 6~10·신규 영웅 5직업(AI 재사용)·월드맵 두 페이지·`WorldMapPopup` 구조 변경은 허용되지 않는다. §11 에 개정안 문안을 둔다. 승인 전에는 구현에 착수하지 않는다. 신규 몬스터·신규 스테이지 규칙·★ 목표·별도 메인 메뉴/세팅은 계속 금지이며 이 문서에 포함하지 않는다.
- **핵심 메커니즘**: (a) `Chapter.json` 에 row 6~10 을 더하면 `StageProgress.MaxStage` 가 5x10=50 으로 자동 확장된다(Chapter.json 행 수 기반). 출시 게이트는 `ChapterGate.PlayableChapterCount`(현재 5)를 챕터 단위로 올려 연다. (b) 신규 영웅 5명은 기존 `HeroArchetype`·`HeroArchetype_<AI>` 관계 데이터에 **row 만 추가**하고, 스킬 15개는 기존 스킬 클래스를 재사용하는 새 스킬 ID 로 둔다(신규 전투 로직 0). (c) 규칙은 기존 6종 재배치(신규 0종), 난이도는 `M_ref` 를 1.35 에서 +0.01/스테이지로 이어 `1.36 → 1.60` 으로 확장한 도출식 결과다. (d) 저장 스키마는 불변이고 `MetaProfile` Version 15 를 유지한다.

---

## 0. 실측 근거와 이 기획이 건드리는 곳

### 0.1 코드·데이터 실측 (파일 기준)

| # | 확인 사항 | 근거 | 결론 |
|---|---|---|---|
| R1 | 스테이지 수는 하드코딩이 아니라 챕터 행 수로 정해진다 | `StageProgress.MaxStage => _chapterCount * StagesPerChapter`, `ConfigureChapterCount(Chapter.json row 수)` | Chapter.json 에 row 5개를 더하면 MaxStage 50. 진행 저장·기록·리더보드 범위가 자동으로 50 |
| R2 | 출시 게이트는 별도 상수 | `ChapterGate.PlayableChapterCount = 5`, `PlayableStageCount` | 데이터를 먼저 넣고 이 상수를 챕터 단위로 올려 연다. 올리기 전 챕터 6~10 탭은 기존 "준비 중" 상태 |
| R3 | 챕터 해금은 일반식 | `StageProgress.IsChapterUnlocked(c, cleared) = IsUnlocked(ToLinear(c,1), cleared)` = `cleared + 1 >= (c-1)*5+1` | 챕터 6 은 5-5 클리어(`ClearedStage` 25) 시 자동 해금. 코드 변경 없음 |
| R4 | 월드맵 탭 수가 5 로 고정 | `WorldMapViewModel.ChapterSlotCount = 5`(상수), `WorldMapPopup._tabs`(직렬화 배열, 프리팹 고정) | 두 페이지 구조(페이지당 5탭)로 확장. 프리팹·ViewModel 구조 변경이 필요(§9) |
| R5 | 데일리 영웅·규칙 풀이 Chapter 행 전체를 읽는다 | `DailyChallenge.LoadHeroes`(Chapter.heroId 오름차순, `ChapterGate` 미참조), `LoadRules`(모든 챕터의 모든 스테이지 규칙) | **row 만 더하면 신규 영웅 5명이 데일리 영웅 풀에 자동 편입**되고 `HeroOfDay` 가 전원 재배치된다. 제외 필터가 필요(§7.2) |
| R6 | 무한의 탑은 opt-in | `TowerDatabase`: `HeroArchetype_Tower.json` 행이 있는 영웅만 탑 영웅(행 수 5 이상 요구, `OwnerChapter` 가 챕터 1개를 요구) | 신규 영웅의 `HeroArchetype_Tower` 행을 만들지 않으면 탑 변화 없음 |
| R7 | 유물 드랍 검증 | `RelicDatabase.cs:439~447`: Chapter 에 속한 모든 (챕터, 스테이지) 가 `Stage_Relic.json` 에 없으면 오류. `Relic_Drop.json` 은 (유물, 영웅) 가중치 행 | `Stage_Relic` 25행 필수. `Relic_Drop` 은 유물 16 x 신규 영웅 5 = 80행 |
| R8 | 런 모드 임계 충돌 검사 | `RunDatabase.cs:240~252`: 모든 챕터 규칙 트리거·모든 영웅 스킬 해금 비율이 `RunConfig.cardHpThresholds` 와 겹치면 오류 | 규칙 트리거는 0.75/0.55/0.35, 스킬 해금은 0.85/0.65/0.45(기존 승인값)만 쓴다 → 충돌 0 |
| R9 | 영웅 초상 조회는 가까운 낮은 키로 클램프 | `HeroStageVariantConfig.GetStage(linear)`(SO, `Portrait` 만 보유, 스탯·티어·스케일은 `Stage.json`) | 챕터 6+ 엔트리가 없으면 5-5 성기사 초상이 뜬다. 초상 25엔트리 필수 |
| R10 | 영웅 스킬은 ID 가 `EHeroSkill` 값이고 클래스는 팩토리 switch 로 정해진다 | `HeroSkillData.cs:28~42` (`case EHeroSkill.X: return new XSkillData(...)`), 데이터는 `HeroSkill`(skillId, nameKey)·`HeroSkill_Param`(skillId, paramKey, value)·`HeroArchetype_Skill`(heroId, phaseIndex, hpFraction, skillId) | 같은 클래스에 다른 수치를 쓰려면 새 skillId 가 필요 → `EHeroSkill` 값 15개 + 팩토리 case 15줄(로직 신규 0) |
| R11 | 소울·XP 보상은 스테이지와 무관 | `SoulRewardCalculator.Calculate(result, deathTime, totalSeconds, heroDamagedRatio, cfg)` 입력에 스테이지 없음 | 보상 곡선 데이터 변경 없음(§7.4) |
| R12 | 도전과제는 스테이지 비의존 | `Achievement.json` condition: `TotalRuns`·`FirstWin`·`WinUnderSeconds`·시너지 티어 등 | 변경 없음 |
| R13 | 저장은 선형 스테이지 번호 | `MetaProfile.ClearedStage`·`SelectedStage`·`StageRecords[].Stage`·난이도 행 `Stage` (모두 선형 int), `MetaProfileMigration.CurrentVersion = 15`, 진행 범위 보정은 `StageProgress.MaxStage` 클램프 | 스키마 불변(§8) |
| R14 | 리더보드·기록 상한은 MaxStage 연동 | `StageLeaderboard.MaxStage => StageProgress.MaxStage`, `RecordsPopup.VisibleStageCount => MaxStage`, `RankingPopup` 은 `Mathf.Clamp(stage, 0, MaxStage)` | 코드 상수 25 없음. Firestore 보안 규칙(콘솔)의 스테이지 상한은 이 레포 밖(§7.5) |
| R15 | 5단계 외형은 Stage.json + 시트 | `Stage.heroScale`(크기)·`heroTier`(0~4), 영웅 프리팹이 시트 5장(`_tier1Frames`~`_tier4Frames`)을 직접 참조(`hero-sheets.md` H4·H8) | 임시 방안: 프리팹 5슬롯 전부에 1단계 시트를 건다(§5) |
| R16 | 하드코딩 영웅 ID | `Scripts` 에 `"Knight"` 등 영웅 문자열 리터럴은 `MetaProfile.SelectedHero = "Knight"` 기본값 1건뿐. `EHero` 사용 파일: `CommonEnum.cs`·`BattleController.cs`·`VillageController.cs`·`MetaProfile.cs`·`RelicRows.cs`·`ChapterDatabase.cs`·`VillageViewModel.cs` | `EHero` 에 값 5개를 추가하면 위 7개 파일의 switch/매핑을 gameplay-programmer 가 전수 점검 |
| R17 | EditMode 테스트 중 25/챕터 5 가정 | `Tests/EditMode` 23개 파일이 `MaxStage`·`PlayableChapterCount`·`25` 를 참조(`Chapter5OpenedWorldTests`·`ChapterGateAndStageLabelsTests`·`RecordsVisibleStageCountTests`·`WorldMapTestSupport` 등) | 게이트를 올리는 단계마다 해당 테스트 기대값 개정 필요 |

### 0.2 이전 챕터 확장의 형식 (이 기획이 따르는 선례)

- 챕터 3·4·5 는 각각 영웅 1명 + 스킬 3종 + 5단계 외형 + 맵 배경 + 스테이지 5행 + 규칙 배치였고 **신규 규칙 0종**이었다. 본 기획은 같은 형식을 5챕터 일괄로 한다.
- 영웅 스킬 게이트는 HP 85/65/45%(패시브 임계 0.9~0.1 과 0.05 오프셋), 규칙 트리거는 0.75/0.55/0.35, 봉인 해제는 0.60/0.55(선례 `chapter-5.md` §5.2).

---

## 1. 영웅 5명 (조선풍 신규 영웅)

### 1.1 확정 매핑 (사용자 결정, 재론하지 않음)

| 챕터 | 영웅 ID (`EHero`·`HeroArchetype.heroId`) | 표시명 | AI (`EHeroAi`) | 서방 대응 | 컨셉 |
|---|---|---|---|---|---|
| 6 | `Byeolgun` | 별군관 | `Melee` | 기사 | 조선 무관, 방패 + 직검 |
| 7 | `Singung` | 신궁 | `Kiter` | 궁수 | 각궁 활잡이 |
| 8 | `Jagaek` | 자객 | `Skirmisher` | 암살자 | 복면 단검 |
| 9 | `Jangsa` | 장사 | `Charger` | 광전사 | 큰 방망이 |
| 10 | `Toemaseung` | 퇴마승 | `Guardian` | 성기사 | 석장 + 부적, 마지막 보스 |

### 1.2 스탯 틀 (`HeroArchetype.json` 추가 5행, 모두 G0/G1 검증 후 확정)

| heroId | nameKey | hpScale | powerScale | range | cooldown | moveSpeed | aiType | 서방 대응 대비 의도 |
|---|---|---|---|---|---|---|---|---|
| Byeolgun | 1026 | 1.15 | 0.90 | 1.5 | 1.0 | 2.9 | Melee | 기사(1.00/1.00/1.5/1.0/3.0)보다 두껍고 느리고 약하다. 방패 무관 = 버티는 정면 영웅 |
| Singung | 1027 | 0.85 | 0.90 | 7.0 | 1.0 | 3.2 | Kiter | 궁수(0.80/0.80/6.0)보다 사거리 +1.0. 각궁은 Hex 사거리(5.0)보다 길다 |
| Jagaek | 1028 | 0.75 | 0.75 | 1.6 | 0.7 | 4.4 | Skirmisher | 암살자(0.70/0.70/1.6/0.7/4.2)보다 +0.05 단단하고 +0.2 빠르다 |
| Jangsa | 1029 | 1.40 | 0.65 | 1.9 | 1.3 | 3.3 | Charger | 광전사(1.25/0.60/1.8/1.2/3.4)보다 육중하고 느리게 내려친다 |
| Toemaseung | 1030 | 1.20 | 0.85 | 1.7 | 1.1 | 2.8 | Guardian | 성기사(1.10/0.85/1.6/1.1/2.9)보다 +0.1 두껍고 사거리 +0.1, 가장 느리다 |

- `aiType` 값은 기존 `EHeroAi` 5값 그대로(신규 AI 0종).
- 영웅 기본 공격력 기준값은 서방과 같은 50. 스테이지 실효 공격력 = `ScaleHeroStat(50, powerScale, powerMultiplier)`(decimal 1회 round-half-up). 표는 §3.3.

### 1.3 AI 튜닝 row (기존 관계 데이터에 row 추가, 스키마 불변)

**HeroArchetype_Kite** (Singung)

| 필드 | Archer(기존) | Singung |
|---|---|---|
| triggerDist | 3.0 | 3.5 |
| resumeDist | 4.5 | 5.5 |
| threatRadius | 4.0 | 4.5 |
| arenaSoftRadius | 7.0 | 7.0 |
| corneredCheckSec / corneredMinMove / minDwellSec | 0.5 / 0.3 / 0.4 | 0.5 / 0.3 / 0.4 |

**HeroArchetype_Skirmish** (Jagaek)

| 필드 | Assassin(기존) | Jagaek |
|---|---|---|
| huntRadius | 9.0 | 10.0 |
| retargetScoreMul | 1.5 | 1.3 (낮을수록 새 표적으로 잘 갈아탄다) |
| strikeWindowSec | 2.8 | 2.8 |
| crowdCount / crowdRadius | 3 / 2.0 | 3 / 2.0 |
| slipDistance / slipDurationSec / slipInvulnSec | 3.5 / 0.2 / 0.2 | 4.0 / 0.2 / 0.2 |
| slipCooldownSec | 5.0 | 4.0 |
| minDwellSec / arenaSoftRadius | 0.4 / 7.0 | 0.4 / 7.0 |

**HeroArchetype_Charge** · **HeroArchetype_Cleave** (Jangsa)

| 필드 | Berserker(기존) | Jangsa |
|---|---|---|
| huntRadius | 10.0 | 10.0 |
| clusterRadius | 2.2 | 2.4 |
| retargetCountMargin / retargetIntervalSec / minDwellSec / arenaSoftRadius | 2 / 1.0 / 0.4 / 7.0 | 2 / 1.0 / 0.4 / 7.0 |
| cleaveRadius | 2.2 | 2.6 |
| cleaveMaxTargets | 4 | 5 |
| cleaveSecondaryMul | 0.5 | 0.5 |

**HeroArchetype_Guard** · **HeroArchetype_DebuffResist** (Toemaseung)

| 필드 | Paladin(기존) | Toemaseung |
|---|---|---|
| retributionLockSec | 2.0 | 2.5 |
| durationMul | 0.6 | 0.6 |
| penaltyMul | 0.6 | 0.6 |

Byeolgun 은 `Melee`(기사와 같은 AI)라 AI 관계 row 가 없다. 프리팹의 중앙 끌림(`_centerPullEnabled`)은 기사와 같은 켬이다.

### 1.4 영웅별 고유 압박 (신규 로직 0, 모두 데이터 조합)

"같은 직업, 다른 판" 을 만드는 장치를 영웅마다 **한 가지 명제**로 고정한다. 모두 위 스탯·AI row·스킬 수치(§2)로 구현되며 신규 패시브·신규 AI 는 없다.

| 영웅 | 고유 압박(한 줄) | 구현 수단 | 서방 대응과 달라지는 점 | 가설상 약한 축 / 강한 축 (qa 게이트로 검증) |
|---|---|---|---|---|
| 별군관 | **방진 버티기** - 곁에 몬스터가 모이면 방진을 펼쳐 5초간 받는 피해 -30% 와 주변 이동 -15%, 돌진 때 몬스터를 크게 밀친다 | 스킬 `ShieldRush`(밀치기 2.5) · `GuardFormation`(Sanctuary 변형) | 기사는 공격 스킬 3개(돌진·광역·회전검). 별군관은 공격 1·방어 1·가속 1 | 약: **Tank**(밀려나 진로를 못 막음) / 강: Dps |
| 신궁 | **백보 사격** - 사거리 7.0 이 Hex(5.0)보다 길고 후퇴 거리 3.5 로 더 멀리 달아난다. 관통 사격이 줄을 서 오는 몬스터를 한 번에 꿴다 | Kite row + `PenetratingArrow`(선 길이 11) | 궁수보다 거리를 더 벌려 몬스터 도달 시간이 길다 | 약: **Tank**·**Swarm**(관통·연사) / 강: 버티는 몬스터가 아닌 빠른 Phantom |
| 자객 | **그림자 사냥** - 사냥 반경 10.0 + 이탈 쿨 4.0 + 처치 시 스킬 쿨 70% 환급으로 먼 곳 Hex·Plague 를 먼저 지운다 | Skirmish row + `MoonlitBlink`(`killRefundFraction` 0.7) | 암살자보다 멀리·자주 뛴다. 포위 탈출이 잦다 | 약: **Dps**(원거리 딜러 Hex) / 강: 둥지에서 먼 곳이 아닌 근접 Tank |
| 장사 | **한 방망이 쓸기 + 밧줄 당기기** - 5마리까지 쓸고(반경 2.6), 6초 뒤에 밧줄로 5.0 안 몬스터를 모은 뒤 다시 쓴다 | Cleave row + `RopePull`(ChainPull 변형) | 광전사는 도약·갈고리·광란. 장사는 당김→쓸기 연계 | 약: **Swarm** / 강: Tank·Dps |
| 퇴마승 | **독경과 부적 결계** - 디버프를 건 몬스터를 2.5초간 끈질기게 응징하고 부적 결계(몬스터 이동 -40%)로 후반 버틴다 | Guard row 2.5 + `TalismanBarrier`(Sanctuary 변형) + `Exorcism` | 성기사보다 응징 시간이 길고 결계 감속이 더 강하다 | 약: **Debuff** / 강: Tank |

**신규 로직이 필요한 후보는 이번 범위에 넣지 않는다** (별도 승인 항목으로 분리, 자동 구현하지 않음):

| 후보 | 설명 | 필요한 신규 요소 | 이번 범위 |
|---|---|---|---|
| 별군관 "방패 파열" | 정면 피해를 흡수하다 방패가 깨지면 일정 시간 약해짐 | 영웅 피해 흡수 게이지(신규 로직) | 제외 |
| 신궁 "화살 위치 이동" | 사격 후 위치를 바꾸는 후퇴 사격 | 신규 AI 분기 | 제외 |
| 퇴마승 "둥지 봉인 부적" | 몬스터 둥지를 일시 봉인 | 신규 스테이지 규칙급 로직(금지) | 제외 |

---

## 2. 영웅 스킬 15개 (기존 스킬 클래스 재사용 변형)

### 2.1 구조 결정

- **추천안 (A)**: 새 `EHeroSkill` 값 15개를 `CommonEnum.cs` 의 `EHeroSkill` 끝에 덧붙이고(int 직렬화 순서 유지), `HeroSkillData.cs` 팩토리에 `case EHeroSkill.<새값>: return new <기존클래스>SkillData(entry.DisplayName, entry.Params);` 15줄을 더한다. `HeroSkill.json`·`HeroSkill_Param.json`·`HeroArchetype_Skill.json` 은 **스키마 불변, row 만 추가**. 신규 전투 로직 0.
- 대안 (B): `HeroSkill` 에 필수 필드 `skillType`(기존 클래스 지정)을 추가해 enum 증가를 없앤다. 장점: 향후 변형 추가가 데이터만으로 끝난다. 단점: `HeroSkill` 스키마 변경 + 기존 15행에 값 채움 + 팩토리 재작성 + 사용자 데이터 구조 승인 필요. 15개 변형으로는 이득이 작아(YAGNI) 제외.
- 비교 결론: A 는 스키마를 건드리지 않고 이전 챕터 확장(챕터 3~5 가 스킬을 `EHeroSkill` 로 추가)과 같은 방식이다.
- FX·컷인·아이콘은 변형이 베이스 클래스의 FX 를 그대로 쓴다(신규 FX 에셋 0). 시각 차별화는 후속 아트 작업(§5.4).
- **코드 접점 실측**: `EHeroSkill` 을 직접 참조하는 파일은 `CommonEnum.cs`(enum)·`HeroSkillData.cs`(팩토리 switch)·`HeroSkillDatabase.cs` 3개뿐이다. `HeroSkillDatabase` 는 ① `RequiredParams` 딕셔너리(`EHeroSkill` → 필수 paramKey 배열, 값마다 항목 필요) ② "EHeroSkill 전 값에 `HeroSkill` 행이 있고 nameKey 가 양수이며 `Strings_Ko` 에 존재" 검증을 가진다. 따라서 새 값 15개마다 `RequiredParams` 항목 1개(베이스 클래스와 같은 키 배열)와 `HeroSkill` 행·문구가 필요하다. FX·아이콘을 skillId 로 찾는 맵은 이 3개 파일 밖에서 발견되지 않았다(§14.5 에 접점 3곳을 명시).
- 영웅 스킬 피해는 스테이지 배율의 영향을 받지 않는 고정값이다(서방 스킬과 같은 규약, `chapter-5.md` §4 "처치 타수" 표가 스테이지 무관).
- 해금 게이트는 영웅 전원 HP **85% / 65% / 45%**(`HeroArchetype_Skill.hpFraction`, 기존과 같은 값 → R8 충돌 0).

### 2.2 스킬 표 (nameKey 1700~1714 배정, 1692~1829 구간이 `Strings_Ko` 에서 비어 있음을 확인)

**별군관 (Byeolgun)**

| phaseIndex | hpFraction | skillId (`EHeroSkill`) | nameKey / 표시명 | 베이스 클래스 | 파라미터 (`HeroSkill_Param`) |
|---|---|---|---|---|---|
| 1 | 0.85 | `ShieldRush` | 1700 방패 돌진 | DashStrike | damage 60 · cooldown 4 · dashLength 3 · coneHalfAngle 90 · knockbackStrength 2.5 · centroidRadius 5 |
| 2 | 0.65 | `GuardFormation` | 1701 방진 | Sanctuary | durationSec 5 · damageTakenMul 0.7 · radius 2.2 · monsterSpeedMul 0.85 · cooldown 16 · triggerMonsterCount 3 · triggerRadius 2.2 |
| 3 | 0.45 | `MilitaryCommand` | 1702 군령 | BloodFrenzy | durationSec 6 · attackCooldownMul 0.7 · damageTakenMul 1.1 · cooldown 20 · triggerMonsterCount 3 · triggerRadius 2.2 |

**신궁 (Singung)**

| phaseIndex | hpFraction | skillId | nameKey / 표시명 | 베이스 클래스 | 파라미터 |
|---|---|---|---|---|---|
| 1 | 0.85 | `PenetratingArrow` | 1703 편전 관통 | PiercingShot | damage 75 · cooldown 4 · lineLength 11 · lineHalfWidth 0.6 · knockbackStrength 0.5 · centroidRadius 10 |
| 2 | 0.65 | `ArrowBarrage` | 1704 비전 연사 | ArrowVolley | damagePerTick 40 · tickCount 5 · tickIntervalSec 0.4 · radius 2.8 · cooldown 9 · targetSearchRadius 8 |
| 3 | 0.45 | `WindStep` | 1705 바람 걸음 | Evade | damage 30 · cooldown 10 · leapDistance 5 · leapDurationSec 0.25 · blastRadius 2 · knockbackStrength 2.5 · triggerMonsterCount 3 · triggerRadius 2 |

**자객 (Jagaek)**

| phaseIndex | hpFraction | skillId | nameKey / 표시명 | 베이스 클래스 | 파라미터 |
|---|---|---|---|---|---|
| 1 | 0.85 | `MoonlitBlink` | 1706 달그림자 베기 | ShadowStrike | damage 120 · cooldown 6 · blinkRange 10 · minBlinkDistance 2.5 · arriveOffset 1.2 · invulnerableSec 0.3 · killRefundFraction 0.7 |
| 2 | 0.65 | `DaggerDance` | 1707 비수 난무 | BladeWhirl | damagePerTick 35 · tickCount 5 · tickIntervalSec 0.25 · radius 2.4 · cooldown 9 · damageTakenMul 0.7 · triggerMonsterCount 2 · triggerRadius 2.4 |
| 3 | 0.45 | `FogBomb` | 1708 연막탄 | SmokeBomb | radius 3 · durationSec 3 · monsterSpeedMul 0.6 · monsterRangeMul 0.5 · monsterMinRange 0.8 · cooldown 12 · triggerMonsterCount 4 · triggerRadius 2.4 |

**장사 (Jangsa)**

| phaseIndex | hpFraction | skillId | nameKey / 표시명 | 베이스 클래스 | 파라미터 |
|---|---|---|---|---|---|
| 1 | 0.85 | `GroundSlam` | 1709 땅울림 | CrushingLeap | damage 95 · cooldown 7 · leapRange 8 · minLeapDistance 3 · leapDurationSec 0.3 · invulnerableSec 0.3 · slamRadius 2.8 · knockbackStrength 1.5 · clusterRadius 2.4 |
| 2 | 0.65 | `RopePull` | 1710 밧줄 당기기 | ChainPull | damage 40 · cooldown 10 · pullRadius 5 · maxTargets 6 · pullToDistance 1.6 · pullDurationSec 0.4 · triggerMonsterCount 4 · triggerRadius 5 |
| 3 | 0.45 | `DrunkenFury` | 1711 취권 광란 | BloodFrenzy | durationSec 6 · attackCooldownMul 0.6 · damageTakenMul 1.2 · cooldown 18 · triggerMonsterCount 3 · triggerRadius 2.2 |

**퇴마승 (Toemaseung)**

| phaseIndex | hpFraction | skillId | nameKey / 표시명 | 베이스 클래스 | 파라미터 |
|---|---|---|---|---|---|
| 1 | 0.85 | `StaffStrike` | 1712 석장 일격 | JudgmentHammer | damage 100 · cooldown 6 · radius 2.6 · stunSec 0.8 · castRange 5 |
| 2 | 0.65 | `Exorcism` | 1713 정화 독경 | PurifyingLight | triggerDebuffCount 2 · healPercent 0.08 · cooldown 12 |
| 3 | 0.45 | `TalismanBarrier` | 1714 부적 결계 | Sanctuary | durationSec 6 · damageTakenMul 0.6 · radius 2.8 · monsterSpeedMul 0.6 · cooldown 18 · triggerMonsterCount 3 · triggerRadius 2.8 |

검산: 파라미터 row 수 = 별군관 6+7+6=19, 신궁 6+6+8=20, 자객 7+8+8=23, 장사 9+8+6=23, 퇴마승 5+3+7=15, 합계 19+20+23+23+15=100 행(`HeroSkill_Param` 추가분). `HeroSkill` 추가 15행, `HeroArchetype_Skill` 추가 15행(영웅당 phaseIndex 1~3).

- 퇴마승 `Exorcism` 은 성기사 `PurifyingLight` 와 같은 수치다(정화 조건은 대상 시한 디버프 2종 이상, 신앙의 가호 동치 패시브 `DebuffResist` 값도 같다). 퇴마승의 차이는 응징 시간 2.5 · 결계 감속 0.6 · 망치 변형의 큰 반경과 긴 기절이다.
- 동시 조건 시 자동 시전 우선순위는 기존 `HeroSkillRunner` 규약을 따른다(신규 로직 없음).

### 2.3 스킬 이름 문구 (`Strings_Ko` 1700~1714 신규 15행)

| id | 값 | id | 값 | id | 값 |
|---|---|---|---|---|---|
| 1700 | 방패 돌진 | 1705 | 바람 걸음 | 1710 | 밧줄 당기기 |
| 1701 | 방진 | 1706 | 달그림자 베기 | 1711 | 취권 광란 |
| 1702 | 군령 | 1707 | 비수 난무 | 1712 | 석장 일격 |
| 1703 | 편전 관통 | 1708 | 연막탄 | 1713 | 정화 독경 |
| 1704 | 비전 연사 | 1709 | 땅울림 | 1714 | 부적 결계 |

---

## 3. 난이도 곡선과 스테이지 표

### 3.1 곡선의 새 문제와 결정 (이 기획의 최대 가정)

- **문제**: 챕터 5 의 5-5 는 eq 2.70(= 260초 x `M_ref` 1.35 / 130)이다. `M_ref` 1.35 는 `chapter-system.md` §0.4 가 정한 상점 효과 최대(+35%)의 100% 소진 시점이고, 상한 `C(130)` = 270 x 1.35 / 130 = 2.80 이다. 목표 클리어 시간도 5분(300초) 제한과 보스 밴드 210~270초에 막혀 있다. 즉 챕터 6 이후를 서방 도출식 그대로 이으면 **eq 가 2.80 위로 올라갈 수 없어 톱니의 골과 보스가 겹친다**.
- **사실**: `M_ref` 정의 당시에는 상점 육성만 있었다. 이후 승격으로 플레이어에게는 상점 위에 **몬스터 등급 2~5**(HP·공격 x1.10/1.22/1.36/1.52, `Grade.json`), **각성석·달빛 인장·심연 결정 육성**(`monster-growth-currencies.md`), **유물 4칸 장착**(`relic-rework.md`)이 더해졌다. 동방 5챕터는 이 확장 육성을 전제로 하는 상위 구간이다.
- **대안 비교**

| 안 | 내용 | 평가 |
|---|---|---|
| **A. `M_ref` 를 1.35 위로 연장 - 추천** | `M_ref(N) = 1.35 + 0.01 x (N - 25)`. 6-1(N=26) 1.36 … 10-5(N=50) 1.60. 서방 5챕터와 같은 +0.01/스테이지 간격 | 서방 도출식·톱니 구조를 그대로 쓴다. 1.60 은 "상점 만렙 위 확장 육성이 +25% 환산 압력을 더 준다" 는 가정(§3.2). 군주 등급 단독 배율 x1.52 보다 작으므로 보수적 |
| B. `M_ref` 1.35 고정 + eq ≤ 2.80 | 동방을 서방 상한 안에 가둔다 | 6-5 부터 eq 가 상한에 붙어 챕터 S1·보스 곡선이 평평해진다(톱니 소실). 확장 육성을 쓰는 상위 플레이어에겐 쉬움 |
| C. `M_ref` +0.02/스테이지 (1.37 → 1.85) | 가파르게 | 10-5 eq 3.77, `ruleFactor` 포함 시 hpMult 가 크게 올라 Hard(x1.30 HP)에서 초과 위험. 5분 제한 안에서 목표시간 달성 확률이 낮음 |

- **결정(A)**: 서방은 위 도출식 그대로 보존하고 동방만 `M_ref` 를 연장한다. **사용자 선택 필요**: 1.60 이라는 상한(= 서방 대비 +25% 확장 육성 가정)을 승인해 주세요. 어긋나면 `M_ref` 한 줄(§3.2 식)만 바꿔 25행을 일괄 재산출한다.
- **가정 진행도**: 10-5 의 목표시간 265초는 "5-5 클리어자가 동방 진입 후 몬스터 4종족 이상 3등급 이상 · 각성 Lv2 이상 · 유물 2칸 장착" 수준에서 달성된다고 본다. 이 진행도는 qa-simulator 게이트(§12.2)의 봇 프로파일 P1~P3 로 쓰고 결과로 `M_ref` 를 재산출한다(수치 확정 전까지 25행은 초안).

### 3.2 도출식과 입력

```
eqRaw(N)          = targetClearSec(N) x M_ref(N) / T1            (T1 = 130)
hpMultiplier(N)   = round2( eqRaw(N) / ( archetype.hpScale x ruleFactor(N) ) )
eq(N)             = round2( eqRaw(N) )
M_ref(N)          = 1.35 + 0.01 x (N - 25)                       (N = 선형 스테이지 번호 26~50)
```

| 입력 | 값 |
|---|---|
| `targetClearSec` S1~S5 (모든 동방 챕터 공통) | 180 / 200 / 220 / 240 / 265 (5-5 의 260 대비 보스 +5, 5분 제한까지 35초 여유, 보스 밴드 210~270 안) |
| `hpScale` | 별군관 1.15 / 신궁 0.85 / 자객 0.75 / 장사 1.40 / 퇴마승 1.20 |
| `ruleFactor` | §4.3 |
| `powerMultiplier` | 챕터 S1 = 1.50 / 1.60 / 1.70 / 1.80 / 1.90, 챕터 안 증가 +0.10 / +0.15 / +0.15 / +0.15 (서방 5챕터와 같은 패턴) |

### 3.3 스테이지 표 (`Stage.json` 추가 25행)

`heroScale`: x-1~x-4 는 1.0, x-5 는 서방 대응 영웅과 같은 값(별군관 1.40 / 신궁 1.25 / 자객 1.20 / 장사 1.35 / 퇴마승 1.30). `heroTier`: x-1~x-5 = 0~4.

| 선형 | 스테이지 | 스테이지명 (nameKey) | targetClearSec | M_ref | eq | ruleFactor | **hpMultiplier** | **powerMultiplier** | 실효 공격력(영웅 기본 50 기준) | heroScale / heroTier |
|---|---|---|---|---|---|---|---|---|---|---|
| 26 | 6-1 | 닫힌 광화문 (1151) | 180 | 1.36 | 1.88 | 1.000 | **1.64** | **1.50** | 68 | 1.0 / 0 |
| 27 | 6-2 | 근정전 월대 (1152) | 200 | 1.37 | 2.11 | 1.139 | **1.61** | **1.60** | 72 | 1.0 / 1 |
| 28 | 6-3 | 경회루 연못가 (1153) | 220 | 1.38 | 2.34 | 1.115 | **1.82** | **1.75** | 79 | 1.0 / 2 |
| 29 | 6-4 | 사정전 회랑 (1154) | 240 | 1.39 | 2.57 | 1.074 | **2.08** | **1.90** | 86 | 1.0 / 3 |
| 30 | 6-5 | 빈 어좌의 별군관 (1155) | 265 | 1.40 | 2.85 | 1.091 | **2.27** | **2.05** | 92 | 1.4 / 4 |
| 31 | 7-1 | 솔숲 오솔길 (1161) | 180 | 1.41 | 1.95 | 1.000 | **2.30** | **1.60** | 72 | 1.0 / 0 |
| 32 | 7-2 | 안개 낀 활터 (1162) | 200 | 1.42 | 2.18 | 1.000 | **2.57** | **1.70** | 77 | 1.0 / 1 |
| 33 | 7-3 | 과녁 언덕 (1163) | 220 | 1.43 | 2.42 | 1.073 | **2.65** | **1.85** | 83 | 1.0 / 2 |
| 34 | 7-4 | 달빛 정자 (1164) | 240 | 1.44 | 2.66 | 1.174 | **2.66** | **2.00** | 90 | 1.0 / 3 |
| 35 | 7-5 | 신궁의 백보 과녁 (1165) | 265 | 1.45 | 2.96 | 1.124 | **3.09** | **2.15** | 97 | 1.25 / 4 |
| 36 | 8-1 | 홍등 골목 (1171) | 180 | 1.46 | 2.02 | 1.000 | **2.70** | **1.70** | 64 | 1.0 / 0 |
| 37 | 8-2 | 장터 뒷길 (1172) | 200 | 1.47 | 2.26 | 1.079 | **2.79** | **1.80** | 68 | 1.0 / 1 |
| 38 | 8-3 | 주막 지붕 (1173) | 220 | 1.48 | 2.50 | 1.000 | **3.34** | **1.95** | 73 | 1.0 / 2 |
| 39 | 8-4 | 비밀 객잔 (1174) | 240 | 1.49 | 2.75 | 1.077 | **3.41** | **2.10** | 79 | 1.0 / 3 |
| 40 | 8-5 | 그림자 시전 (1175) | 265 | 1.50 | 3.06 | 1.124 | **3.63** | **2.25** | 84 | 1.2 / 4 |
| 41 | 9-1 | 산성 성문 (1181) | 180 | 1.51 | 2.09 | 1.000 | **1.49** | **1.80** | 59 | 1.0 / 0 |
| 42 | 9-2 | 연무장 모래판 (1182) | 200 | 1.52 | 2.34 | 1.064 | **1.57** | **1.90** | 62 | 1.0 / 1 |
| 43 | 9-3 | 무기고 앞마당 (1183) | 220 | 1.53 | 2.59 | 1.054 | **1.75** | **2.05** | 67 | 1.0 / 2 |
| 44 | 9-4 | 성곽 망루 (1184) | 240 | 1.54 | 2.84 | 1.028 | **1.98** | **2.20** | 72 | 1.0 / 3 |
| 45 | 9-5 | 대방망이 씨름판 (1185) | 265 | 1.55 | 3.16 | 1.124 | **2.01** | **2.35** | 76 | 1.35 / 4 |
| 46 | 10-1 | 일주문 (1191) | 180 | 1.56 | 2.16 | 1.000 | **1.80** | **1.90** | 81 | 1.0 / 0 |
| 47 | 10-2 | 천왕문 (1192) | 200 | 1.57 | 2.42 | 1.065 | **1.89** | **2.00** | 85 | 1.0 / 1 |
| 48 | 10-3 | 석탑 마당 (1193) | 220 | 1.58 | 2.67 | 1.077 | **2.07** | **2.15** | 91 | 1.0 / 2 |
| 49 | 10-4 | 무너진 대웅전 (1194) | 240 | 1.59 | 2.94 | 1.160 | **2.11** | **2.30** | 98 | 1.0 / 3 |
| 50 | 10-5 | 퇴마승의 금당 (1195) | 265 | 1.60 | 3.26 | 1.157 | **2.35** | **2.45** | 104 | 1.3 / 4 |

**검산** (비반올림 eqRaw → 분모 `hpScale x ruleFactor` → 비반올림 hpMult)

| 스테이지 | eqRaw = 목표 x M_ref / 130 | 분모 | hpMult 비반올림 → 표 |
|---|---|---|---|
| 6-1 | 180 x 1.36 / 130 = 244.8 / 130 = 1.8831 | 1.15 x 1.000 = 1.1500 | 1.6375 → 1.64 |
| 6-2 | 200 x 1.37 / 130 = 274 / 130 = 2.1077 | 1.15 x 1.139 = 1.3099 | 1.6091 → 1.61 |
| 6-3 | 220 x 1.38 / 130 = 303.6 / 130 = 2.3354 | 1.15 x 1.115 = 1.2823 | 1.8213 → 1.82 |
| 6-4 | 240 x 1.39 / 130 = 333.6 / 130 = 2.5662 | 1.15 x 1.074 = 1.2351 | 2.0777 → 2.08 |
| 6-5 | 265 x 1.40 / 130 = 371 / 130 = 2.8538 | 1.15 x 1.091 = 1.2547 | 2.2747 → 2.27 |
| 7-1 | 180 x 1.41 / 130 = 253.8 / 130 = 1.9523 | 0.85 x 1.000 = 0.8500 | 2.2968 → 2.30 |
| 7-2 | 200 x 1.42 / 130 = 284 / 130 = 2.1846 | 0.85 x 1.000 = 0.8500 | 2.5701 → 2.57 |
| 7-3 | 220 x 1.43 / 130 = 314.6 / 130 = 2.4200 | 0.85 x 1.073 = 0.9121 | 2.6533 → 2.65 |
| 7-4 | 240 x 1.44 / 130 = 345.6 / 130 = 2.6585 | 0.85 x 1.174 = 0.9979 | 2.6641 → 2.66 |
| 7-5 | 265 x 1.45 / 130 = 384.25 / 130 = 2.9558 | 0.85 x 1.124 = 0.9554 | 3.0939 → 3.09 |
| 8-1 | 180 x 1.46 / 130 = 262.8 / 130 = 2.0215 | 0.75 x 1.000 = 0.7500 | 2.6954 → 2.70 |
| 8-2 | 200 x 1.47 / 130 = 294 / 130 = 2.2615 | 0.75 x 1.079 = 0.8093 | 2.7947 → 2.79 |
| 8-3 | 220 x 1.48 / 130 = 325.6 / 130 = 2.5046 | 0.75 x 1.000 = 0.7500 | 3.3395 → 3.34 |
| 8-4 | 240 x 1.49 / 130 = 357.6 / 130 = 2.7508 | 0.75 x 1.077 = 0.8078 | 3.4055 → 3.41 |
| 8-5 | 265 x 1.50 / 130 = 397.5 / 130 = 3.0577 | 0.75 x 1.124 = 0.8430 | 3.6272 → 3.63 |
| 9-1 | 180 x 1.51 / 130 = 271.8 / 130 = 2.0908 | 1.40 x 1.000 = 1.4000 | 1.4934 → 1.49 |
| 9-2 | 200 x 1.52 / 130 = 304 / 130 = 2.3385 | 1.40 x 1.064 = 1.4896 | 1.5699 → 1.57 |
| 9-3 | 220 x 1.53 / 130 = 336.6 / 130 = 2.5892 | 1.40 x 1.054 = 1.4756 | 1.7547 → 1.75 |
| 9-4 | 240 x 1.54 / 130 = 369.6 / 130 = 2.8431 | 1.40 x 1.028 = 1.4392 | 1.9755 → 1.98 |
| 9-5 | 265 x 1.55 / 130 = 410.75 / 130 = 3.1596 | 1.40 x 1.124 = 1.5736 | 2.0079 → 2.01 |
| 10-1 | 180 x 1.56 / 130 = 280.8 / 130 = 2.1600 | 1.20 x 1.000 = 1.2000 | 1.8000 → 1.80 |
| 10-2 | 200 x 1.57 / 130 = 314 / 130 = 2.4154 | 1.20 x 1.065 = 1.2780 | 1.8900 → 1.89 |
| 10-3 | 220 x 1.58 / 130 = 347.6 / 130 = 2.6738 | 1.20 x 1.077 = 1.2924 | 2.0689 → 2.07 |
| 10-4 | 240 x 1.59 / 130 = 381.6 / 130 = 2.9354 | 1.20 x 1.160 = 1.3920 | 2.1088 → 2.11 |
| 10-5 | 265 x 1.60 / 130 = 424 / 130 = 3.2615 | 1.20 x 1.157 = 1.3884 | 2.3492 → 2.35 |

**실효 공격력 검산** (`ScaleHeroStat(50, powerScale, pm)`, round-half-up)

| 영웅 | 기준 50 x powerScale | pm 별 값 → 정수 |
|---|---|---|
| 별군관 0.90 → 45.0 | 1.50 / 1.60 / 1.75 / 1.90 / 2.05 | 67.5→68 / 72.0→72 / 78.75→79 / 85.5→86 / 92.25→92 |
| 신궁 0.90 → 45.0 | 1.60 / 1.70 / 1.85 / 2.00 / 2.15 | 72.0→72 / 76.5→77 / 83.25→83 / 90.0→90 / 96.75→97 |
| 자객 0.75 → 37.5 | 1.70 / 1.80 / 1.95 / 2.10 / 2.25 | 63.75→64 / 67.5→68 / 73.125→73 / 78.75→79 / 84.375→84 |
| 장사 0.65 → 32.5 | 1.80 / 1.90 / 2.05 / 2.20 / 2.35 | 58.5→59 / 61.75→62 / 66.625→67 / 71.5→72 / 76.375→76 |
| 퇴마승 0.85 → 42.5 | 1.90 / 2.00 / 2.15 / 2.30 / 2.45 | 80.75→81 / 85.0→85 / 91.375→91 / 97.75→98 / 104.125→104 |

기본 공격 DPS(쿨다운 반영, 표 값 / cooldown): 별군관 68 / 72 / 79 / 86 / 92, 신궁 72 / 77 / 83 / 90 / 97, 자객 91.4 / 97.1 / 104.3 / 112.9 / 120.0 (64/0.7, 68/0.7, 73/0.7, 79/0.7, 84/0.7), 장사 45.4 / 47.7 / 51.5 / 55.4 / 58.5 (59/1.3, 62/1.3, 67/1.3, 72/1.3, 76/1.3), 퇴마승 73.6 / 77.3 / 82.7 / 89.1 / 94.5 (81/1.1, 85/1.1, 91/1.1, 98/1.1, 104/1.1). 장사는 범위 베기로 최대 5마리에 2번째부터 x0.5 라 실질 화력이 높다.

### 3.4 톱니 곡선 점검

| 구간 | eq 배수 | 비고 |
|---|---|---|
| 챕터 S1 끼리 (서방 → 동방) | 1.00 → 1.25 → 1.44 → 1.60 → 1.71 → **1.88 → 1.95 → 2.02 → 2.09 → 2.16** | 단조 상승. 5→6 은 +0.17(동방 진입 도약: S1 목표 180 · M_ref 1.36), 이후 +0.07 씩 |
| 챕터 보스 끼리 | 1.98 → 2.28 → 2.45 → 2.55 → 2.70 → **2.85 → 2.96 → 3.06 → 3.16 → 3.26** | 단조 상승(+0.15 / +0.11 / +0.10 / +0.10 / +0.10). 마지막 보스(10-5)가 최고점 |
| 챕터 경계 하강 (이전 보스 → 다음 S1) | 5-5 2.70 → 6-1 1.88 (-30.4%) / 6-5 2.85 → 7-1 1.95 (-31.6%) / 7-5 2.96 → 8-1 2.02 (-31.8%) / 8-5 3.06 → 9-1 2.09 (-31.7%) / 9-5 3.16 → 10-1 2.16 (-31.6%) | 서방(Ch4→5 -32.9%)과 같은 -30%대 하강이 유지된다 |
| 챕터 안 | 6장 1.88 → 2.11 → 2.34 → 2.57 → 2.85, 7장 1.95 → 2.18 → 2.42 → 2.66 → 2.96, 8장 2.02 → 2.26 → 2.50 → 2.75 → 3.06, 9장 2.09 → 2.34 → 2.59 → 2.84 → 3.16, 10장 2.16 → 2.42 → 2.67 → 2.94 → 3.26 | 5챕터 모두 단조 증가 |

검산(하강률): (2.70 - 1.88) / 2.70 = 0.82 / 2.70 = 30.4%, (2.85 - 1.95) / 2.85 = 0.90 / 2.85 = 31.6%, (2.96 - 2.02) / 2.96 = 0.94 / 2.96 = 31.8%, (3.06 - 2.09) / 3.06 = 0.97 / 3.06 = 31.7%, (3.16 - 2.16) / 3.16 = 1.00 / 3.16 = 31.6%.

- raw `hpMultiplier` 가 챕터 안에서 비단조인 경우(6-1 1.64 → 6-2 1.61, 9-5 → 10-1 처럼 영웅이 바뀌면 낮아짐)는 `ruleFactor`·`hpScale` 이 분모에 있기 때문이다(`chapter-5.md` §5.3 와 같은 설명). 난이도는 raw 가 아니라 eq 로 판단한다.
- 분자 상한: `hpScale x hpMultiplier` 최대 = 3.26 / 1.157 = 2.82(10-5), 서방 가이드 3.5 미만. Hard(x1.30)에서는 2.82 x 1.30 = 3.67 로 3.5 를 넘는다. 이는 Easy 기준 도출식의 가이드이며 Hard 는 별도 게이트(§12 CH10)로 승률을 본다.
- 6-5 의 5분 제한 여유 35초는 서방(5-5 40초)보다 5초 짧다. 마지막 구간 시간은 qa 게이트 CH7 로 확인한다.

---

## 4. 챕터 6~10 규칙 배치 (신규 규칙 0종, 기존 6종 재배치)

### 4.1 배치 표

규칙 6종 = `HolySpring`(샘) · `DenseFog`(안개) · `SealedNest`(둥지 봉인) · `BossBulwark`(보스 결계) · `ArrowRain`(화살비) · `HunterTraps`(사냥꾼 덫). 각 챕터 S1 은 규칙 없음(영웅 학습 구간, 서방 5챕터 공통). 스테이지당 규칙 수는 서방 최대치(보스 2)를 지키되 **마지막 보스 10-5 만 3페이즈**다(추천안, 아래 대안 비교).
`SealedNest.lockedSpecies` 정수: Wisp 0 · Wraith 1 · Reaper 2 · Hex 3 · Plague 4 · Phantom 5.

| 스테이지 | 규칙 (ruleIndex 순, 트리거 hpFraction) | 의도 |
|---|---|---|
| 6-1 | 없음 | 별군관의 방진·밀치기 학습 |
| 6-2 | `SealedNest` Reaper(2), 해제 0.60 | 주력 딜러가 늦게 열려 시간 압박 (Dps 축 시험) |
| 6-3 | `HolySpring` | 중앙 끌림이 있는 별군관이 샘에 오래 머문다(체류율 0.6) → 처치 시간 압박 |
| 6-4 | `DenseFog` + `SealedNest` Wraith(1), 해제 0.55 | 안개로 원거리가 짧아지고 거대 몬스터가 늦게 열린다 |
| 6-5 | `BossBulwark` 0.75 + `ArrowRain` 0.35 | 방진 위에 결계가 겹쳐 중반 버티기, 후반 화살비가 모인 몬스터를 친다 |
| 7-1 | 없음 | 신궁의 거리 벌리기 학습 |
| 7-2 | `DenseFog` | 몬스터 사거리 x0.7 이라 신궁의 7.0 사거리 우위가 더 커진다 |
| 7-3 | `SealedNest` Wisp(0), 해제 0.60 | 버티는 몬스터가 늦게 열려 근접 접촉이 더 적다 |
| 7-4 | `HolySpring` + `SealedNest` Hex(3), 해제 0.55 | 신궁과 같은 원거리 몬스터(Hex)가 55% 까지 잠긴다 |
| 7-5 | `HunterTraps` 0.55 + `ArrowRain` 0.35 | 덫으로 몬스터가 영웅에게서 느려지고 후반 화살비가 필드를 훑는다 |
| 8-1 | 없음 | 자객의 이탈 학습 |
| 8-2 | `SealedNest` Hex(3), 해제 0.60 | 자객이 먼저 노리는 원거리 몬스터가 잠긴다 |
| 8-3 | `DenseFog` | 몬스터 사거리 단축 |
| 8-4 | `HolySpring` + `DenseFog` | 자객이 샘 구역을 지나가며 회복(체류율 0.4) |
| 8-5 | `ArrowRain` 0.55 + `HunterTraps` 0.35 | 화살비가 먼저 필드를 정리하고 후반 덫이 자객의 이탈 경로를 막는다 |
| 9-1 | 없음 | 장사의 군집 돌진 학습 |
| 9-2 | `HolySpring` | 샘 구역 |
| 9-3 | `SealedNest` Phantom(5), 해제 0.60 | 소형 다수가 늦게 열려 군집 베기 효율이 낮다 |
| 9-4 | `DenseFog` + `SealedNest` Plague(4), 해제 0.55 | 안개 + 디버퍼 봉인 |
| 9-5 | `HunterTraps` 0.75 + `ArrowRain` 0.35 | 덫으로 모은 몬스터를 장사가 쓸고, 후반 화살비가 필드를 훑는다 |
| 10-1 | 없음 | 퇴마승의 응징 학습 |
| 10-2 | `SealedNest` Wraith(1), 해제 0.60 | 거대 몬스터가 늦게 열린다 |
| 10-3 | `DenseFog` + `HolySpring` | 안개 + 샘 |
| 10-4 | `SealedNest` Reaper(2), 해제 0.55 + `DenseFog` | 주력 딜러 봉인 + 안개 |
| 10-5 | `ArrowRain` 0.75 → `HunterTraps` 0.55 → `BossBulwark` 0.35 (3페이즈) | 마지막 보스의 에스컬레이션 |

보스 5개의 페이즈 구성은 서방 5개(Ch1 결계 0.55 · Ch2 화살비 0.75+덫 0.35 · Ch3 결계 0.75+덫 0.35 · Ch4 결계 0.55+화살비 0.35 · Ch5 덫 0.75+결계 0.35)와 모두 다르다: 6-5 결계 0.75+화살비 0.35 · 7-5 덫 0.55+화살비 0.35 · 8-5 화살비 0.55+덫 0.35 · 9-5 덫 0.75+화살비 0.35 · 10-5 3페이즈.

**10-5 보스 페이즈 대안 비교** (사용자 선택 필요)

| 안 | 구성 | 평가 |
|---|---|---|
| **A. 3페이즈 `ArrowRain` 0.75 → `HunterTraps` 0.55 → `BossBulwark` 0.35 - 추천** | 규칙 3개, ruleFactor 1.157 | 마지막 보스 에스컬레이션이 분명하다. `chapter-4.md` 가 3페이즈를 기각한 사유(필드 점유 12마리 미만 위험, 추정 ruleFactor 확대)가 그대로 남으므로 게이트 CH4 에서 필드 점유 평균 12마리 이상을 확인하고 미달 시 B 로 되돌린다 |
| B. 2페이즈 `ArrowRain` 0.75 + `BossBulwark` 0.35 | 규칙 2개, ruleFactor 1.091 → hpMultiplier 2.35 대신 2.49(= 3.2615 / (1.20 x 1.091 = 1.3092) = 2.4912, round2 2.49) | 안전하다. 6-5 와 페이즈 순서가 반대라 복제는 아니다. 마감 서사가 약하다 |
| C. 2페이즈 `HunterTraps` 0.55 + `BossBulwark` 0.35 | 규칙 2개 | 서방 5-5(덫 0.75+결계 0.35)와 거의 같다 |

### 4.2 규칙 row 값 (`Stage_Rule*.json` 추가, 파라미터는 기존 승인값 그대로, 신규 키 없음)

| 규칙 | 파라미터 (`Stage_Rule_Param`) |
|---|---|
| `SealedNest` | `lockedSpecies` (위 정수), `unlockHpFraction` (해제 값) |
| `DenseFog` | `monsterRangeMul` 0.7, `minRange` 0.8 |
| `HolySpring` | `centerX` 0.0, `centerZ` 0.0, `radius` 3.0, `healPercentPerSec` 0.4, `activeSec` 8, `periodSec` 40, `firstActiveSec` 20 |
| `HunterTraps` | `trapCount` 6, `ringDistance` 3.5, `trapRadius` 1.2, `lifeSec` 12, `rearmSec` 15, `monsterSpeedMul` 0.5, `damagePerSec` 10 |
| `BossBulwark` | `damageTakenMul` 0.6, `durationSec` 15 |
| `ArrowRain` | `intervalSec` 10, `searchRadius` 8.0, `radius` 3.5, `tickCount` 4, `tickIntervalSec` 0.5, `damagePerTick` 50 |

- `Stage_Rule.json` 추가 32행(6-2~6-5 6행 · 7장 6행 · 8장 6행 · 9장 6행 · 10장 8행, 검산 6x4 + 8 = 32). `Stage_Rule_Trigger.json` 추가 11행(보스 2+2+2+2+3). 트리거는 0.75 / 0.55 / 0.35 만 쓴다(패시브 임계 0.9~0.1 · 스킬 0.85/0.65/0.45 와 0.05 이상 이격, 런 임계 검사 R8 통과).
- 같은 스테이지에 `SealedNest` 두 개를 두지 않는다(10-4 는 봉인 1 + 안개 1). 규칙 개수는 비보스 최대 2.
- 봉인 해제 0.60 은 패시브 임계와 같아 해제 효과(스폰 버스트)는 카드 팝업이 닫힌 뒤 처리한다(`chapter-system.md` E-4, 기존 동작). 0.55 는 어느 임계와도 같지 않다.
- 덫 감속 x0.5 와 결계·부적 감속 x0.6~0.85 가 겹치면 곱연산(엣지 E-3).

### 4.3 `ruleFactor` 산식 (dps-share 비중 `chapter-system.md` §4.1: Wisp 17.0% · Wraith 15.3% · Reaper 30.6% · Hex 18.3% · Plague 6.1% · Phantom 12.7%)

| 항목 | 산식 | 값 |
|---|---|---|
| 봉인 Reaper 0.60 | 1 / (1 - 30.6% x 0.40) = 1 / (1 - 0.1224) = 1 / 0.8776 | 1.139 |
| 봉인 Reaper 0.55 | 1 / (1 - 30.6% x 0.45) = 1 / (1 - 0.1377) = 1 / 0.8623 | 1.160 |
| 봉인 Wraith 0.60 | 1 / (1 - 15.3% x 0.40) = 1 / 0.93880 | 1.065 |
| 봉인 Wraith 0.55 | 1 / (1 - 15.3% x 0.45) = 1 / 0.93115 | 1.074 |
| 봉인 Wisp 0.60 | 1 / (1 - 17.0% x 0.40) = 1 / 0.9320 | 1.073 |
| 봉인 Hex 0.60 | 1 / (1 - 18.3% x 0.40) = 1 / 0.9268 | 1.079 |
| 봉인 Hex 0.55 | 1 / (1 - 18.3% x 0.45) = 1 / 0.91765 | 1.090 |
| 봉인 Phantom 0.60 | 1 / (1 - 12.7% x 0.40) = 1 / 0.9492 | 1.054 |
| 봉인 Plague 0.55 | 1 / (1 - 6.1% x 0.45) = 1 / 0.97255 | 1.028 |
| 안개 | 단독 미보정(1-3 선례) | 1.000 |
| 샘 개방 횟수 | floor((T - 20) / 40) + 1: T=200 → 5회 · T=220 → 6회 · T=240 → 6회. 1회 회복 = 0.4% x 8초 = 3.2% | - |
| 샘 체류율 | 별군관(중앙 끌림 있음, 기사와 같음) 0.6 · 신궁·자객·장사·퇴마승 0.4(서방 궁수·성기사 선례) | - |
| 샘 factor | 1 + 횟수 x 3.2% x 체류율 | 6-3: 1 + 6 x 3.2% x 0.6 = 1.1152 → 1.115 · 9-2: 1 + 5 x 3.2% x 0.4 = 1.064 · 7-4/8-4/10-3: 1 + 6 x 3.2% x 0.4 = 1.0768 → 1.077 |
| 결계 (보스 T=265) | 15초 x 40% 경감 x 후반 피격 가중 1.3 / 265 = 7.8 / 265 = 2.943% | 1.029 |
| 덫·화살비 | 각각 추정 6% (2-5·3-5·4-5·5-5 선례) | 1.06 |

| 스테이지 | 조합 산식 | ruleFactor |
|---|---|---|
| 6-2 | 봉인 Reaper 0.60 | 1.139 |
| 6-3 | 샘 | 1.115 |
| 6-4 | 안개 1.000 x 봉인 Wraith 0.55 1.074 | 1.074 |
| 6-5 | 결계 1.029 x 화살비 1.06 = 1.0907 | 1.091 |
| 7-2 / 7-1 | 안개 / 없음 | 1.000 |
| 7-3 | 봉인 Wisp 0.60 | 1.073 |
| 7-4 | 샘 1.0768 x 봉인 Hex 0.55 1.0897 = 1.1735 | 1.174 |
| 7-5 · 8-5 · 9-5 | 덫 1.06 x 화살비 1.06 = 1.1236 | 1.124 |
| 8-2 | 봉인 Hex 0.60 | 1.079 |
| 8-3 | 안개 | 1.000 |
| 8-4 | 샘 1.0768 x 안개 1.000 | 1.077 |
| 9-2 | 샘(T=200, 체류 0.4) | 1.064 |
| 9-3 | 봉인 Phantom 0.60 | 1.054 |
| 9-4 | 안개 x 봉인 Plague 0.55 | 1.028 |
| 10-2 | 봉인 Wraith 0.60 | 1.065 |
| 10-3 | 안개 x 샘 1.0768 | 1.077 |
| 10-4 | 봉인 Reaper 0.55 x 안개 | 1.160 |
| 10-5 | 화살비 1.06 x 덫 1.06 x 결계 1.0294 = 1.1566 | 1.157 |

> 덫·화살비·결계의 6% 와 샘 체류율은 **추정치**다(정량 모델 없음). 게이트 CH3·CH4 실측 뒤 도출식으로 재산출한다(규칙 구조·파라미터 불변).

---

## 5. 5단계 외형

### 5.1 현재 자산

`Assets/_Lair/Art/Sprites/Heroes2D/{Byeolgun,Singung,Jagaek,Jangsa,Toemaseung}_Sheet.png` 5장만 설치돼 있다(1단계, 6행 x 6열, 1152x1152, 셀 192, 행: 대기·이동·공격·피격·사망·등장, `hero-sheets.md` H1·H3 규격과 같음, 커밋 61f6ac7a). **없는 것**: 2~5단계 시트(`_Sheet_S2~S5`), 초상 `HeroIcons/{ID}.png`, 클립 9종 x 5, 컨트롤러 `{ID}_2D.controller` x 5, 프리팹 x 5, `{ID}_SheetSpec.json` x 5.

### 5.2 방안 비교

| 안 | 내용 | 장점 | 단점 |
|---|---|---|---|
| **A. 임시: 1단계 시트를 5슬롯 전부에 연결 + 보스 크기 - 추천** | 영웅 프리팹의 `_tier1Frames`~`_tier4Frames` 와 몸 시트에 같은 1단계 시트를 건다. `Stage.heroTier` 는 최종값 0~4 를 그대로 둔다. x-5 만 `heroScale`(1.2~1.4) | 정식 시트가 오면 **프리팹의 시트 참조 교체만** 하면 된다(JSON·스키마 불변). 코드 변경 0. 색 변경이 없어 "몬스터·영웅 원색 표시(2026-11-27)" 와 충돌 0 | 5판 내내 영웅 외형이 같다(보스만 큼) |
| B. 임시: 1단계 시트 + 단계별 색 보정(틴트) | 단계마다 몸 색을 곱한다 | 단계 구분 | **2026-11-27 원색 규칙 위반**(몸 색 변경 금지)이고 머티리얼·코드 변경이 필요. 제외 |
| C. 정식: 2~5단계 시트 20장 + 초상 | `hero-sheets.md` 와 같은 파이프라인(영웅 25종 방식)으로 시트 20장 제작 | 서방과 같은 품질 | 아트 작업 선행. 이번 구현 범위 밖(후속) |

- **추천: A 로 출시하고 C 는 후속 아트 작업으로 분리**한다. 정식 시트가 올 때마다 영웅 단위로 프리팹 참조를 바꿔 끼운다(챕터별 점진 교체 가능).
- 5단계 정식 시트 외형 요구(후속 아트 단계에서 확정): 단계마다 장식 추가(별군관 갑주 → 투구 깃·견갑, 신궁 화살통·각궁 장식, 자객 복면·망토, 장사 큰 방망이 가시·어깨 털, 퇴마승 염주·부적·후광), 5단계(보스)만 `ScaleMultiplier` 적용. 서방 `hero-sheets.md` 의 규약(대기 F0 bbox 높이를 1단계 월드 높이로 정규화 H9, 발광 없음 H7, 임포트 H12)을 따른다.

### 5.3 영웅 에셋 목록 (이번 구현 범위, 안 A 기준)

| 에셋 | 경로 | 수량 | 비고 |
|---|---|---|---|
| 시트 | `Art/Sprites/Heroes2D/{ID}_Sheet.png` | 5(설치됨) | 임포트 설정은 `hero-sheets.md` H12(Sprite Multiple · Bilinear · 밉맵 on · ASTC 6x6 · Max 2048), 슬라이스 `{ID}_Sheet_{0~35}` |
| 시트 규격 | `Art/Sprites/Heroes2D/{ID}_SheetSpec.json` | 5 | `hero-sheets.md` §10 구조(clips·strikeFrame·keyTimes). 안 A 에서 `tiers` 는 5슬롯 모두 `{ID}_Sheet` |
| 초상 | `Art/Sprites/HeroIcons/{ID}.png` | 5 | 192x192, 대기 F0 의 불투명 bbox 중심 정사각 크롭, 가장자리 여백 6%(= 11px). 스테이지 5판이 같은 초상을 쓴다 |
| 클립 | `Art/Animations/Heroes2D/{ID}_{Idle,Walk,Run,Slash01,Slash02,Stab,Hit,Death,Spawn}.anim` | 45 | `hero-sheets.md` §3.2 행 매핑·§5 키프레임 방식. 공격 3클립(Slash01·Slash02·Stab)은 같은 6프레임 |
| 컨트롤러 | `Art/Animations/Heroes2D/{ID}_2D.controller` | 5 | 서방 컨트롤러와 같은 파라미터(Speed·Attack·AttackVariant·Hit·Dead·Spawn) |
| 프리팹 | `Art/Characters/{ID}.prefab` | 5 | Addressable 주소 = `EHero` 값명(Rule 03 §2). 서방 영웅 프리팹의 Prefab Variant 로 만들면 AI·충돌체·그림자 설정을 상속 |
| 초상 SO 엔트리 | `HeroStageVariantConfig`(SO) | 25 | (6,1)~(10,5) `Portrait` = 해당 영웅 초상 |

- 공격 타이밍(서방 규약 재사용): strike 시각 = 별군관 0.5s(기사와 같음) · 신궁 0.3s(궁수) · 자객 0.2s · 장사 0.2s · 퇴마승 0.2s, 공격 락 해제 = 5명 모두 클립 `OnAttackEnd` 로컬 0.58s(`_attackEndFallback` 0.65). 타격 프레임은 공격 행 인덱스 3(F3, 게임 인덱스 15).
- 소스 시트의 방향은 오른쪽을 본다(flipX 규칙 불변).

### 5.4 후속 아트(이번 범위 밖, 승격 불필요한 기존 허용 범위 안)

2~5단계 시트 20장 · 초상 20장(`{ID}_S2~S5.png`) · 스킬 FX 변형(조선풍 부적·화살·연막) 은 "아트/에셋 작업 허용"(§8) 안에서 별도 작업으로 진행한다. 기존 영웅 시트 25종 교체와 같은 변환 도구(`hero-sheets.md` §3)를 쓴다.

---

## 6. 챕터 6~10 전투 배경

### 6.1 챕터 테마와 정식 배경 방향

| 챕터 | 이름 (nameKey) | 테마 문구 (themeTextKey) | 정식 배경 키(후속 아트, `EBackdrop` 추가) | 모티프 | 발광색 방향(색상각) |
|---|---|---|---|---|---|
| 6 | 한양 폐궁 (1006) | 무너진 궁궐의 방진 (1016) | `Battle_Backdrop_HanyangPalace` | 달밤의 경복궁 폐허, 청기와·단청 기둥·월대 석조 | 단청 홍 350° |
| 7 | 송림 활터 (1007) | 달빛 아래 각궁 (1017) | `Battle_Backdrop_PineArchery` | 솔숲 속 활터, 과녁 더미·정자·안개 | 청송 녹 135° |
| 8 | 한밤 저잣 (1008) | 홍등 아래 비수 (1018) | `Battle_Backdrop_NightMarket` | 홍등 매달린 저잣골목, 기와 지붕·주막 | 홍등 자홍 320° |
| 9 | 산성 연무장 (1009) | 산성의 큰 방망이 (1019) | `Battle_Backdrop_FortressYard` | 산성 성벽 안 연무장, 횃불·무기고·씨름판 | 남색 횃불 230° |
| 10 | 폐사 금당 (1010) | 마지막 독경 (1020) | `Battle_Backdrop_RuinedTemple` | 폐사지 대웅전·석탑·부적 줄, 금박 | 부적 자주 280° |

- 서방 5장 발광 색상각(155 / 95 / 260 / 14 / 200)과 25° 이상 이격을 모두 지키는 건 불가능하다(10색이 360°). 서방/동방이 월드맵에서 페이지로 나뉘므로 같은 페이지 안(동방 5장끼리)의 이격만 보장한다: 135 → 230(95°) → 280(50°) → 320(40°) → 350(30°). 정식 배경 제작 단계에서 확정한다.

### 6.2 임시 폴백 (이번 구현 범위) - 데이터만 사용

**추천안**: `Chapter.backdropKey` 에 **기존 `EBackdrop` 5종을 1:1 로 재사용**한다(틴트 없음, 신규 머티리얼·코드 0, 데이터 값 변경만).

| 챕터 | 임시 `backdropKey` | 선택 이유 |
|---|---|---|
| 6 한양 폐궁 | `Battle_Backdrop_ShadowCitadel` | 석조 성채 = 궁성 느낌이 가장 가깝다 |
| 7 송림 활터 | `Battle_Backdrop_DarkForest` | 숲 = 솔숲 |
| 8 한밤 저잣 | `Battle_Backdrop_EmberForge` | 주황 불빛 = 홍등 분위기 |
| 9 산성 연무장 | `Battle_Backdrop` | 지하 묘지의 돌바닥 = 연무장 |
| 10 폐사 금당 | `Battle_Backdrop_FrostCathedral` | 높은 대성당 천장 = 대웅전 |

- 대안: 전부 한 배경 재사용(5개 챕터가 같은 배경)은 챕터 정체성이 사라져 제외. 틴트(`SpriteRenderer.color` 곱)는 배경 머티리얼·코드 변경과 "공통 UI 아트 교체"·"씬 배경 HD 리뉴얼" 금지 범위(신규 레이어·머티리얼)에 걸려 제외.
- 정식 배경이 도착하면 `EBackdrop` 값 5개 추가 + `Chapter.backdropKey` 5값 교체 + Addressable 등록 + `Backdrop2D_SheetSpec.json` 엔트리 5개만 하면 된다(`scene-backgrounds.md` 규격).

---

## 7. 메타·보상·타 시스템 영향

### 7.1 난이도(Easy / Normal / Hard)

- `Difficulty.json`(난이도 0~2 의 HP x1.00/1.15/1.30 · 공격 x1.00/1.10/1.22), `Difficulty_Relic*`, `Difficulty_Awaken`, `Difficulty_TowerCrystal` 은 **난이도 키만 가지며 챕터·스테이지 키가 없다**(실측). 변경 없음.
- 해금 규칙(스테이지별 "Easy 클리어 → Normal, Normal 클리어 → Hard")·`MetaProfile` 의 스테이지별 최고 클리어 난이도(`GetMaxClearedDifficulty(linear)`)는 선형 번호 기반이라 26~50 에 그대로 적용된다.
- 도출식은 Easy 기준이다. Normal·Hard 의 영웅 HP·공격 배율은 위 곱연산이므로 10-5 Hard 의 실효 영웅 HP 배율 = 2.35 x 1.30 = 3.055(= hpMultiplier x Difficulty.hpMultiplier, 검산 2.35 x 1.30 = 3.055), 실효 공격 104 x 1.22 = 126.9 → `ScaleHeroStat` 이 난이도를 어떻게 곱하는지는 구현 확인 항목(§14.6). Hard 승률 목표는 게이트 CH10.
- 첫 클리어 각성석 지급·"첫 클리어 지급 기록"(MetaProfile v12)은 스테이지 번호별 기록이라 신규 26~50 은 미지급(0)으로 시작한다.

### 7.2 데일리 (제외 - 추천)

- **사실(R5)**: 행만 더하면 신규 영웅 5명이 데일리 풀에 자동 편입되고, 6-2~10-2 가 오늘의 영웅 기준 스테이지가 되며, 6~10 챕터 규칙이 데일리 규칙 후보(상시/페이즈 프리셋)에 들어간다. `HeroOfDay` 배치가 전원 바뀌어 현재 데일리 진행 중인 사용자에게도 영향이 간다.
- **추천 (A, 제외)**: `ChapterGate` 에 `DailyChapterLimit = 5` 를 두고 `DailyChallenge.LoadHeroes`·`LoadRules` 가 `chapterId > DailyChapterLimit` 챕터를 건너뛴다. 이유: ① 데일리 승격 문안이 "기존 영웅·스테이지 규칙·유물·카드 풀의 날짜 시드 재조합" 이라 신규 영웅 편입은 범위 해석이 모호하다. ② 데일리 밸런스는 게이트 DQ1~DQ5 로 확정한 상태이고 신규 영웅·`M_ref` 연장 스테이지가 들어가면 재검증이 필요하다. ③ 영웅 풀 확대가 다음 승격 후보로 남는다.
- 대안 (B, 포함): 풀 10명, 기준 스테이지 x-2 의 배율이 6-2(hp 1.61/atk 72)~10-2(1.89/85)까지 올라가 데일리 영웅 풀 안의 난이도 편차가 커지고(서방 1-2 hp 1.10/atk 55 ~ 5-2 hp 1.63/atk 64) 풀 확률이 바뀐다. 데일리 게이트 DQ 재측정이 필요하다.
- 대안 (C, 제한 포함): 신규 영웅 5명을 풀에 넣되 서방 기준 스테이지 배율을 쓴다 - 영웅 고유 스탯이 다르므로 별도 배율 표가 필요해 YAGNI.
- 결정: A. `DailyConfig.json` 변경 없음. 규칙 풀·영웅 풀 필터는 코드 1줄 수준이며 `ChapterGate.PlayableChapterCount` 와 무관한 별도 상수다.

### 7.3 무한의 탑 · 런 모드

- 탑(R6): `HeroArchetype_Tower.json` 에 신규 영웅 행을 만들지 않는다 → 탑 영웅 5명 그대로, 변경 없음. 신규 영웅의 탑 편입은 후속 승격 후보.
- 런 모드: 1-1~1-3 고정이며 `RunDatabase` 임계 충돌 검사(R8)만 신규 영웅 스킬·규칙 트리거에 대해 통과해야 한다(수치가 기존 승인값 0.85/0.65/0.45·0.75/0.55/0.35 라 통과).

### 7.4 보상·유물 드랍·도감

| 항목 | 처리 |
|---|---|
| 소울·XP | `SoulRewardCalculator` 는 스테이지를 입력으로 받지 않는다(R11) → 곡선 연장 없음. 후반 챕터는 같은 소울을 주므로 동방 25판은 "보상 대비 난이도 상승" 구조이며, 진행 동기는 각성석(Normal/Hard)·유물 드랍으로 이어진다. 챕터 보너스 소울 도입은 이 기획 범위 밖(YAGNI) |
| 유물 드랍 확률 (`Stage_Relic` 추가 25행) | 서방과 같은 패턴: 비보스 0.30, 보스(x-5) 0.60 (실측 20행 0.3 · 5행 0.6). 승리 정상, 패배 1/4 는 기존 규칙 |
| 유물 가중치 (`Relic_Drop` 추가 80행) | 유물 16종 x 신규 영웅 5명. 서방 대응 영웅의 가중치를 그대로 복제한다(별군관=기사 · 신궁=궁수 · 자객=암살자 · 장사=광전사 · 퇴마승=성기사). 이유: 드랍 구성이 직업 역할에 연동돼 있고 신규 가중치 설계는 `relic-rework.md` 의 qa 일괄 튜닝 대상이다 |
| 각성석·달빛 인장·심연 결정 | 난이도 키·콘텐츠 키 기반이라 변경 없음(§7.1) |
| 도감(몬스터) | 해금 조건 "전투에서 그 종족을 만난다" 는 스테이지 비의존이라 변경 없음. 몬스터 6종·등급·티어 불변(신규 몬스터 금지) |
| 도전과제 | `Achievement.json` condition 이 스테이지 비의존(R12). 챕터 6~10 클리어 도전과제는 이 기획에 넣지 않는다(YAGNI, 후속) |

### 7.5 기록·랭킹·리더보드

- 기록 팝업: `RecordsPopup.VisibleStageCount => StageProgress.MaxStage` 이므로 50행이 되고, 목록 스크롤 구조는 기존(`CHPoolingScrollView`)이라 코드 변경 없음. 행에 쓰이는 영웅 초상은 `HeroStageVariantConfig` 25엔트리가 필수(R9).
- 랭킹(스테이지별 최단 기록, Easy 한정)은 `StageLeaderboard.IsValidStage` 가 MaxStage 연동이라 클라이언트 제출·조회가 26~50 에서 자동 동작한다. **`RankingPopup` 의 스테이지 선택 UI 가 50칸을 수용하는지는 ui-layout-engineer 가 프리팹을 열어 확인**한다(§13 단계 4).
- **사용자(콘솔) 조치 필요**: Firestore 보안 규칙이 스테이지 번호 상한 25 를 하드코딩했을 수 있다(콘솔 소관, 이 레포 밖). 챕터 게이트를 올리기 전에 상한을 50 으로 확인해 주세요. 확인하지 않으면 26+ 제출이 서버에서 거부되어 랭킹 UX 에서 실패로 보인다.

---

## 8. 저장·클라우드 (MetaProfile)

| 항목 | 결정 | 근거 |
|---|---|---|
| 스키마 | **불변** (필드 추가 0) | 진행·기록·난이도 행 모두 선형 `int Stage` 기반(R13) |
| `CurrentVersion` | **15 유지 (추천)** | 필드 변경이 없고 `Apply` 가 `MaxStage` 클램프만 한다. 구버전(<15) 이행 규칙은 기존 그대로 |
| 신규 스테이지 진행 | 기존 값 보존, 26~50 은 미클리어(0) | `ClearedStage` 가 25 인 사용자는 챕터 6 이 자동 해금(5-5 클리어 = `ClearedStage` 25, R3). 서방 올클리어 전 사용자 전원이 대상 |
| 클라우드 복원 | 전체 대체(병합 없음, 기존 규칙). 복원 직후 같은 `Apply` 를 재적용 | 신규 필드 없음 → 호환 문제 없음 |
| `MaxStage` 상승 시점 | `Chapter.json` 행 수 로드 직후(`ConfigureChapterCount`) | 챕터 데이터 미로드 시점의 `Apply` 는 이미 `skipRange`/조기 반환으로 범위를 자르지 않는다(기존 방어) |

**버전 증가 대안 비교**

| 안 | 내용 | 평가 |
|---|---|---|
| **A. 15 유지 - 추천** | 변경 없음 | 필드가 없는 변경에 버전을 올리지 않는다(v6 은 필드 의미 변경이 있었다). 이행 코드 0 |
| B. 16 으로 올림(표식) | `Version = 16`, 이행 단계 없음 | 구앱(15)은 `Version > Current` 를 구분하는 코드가 없어(실측: `MetaProfileStore` 는 `Version < Current` 일 때만 이행) 보호 효과가 없다 |

**알려진 제약(사용자 확인)**: 구앱(MaxStage 25)이 설치된 기기가 신앱에서 올린 클라우드 세이브(`ClearedStage` > 25)를 복원하면 구앱이 `ClearedStage` 를 25 로 클램프하고 다음 백업에 그 값을 올릴 수 있다. 같은 계정으로 신앱·구앱을 번갈아 쓰는 경우에만 발생한다. 완화책은 앱 배포 순서(신앱 전량 업데이트 후 챕터 6 게이트 오픈)이며 코드 변경은 하지 않는다.

---

## 9. 월드맵 팝업 UI 확장

### 9.1 현재 구조 (실측)

`WorldMapPopup` 은 `WorldMapChapterTabView[] _tabs`(직렬화 5개)를 가지며 `WorldMapViewModel.ChapterSlotCount = 5` 만큼 탭 데이터를 만든다(`RebuildTabs`, 챕터가 없으면 "{0}장 ???" 자리 표시자). 탭 잠금 라벨: 준비 중(`StrNotReady`) · 잠김(`StrLocked`) · "{0}장은 {1}장 보스를 클리어하면 열립니다"(`StrChapterLockedHint`). 노드 5개는 챕터 안 스테이지(`StagesPerChapter`)다.

### 9.2 방안 비교

| 안 | 구성 | 장점 | 단점 |
|---|---|---|---|
| **A. 두 지역 페이지(서방 1~5 / 동방 6~10) - 추천** | 탭 레일 위에 지역 토글 2개(서방 대륙 / 동방). 각 페이지는 기존 5탭 위젯 재사용. 현재 선택 챕터가 속한 페이지로 자동 열림 | 기존 탭 5개·노드 5개 위젯·잔여 레이아웃 불변. 서방(서양)/동방(조선) 톤 분리가 UI 에서 읽힌다. 프리팹 변경은 토글 2개 + 페이지 라벨 | ViewModel 에 페이지 개념 추가 |
| B. 탭 10개 한 줄 스크롤 | 탭 레일을 스크롤 | 한 화면에 전체 | 탭 위젯 5→10 증설 + 레일 스크롤 구조 신설. 좁은 레일(팝업 좌측)에서 글자 가독성↓ |
| C. 챕터 페이징(◀ ▶) | 5탭 + 이전/다음 쪽 버튼 | 일반적 | 지역 구분이 없고 "6장이 어디 있는지" 발견성↓ |

### 9.3 추천안 A 상세

- **페이지**: `Page = (chapterId - 1) / 5` → 0(서방) 1(동방). `ChapterSlotCount` 는 5 로 유지하고 탭 슬롯 `slot` 에 페이지 오프셋을 더해 챕터를 정한다: `chapterId = Page * 5 + slot`.
- **초기 페이지**: 선택 스테이지의 챕터가 속한 페이지. 선택이 5-5 클리어 직후(`SelectedStage` 가 26 이 되는 경우)면 동방 페이지로 열린다.
- **현행 치수(실측, `.art-incoming/wm-set/APPLY_PLAN.md`)**: 패널 1136x640, 탭 200x84 5개(레일 472 = 84x5 + 간격 13x4), 지도 520x472, 상세 352x472, 규칙은 상세 패널의 한 덩어리 텍스트(`_detailRulesText`)로 표시된다(규칙 행 위젯 배열 없음 → 10-5 의 규칙 3개도 위젯 증설 없이 줄 수만 늘어난다. 상세 패널 규칙 영역 높이는 ui-visual-reviewer 가 3줄 기준으로 확인, §12.3).
- **지역 토글**: 위치 = 탭 레일(472) 위쪽 띠, 크기 200x36 제안(탭 간격 13 을 건드리지 않기 위해 레일 영역 밖에 둔다). 라벨 "서방 대륙 1~5" / "동방 6~10"(문구 id 1716·1717). 동방은 챕터 6 이 잠겨 있으면(5-5 미클리어) 라벨 옆에 잠금 표시를 달되 **선택은 가능**(미리 구경). 동방 페이지의 잠긴 탭은 기존 "{0}장은 {1}장 보스를 클리어하면 열립니다" 문구(`StrChapterLockedHint`)를 그대로 쓴다(6장은 5장 보스).
- **게이트 전 상태**: `ChapterGate.PlayableChapterCount` 가 5 인 동안 동방 6~10 탭은 기존 "준비 중"(`StrNotReady`, `IsLocked`) 로 표시된다(데이터를 먼저 넣고 단계별로 연다, §13).
- **스테이지 노드**: 선택 챕터의 5노드를 그대로 쓴다. 노드 색은 챕터별 포인트 색(서방 5 + 동방 5 = 10색, 목업 값 참조).
- **상세 패널**: 챕터명·영웅 이름(`StrThemeHero`), 규칙 목록, 최단 기록, 난이도 박스는 기존 그대로.
- **HeroSelectPopup**: 챕터별 5스테이지 영웅 초상(`StagesPerChapter` 루프)을 쓰는 기존 구조 그대로다. 코드는 챕터 ID 를 일반식으로 쓰므로 신규 영웅의 초상(25엔트리)만 채우면 된다.
- **마을 스테이지 캐러셀**(`VillageViewModel`): `ChapterGate.PlayableStageCount` 까지 ◀▶ 로 이동하며 게이트와 함께 25 → 50 이 된다.
- **프리팹 구조 변경**: `WorldMapPopup` 에 지역 토글 2개(버튼 2 + 선택 상태 표시) 위젯 추가. §11 개정안이 이 변경을 허용 범위에 명시한다(현재 공통 UI 아트 교체 항목은 프리팹 구조 변경을 금지하므로 필수 승인 항목).
- **UI 목업**: `.mockups/chapters-6-10-worldmap.html`(옻칠·놋쇠·단청 톤, 1280x720 기준, 페이지 토글·탭·노드 선택·진행도 시나리오 전환이 동작).

### 9.4 해금 흐름

| 상태 | 서방 페이지 | 동방 페이지 |
|---|---|---|
| 5-5 미클리어 | 정상 | 6~10 탭 잠김(6장 "5장 보스를 클리어하면 열립니다") |
| 5-5 클리어(`ClearedStage` 25) | 5장 전부 클리어 표시 | 6장 해금(6-1 노드 열림), 7~10 잠김 |
| 6-5 클리어 | 변화 없음 | 7장 해금. 이후 챕터 보스 클리어마다 다음 챕터 |
| 게이트(`PlayableChapterCount`)가 챕터 c 미만 | - | c 탭 "준비 중"(해금 조건을 충족해도 출격 불가) |

---

## 10. 데이터 구조표 (사용자 승인 게이트 - 필수 확인)

> Rule 02 §11-1 적용. **이 기획의 데이터 변경은 전부 기존 스키마에 row 를 추가하는 것이며 신규 스키마 0종, 필드 변경 0건이다.** 스키마가 바뀌는 항목은 없다. (구조 변경 후보 B안들은 §2.1·§7.2·§8 에서 제외로 정리했다.)

### 10.1 엔티티 / 관계 트리 (추가·변경 row 만)

```
Chapter (ChapterRow)           <- row 6~10 추가 (heroId, backdropKey = 임시 기존 5종 재사용)
 +-- Stage (StageRow)          <- (6,1)~(10,5) 25 row 추가
 |     +-- Stage_Rule / _Param / _Trigger   <- 32 / (규칙별 기존 키) / 11 row 추가 (§4)
 |     +-- Stage_Relic                      <- 25 row 추가 (필수, 누락 시 로드 오류, R7)
 +-- (Chapter.heroId) --> HeroArchetype (HeroArchetypeRow)  <- 5 row 추가
                           +-- HeroArchetype_Kite        <- Singung 1 row
                           +-- HeroArchetype_Skirmish    <- Jagaek 1 row
                           +-- HeroArchetype_Charge      <- Jangsa 1 row
                           +-- HeroArchetype_Cleave      <- Jangsa 1 row
                           +-- HeroArchetype_Guard       <- Toemaseung 1 row
                           +-- HeroArchetype_DebuffResist<- Toemaseung 1 row
                           +-- HeroArchetype_Skill       <- 15 row (영웅당 phaseIndex 1~3)
                           +-- Relic_Drop                <- 80 row (유물 16 x 영웅 5)
                           (HeroArchetype_Tower: 추가 없음 = 탑 제외)
HeroSkill (skillId PK)         <- 15 row 추가 --- HeroSkill_Param (skillId, paramKey) <- 100 row
SO(Object 참조): HeroStageVariantConfig  <- (6,1)~(10,5) 25 엔트리 (초상 Sprite)
Strings_Ko                     <- 문구 row 추가 (§10.3)
```

### 10.2 row 추가 목록 (스키마 불변 / 키 / 관계)

| JSON (EData 값명) | 추가 row 수 | 스키마 변경 | 키 · 외래키 | 비고 |
|---|---|---|---|---|
| `Chapter` | 5 | 없음 | PK chapterId. `heroId` → `HeroArchetype.heroId`(필수 1:1), `backdropKey` → `EBackdrop` | 행 수 10 → `MaxStage` 50 |
| `HeroArchetype` | 5 | 없음 | PK heroId, `aiType` → `EHeroAi` | §1.2 |
| `HeroArchetype_Kite` | 1 | 없음 | PK heroId(Singung) | 선택적 관계 |
| `HeroArchetype_Skirmish` | 1 | 없음 | PK heroId(Jagaek) | 선택적 관계 |
| `HeroArchetype_Charge` | 1 | 없음 | PK heroId(Jangsa) | 선택적 관계 |
| `HeroArchetype_Cleave` | 1 | 없음 | PK heroId(Jangsa) | 선택적 관계 |
| `HeroArchetype_Guard` | 1 | 없음 | PK heroId(Toemaseung) | 선택적 관계 |
| `HeroArchetype_DebuffResist` | 1 | 없음 | PK heroId(Toemaseung) | 선택적 관계 |
| `HeroSkill` | 15 | 없음 | PK skillId → `EHeroSkill`(값 15개 추가) | 값명 = skillId |
| `HeroSkill_Param` | 100 | 없음 | 복합 키 (skillId, paramKey) | §2.2 |
| `HeroArchetype_Skill` | 15 | 없음 | 복합 키 (heroId, phaseIndex), `skillId` → `HeroSkill.skillId` | `hpFraction` 0.85/0.65/0.45 |
| `Stage` | 25 | 없음 | 복합 키 (chapterId, stageIndex) | §3.3 |
| `Stage_Rule` | 32 | 없음 | 복합 키 (chapterId, stageIndex, ruleIndex) → `ruleId` (`EStageRule`) | §4.1 |
| `Stage_Rule_Param` | 규칙별 기존 키만 | 없음 | 복합 키 (chapterId, stageIndex, ruleIndex, paramKey) | §4.2 |
| `Stage_Rule_Trigger` | 11 | 없음 | 복합 키 (chapterId, stageIndex, ruleIndex) | 보스 페이즈만 |
| `Stage_Relic` | 25 | 없음 | 복합 키 (chapterId, stageIndex) | 0.3 x 20 + 0.6 x 5 |
| `Relic_Drop` | 80 | 없음 | 복합 키 (relicId, heroId) | 서방 대응 영웅 복제 |
| `Strings_Ko` | §10.3 | 없음 | PK id | 문구 |
| `HeroStageVariantConfig`(SO) | 25 엔트리 | 없음 | (ChapterId, StageIndex) | `Portrait` |

### 10.3 `Strings_Ko` id 배정 (기존 규칙: 챕터명 100x · 테마 101x · 영웅명 102x · 스테이지명 11x1~11x5 · 스킬명 1700~; 아래 id 는 실측으로 미사용 확인)

| 구분 | id | 값 |
|---|---|---|
| 챕터명 | 1006 / 1007 / 1008 / 1009 / 1010 | 한양 폐궁 / 송림 활터 / 한밤 저잣 / 산성 연무장 / 폐사 금당 |
| 테마 | 1016 / 1017 / 1018 / 1019 / 1020 | 무너진 궁궐의 방진 / 달빛 아래 각궁 / 홍등 아래 비수 / 산성의 큰 방망이 / 마지막 독경 |
| 영웅명 | 1026 / 1027 / 1028 / 1029 / 1030 | 별군관 / 신궁 / 자객 / 장사 / 퇴마승 |
| 스테이지명 6장 | 1151~1155 | 닫힌 광화문 / 근정전 월대 / 경회루 연못가 / 사정전 회랑 / 빈 어좌의 별군관 |
| 7장 | 1161~1165 | 솔숲 오솔길 / 안개 낀 활터 / 과녁 언덕 / 달빛 정자 / 신궁의 백보 과녁 |
| 8장 | 1171~1175 | 홍등 골목 / 장터 뒷길 / 주막 지붕 / 비밀 객잔 / 그림자 시전 |
| 9장 | 1181~1185 | 산성 성문 / 연무장 모래판 / 무기고 앞마당 / 성곽 망루 / 대방망이 씨름판 |
| 10장 | 1191~1195 | 일주문 / 천왕문 / 석탑 마당 / 무너진 대웅전 / 퇴마승의 금당 |
| 스킬명 | 1700~1714 | §2.3 |
| 지역 토글 라벨 (신규 UI 문구, §9) | 1716 / 1717 | 서방 대륙 1~5장 / 동방 6~10장 |

- 규칙명·규칙 설명·UI 기본 문구(1201~1206 · 1221~1226 · 1301~1337)는 기존 id 재사용. `StrChapterPlaceholder`("{0}장 ???")는 계속 보존한다.
- 1716·1717 도 1692~1829 구간(미사용 확인)에 둔다.

### 10.4 enum·에셋 키 (스키마가 아닌 코드 값)

| 대상 | 추가 | 파일 |
|---|---|---|
| `EHero` | `Byeolgun`, `Singung`, `Jagaek`, `Jangsa`, `Toemaseung` (기존 5값 뒤에 덧붙임, 값명 = `HeroArchetype.heroId` = 프리팹 Addressable 주소) | `CommonEnum.cs` |
| `EHeroSkill` | `ShieldRush`, `GuardFormation`, `MilitaryCommand`, `PenetratingArrow`, `ArrowBarrage`, `WindStep`, `MoonlitBlink`, `DaggerDance`, `FogBomb`, `GroundSlam`, `RopePull`, `DrunkenFury`, `StaffStrike`, `Exorcism`, `TalismanBarrier` (15값, 기존 15값 뒤에 덧붙임) | `CommonEnum.cs` |
| `EHeroAi`, `EStageRule` | 변경 없음 | - |
| `EBackdrop` | 변경 없음(임시 폴백). 정식 배경 도착 시 5값 추가 | - |

---

## 11. CLAUDE.md §8 개정안 초안 (승인 후 메인이 반영, 이 문서는 CLAUDE.md 를 수정하지 않음)

### 11.1 "챕터 구조 허용" 항목 교체 문안

> - **챕터 구조 허용 (2026-10-03 v0.3 승격, 2026-10-08 챕터 3, 2026-10-17 챕터 4, 2026-10-18 챕터 5, 챕터 6~10 추가: 승인일은 메인이 반영할 때 기입, 이 문안은 2026-12-02 초안) — 단 5챕터 x 5스테이지(Ch1~5)에 동방 5챕터(6~10, 선형 26~50)를 더한 범위에 한정** — 허용 범위는 ① 챕터/스테이지 JSON 데이터화와 진행 저장 일반화(선형 스테이지 번호) ② 스테이지 규칙 엔진(`IStageRule`) 및 규칙 6종 ③ 챕터별 영웅 직업(궁수·암살자·광전사·성기사) 신규 영웅 아트·스킬·AI ④ 챕터 월드맵 팝업(마을 HUD 안, `HeroSelectPopup` 확장) ⑤~⑦ 챕터 3~5 (이전 문안 유지) ⑧ **챕터 6~10(6-1~10-5) "동방 5장"**: 조선풍 신규 영웅 5명(별군관·신궁·자객·장사·퇴마승, **기존 `EHeroAi` 5종 재사용 — 신규 AI 0**), 영웅 스킬 15개(**기존 스킬 클래스 재사용 변형, 신규 스킬 로직 0, `EHero`·`EHeroSkill` 값 추가**), 영웅 시트·초상·클립·프리팹·챕터 배경(정식 도착 시 `EBackdrop` 값 추가), 스테이지·규칙 데이터(**기존 규칙 6종 재배치, 신규 규칙 0**), 보상 데이터(`Stage_Relic`·`Relic_Drop` 행 추가), 월드맵 **지역 페이지 확장**(서방 1~5 / 동방 6~10, `WorldMapPopup` 프리팹에 지역 토글 2개 추가와 `WorldMapViewModel` 페이지 개념 추가 — 이 팝업에 한한 구조 변경 허용), `ChapterGate`·`StageProgress` 의 챕터 수 연동, `MetaProfile` 은 **스키마·버전 불변(Version 15 유지)**, 데일리 영웅·규칙 풀은 챕터 5 이하로 제한하는 필터(`ChapterGate.DailyChapterLimit`)와 무한의 탑은 신규 영웅 비편입. 동방 곡선은 도출식의 `M_ref` 연장(1.36~1.60)을 쓰며 qa-simulator 게이트 CH1~CH10 으로 확정한다. **★ 목표, 신규 몬스터 6종, 신규 스테이지 규칙, 신규 영웅 AI, 신규 영웅 패시브·방패 게이지 같은 신규 전투 로직, 챕터 11 이상, 데일리·탑 영웅 풀 확대, 별도 메인 메뉴/세팅 화면은 개별 승격 전까지 금지.** 2~5단계 영웅 시트·초상·스킬 FX 변형(후속 아트)은 "아트/에셋 작업 허용" 으로 별도 진행한다. 세부는 `docs/design/chapters-6-10.md`.

### 11.2 부수 개정 (한 줄씩)

- "공통 UI 아트 교체 허용" 항목에 예외 한 줄: "`WorldMapPopup` 은 챕터 6~10 확장에 한해 지역 토글 위젯 추가(프리팹 구조 변경)를 허용한다."
- "데일리(일일 도전) 허용" 항목에 한 줄: "영웅·규칙 풀은 챕터 5 이하 챕터로 제한한다(챕터 6~10 편입은 별도 승격)."
- "무한의 탑 1차 허용" 항목은 변경 없음(신규 영웅 비편입을 §11.1 이 명시).
- §2 현재 단계의 서술에 한 줄: "챕터 구조는 5챕터(25스테이지)에서 10챕터(50스테이지)로 확장 중이다."

---

## 12. 검증 게이트

### 12.1 EditMode 불변식 (test-engineer, 데이터 로드 후 단위 테스트)

| # | 불변식 | 기대 |
|---|---|---|
| T1 | `Chapter.json` 행 수 · `StageProgress.MaxStage` | 10 · 50 (게이트를 올리는 단계에 맞춰 기존 `Chapter5OpenedWorldTests` 류 기대값 개정) |
| T2 | 챕터별 스테이지 수 | 챕터당 정확히 5(`ChapterDatabase` 검증), (chapterId, stageIndex) 중복 0 |
| T3 | 챕터-영웅 매핑 | 6→Byeolgun · 7→Singung · 8→Jagaek · 9→Jangsa · 10→Toemaseung, 각 `HeroArchetype` 존재, 영웅 ID 중복 0, `aiType` 이 Melee/Kiter/Skirmisher/Charger/Guardian 순 |
| T4 | AI 관계 row 존재 | Kite=Singung, Skirmish=Jagaek, Charge/Cleave=Jangsa, Guard/DebuffResist=Toemaseung 에만, 그 외 영웅에 없음 |
| T5 | 규칙 ID 참조 무결성 | `Stage_Rule.ruleId` 가 `EStageRule` 6값 안, 스테이지 (c,s) 가 `Stage` 에 존재, `Stage_Rule_Trigger` 의 (c,s,i) 가 `Stage_Rule` 에 존재, `SealedNest.lockedSpecies` ∈ 0~5, 같은 스테이지에 `SealedNest` 2개 없음 |
| T6 | 트리거 이격 | 모든 `hpFraction` 이 패시브 임계(0.9~0.1)·스킬 해금(0.85/0.65/0.45)과 같지 않음(런 임계 검사 R8 통과) |
| T7 | 스킬 무결성 | `HeroArchetype_Skill` 의 skillId ∈ `HeroSkill`, `HeroSkill` 15행 ↔ `EHeroSkill` 값 일치, `HeroSkill_Param` 이 베이스 클래스가 읽는 키를 전부 가짐(누락 시 로드 오류), phaseIndex 1~3 연속·hpFraction 단조 감소 |
| T8 | 곡선 단조성 | 챕터 내 eq(= round2(target x M_ref / 130)) 단조 증가, 챕터 S1 eq 단조 증가, 챕터 보스 eq 단조 증가, 챕터 경계 하강률 25% 이상 35% 이하(표 30.4%~31.8%), 최대 eq 3.26 이하 |
| T9 | 실효 공격력 | `ScaleHeroStat(50, powerScale, pm)` 이 §3.3 표와 일치(25값) |
| T10 | 보상 데이터 | `Stage_Relic` 에 (6,1)~(10,5) 25행 전부, 비보스 0.3 · 보스 0.6, `Relic_Drop` 이 (유물 16 x 영웅 10) 전체 존재 |
| T11 | 초상·에셋 | `HeroStageVariantConfig` 에 (6,1)~(10,5) 25엔트리 `Portrait` 비어 있지 않음, 영웅 프리팹 5개가 Addressable 에 `EHero` 값명으로 등록 |
| T12 | 세이브 이행 | v15 프로필(`ClearedStage` 25)이 `Apply` 뒤 25 유지, `ClearedStage` 40·`StageRecords` 에 stage 50 이 MaxStage 50 에서 보존, MaxStage 25 상태에서 자르지 않음(조기 반환 경로), 구버전(v13) 프로필이 신규 챕터에서 오류 없이 이행 |
| T13 | 해금 | `IsChapterUnlocked(6, 25)` true, `IsChapterUnlocked(6, 24)` false, `IsChapterUnlocked(7, 29)` false · `(7, 30)` true |
| T14 | 게이트 | `ChapterGate.PlayableChapterCount` 증분별로 `IsStagePlayable(26)` 등이 올바름 |
| T15 | 데일리 격리 | 필터 적용 시 `DailyChallenge.HeroIds` 가 5명(Knight~Paladin), 데일리 규칙 풀에 챕터 6~10 규칙 0개, 필터 도입 전후 같은 날짜의 `HeroOfDay` 가 동일 |
| T16 | 탑 격리 | `TowerDatabase.HeroCount` 가 5 그대로 |
| T17 | 월드맵 VM | 페이지 0·1 의 탭 5개 구성, 선택 챕터가 동방이면 초기 페이지 1, 페이지 전환이 선택 챕터를 바꾸지 않음, 게이트 5 에서 동방 탭 `IsLocked`/준비 중 라벨 |
| T18 | 랭킹·기록 | `StageLeaderboard.IsValidStage(50)` true · `(51)` false, `RecordsPopup.VisibleStageCount` 50 |

### 12.2 qa-simulator 게이트 (수치 확정 게이트, 모든 수치는 초안)

봇 프로파일(상점 만렙 위 확장 육성 가정): **P1**(5-5 직후) = 몬스터 6종 2~3등급 혼합 · 각성 Lv0~1 · 유물 장착 0~1칸, **P2**(중간) = 4종 이상 3등급 이상 · 각성 Lv2 · 유물 2칸, **P3**(상위) = 전종 4등급 이상 · 각성 Lv3 이상 · 유물 4칸. 챕터별 대표 프로파일: 6장 P1, 7·8장 P2, 9·10장 P3. 카드 선택·편성은 기존 봇 정책. Easy 기준.

| 게이트 | 대상 | 지표 | 통과 범위 | 어긋나면 조정하는 값 |
|---|---|---|---|---|
| CH1 | 6-1 (P1) | 승률 · 평균 클리어 시간 | 승률 70~85%, 시간 `targetClearSec`(180) ±15% | 6-1 `hpMultiplier` |
| CH2 | 각 챕터 S1~S4 (챕터 대표 프로파일) | 스테이지별 승률 · 평균 클리어 시간 | 시간 target ±15%, 승률이 챕터 안에서 비증가 | 해당 스테이지 `hpMultiplier` (도출식 재산출) |
| CH3 | 보스 6-5·7-5·8-5·9-5 첫 도전 | 승률 · 보스 구간 시간 | 승률 40~50%, 보스 구간 210~270초 | 보스 `hpMultiplier`·`ruleFactor` |
| CH4 | 10-5 (P3) | 승률 · 3페이즈 필드 점유 | 승률 35~50%, 페이즈 중 필드 평균 몬스터 12마리 이상 | 미달 시 §4.1 B 안 전환 후 재측정 |
| CH5 | 영웅 정체성 — 영웅별 빌드 승률(Tank·Dps·Swarm·Debuff) | §1.4 의 약한 축 승률이 챕터 평균보다 낮고 강한 축이 높다. 어느 축도 평균의 0.5배 미만이 아니다(죽은 빌드 방지). 서방 대응 영웅과 같은 약한 축이 겹쳐도 승률 차이가 5%p 이상 나는 축이 영웅당 1개 이상 | 스킬·AI row 수치 |
| CH6 | 스킬 발동 통계 | 영웅 스킬 15개 각각 판당 발동 1회 이상인 비율 80% 이상, 퇴마승 `Exorcism` 판당 평균 0.5회 이상 | 스킬 trigger 값(예: `triggerMonsterCount`) |
| CH7 | 마지막 구간 시간 | 승리 판의 보스전 종료 시각이 5분 제한까지 평균 25초 이상 남는다(특히 6-5·10-5 의 결계+영웅 방어 스킬 겹침) | 결계 `durationSec`·보스 `hpMultiplier` |
| CH8 | Normal 승률 | 동방 전 스테이지 Normal 승률이 Easy 의 0.6배 이상 | `Difficulty` 는 건드리지 않고 `M_ref` 재산출 |
| CH9 | 진행 속도 | P1 이 6-1 에서 10-5 까지 도달하는 판 수 중앙값(성장 포함 시뮬) 40~80판, 각 챕터에서 막히는 판 수 중앙값 8판 이하 | `M_ref` 연장 기울기(0.01) |
| CH10 | Hard 승률 | 동방 보스 Hard 승률 5~25%(P3), 10-5 Hard 승률 0~10%. Hard 10-5 실효 영웅 HP 가 서방 Hard 5-5 의 1.2배 이내 | `M_ref` 상한 1.60 |

### 12.3 시각·UI 검증 (메인 + ui-visual-reviewer)

- 월드맵 팝업: 서방/동방 토글, 동방 6~10 탭(준비 중·잠김·열림 3상태), 노드 5개, 영웅 초상(임시 5장), 규칙 텍스트(10-5 는 3줄, 현행 최대 2줄) 가독성·영역 넘침, 전투 HUD 의 규칙·페이즈 표시가 규칙 3개를 가정하지 않는지, 글자 넘침(챕터명 최장 "산성 연무장" 6자·"송림 활터"). 팝업 크기 규격(`ui-art-refresh.md` §4.4) 유지.
- 영웅 5명: 대기·이동·공격·피격·사망·등장 6상태가 시트 행과 일치(`PlayDriver` 스위프 + 캡처), 공격 strike 이벤트 타이밍, 보스 `heroScale` 충돌체 확인.
- PlayDriver 스위프(Rule 05): 월드맵 신규 버튼(지역 토글)은 제외 목록 불필요(저장·서버 쓰기 없음). 동방 출격 버튼은 스위프가 의도적으로 제어하는 진입이라 기존 제외 목록 규칙을 따른다.

---

## 13. 구현 단계 분할 (제안)

| 단계 | 담당 | 내용 | 게이트(게이트 상수) | 선행 |
|---|---|---|---|---|
| 0 | 사용자 | §11 개정안 승인 + §3.1 `M_ref` 연장 승인 + §7.5 Firestore 상한 확인 | - | - |
| 1 | gameplay-programmer | 코드: `EHero`·`EHeroSkill` 값 추가, `HeroSkillData` 팩토리 15 case, `ChapterGate.DailyChapterLimit` + `DailyChallenge` 필터, `WorldMapViewModel` 페이지 개념(`ChapterSlotCount` 는 페이지당 5), 7개 `EHero` 사용 파일 점검(R16). 데이터: §10.2 의 JSON row 전부(§3·§4 수치 그대로, 초안) | `PlayableChapterCount` 5 유지 | 승인 |
| 2 | test-engineer | §12.1 EditMode 테스트(서방 기대값 개정 포함) | - | 1 |
| 3 | 메인 + 사용자 | 영웅 에셋 파이프라인(§5.3): 초상 5·클립 45·컨트롤러 5·프리팹 5·SheetSpec 5·`HeroStageVariantConfig` 25엔트리 (ui 가 아닌 에셋 작업은 메인 지시로 에디터 툴 + gameplay-programmer) | - | 1 |
| 4 | ui-layout-engineer | `WorldMapPopup` 지역 토글 프리팹 배선(목업 승인 후), `RankingPopup` 스테이지 선택 50칸 수용 확인, 기록 팝업 50행 확인 | - | 1, 목업 승인 |
| 5 | code-reviewer → ui-visual-reviewer | 룰·기획서 일치 검토, 동방 페이지 캡처 검토 | - | 1~4 |
| 6 | qa-simulator | 게이트 CH1~CH10 시뮬 → 수치 재산출 보고 | 단계별 아래 | 1~3 |
| 7 | gameplay-programmer | 챕터 단위 개방: `PlayableChapterCount` 6 → 7 → 8 → 9 → 10 (각 챕터 게이트 통과 후 한 챕터씩) + 해당 단계 테스트 기대값 개정 | 6~10 | 6 |
| 8 | (후속 아트) | 2~5단계 영웅 시트·초상 20장·정식 배경 5장·스킬 FX 변형 → 프리팹 참조/데이터 키만 교체 | - | 7 |

- 단계 1~2 에서 `PlayableChapterCount` 를 5 로 두면 동방 탭은 "준비 중" 이라 사용자 영향이 없다. 단계 7 에서 챕터씩 연다.
- 스토어 출시 순서 권고: 서방 사용자 전원이 신앱으로 갱신한 뒤 챕터 6 을 연다(§8 제약).

---

## 14. 구현 요청사항 (gameplay-programmer 용 - 승인 후)

### 14.1 Enum
- `EHero` 에 `Byeolgun`, `Singung`, `Jagaek`, `Jangsa`, `Toemaseung` 추가(기존 값 뒤, int 직렬화 순서 유지).
- `EHeroSkill` 에 15값 추가(§10.4, 기존 값 뒤).
- `EHeroAi`·`EStageRule`·`EBackdrop` 변경 없음.

### 14.2 Interface
- 신규 Interface 없음. 기존 `IStageRule`·영웅 스킬 인터페이스 재사용.

### 14.3 에셋 키
- 영웅 프리팹 5개: `Art/Characters/Byeolgun.prefab` 등, Addressable 주소 = `EHero` 값명(Rule 03 §2). 서방 영웅 프리팹의 Prefab Variant 로 제작(Rule 04 §1).
- 시트·초상·클립·컨트롤러: §5.3 경로·파일명. `HeroStageVariantConfig` 25엔트리 추가(SO).

### 14.4 JSON·SO 스키마
- **신규 스키마 없음.** §10.2 의 모든 JSON 은 기존 row 클래스에 행만 추가한다. 새 행에도 첫 행 `_필드명` 주석 규약(Rule 02 §11-2)은 기존 파일이 이미 가졌으므로 추가 작업 없음. 줄바꿈·2칸 들여쓰기·한글 유니코드 비이스케이프를 지킨다.
- `Stage.json` 의 `heroScale`·`heroTier`(필수 1:1 직접 필드, 이미 존재), `Chapter.json` 의 `backdropKey` 는 §3.3·§6.2 값.

### 14.5 코드 연결점 (실측 위치)
- `HeroSkillDatabase.cs:47~63` `RequiredParams` 에 새 값 15개 항목 추가(각 값의 키 배열 = 아래 베이스 클래스의 키 배열 그대로).
- `CommonEnum.cs`(`EHero`·`EHeroSkill`), `HeroSkillData.cs:28~42`(팩토리 case 15줄 추가, `ShieldRush → DashStrikeSkillData`, `GuardFormation → SanctuarySkillData`, `MilitaryCommand → BloodFrenzySkillData`, `PenetratingArrow → PiercingShotSkillData`, `ArrowBarrage → ArrowVolleySkillData`, `WindStep → EvadeSkillData`, `MoonlitBlink → ShadowStrikeSkillData`, `DaggerDance → BladeWhirlSkillData`, `FogBomb → SmokeBombSkillData`, `GroundSlam → CrushingLeapSkillData`, `RopePull → ChainPullSkillData`, `DrunkenFury → BloodFrenzySkillData`, `StaffStrike → JudgmentHammerSkillData`, `Exorcism → PurifyingLightSkillData`, `TalismanBarrier → SanctuarySkillData`).
- 스킬이 영웅 직업 가정을 하는 지점(예: 스킬 FX 프리팹 키, `BattleController` 의 로드아웃 맵·`WarmVisual`, `chapter-5.md` §3.3 #8 이 지목한 영웅별 분기)에서 `EHero` 를 일반 처리하는지 점검하고 새 값 5개를 포함시킨다.
- `ChapterGate.cs`(`PlayableChapterCount` 단계 상승), `DailyChallenge.cs:171~220`(`LoadHeroes`·`LoadRules` 에 `DailyChapterLimit` 필터), `WorldMapViewModel.cs`(`ChapterSlotCount`·`RebuildTabs`·`RebuildNodes`·`SelectChapter` 페이지 개념), `WorldMapPopup.cs`(지역 토글 배선), `RankingPopup.cs`.
- 영웅 프리팹 컴포넌트(서방 프리팹과 같은 구성): `AutoCombatAI`(aiType 별 설정 주입), `HeroAttackGate`, 몸 렌더러 + 오버레이(`MonsterTierOverlay`) 5슬롯, 그림자, 콜라이더.

### 14.6 구현 중 확인할 항목 (결정이 아니라 사실 확인)
- 난이도 배율이 `ScaleHeroStat` 에서 어느 단계에 곱해지는지(§7.1 의 Hard 실효 공격 계산용).
- `Relic_Drop` 검증이 (유물, 영웅) 전수 존재를 요구하는지(요구하지 않아도 80행은 추가한다).
- `TowerFloorGenerator` 의 `GetHeroOfLinear` 사용이 신규 챕터 영웅으로 영향을 받는지(탑 영웅 풀은 `HeroArchetype_Tower` 로 제한됨, R6).
- 규칙 3개 스테이지(10-5)를 처리하는 전투 HUD 규칙/페이즈 표시와 `StageRuleRunner` 계열이 규칙 개수 상한을 갖는지(실측: `ChapterDatabase` 검증에는 스테이지당 규칙 수 상한이 없고 월드맵은 한 덩어리 텍스트다. 전투 HUD 는 미확인). 상한이 2 이면 D3 를 2페이즈로 전환한다.

---

## 15. 엣지 케이스

| # | 상황 | 처리 |
|---|---|---|
| E-1 | 5-5 클리어자가 동방 해금 직후 6-1 에서 막힘 | 도출식상 6-1 은 5-5 보다 eq 가 30% 낮아 진입 장벽은 낮다. CH1·CH9 로 확인 |
| E-2 | `ClearedStage` 25 인 사용자가 `PlayableChapterCount` 5 인 동안 월드맵 동방 탭 | "준비 중" 표시, 출격 불가(`IsChapterPlayable`). 해금 안내 문구는 출시 후 |
| E-3 | 동방 덫 감속 x0.5 와 부적 결계 감속 x0.6 이 겹침 | 곱연산 x0.30. 10-5 3페이즈에서 덫(0.55~)과 결계 부적(퇴마승 45% 스킬)이 겹칠 수 있다(CH4) |
| E-4 | 결계(받는 피해 x0.6)와 방진(x0.7)·부적 결계(x0.6)가 겹침 | 곱연산 x0.42(별군관 6-5)·x0.36(퇴마승 10-5). 마지막 구간 시간은 CH7 |
| E-5 | `SealedNest` 해제 0.60 이 패시브 임계 0.6 과 같음 | 기존 규약(해제 효과는 카드 팝업 종료 후) |
| E-6 | 신규 영웅 초상이 비어 있음 | `HeroStageVariantConfig.GetStage` 가 낮은 키(5-5 성기사)를 반환 → T11 이 25엔트리 비어 있음을 검출 |
| E-7 | 정식 시트 도입 전후 `heroTier` 불일치 | 안 A 는 JSON 이 최종값 0~4 라 시트 교체가 프리팹 참조만 바꾼다. 일부 챕터만 정식 시트면 그 영웅 프리팹 슬롯만 교체 |
| E-8 | 구앱 클램프 | §8 알려진 제약 |
| E-9 | 동방 페이지에서 챕터 선택 중 게이트가 그 챕터를 닫는 설정으로 바뀜 | `WorldMapViewModel` 초기 선택 보정(기존 "잠금/출격 불가 값이면 최대 플레이 가능 스테이지로 보정")과 같은 경로 |
| E-10 | 장사 범위 베기 5마리와 둥지 6곳 | 둥지 6 > 5 라 한 번에 전부는 못 쓴다(서방 4와 같은 구조) |

---

## 16. 결정 항목 (사용자 선택 필요) 요약

| # | 질문 | 추천 | 대안 |
|---|---|---|---|
| D1 | 동방 곡선의 `M_ref` 상한 1.60(서방 대비 확장 육성 +25% 가정) 승인 | A (1.36→1.60) | B (1.35 고정, 곡선 평탄) / C (+0.02/스테이지) |
| D2 | 데일리에 신규 영웅 포함 여부 | 제외 (챕터 5 이하 필터) | 포함 / 별도 배율표 |
| D3 | 10-5 보스 페이즈 | 3페이즈 | 2페이즈(`ArrowRain` 0.75 + `BossBulwark` 0.35) |
| D4 | 월드맵 구조 | 서방/동방 두 페이지 | 탭 10개 스크롤 / 챕터 페이징 |
| D5 | 임시 외형·배경(안 A, 기존 배경 5종 재사용)로 출시하고 정식 아트는 후속 | 임시 우선 | 정식 아트 완성 후 출시 |
| D6 | 스킬 구조 | 새 skillId 15개(스키마 불변) | `skillType` 필드 추가 |
| D7 | `MetaProfile` Version | 15 유지 | 16 표식 |
| D8 | 무한의 탑에 신규 영웅 포함 | 제외 | 포함(별도 승격) |
| D9 | Firestore 보안 규칙의 스테이지 상한 50 확인 | 사용자 확인 | - |

---

## Self-Review

- Placeholder 잔존: 0건. 미정 수치는 "게이트 CH n 후 확정"으로 명시(§3.1 가정, §4.3 추정치).
- 내부 일관성: 영웅 ID·skillId·nameKey·hpMultiplier 표가 §1~§3·§10 에서 동일. `M_ref(N)=1.35+0.01(N-25)` 와 §3.3 표 M_ref 열 일치. 파라미터 행 수 100 = 19+20+23+23+15. 규칙 행 32 = 6x4+8.
- 시그니처/명명: `Byeolgun`·`Singung`·`Jagaek`·`Jangsa`·`Toemaseung`, `DailyChapterLimit`, `PlayableChapterCount`, `HeroArchetype_<AI>` 이름 규칙 일관.
- 스코프: 단일 기능이나 구현이 크므로 §13 으로 단계 분할(데이터 선행 → 게이트 챕터 단위 개방).
- UI 목업: `.mockups/chapters-6-10-worldmap.html` 작성.

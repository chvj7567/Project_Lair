# 영웅 10종 스킬 세트

## § 헤더

- **목표** — 영웅 10종이 각자 다른 압박을 주어, 상대에 따라 몬스터 3종 편성과 둥지 위치를 바꾸게 한다.
- **검증 가설** — 영웅마다 잘 잡는 몬스터와 약한 몬스터가 있으면 정답 편성이 하나로 굳지 않는다.
- **현재 단계 범위** — v0.3 의 기존 영웅 10종 스킬 교체안. 외형·표시명·전투 AI 5종·HP 해금(85/65/45%)은 그대로다.
- **핵심 메커니즘** — 영웅의 스킬 3개가 앞 스킬이 남긴 것(표식·불길·실·중첩·웅덩이)을 이용한다.
- **상태** — 승인(2026-12-03). 수치는 첫 검증 기준값이다.

## 공통 규칙

- 해금한 스킬은 이후에도 조건이 맞으면 자동 시전한다. 조건 미충족이면 쿨다운을 소비하지 않는다. 첫 시전 대기는 쿨다운만큼이다.
- 거리 단위는 유닛, 시간은 전투 시간(일시정지 중 멈춤), 판정은 XZ 평면. 피해는 영웅 스킬 피해 배율 적용 전 값이다.
- 이동·정지를 쓰는 스킬은 영웅이 다른 이동 중이면 대기한다. 영웅이 행동 불가(시간 정지·침묵)면 시전과 예고 진행을 보류한다. 이미 깔린 지대와 표식의 시간은 계속 흐른다.
- 표식·실·불길·웅덩이는 영웅 사망, 전투 종료, 스킬 해제 때 전부 제거한다. 몬스터에 거는 표식은 풀 재사용 개체로 넘어가지 않는다.
- 한 번의 폭발은 몬스터당 1회만 피해를 준다.

## 상성 요약

| 장 | 영웅 | AI | 질문 | 잘 잡음 | 약함 |
|---|---|---|---|---|---|
| 1 | 종지기 (`Knight`) | Melee | 뭉쳐서 들어갈 것인가 | 도깨비불 | 역병귀 |
| 2 | 묘등지기 (`Archer`) | Kiter | 같은 길로 따라갈 것인가 | 환령 | 망령 |
| 3 | 균열 봉합사 (`Assassin`) | Skirmisher | 뒤에 두면 안전한가 | 저주술사 | 도깨비불 |
| 4 | 석묘 운반인 (`Berserker`) | Charger | 한데 모아 둘 것인가 | 망령 | 사신 |
| 5 | 유리 연금술사 (`Paladin`) | Guardian | 한자리에 붙어 있을 것인가 | 사신 | 환령 |
| 6 | 별군관 (`Byeolgun`) | Melee | 정면으로 갈 것인가, 돌아갈 것인가 | 도깨비불 | 저주술사 |
| 7 | 신궁 (`Singung`) | Kiter | 한 줄로 설 것인가, 뒤에 숨을 것인가 | 저주술사 | 환령 |
| 8 | 자객 (`Jagaek`) | Skirmisher | 약한 몬스터를 어디에 둘 것인가 | 역병귀 | 도깨비불 |
| 9 | 장사 (`Jangsa`) | Charger | 가장 튼튼한 몬스터를 믿을 것인가 | 망령 | 저주술사 |
| 10 | 퇴마승 (`Toemaseung`) | Guardian | 디버프에 기댈 것인가 | 역병귀 | 사신 |

상성은 설계 의도이며 시뮬레이션으로 확인하기 전에는 사실로 쓰지 않는다.

## 스킬 사양

### 1. 종지기 (`Knight`)

| 해금 HP | 스킬 (ID) | 시전과 판정 | paramKey=값 |
|---|---|---|---|
| 85% | **종 후려치기** (`BellSmash`) | 가장 가까운 몬스터가 range 안이면 그 방향 부채꼴 1회. | `cooldown=4, damage=60, range=3, halfAngleDeg=55, knockback=1.2` |
| 65% | **귀울림** (`EarRinging`) | radius 안 몬스터가 triggerMonsterCount 이상. 원형 1회 피해 후 표식 부여, 재적중 시 지속시간 갱신. | `cooldown=8, damage=35, radius=3.5, markSec=5, triggerMonsterCount=2` |
| 45% | **대종 울림** (`GreatToll`) | radius 안에 몬스터가 있으면 chargeSec 동안 제자리 예고 후 원형 1회. 표식 대상은 damage x markedMul + stunSec 기절, 표식 소모. | `cooldown=11, damage=55, radius=5, chargeSec=1.5, markedMul=2, stunSec=1` |

### 2. 묘등지기 (`Archer`)

| 해금 HP | 스킬 (ID) | 시전과 판정 | paramKey=값 |
|---|---|---|---|
| 85% | **불씨 던지기** (`LanternEmber`) | targetSearchRadius 안 최근접 몬스터의 현재 위치에 고정 착탄. tickIntervalSec 마다 불길 안 전원 피해. | `cooldown=4, damage=45, damagePerTick=10, radius=1.1, durationSec=4, tickIntervalSec=0.5, travelSec=0.25, targetSearchRadius=8` |
| 65% | **물러서는 등불** (`LanternTrail`) | triggerRadius 안에 몬스터가 있으면 반대 방향 leapDistance 후퇴, 실제 이동 선분에 불길. | `cooldown=8, damagePerTick=18, leapDistance=3.5, leapDurationSec=0.25, lineHalfWidth=0.65, durationSec=2, tickIntervalSec=0.5, triggerRadius=2.5` |
| 45% | **일제 점등** (`LanternIgnition`) | 불길이 1개 이상일 때만 시전. warningSec 예고 후 모든 불길(원·선)을 widthMul 배로 넓혀 1회 폭발하고 제거. 몬스터당 1회. | `cooldown=11, damage=80, widthMul=1.6, warningSec=0.7` |

### 3. 균열 봉합사 (`Assassin`)

| 해금 HP | 스킬 (ID) | 시전과 판정 | paramKey=값 |
|---|---|---|---|
| 85% | **바늘 던지기** (`NeedleThrow`) | targetSearchRadius 안 가장 먼 몬스터 1체 피해, threadSec 동안 실 표식. | `cooldown=4, damage=45, targetSearchRadius=7, threadSec=6` |
| 65% | **실 타기** (`ThreadRide`) | 살아 있는 실 대상이 있을 때만. 대상 곁으로 이동, invulnerableSec 무적, 피해 1회, 실 유지. | `cooldown=8, damage=75, arriveOffset=0.8, invulnerableSec=0.3` |
| 45% | **매듭 당기기** (`KnotPull`) | targetSearchRadius 안 maxTargets 체(실 대상 우선). warningSec 후 무게중심으로 당기고 1회 피해. | `cooldown=11, damage=70, maxTargets=4, targetSearchRadius=6, warningSec=0.8, pullDurationSec=0.35` |

### 4. 석묘 운반인 (`Berserker`)

| 해금 HP | 스킬 (ID) | 시전과 판정 | paramKey=값 |
|---|---|---|---|
| 85% | **석관 쓸기** (`CoffinSweep`) | range 안 최근접 방향 부채꼴, 좌우 바깥으로 밀침. | `cooldown=4, damage=60, range=3, halfAngleDeg=65, knockback=1.5` |
| 65% | **석관 낙하** (`CoffinDrop`) | 밀집 지점으로 도약, 착지 원형 피해·밀침 후 recoverySec 정지. | `cooldown=8, damage=75, targetSearchRadius=6, radius=2.1, knockback=1.5, leapDurationSec=0.35, recoverySec=0.8` |
| 45% | **석관 방벽** (`CoffinBulwark`) | radius 안 몬스터가 triggerMonsterCount 이상. durationSec 제자리 + 받는 피해 x damageTakenMul, 끝에 원형 폭발. | `cooldown=11, damage=90, radius=2.8, knockback=2, durationSec=2, damageTakenMul=0.4, triggerMonsterCount=3` |

### 5. 유리 연금술사 (`Paladin`)

| 해금 HP | 스킬 (ID) | 시전과 판정 | paramKey=값 |
|---|---|---|---|
| 85% | **부식 병** (`CorrosiveFlask`) | 밀집 지점에 웅덩이. durationSec 동안 tickIntervalSec 마다 피해. | `cooldown=4, damagePerTick=14, radius=1.4, durationSec=5, tickIntervalSec=0.5, targetSearchRadius=7` |
| 65% | **응고 시약** (`CoagulantFlask`) | 밀집 지점에 감속 웅덩이. | `cooldown=8, radius=2.2, durationSec=4, monsterSpeedMul=0.6, targetSearchRadius=7` |
| 45% | **연쇄 반응** (`ChainReaction`) | 웅덩이가 1개 이상일 때만. warningSec 후 모든 웅덩이를 폭발시키고 제거. 몬스터당 1회. | `cooldown=11, damage=90, warningSec=1, widthMul=1.3` |

### 6. 별군관 (`Byeolgun`)

| 해금 HP | 스킬 (ID) | 시전과 판정 | paramKey=값 |
|---|---|---|---|
| 85% | **방패 돌진** (`ShieldCharge`) | 가장 가까운 몬스터 방향으로 dashLength 돌진, 반폭 안 전원 1회. | `cooldown=4, damage=55, dashLength=3, lineHalfWidth=0.8, knockback=1.8, leapDurationSec=0.27` |
| 65% | **방패 세우기** (`ShieldStance`) | range 안에 몬스터가 있으면 방향 고정 후 durationSec 동안 제자리. 정면 피해 x damageTakenMul, 정면 피격 1회당 1중첩(최대 maxStack). | `cooldown=8, durationSec=3, damageTakenMul=0.35, range=3, maxStack=8` |
| 45% | **환도 되갚기** (`Riposte`) | range 안에 몬스터가 있으면 부채꼴 1회. 피해 = damage + damagePerStack x 중첩. 사용 후 중첩 0. | `cooldown=11, damage=60, damagePerStack=10, range=3.6, halfAngleDeg=65, knockback=0.8` |

### 7. 신궁 (`Singung`)

| 해금 HP | 스킬 (ID) | 시전과 판정 | paramKey=값 |
|---|---|---|---|
| 85% | **꿰뚫는 살** (`PiercingLine`) | lineLength 안 몬스터 각 방향 중 최다 적중 방향. warningSec 조준선 후 1회. | `cooldown=4, damage=60, lineLength=8, lineHalfWidth=0.45, warningSec=0.4` |
| 65% | **물러 쏘기** (`StepBackShot`) | triggerRadius 안에 몬스터가 있으면 전방 부채꼴 피해·밀침 후 후퇴. | `cooldown=8, damage=40, range=2.5, halfAngleDeg=50, knockback=2, leapDistance=3, leapDurationSec=0.25, triggerRadius=2.5` |
| 45% | **천 보 일시** (`ThousandPace`) | targetSearchRadius 안 가장 먼 몬스터 방향 고정. aimSec 동안 제자리 후 선상 전원 1회. | `cooldown=11, damage=130, targetSearchRadius=10, lineHalfWidth=0.5, aimSec=1.3` |

### 8. 자객 (`Jagaek`)

| 해금 HP | 스킬 (ID) | 시전과 판정 | paramKey=값 |
|---|---|---|---|
| 85% | **그림자 습격** (`ShadowCut`) | blinkRange 안 현재 HP 최저 몬스터 뒤로 순간이동, 피해 1회. | `cooldown=4, damage=60, blinkRange=7, arriveOffset=0.8, invulnerableSec=0.25` |
| 65% | **비수 뿌리기** (`KnifeScatter`) | radius 안 몬스터가 triggerMonsterCount 이상. 원형 피해 후 몬스터 무게중심 반대로 후퇴. | `cooldown=8, damage=40, radius=2.5, leapDistance=2.5, leapDurationSec=0.2, triggerMonsterCount=2` |
| 45% | **숨통 끊기** (`FinishingStrike`) | HP 최저 대상 타격. 처치 시에만 chainIntervalSec 후 다음 대상, 총 maxChain 타. | `cooldown=11, damage=90, blinkRange=6, maxChain=3, chainIntervalSec=0.25, arriveOffset=0.8` |

### 9. 장사 (`Jangsa`)

| 해금 HP | 스킬 (ID) | 시전과 판정 | paramKey=값 |
|---|---|---|---|
| 85% | **밧줄 낚기** (`RopeHook`) | range 안 최근접 방향 부채꼴 전원을 pullToDistance 까지 당김. | `cooldown=4, damage=35, range=5, halfAngleDeg=40, pullToDistance=1.5, pullDurationSec=0.35` |
| 65% | **메치기** (`Throw`) | grabRadius 안 최대 HP 최고 1체를 밀집 지점(자신 제외)으로 던짐. 착지 원형 안 전원과 던진 대상에게 피해. | `cooldown=8, damage=80, grabRadius=3, targetSearchRadius=6, radius=1.8, throwDurationSec=0.4` |
| 45% | **회오리 망치** (`Whirlwind`) | radius 안 몬스터가 triggerMonsterCount 이상. 당긴 뒤 warningSec 예고, 원형 1회. | `cooldown=11, damage=95, radius=4, pullToDistance=1.5, pullDurationSec=0.4, warningSec=0.5, knockback=2.5, triggerMonsterCount=3` |

### 10. 퇴마승 (`Toemaseung`)

| 해금 HP | 스킬 (ID) | 시전과 판정 | paramKey=값 |
|---|---|---|---|
| 85% | **석장 파동** (`StaffWave`) | radius 안에 몬스터가 있으면 원형 1회. | `cooldown=4, damage=55, radius=2.5, knockback=1.5` |
| 65% | **봉인 부적** (`SealTalisman`) | targetSearchRadius 안 위협 점수(DPS / 현재 HP) 최상위 1체 피해 + stunSec. | `cooldown=8, damage=50, stunSec=2, targetSearchRadius=7` |
| 45% | **천도재** (`GreatRite`) | radius 안에 몬스터가 있거나 시한 디버프가 1개 이상. 시한 디버프 전부 해제, 회복 = healPercentPerDebuff x 수, 피해 = damage + damagePerDebuff x 수(수는 maxCount 상한). | `cooldown=11, damage=50, damagePerDebuff=20, healPercentPerDebuff=0.02, maxCount=4, radius=3.5, warningSec=0.8` |

## 구현 요청사항

- **데이터** — 스키마 변경 없음. `HeroSkill`, `HeroSkill_Param`, `HeroSkill_Desc`, `HeroArchetype_Skill`, `Strings_Ko` 에 행을 교체한다. 위 표의 수치는 전부 `HeroSkill_Param` 에 두고 코드에 상수로 적지 않는다.
- **값 규칙** — 모든 value 는 0 초과(현행 검증). 피해가 없는 스킬(`ShieldStance`, `CoagulantFlask`)은 damage 키를 두지 않는다. 정수 키에 `maxStack`, `maxChain`, `maxCount`, `damagePerStack`, `damagePerDebuff` 를 더한다.
- **ID** — `EHeroSkill` 을 위 ID 로 맞춘다. `LanternEmber`, `LanternTrail`, `CoffinSweep` 은 기존 이름을 쓰되 파라미터가 바뀔 수 있다. 쓰지 않게 된 값과 클래스는 지운다.
- **기존 기능 재사용** — 도약·순간이동, 부채꼴·원·선 피해, 밀침·당김, 밀집 지점, 감속 지대(동시 1개), 기절, 무적, 받는 피해 배율, 방향 방패, 디버프 해제·회복.
- **새로 필요한 처리** — 몬스터 표식(귀울림·실), 남는 지대 목록과 일괄 폭발(불길·웅덩이), 방패 정면 피격 횟수 세기(현행 방향 방패는 첫 타격 여부만 알려 준다), 던지기 연출.
- **작업 중인 코드** — 커밋되지 않은 GPT 작업분(27개 스킬)과 겹친다. 구현 시작 전에 그 변경을 이어받을지 버릴지 먼저 정하고, 같은 파일을 두 세션이 동시에 고치지 않는다.
- **범위 문서** — `CLAUDE.md` §8 챕터 항목의 "기존 스킬 클래스 재사용 변형, 신규 스킬 로직 0, 영웅 스킬 15개" 문구와 어긋난다. 승인 시 이 항목을 개정한 뒤 착수한다.

## 검증 기준

- 로딩 검증 실패 로그 0, 마을 메뉴와 런 시작이 열린다.
- 영웅 10종 각각에서 85·65·45% 해금, 스킬 30개의 시전과 효과 1회 이상을 전투에서 확인한다. 6~10장은 출격이 잠겨 있어 검증용 진입 경로를 쓴다.
- 연계 확인: 표식 2배, 불길·웅덩이가 없으면 3번 스킬 미시전, 방패 중첩 비례 피해, 처치 시에만 연쇄, 디버프 0개 천도재.
- 같은 시드·편성 비교로 영웅별 스킬당 피해와 "약함" 몬스터 포함 편성의 승률 차이를 본다. 차이가 없으면 상성 설계를 고친다.

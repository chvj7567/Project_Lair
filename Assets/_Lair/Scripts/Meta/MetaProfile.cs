using System;
using System.Collections.Generic;
using Lair.Battle;
using Lair.Data;

namespace Lair.Meta
{
    //# 메타 진행 세이브 모델 — JsonUtility 직렬화 (Dictionary 불가 → 엔트리 리스트).
    //# 스키마 변경 시 Version 증가 + Store 마이그레이션 분기 (spec §5.7).
    [Serializable]
    public class MetaProfile
    {
        public int Version = MetaProfileMigration.CurrentVersion;
        public int Souls;
        //# 스테이지 진행(chapter-system §2.1) — 선형 스테이지 번호 = (챕터-1) x 5 + 인덱스.
        //# SelectedStage=마지막 선택(1~MaxStage, 기본 1), ClearedStage=클리어한 최고 스테이지(0~MaxStage, 0=미클리어). 구버전 세이브는 필드 부재 → C# 초기값 자동 적용.
        public int SelectedStage = 1;
        public int ClearedStage = 0;
        public int LordXp;                                       //# 누적 XP — 레벨은 LordLevelService 가 계산
        //# 영주 보상 자동 수령의 멱등 가드 — 지급 완료된 최고 레벨 (기획서 §4.4, 초기값 1).
        public int LordRewardGrantedLevel = 1;
        public List<ShopLevelEntry> ShopLevels = new List<ShopLevelEntry>();
        //# 스테이지별 전적(spec §4) — JsonUtility 가 Dictionary 를 못 다뤄 ShopLevels 와 같은 엔트리-리스트.
        //# 구버전 세이브엔 이 키가 없어 빈 리스트로 로드된다 = 기존 유저는 전 스테이지 0부터.
        public List<StageRecordEntry> StageRecords = new List<StageRecordEntry>();
        public List<string> AchievedIds = new List<string>();    //# 달성한 도전과제 Id
        public List<string> SeenMonsters = new List<string>();   //# 도감 — EMonster.ToString()
        public List<string> PickedCards = new List<string>();    //# 도감 — ECardId.ToString() (distinct)
        //# 카드별 누적 픽 횟수(v4) — 픽한 카드만 행이 존재(sentinel 없음). 기록 팝업 "가장 많이 픽한 카드"용.
        //# 구버전 세이브엔 키가 없어 빈 리스트로 로드 → 이후 판부터 집계.
        public List<CardPickCountEntry> CardPickCounts = new List<CardPickCountEntry>();
        public int TotalRuns;
        public int TotalWins;
        public float BestClearTime = -1f;                        //# 승리 최단 시간(초). 없으면 -1
        public string SelectedHero = "Knight";                   //# EHero.ToString()
        //# 난이도(v7, difficulty-select §2) — 0=Easy. 구버전 세이브엔 키가 없어 Easy/빈 리스트로 로드.
        public int SelectedDifficulty;
        //# 스테이지별 클리어한 최고 난이도 — Normal 이상을 클리어한 스테이지만 행 존재(MaxDifficulty >= 1 불변식).
        public List<DifficultyClearEntry> DifficultyClears = new List<DifficultyClearEntry>();
        //# 유물(v8, relics §3.2) — 보유한 유물만 행 존재. 중첩 폐지(v15)로 Stack 은 레거시 필드이며 이행 후 항상 1. 구버전 세이브엔 키가 없어 빈 리스트로 로드.
        public List<RelicEntry> Relics = new List<RelicEntry>();
        //# 장착 칸(v15, relic-rework §6.1) — 차 있는 칸만 행 존재. 빈 칸은 행이 없다.
        public List<EquippedRelicEntry> EquippedRelics = new List<EquippedRelicEntry>();
        //# 유물 개편 이행 1회 가드(v15) — Version 과 독립(유물 DB 가 늦게 로드돼도 이행이 건너뛰어지지 않게). 신규 프로필도 false 로 시작해 첫 부팅에서 빈 이행 후 true.
        public bool RelicReworkDone;
        //# 이행 안내 팝업 1회 표시용 — 로컬 전용이라 CopyFrom(클라우드 복원)이 복사하지 않는다(BattleSpeedOn 선례).
        public bool RelicReworkNoticePending;
        //# 승리 굴림 연속 미획득 수(소프트 pity). 0 = 연패 0 이라는 실제 값.
        public int RelicMissStreak;
        //# 던전 편성(v9, dungeon-formation §3.2) — 0행 = 기본 편성(바꾼 적 없음), 6행 = 사용자 편성. 구버전 세이브엔 키가 없어 빈 리스트로 로드.
        public bool HasCustomFormation;
        public List<FormationSlotEntry> Formation = new List<FormationSlotEntry>();
        //# 무한의 탑(v10, infinite-tower §4.2) — TowerFloorClears 가 기록된 시즌. 리스트가 비어 있으면 값의 의미가 없다(진행 없음 = 빈 리스트로 판정).
        public int TowerSeason;
        //# 이번 시즌에 클리어한 층만 행 존재(Floor >= 1, ClearTime > 0 불변식). 구버전 세이브엔 키가 없어 빈 리스트로 로드.
        public List<TowerFloorClearEntry> TowerFloorClears = new List<TowerFloorClearEntry>();
        //# 데일리(v11, daily-challenge §4.2) — 그날 도전을 1회라도 시작한 날만 행 존재(AttemptsUsed >= 1). 구버전 세이브엔 키가 없어 빈 리스트로 로드.
        public List<DailyDayEntry> DailyDays = new List<DailyDayEntry>();
        //# 그날 1판이라도 끝낸 날만 행 존재(BestScore 1~301000). "시작했지만 못 끝낸 날" 에 sentinel 이 생기지 않게 DailyDays 와 분리.
        public List<DailyResultEntry> DailyResults = new List<DailyResultEntry>();
        //# 마지막으로 기록된 연속 참가 일수. 0 = 연속 0일이라는 실제 값.
        public int DailyStreak;
        //# 몬스터 육성 재화(v12, monster-growth-currencies §7.1) — 한 번이라도 얻은 특수 재화만 행 존재(TotalEarned >= 1). 소울은 Souls 그대로(행 없음).
        public List<CurrencyEntry> Currencies = new List<CurrencyEntry>();
        //# 몬스터 등급(v13, monster-grades §8) — 승급한 종족만 행 존재(Grade 2~5). 행 없음 = 1등급만 보유.
        public List<RaceGradeEntry> RaceGrades = new List<RaceGradeEntry>();
        //# 전투 2배속 토글 마지막 상태 — 로컬 선호값이라 CopyFrom(클라우드 복원)이 복사하지 않는다(DisplayName 선례).
        public bool BattleSpeedOn;
        //# 사용자 지정 표시명. 빈 값이면 기본명("영주 #"+deviceId 앞4자 대문자) 사용. 로컬 전용 — 클라우드 동기 대상 아님(기획서 §1).
        public string DisplayName;

        //# 리스트 탐색 — 없으면 0 (미구매).
        public int GetShopLevel(string itemId)
        {
            foreach (ShopLevelEntry entry in ShopLevels)
            {
                if (entry != null && entry.ItemId == itemId)
                    return entry.Level;
            }
            return 0;
        }

        //# 있으면 갱신, 없으면 추가.
        public void SetShopLevel(string itemId, int level)
        {
            foreach (ShopLevelEntry entry in ShopLevels)
            {
                if (entry != null && entry.ItemId == itemId)
                {
                    entry.Level = level;
                    return;
                }
            }
            ShopLevels.Add(new ShopLevelEntry { ItemId = itemId, Level = level });
        }

        //# 스테이지 전적 조회 — 없으면 기본값(0/0/-1) 엔트리를 반환하되 리스트에 넣지 않는다(조회는 부수효과 0).
        public StageRecordEntry GetStageRecord(int stage)
        {
            foreach (StageRecordEntry entry in StageRecords)
            {
                if (entry != null && entry.Stage == stage)
                    return entry;
            }
            return new StageRecordEntry { Stage = stage };
        }

        //# 한 판 결과를 스테이지 전적에 반영 — 엔트리 없으면 생성. 최단은 승리 시에만, 더 빠를 때만 갱신.
        //# recordBest=false(Normal/Hard 판)면 Runs/Wins 만 올리고 최단 기록은 건드리지 않는다(difficulty-select §1.6).
        public void RecordStageRun(int stage, bool win, float clearTime, bool recordBest = true)
        {
            StageRecordEntry entry = null;
            foreach (StageRecordEntry e in StageRecords)
            {
                if (e != null && e.Stage == stage)
                {
                    entry = e;
                    break;
                }
            }
            if (entry == null)
            {
                entry = new StageRecordEntry { Stage = stage };
                StageRecords.Add(entry);
            }

            entry.Runs++;
            if (win == false)
                return;

            entry.Wins++;
            if (recordBest && (entry.BestClearTime < 0f || clearTime < entry.BestClearTime))
            {
                entry.BestClearTime = clearTime;
            }
        }

        //# 클리어한 최고 난이도 — 행 없으면 0(조회는 부수효과 0). 0 은 "Easy 까지" 의미이며 저장되는 값이 아니다.
        public int GetMaxClearedDifficulty(int stage)
        {
            if (DifficultyClears == null)
                return 0;
            foreach (DifficultyClearEntry entry in DifficultyClears)
            {
                if (entry != null && entry.Stage == stage)
                    return entry.MaxDifficulty;
            }
            return 0;
        }

        //# 스테이지 stage 의 선택 가능 최대 난이도 — 규칙은 StageProgress 단일 소유, 여기선 프로필 값만 공급.
        public int MaxSelectableDifficulty(int stage, int maxDifficulty)
        {
            return StageProgress.MaxSelectableDifficulty(stage, ClearedStage, GetMaxClearedDifficulty(stage), maxDifficulty);
        }

        //# 읽기 전용 보정 — 프로필을 수정하지 않는다.
        public int ClampDifficulty(int difficulty, int stage, int maxDifficulty)
        {
            return StageProgress.ClampDifficulty(difficulty, stage, ClearedStage, GetMaxClearedDifficulty(stage), maxDifficulty);
        }

        //# 승리 시 최고 난이도 기록(§1.5) — difficulty >= 1 이고 기존보다 높을 때만 갱신/추가.
        public void RecordDifficultyClear(int stage, int difficulty)
        {
            if (difficulty < 1)
                return;
            if (DifficultyClears == null)
            {
                DifficultyClears = new List<DifficultyClearEntry>();
            }
            foreach (DifficultyClearEntry entry in DifficultyClears)
            {
                if (entry != null && entry.Stage == stage)
                {
                    entry.MaxDifficulty = Math.Max(entry.MaxDifficulty, difficulty);
                    return;
                }
            }
            DifficultyClears.Add(new DifficultyClearEntry { Stage = stage, MaxDifficulty = difficulty });
        }

        //# 유물 보유 여부 — 조회는 부수효과 0.
        public bool HasRelic(string relicId)
        {
            if (Relics == null || string.IsNullOrEmpty(relicId))
                return false;
            foreach (RelicEntry entry in Relics)
            {
                if (entry != null && entry.RelicId == relicId)
                    return true;
            }
            return false;
        }

        //# 유물 추가 — 이미 있으면 아무것도 바꾸지 않고 false(분해는 호출부). 새로 추가했으면 true. 보유는 0/1 이라 Stack 은 항상 1.
        public bool AddRelic(string relicId)
        {
            if (string.IsNullOrEmpty(relicId) || HasRelic(relicId))
                return false;
            if (Relics == null)
            {
                Relics = new List<RelicEntry>();
            }
            Relics.Add(new RelicEntry { RelicId = relicId, Stack = 1 });
            return true;
        }

        //# 그 칸에 장착된 유물 id — 빈 칸이면 null. 조회는 부수효과 0.
        public string GetEquippedRelicAt(int slot)
        {
            EquippedRelicEntry entry = FindEquippedSlot(slot);
            return entry != null ? entry.RelicId : null;
        }

        //# 장착된 칸 번호 — 장착 안 했으면 -1(질의 결과 표현, 저장값 아님).
        public int GetEquippedSlotOf(string relicId)
        {
            if (EquippedRelics == null || string.IsNullOrEmpty(relicId))
                return -1;
            foreach (EquippedRelicEntry entry in EquippedRelics)
            {
                if (entry != null && entry.RelicId == relicId)
                    return entry.Slot;
            }
            return -1;
        }

        //# 칸에 유물을 놓는다 — 그 칸·같은 유물의 기존 행은 먼저 지운다(유물 1칸 불변식). 규칙 판정(소유·칸 범위)은 호출부(RelicEquipment).
        public void SetEquippedRelic(int slot, string relicId)
        {
            if (slot < 0 || string.IsNullOrEmpty(relicId))
                return;
            if (EquippedRelics == null)
            {
                EquippedRelics = new List<EquippedRelicEntry>();
            }
            EquippedRelics.RemoveAll(entry => entry == null || entry.Slot == slot || entry.RelicId == relicId);
            EquippedRelics.Add(new EquippedRelicEntry { Slot = slot, RelicId = relicId });
        }

        //# 칸을 비운다 — 행 제거. 없으면 무동작.
        public void ClearEquippedSlot(int slot)
        {
            if (EquippedRelics == null)
                return;
            EquippedRelics.RemoveAll(entry => entry == null || entry.Slot == slot);
        }

        private EquippedRelicEntry FindEquippedSlot(int slot)
        {
            if (EquippedRelics == null)
                return null;
            foreach (EquippedRelicEntry entry in EquippedRelics)
            {
                if (entry != null && entry.Slot == slot)
                    return entry;
            }
            return null;
        }

        //# 첫 클리어 각성석을 받은 최고 난이도 — 행 없으면 0(조회는 부수효과 0).
        public int GetAwakenPaid(int stage)
        {
            if (DifficultyClears == null)
                return 0;
            foreach (DifficultyClearEntry entry in DifficultyClears)
            {
                if (entry != null && entry.Stage == stage)
                    return entry.AwakenPaid;
            }
            return 0;
        }

        //# 특수 재화 잔액 — 소울이면 Souls, 그 외 행 없으면 0. 조회는 부수효과 0.
        public int GetCurrency(ECurrency currency)
        {
            if (currency == ECurrency.Soul)
                return Souls;
            CurrencyEntry entry = FindCurrency(currency);
            return entry != null ? entry.Amount : 0;
        }

        //# 누적 획득 — 소울은 집계하지 않아 0. 잔해 해금 판정(TotalEarned >= 1)에 쓴다.
        public int GetCurrencyTotalEarned(ECurrency currency)
        {
            CurrencyEntry entry = currency == ECurrency.Soul ? null : FindCurrency(currency);
            return entry != null ? entry.TotalEarned : 0;
        }

        //# 재화 가산 — amount 1 이상만. 특수 재화는 TotalEarned 도 함께 올린다.
        public void AddCurrency(ECurrency currency, int amount)
        {
            if (amount < 1)
                return;
            if (currency == ECurrency.Soul)
            {
                Souls += amount;
                return;
            }
            CurrencyEntry entry = FindCurrency(currency);
            if (entry == null)
            {
                Currencies.Add(new CurrencyEntry { CurrencyId = currency.ToString(), Amount = amount, TotalEarned = amount });
                return;
            }
            entry.Amount += amount;
            entry.TotalEarned += amount;
        }

        //# 재화 차감 — 잔액이 모자라면 아무것도 바꾸지 않고 false. amount 0 이하는 성공(변화 없음).
        public bool TrySpendCurrency(ECurrency currency, int amount)
        {
            if (amount <= 0)
                return true;
            if (GetCurrency(currency) < amount)
                return false;
            if (currency == ECurrency.Soul)
            {
                Souls -= amount;
                return true;
            }
            FindCurrency(currency).Amount -= amount;
            return true;
        }

        private CurrencyEntry FindCurrency(ECurrency currency)
        {
            if (Currencies == null)
            {
                Currencies = new List<CurrencyEntry>();
            }
            string id = currency.ToString();
            foreach (CurrencyEntry entry in Currencies)
            {
                if (entry != null && entry.CurrencyId == id)
                    return entry;
            }
            return null;
        }

        //# 탑 최고 클리어 층 — 빈 리스트면 0. 도전 층 = 최고 층 + 1 (층 구멍은 보정하지 않는다, infinite-tower E-7). 조회는 부수효과 0.
        public int GetTowerHighestFloor()
        {
            int highest = 0;
            if (TowerFloorClears == null)
                return highest;
            foreach (TowerFloorClearEntry entry in TowerFloorClears)
            {
                if (entry != null && entry.Floor > highest)
                {
                    highest = entry.Floor;
                }
            }
            return highest;
        }

        //# 층 클리어 시간 — 행이 없으면 0 (불변식 ClearTime > 0 이라 0 은 "기록 없음"). 조회는 부수효과 0.
        public float GetTowerFloorClearTime(int floor)
        {
            if (TowerFloorClears == null)
                return 0f;
            foreach (TowerFloorClearEntry entry in TowerFloorClears)
            {
                if (entry != null && entry.Floor == floor)
                    return entry.ClearTime;
            }
            return 0f;
        }

        //# 탑 승리 기록 — 행이 없으면 추가, 있으면 더 짧을 때만 갱신. 시즌을 함께 기록한다. 입력이 불변식(Floor >= 1, ClearTime > 0)을 어기면 무시.
        public void RecordTowerClear(int floor, float clearTime, int seasonId)
        {
            if (floor < 1 || clearTime > 0f == false)
                return;
            if (TowerFloorClears == null)
            {
                TowerFloorClears = new List<TowerFloorClearEntry>();
            }
            TowerSeason = seasonId;
            foreach (TowerFloorClearEntry entry in TowerFloorClears)
            {
                if (entry != null && entry.Floor == floor)
                {
                    entry.ClearTime = Math.Min(entry.ClearTime, clearTime);
                    return;
                }
            }
            TowerFloorClears.Add(new TowerFloorClearEntry { Floor = floor, ClearTime = clearTime });
        }

        //# 시즌 정리 (infinite-tower §4.6) — 기록이 있고 시즌이 다르면 리스트를 비우고 새 시즌으로. 반환 = 지웠는가. TowerConfig 로드 성공 시에만 호출한다.
        public bool NormalizeTowerSeason(int seasonId)
        {
            if (TowerFloorClears == null || TowerFloorClears.Count == 0 || TowerSeason == seasonId)
                return false;
            TowerFloorClears = new List<TowerFloorClearEntry>();
            TowerSeason = seasonId;
            return true;
        }

        //# 그날 시작한 데일리 도전 수 — 행이 없으면 0. 조회는 부수효과 0.
        public int GetDailyAttemptsUsed(int day)
        {
            DailyDayEntry entry = FindDailyDay(day);
            return entry != null ? entry.AttemptsUsed : 0;
        }

        //# 남은 도전 = Max(0, perDay - 사용) — 설정이 줄어도 음수가 되지 않는다(E-15, 세이브 비수정).
        public int DailyAttemptsLeft(int day, int attemptsPerDay)
        {
            return Math.Max(0, attemptsPerDay - GetDailyAttemptsUsed(day));
        }

        //# 도전 1회 차감 (영웅 스폰 직후, §10.1) — 행이 없으면 1 로 추가. 7일 밖 행은 함께 정리.
        public void UseDailyAttempt(int day)
        {
            if (day < 0)
                return;
            EnsureDailyLists();
            DailyDayEntry entry = FindDailyDay(day);
            if (entry == null)
            {
                DailyDays.Add(new DailyDayEntry { Day = day, AttemptsUsed = 1 });
            }
            else
            {
                entry.AttemptsUsed++;
            }
            PruneDaily(day);
        }

        //# 그날 최고(최소) 점수 — 끝낸 판이 없으면 false.
        public bool TryGetDailyBest(int day, out int score)
        {
            DailyResultEntry entry = FindDailyResult(day);
            score = entry != null ? entry.BestScore : 0;
            return entry != null;
        }

        public bool HasDailyWin(int day)
        {
            return TryGetDailyBest(day, out int score) && DailyRules.IsWinScore(score);
        }

        //# 한 판 결과 기록 (§7.2) — 그날 첫 종료면 연속 갱신(어제 행 있으면 +1, 없으면 1), 점수는 더 작을 때만 갱신. 첫 승리 판정은 갱신 "전" 기록으로.
        public DailyRecordResult RecordDailyResult(int day, int score)
        {
            DailyRecordResult result = new DailyRecordResult();
            if (day < 0 || DailyRules.IsValidScore(score) == false)
                return result;
            EnsureDailyLists();
            bool hadWin = HasDailyWin(day);
            DailyResultEntry entry = FindDailyResult(day);
            if (entry == null)
            {
                result.IsFirstFinish = true;
                DailyStreak = FindDailyResult(day - 1) != null ? Math.Max(0, DailyStreak) + 1 : 1;
                DailyResults.Add(new DailyResultEntry { Day = day, BestScore = score });
            }
            else if (score < entry.BestScore)
            {
                entry.BestScore = score;
            }
            result.IsFirstWin = hadWin == false && DailyRules.IsWinScore(score);
            result.Streak = DailyStreak;
            TryGetDailyBest(day, out result.BestScore);
            PruneDaily(day);
            return result;
        }

        //# 표시용 연속 — 오늘·어제 모두 끝낸 판이 없으면 끊긴 연속이라 0 (§4.3). 저장값은 다음 갱신 때 덮인다.
        public int DisplayDailyStreak(int today)
        {
            bool alive = FindDailyResult(today) != null || FindDailyResult(today - 1) != null;
            return alive ? DailyStreak : 0;
        }

        //# 첫 승리 보상 미리보기용 연속 (§7.1) — 오늘 끝낸 판이 있으면 저장값, 없으면 이번 판으로 갱신될 값.
        public int PreviewDailyStreak(int today)
        {
            if (FindDailyResult(today) != null)
                return DailyStreak;
            return FindDailyResult(today - 1) != null ? Math.Max(0, DailyStreak) + 1 : 1;
        }

        //# 그날 끝낸 판이 있는가 — 출석 칸 표시용.
        public bool HasDailyResult(int day)
        {
            return FindDailyResult(day) != null;
        }

        //# 클라우드 복원 직후 병합 (§5.2) — 복원 전 로컬 값과 날짜별로 합친다: 도전 수 최댓값 · 점수 최솟값 · 한쪽만 있는 행 유지 · 연속 최댓값.
        //# 오래된 클라우드 세이브로 오늘 쓴 도전 횟수가 되살아나지 않게 한다(E-7). 데일리 3필드에만 적용.
        public void MergeDailyFrom(List<DailyDayEntry> localDays, List<DailyResultEntry> localResults, int localStreak)
        {
            EnsureDailyLists();
            if (localDays != null)
            {
                foreach (DailyDayEntry local in localDays)
                {
                    if (local == null)
                        continue;
                    DailyDayEntry entry = FindDailyDay(local.Day);
                    if (entry == null)
                    {
                        DailyDays.Add(new DailyDayEntry { Day = local.Day, AttemptsUsed = local.AttemptsUsed });
                    }
                    else
                    {
                        entry.AttemptsUsed = Math.Max(entry.AttemptsUsed, local.AttemptsUsed);
                    }
                }
            }
            if (localResults != null)
            {
                foreach (DailyResultEntry local in localResults)
                {
                    if (local == null)
                        continue;
                    DailyResultEntry entry = FindDailyResult(local.Day);
                    if (entry == null)
                    {
                        DailyResults.Add(new DailyResultEntry { Day = local.Day, BestScore = local.BestScore });
                    }
                    else
                    {
                        entry.BestScore = Math.Min(entry.BestScore, local.BestScore);
                    }
                }
            }
            DailyStreak = Math.Max(DailyStreak, localStreak);
        }

        //# 보관 정리 — Day < today - 6 행 제거 (최근 7일만, 어제 행은 남는다).
        public void PruneDaily(int today)
        {
            EnsureDailyLists();
            int oldest = today - (DailyRules.KeepDays - 1);
            DailyDays.RemoveAll(entry => entry == null || entry.Day < oldest);
            DailyResults.RemoveAll(entry => entry == null || entry.Day < oldest);
        }

        private void EnsureDailyLists()
        {
            if (DailyDays == null)
            {
                DailyDays = new List<DailyDayEntry>();
            }
            if (DailyResults == null)
            {
                DailyResults = new List<DailyResultEntry>();
            }
        }

        private DailyDayEntry FindDailyDay(int day)
        {
            if (DailyDays == null)
                return null;
            foreach (DailyDayEntry entry in DailyDays)
            {
                if (entry != null && entry.Day == day)
                    return entry;
            }
            return null;
        }

        private DailyResultEntry FindDailyResult(int day)
        {
            if (DailyResults == null)
                return null;
            foreach (DailyResultEntry entry in DailyResults)
            {
                if (entry != null && entry.Day == day)
                    return entry;
            }
            return null;
        }

        //# 카드 픽 횟수 조회 — 픽한 적 없으면 0(조회는 부수효과 0).
        public int GetCardPickCount(string cardId)
        {
            foreach (CardPickCountEntry entry in CardPickCounts)
            {
                if (entry != null && entry.CardId == cardId)
                    return entry.Count;
            }
            return 0;
        }

        //# 픽 횟수 누적 — 엔트리 없으면 생성. count 는 1 이상만 반영.
        public void AddCardPick(string cardId, int count = 1)
        {
            if (string.IsNullOrEmpty(cardId) || count < 1)
                return;
            foreach (CardPickCountEntry entry in CardPickCounts)
            {
                if (entry != null && entry.CardId == cardId)
                {
                    entry.Count += count;
                    return;
                }
            }
            CardPickCounts.Add(new CardPickCountEntry { CardId = cardId, Count = count });
        }

        //# 가장 많이 픽한 카드 — 동률이면 카드 ID 사전순(ordinal) 첫 번째로 고정. 기록 없으면 null.
        public CardPickCountEntry GetMostPickedCard()
        {
            CardPickCountEntry best = null;
            foreach (CardPickCountEntry entry in CardPickCounts)
            {
                if (entry == null || entry.Count < 1 || string.IsNullOrEmpty(entry.CardId))
                    continue;
                if (best == null
                    || entry.Count > best.Count
                    || (entry.Count == best.Count && string.CompareOrdinal(entry.CardId, best.CardId) < 0))
                {
                    best = entry;
                }
            }
            return best;
        }

        //# 이번 판이 스테이지 최단 신기록인가 — 승리이면서 이전 최단이 없거나 더 빠를 때. RecordStageRun 호출 "전에" 판정해야 한다.
        public bool IsNewStageBest(int stage, bool win, float clearTime)
        {
            if (win == false)
                return false;
            float previous = GetStageRecord(stage).BestClearTime;
            return previous < 0f || clearTime < previous;
        }

        //# 클라우드 복원 — 서버 프로필 값을 이 인스턴스에 in-place 복사(참조 유지 → VM/View 가 보던 객체 그대로).
        //# DisplayName 은 로컬 전용이라 복원으로 덮지 않는다(기획서 §1 — 새 기기는 기본명 시작).
        public void CopyFrom(MetaProfile other)
        {
            if (other == null)
                return;
            Version = other.Version;
            Souls = other.Souls;
            //# 진행 데이터 — 클라우드 복원 대상. SelectedStage 는 로컬 preference 이나 일관성 위해 함께 복사(plan Task 1).
            SelectedStage = other.SelectedStage;
            ClearedStage = other.ClearedStage;
            LordXp = other.LordXp;
            LordRewardGrantedLevel = other.LordRewardGrantedLevel;
            ShopLevels = other.ShopLevels ?? new List<ShopLevelEntry>();
            //# 스테이지 전적도 클라우드 복원 대상 — 빠뜨리면 복원 시 이 기록만 유실된다(spec §8).
            StageRecords = other.StageRecords ?? new List<StageRecordEntry>();
            AchievedIds = other.AchievedIds ?? new List<string>();
            SeenMonsters = other.SeenMonsters ?? new List<string>();
            PickedCards = other.PickedCards ?? new List<string>();
            //# 카드 픽 횟수도 복원 대상 — 빠뜨리면 복원 시 "가장 많이 픽한 카드" 만 유실된다.
            CardPickCounts = other.CardPickCounts ?? new List<CardPickCountEntry>();
            TotalRuns = other.TotalRuns;
            TotalWins = other.TotalWins;
            BestClearTime = other.BestClearTime;
            SelectedHero = other.SelectedHero;
            //# 난이도 진행도 복원 대상 — 빠뜨리면 복원 시 난이도 진행만 유실된다.
            SelectedDifficulty = other.SelectedDifficulty;
            DifficultyClears = other.DifficultyClears ?? new List<DifficultyClearEntry>();
            //# 유물은 수집 노력이 큰 자산 — 빠뜨리면 복원 시 유물 전부 유실. BattleSpeedOn 은 로컬 선호값이라 복사하지 않는다.
            Relics = other.Relics ?? new List<RelicEntry>();
            //# 장착·이행 가드도 복원 대상(전체 대체, 병합 없음 — relic-rework §6.3). NoticePending 은 로컬 전용이라 복사하지 않는다. 행은 새 인스턴스로.
            EquippedRelics = CopyEquippedRelics(other.EquippedRelics);
            RelicReworkDone = other.RelicReworkDone;
            RelicMissStreak = other.RelicMissStreak;
            //# 편성은 플레이어의 계획 — 빠뜨리면 복원 시 편성만 유실된다.
            HasCustomFormation = other.HasCustomFormation;
            Formation = CopyFormation(other.Formation);
            //# 탑 진행은 시즌 기록 — 빠뜨리면 복원 시 탑 진행만 유실된다. 행은 새 인스턴스로(원본 공유 방지).
            TowerSeason = other.TowerSeason;
            TowerFloorClears = CopyTowerClears(other.TowerFloorClears);
            //# 데일리 기록 — 같은 전체 대체 규약. 도전 횟수 환불 방지 병합은 복원 호출부가 MergeDailyFrom 으로 이어서 한다(§5.2).
            DailyDays = CopyDailyDays(other.DailyDays);
            DailyResults = CopyDailyResults(other.DailyResults);
            DailyStreak = other.DailyStreak;
            //# 특수 재화 — 빠뜨리면 복원 시 재화 전부 유실(§7.4). 행은 새 인스턴스로.
            Currencies = CopyCurrencies(other.Currencies);
            //# 보유 등급 — 빠뜨리면 복원 시 승급이 전부 유실된다. 행은 새 인스턴스로.
            RaceGrades = CopyRaceGrades(other.RaceGrades);
        }

        private static List<EquippedRelicEntry> CopyEquippedRelics(List<EquippedRelicEntry> source)
        {
            List<EquippedRelicEntry> copy = new List<EquippedRelicEntry>();
            if (source == null)
                return copy;
            foreach (EquippedRelicEntry entry in source)
            {
                copy.Add(entry == null ? null : new EquippedRelicEntry { Slot = entry.Slot, RelicId = entry.RelicId });
            }
            return copy;
        }

        private static List<RaceGradeEntry> CopyRaceGrades(List<RaceGradeEntry> source)
        {
            List<RaceGradeEntry> copy = new List<RaceGradeEntry>();
            if (source == null)
                return copy;
            foreach (RaceGradeEntry entry in source)
            {
                copy.Add(entry == null ? null : new RaceGradeEntry { Race = entry.Race, Grade = entry.Grade });
            }
            return copy;
        }

        //# 종족의 보유 최고 등급 — 행이 없으면 1. 조회는 부수효과 0.
        public int GetRaceGrade(ERace race)
        {
            RaceGradeEntry entry = FindRaceGrade(race);
            return entry != null ? Math.Max(MonsterGrades.MinGrade, entry.Grade) : MonsterGrades.MinGrade;
        }

        //# 보유 최고 등급 기록 — 1 이하면 행 제거(행 없음 = 1등급).
        public void SetRaceGrade(ERace race, int grade)
        {
            if (RaceGrades == null)
            {
                RaceGrades = new List<RaceGradeEntry>();
            }
            RaceGradeEntry entry = FindRaceGrade(race);
            if (grade <= MonsterGrades.MinGrade)
            {
                if (entry != null)
                {
                    RaceGrades.Remove(entry);
                }
                return;
            }
            if (entry == null)
            {
                RaceGrades.Add(new RaceGradeEntry { Race = race.ToString(), Grade = grade });
                return;
            }
            entry.Grade = grade;
        }

        private RaceGradeEntry FindRaceGrade(ERace race)
        {
            if (RaceGrades == null)
                return null;
            string key = race.ToString();
            foreach (RaceGradeEntry entry in RaceGrades)
            {
                if (entry != null && entry.Race == key)
                    return entry;
            }
            return null;
        }

        private static List<CurrencyEntry> CopyCurrencies(List<CurrencyEntry> source)
        {
            List<CurrencyEntry> copy = new List<CurrencyEntry>();
            if (source == null)
                return copy;
            foreach (CurrencyEntry entry in source)
            {
                copy.Add(entry == null ? null : new CurrencyEntry { CurrencyId = entry.CurrencyId, Amount = entry.Amount, TotalEarned = entry.TotalEarned });
            }
            return copy;
        }

        //# 데일리 행 복사 — null 이면 빈 리스트, 행은 새 인스턴스로(원본 공유 방지). 복원 전 로컬 스냅샷에도 쓴다.
        public static List<DailyDayEntry> CopyDailyDays(List<DailyDayEntry> source)
        {
            List<DailyDayEntry> copy = new List<DailyDayEntry>();
            if (source == null)
                return copy;
            foreach (DailyDayEntry entry in source)
            {
                copy.Add(entry == null ? null : new DailyDayEntry { Day = entry.Day, AttemptsUsed = entry.AttemptsUsed });
            }
            return copy;
        }

        public static List<DailyResultEntry> CopyDailyResults(List<DailyResultEntry> source)
        {
            List<DailyResultEntry> copy = new List<DailyResultEntry>();
            if (source == null)
                return copy;
            foreach (DailyResultEntry entry in source)
            {
                copy.Add(entry == null ? null : new DailyResultEntry { Day = entry.Day, BestScore = entry.BestScore });
            }
            return copy;
        }

        //# 탑 클리어 행 복사 — null 이면 빈 리스트, 행은 새 인스턴스로.
        private static List<TowerFloorClearEntry> CopyTowerClears(List<TowerFloorClearEntry> source)
        {
            List<TowerFloorClearEntry> copy = new List<TowerFloorClearEntry>();
            if (source == null)
                return copy;
            foreach (TowerFloorClearEntry entry in source)
            {
                copy.Add(entry == null ? null : new TowerFloorClearEntry { Floor = entry.Floor, ClearTime = entry.ClearTime, CrystalPaid = entry.CrystalPaid });
            }
            return copy;
        }

        //# 편성 행 복사 — null 이면 빈 리스트(기본 편성), 행은 새 인스턴스로(원본 공유 방지).
        private static List<FormationSlotEntry> CopyFormation(List<FormationSlotEntry> source)
        {
            List<FormationSlotEntry> copy = new List<FormationSlotEntry>();
            if (source == null)
                return copy;
            foreach (FormationSlotEntry entry in source)
            {
                copy.Add(entry == null ? null : new FormationSlotEntry { Slot = entry.Slot, Monster = entry.Monster });
            }
            return copy;
        }

        //# 랭킹 제출 표시명 결정(기획서 §1) — DisplayName 우선, 빈 값이면 기본명("영주 #"+deviceId 앞4자 대문자).
        //# static 헬퍼라 PlayerPrefs 의존 없이 단위 테스트 가능(deviceId 는 호출부 주입).
        public static string ResolveDisplayName(string displayName, string deviceId)
        {
            if (string.IsNullOrEmpty(displayName) == false)
                return displayName;
            string prefix = string.IsNullOrEmpty(deviceId) ? string.Empty
                : deviceId.Substring(0, Math.Min(4, deviceId.Length)).ToUpperInvariant();
            return "영주 #" + prefix;
        }

        //# 표시명 입력 검증/절삭(기획서 §1) — null/빈값(trim 후)=거부(null 반환). 그 외 trim + 12자 절삭한 확정 표시명 반환. 부수효과 0(순수).
        //# ResolveDisplayName 과 구분 — 저쪽은 랭킹 제출용 기본명 폴백, 이쪽은 사용자 입력 검증.
        public static string NormalizeDisplayName(string raw)
        {
            string trimmed = raw != null ? raw.Trim() : string.Empty;
            if (string.IsNullOrEmpty(trimmed))
                return null;
            if (trimmed.Length > 12)
            {
                trimmed = trimmed.Substring(0, 12);
            }
            return trimmed;
        }

        //# 도감 누적용 — 중복 없이 추가.
        public void AddDistinct(List<string> list, string value)
        {
            if (list == null || string.IsNullOrEmpty(value))
                return;
            if (list.Contains(value))
                return;
            list.Add(value);
        }
    }

    [Serializable]
    public class ShopLevelEntry
    {
        public string ItemId;
        public int Level;
    }

    //# 카드 하나의 누적 픽 횟수 — MetaProfile 소속 선택적 관계 데이터(픽한 카드만 존재). JsonUtility 직렬화 대상.
    [Serializable]
    public class CardPickCountEntry
    {
        public string CardId;    //# ECardId.ToString() — PickedCards 와 같은 키
        public int Count;        //# 누적 픽 횟수 (>= 1)
    }

    //# 스테이지별 클리어한 최고 난이도 — Normal 이상 클리어한 스테이지만 행 존재. JsonUtility 직렬화 대상.
    [Serializable]
    public class DifficultyClearEntry
    {
        public int Stage;            //# 선형 스테이지 번호 1~MaxStage
        public int MaxDifficulty;    //# 클리어한 최고 난이도 인덱스 (>= 1)
        //# 첫 클리어 각성석을 받은 최고 난이도 (v12). 불변식 0 <= AwakenPaid <= MaxDifficulty. 0 = 받은 것 없음(Easy 는 지급 대상 아님).
        public int AwakenPaid;
    }

    //# 특수 재화 하나의 잔액 — 한 번이라도 얻은 재화만 행 존재. JsonUtility 직렬화 대상 (monster-growth-currencies §7.1).
    [Serializable]
    public class CurrencyEntry
    {
        public string CurrencyId;    //# ECurrency 값명 (Soul 제외), PK
        public int Amount;           //# 현재 잔액. 불변식 >= 0
        public int TotalEarned;      //# 누적 획득. 불변식 >= 1, >= Amount
    }

    //# 종족 하나의 보유 최고 등급 — 승급한 종족만 행 존재. JsonUtility 직렬화 대상 (monster-grades §8).
    [Serializable]
    public class RaceGradeEntry
    {
        public string Race;   //# ERace 값명, PK
        public int Grade;     //# 보유 최고 등급. 불변식 2~5
    }

    //# 보유 유물 하나 — 보유한 유물만 행 존재. JsonUtility 직렬화 대상.
    [Serializable]
    public class RelicEntry
    {
        public string RelicId;   //# Relic.relicId (ERelic 값명)
        public int Stack;        //# 레거시 필드(구버전 호환) — 이행 후 항상 1 (relic-rework §6.1)
    }

    //# 장착 칸 하나 — 차 있는 칸만 행 존재. JsonUtility 직렬화 대상 (relic-rework §6.1).
    [Serializable]
    public class EquippedRelicEntry
    {
        public int Slot;         //# 0 ~ RelicConfig.equipSlotCount-1, 칸 내 유일
        public string RelicId;   //# Relics 에 있어야 하는 유물
    }

    //# 수동 편성에서 채운 한 둥지. 슬롯 행이 없으면 빈 둥지다.
    [Serializable]
    public class FormationSlotEntry
    {
        public int Slot;         //# FormationSlot.slot 1~6
        public string Monster;   //# EMonster 값명
    }

    //# 탑 클리어한 층 하나 — 클리어한 층만 행 존재. JsonUtility 직렬화 대상.
    [Serializable]
    public class TowerFloorClearEntry
    {
        public int Floor;        //# 1 이상, PK
        public float ClearTime;  //# 그 층 클리어 시간(게임초). 불변식 > 0
        public bool CrystalPaid; //# 그 층 심연 결정 지급 여부 (v12). 필드 부재(구버전) = false → 정산 함수가 소급
    }

    //# 데일리 도전을 시작한 날 하나 — 시작한 날만 행 존재. JsonUtility 직렬화 대상.
    [Serializable]
    public class DailyDayEntry
    {
        public int Day;            //# dayIndex (>= 0), PK
        public int AttemptsUsed;   //# 시작한 도전 수. 불변식 >= 1
    }

    //# 데일리 판을 끝낸 날 하나 — 끝낸 날만 행 존재. JsonUtility 직렬화 대상.
    [Serializable]
    public class DailyResultEntry
    {
        public int Day;            //# dayIndex, PK
        public int BestScore;      //# 그날 최고(최소) 점수 1~301000 (daily-challenge §6.1)
    }

    //# RecordDailyResult 결과 — 보상·결과창 분기 입력.
    public struct DailyRecordResult
    {
        public bool IsFirstFinish;   //# 그날 첫 종료 (연속 갱신 시점)
        public bool IsFirstWin;      //# 그날 첫 승리 (보너스 소울 + 확정 유물)
        public int Streak;           //# 갱신 후 연속 일수
        public int BestScore;        //# 갱신 후 그날 최고 점수
    }

    //# 스테이지 한 칸의 누적 전적. JsonUtility 직렬화 대상.
    [Serializable]
    public class StageRecordEntry
    {
        public int Stage;                    //# 선형 스테이지 번호 1~MaxStage
        public int Runs;
        public int Wins;
        public float BestClearTime = -1f;    //# 승리 기록 없으면 -1 (MetaProfile.BestClearTime 과 같은 규약)
    }
}

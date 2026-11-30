using System.Collections.Generic;
using Lair.Data;

namespace Lair.RunMode
{
    //# 획득한 런 카드 1장. Race null = Team·조합.
    public readonly struct RunPick
    {
        public readonly string CardId;
        public readonly ERace? Race;
        public readonly int Grade;
        //# 이 획득에 영혼 룰렛 결과가 적용됐는가 — 결과창 등급 표시용. Grade 는 효과 계산용이라 룰렛 없음도 중립 등급이다.
        public readonly bool Rolled;

        public RunPick(string cardId, ERace? race, int grade, bool rolled = false)
        {
            CardId = cardId;
            Race = race;
            Grade = grade;
            Rolled = rolled;
        }
    }

    //# 유물 상인 판정 결과 1건 — 방문마다 한 번 기록한다(재판정 없음).
    public readonly struct RunMerchantRoll
    {
        public readonly bool Appeared;
        public readonly string RelicId;

        public RunMerchantRoll(bool appeared, string relicId)
        {
            Appeared = appeared;
            RelicId = relicId;
        }
    }

    //# 한 판의 런 상태 — 메모리 전용 (run-start-formation-soul-slot §5.1). MetaProfile·저장·클라우드 변경 없음.
    //# 정적 보유(MetaSession 방식)라 Battle 씬 재로드(다음 판)에서도 남고, 마을 진입(VillageController)이 지운다.
    public sealed class RunSession : IRunSession
    {
        //# 마을 "런 시작" 이 세우고 Battle 이 읽는다. null = 진행 중인 런 없음.
        public static RunSession Current { get; set; }

        private readonly List<ERace> _selected;
        //# 시작 3종 + 영입으로 처음 합류한 몬스터(합류 순). _joinCards 는 합류 보정(보유 카드 수 가산, 실제 획득 수와 별개).
        private readonly List<ERace> _joined;
        private readonly Dictionary<ERace, int> _joinCards = new Dictionary<ERace, int>();
        private readonly List<ERace> _pendingJoin = new List<ERace>();
        private readonly int _joinCardsMin;
        private readonly ERace[] _nestRace;
        private readonly int[] _nestTiers;
        private readonly List<RunPick> _picks = new List<RunPick>();
        private readonly List<string> _awakened = new List<string>();
        private readonly int[] _nestOutputBonus;
        private readonly int[] _nestHasteCount;
        private readonly Dictionary<ERace, int> _tiers = new Dictionary<ERace, int>();
        private readonly List<string> _relics = new List<string>();
        private readonly Dictionary<int, RunMerchantRoll> _merchantRolls = new Dictionary<int, RunMerchantRoll>();
        private bool _shopVisitOpen;
        //# 조합 카드(대상 둘)의 보유 수 계산용. null 이면 조합은 세지 않는다.
        private readonly RunCardDatabase _cards;

        public RunSession(IReadOnlyList<ERace> selectedInOrder, IReadOnlyList<ERace> nestRace, int startShards, int startStageLinear,
            RunCardDatabase cards = null, int runSeed = 0, int joinCardsMin = 1)
        {
            _selected = new List<ERace>(selectedInOrder);
            _joined = new List<ERace>(selectedInOrder);
            _joinCardsMin = joinCardsMin;
            _nestRace = new ERace[nestRace.Count];
            for (int i = 0; i < nestRace.Count; ++i)
            {
                _nestRace[i] = nestRace[i];
            }
            _nestTiers = new int[nestRace.Count];
            _nestOutputBonus = new int[nestRace.Count];
            _nestHasteCount = new int[nestRace.Count];
            SoulShards = startShards;
            StageLinear = startStageLinear;
            _cards = cards;
            RunSeed = runSeed;
        }

        public IReadOnlyList<ERace> SelectedRaces => _selected;
        public IReadOnlyList<ERace> JoinedRaces => _joined;
        public IReadOnlyList<ERace> PendingJoinRaces => _pendingJoin;
        public IReadOnlyList<ERace> NestRace => _nestRace;
        public IReadOnlyList<int> NestTiers => _nestTiers;
        public int SoulShards { get; private set; }
        public IReadOnlyList<RunPick> Picks => _picks;
        public int StageLinear { get; private set; }
        public int RunSeed { get; }
        public int Coins { get; private set; }
        public int Rerolls { get; private set; }
        public IReadOnlyList<string> AwakenedSecrets => _awakened;
        public IReadOnlyList<int> NestOutputBonus => _nestOutputBonus;
        public IReadOnlyList<int> NestHasteCount => _nestHasteCount;
        public IReadOnlyList<string> OwnedRelicIds => _relics;
        public int ShopVisitCount { get; private set; }
        public int ShopSkipStreak { get; private set; }

        //# 고른 순서 그대로의 종족으로 새 런을 만든다. 배정 실패(3종이 아님·후보 밖·중복)면 null.
        public static RunSession Start(IReadOnlyList<ERace> selected, RunDatabase db)
        {
            if (db == null)
                return null;
            ERace?[] nests = RunNestLayout.Assign(selected, db.Races, db.Config.pickCount, db.NestMap);
            if (nests == null)
                return null;
            List<ERace> nestRace = new List<ERace>();
            foreach (ERace? nest in nests)
            {
                nestRace.Add(nest.Value);
            }
            return new RunSession(selected, nestRace, db.Slot.startShards, db.Config.startStageLinear, db.Cards, new System.Random().Next(1, int.MaxValue), db.Config.joinCardsMin);
        }

        public int ActiveRaceCount
        {
            get
            {
                HashSet<ERace> active = new HashSet<ERace>();
                foreach (ERace nest in _nestRace)
                {
                    active.Add(nest);
                }
                return active.Count;
            }
        }

        //# 보유 카드 수 = 대상 획득 + 합류 보정. 숨은 능력 판정(RunSecretRules)은 Picks 를 직접 세므로 보정이 섞이지 않는다.
        public int CardCountOf(ERace race)
        {
            int count = _joinCards.TryGetValue(race, out int bonus) ? bonus : 0;
            foreach (RunPick pick in _picks)
            {
                if (pick.Race == race)
                {
                    ++count;
                    continue;
                }
                if (pick.Race.HasValue)
                    continue;
                RunCard card = _cards?.GetCard(pick.CardId);
                if (card != null && card.Races.Contains(race))
                {
                    ++count;
                }
            }
            return count;
        }

        public int PickCountOf(string cardId, ERace? race)
        {
            int count = 0;
            foreach (RunPick pick in _picks)
            {
                if (pick.CardId == cardId && pick.Race == race)
                {
                    ++count;
                }
            }
            return count;
        }

        public int NestCountOf(ERace race)
        {
            int count = 0;
            foreach (ERace nest in _nestRace)
            {
                if (nest == race)
                {
                    ++count;
                }
            }
            return count;
        }

        public bool RecruitNest(int nestIndex, ERace race)
        {
            if (nestIndex < 0 || nestIndex >= _nestRace.Length || _nestRace[nestIndex] == race)
                return false;
            bool firstJoin = _joined.Contains(race) == false;
            if (firstJoin)
            {
                //# 교체 직전의 출전 몬스터 보유 카드 수로 계산한다 — 둥지를 바꾸기 전에.
                List<int> activeCounts = new List<int>();
                HashSet<ERace> seen = new HashSet<ERace>();
                foreach (ERace active in _nestRace)
                {
                    if (seen.Add(active))
                    {
                        activeCounts.Add(CardCountOf(active));
                    }
                }
                _joinCards[race] = RunGrowth.JoinCards(activeCounts, _joinCardsMin);
                _joined.Add(race);
                _pendingJoin.Add(race);
            }
            _nestRace[nestIndex] = race;
            return true;
        }

        public void ConsumeJoinGuarantees()
        {
            _pendingJoin.Clear();
        }

        public bool TrySpendShards(int amount)
        {
            if (amount < 0 || amount > SoulShards)
                return false;
            SoulShards -= amount;
            return true;
        }

        public void RecordPick(string cardId, ERace? race, int grade, bool rolled = false)
        {
            _picks.Add(new RunPick(cardId, race, grade, rolled));
        }

        public void AddCoins(int amount)
        {
            if (amount > 0)
            {
                Coins += amount;
            }
        }

        public void AddRerolls(int amount)
        {
            if (amount > 0)
            {
                Rerolls += amount;
            }
        }

        public bool TryUseReroll()
        {
            if (Rerolls <= 0)
                return false;
            --Rerolls;
            return true;
        }

        public void MarkAwakened(string secretId)
        {
            if (_awakened.Contains(secretId) == false)
            {
                _awakened.Add(secretId);
            }
        }

        public void AddShards(int amount)
        {
            if (amount > 0)
            {
                SoulShards += amount;
            }
        }

        public bool TrySpendCoins(int amount)
        {
            if (amount < 0 || amount > Coins)
                return false;
            Coins -= amount;
            return true;
        }

        public void AddNestOutput(int nestIndex, int amount)
        {
            if (nestIndex >= 0 && nestIndex < _nestOutputBonus.Length && amount > 0)
            {
                _nestOutputBonus[nestIndex] += amount;
            }
        }

        public void AddNestHaste(int nestIndex)
        {
            if (nestIndex >= 0 && nestIndex < _nestHasteCount.Length)
            {
                ++_nestHasteCount[nestIndex];
            }
        }

        public int TierOf(ERace race) => _tiers.TryGetValue(race, out int tier) ? tier : 0;

        //# 티어는 몬스터 단위·메모리 값이다. 최대(RunShopDatabase.MaxTier)면 거절. 둥지가 0곳이어도 값은 보존한다.
        public bool AdvanceTier(ERace race)
        {
            int tier = TierOf(race);
            if (tier >= RunShopDatabase.MaxTier)
                return false;
            _tiers[race] = tier + 1;
            return true;
        }

        //# 열린 방문이 있으면 그 번호를 그대로 돌려주고(재진입), 없으면 새 방문을 연다.
        public int BeginShopVisit()
        {
            if (_shopVisitOpen == false)
            {
                ++ShopVisitCount;
                _shopVisitOpen = true;
            }
            return ShopVisitCount;
        }

        //# 구매 0건이면 빈손 연속 +1, 아니면 0. 열린 방문이 없으면 무시(이중 호출 방지). 새로고침은 구매가 아니다.
        public void CloseShopVisit(bool boughtAnything)
        {
            if (_shopVisitOpen == false)
                return;
            _shopVisitOpen = false;
            ShopSkipStreak = boughtAnything ? 0 : ShopSkipStreak + 1;
        }

        public RunMerchantRoll? MerchantRollOf(int visit)
        {
            return _merchantRolls.TryGetValue(visit, out RunMerchantRoll roll) ? roll : (RunMerchantRoll?)null;
        }

        //# 방문마다 1회만 기록한다 — 이미 있으면 거절(재판정 없음).
        public bool RecordMerchantRoll(int visit, bool appeared, string relicId)
        {
            if (visit < 1 || _merchantRolls.ContainsKey(visit))
                return false;
            _merchantRolls[visit] = new RunMerchantRoll(appeared, relicId);
            return true;
        }

        public void AddRelic(string relicId)
        {
            if (string.IsNullOrEmpty(relicId) == false && _relics.Contains(relicId) == false)
            {
                _relics.Add(relicId);
            }
        }

        public void AdvanceStage()
        {
            ++StageLinear;
        }
    }
}

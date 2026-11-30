using System;
using System.Collections.Generic;
using Lair.Data;

namespace Lair.RunMode
{
    //# 진열된 일반 칸 1개 — 진열 시점에 대상·가격이 정해진다. Race/CardId 는 BoostCard, Race/NextTier/Strike 는 TierUp 만 의미가 있다.
    public sealed class RunShopSlot
    {
        public RunShopSlot(RunShopItemDef item, int price)
        {
            Item = item;
            Price = price;
        }

        public RunShopItemDef Item { get; }
        public int Price { get; }
        public ERace? Race { get; set; }
        public string CardId { get; set; }
        public int NextTier { get; set; }
        public RunStrikeRule Strike { get; set; }
        public bool Bought { get; private set; }

        public void MarkBought()
        {
            Bought = true;
        }
    }

    //# 진열된 영입 칸 1개 — 어느 몬스터인지는 진열이 정하고 플레이어는 바꿀 둥지만 고른다(§5.4).
    public sealed class RunRecruitSlot
    {
        public RunRecruitSlot(ERace race, int price)
        {
            Race = race;
            Price = price;
        }

        public ERace Race { get; }
        public int Price { get; }
        public bool Bought { get; private set; }

        public void MarkBought()
        {
            Bought = true;
        }
    }

    //# 유물 상인이 판 유물 칸. 이미 보유한 유물이면 Bought.
    public sealed class RunShopRelicSlot
    {
        public RunShopRelicSlot(RunRelicDef relic, bool bought)
        {
            Relic = relic;
            Bought = bought;
        }

        public RunRelicDef Relic { get; }
        public bool Bought { get; private set; }

        public void MarkBought()
        {
            Bought = true;
        }
    }

    //# 상점 한 번의 방문 (run-roguelike-build §5). 생성자가 방문을 열고 유물 상인을 한 번만 판정한다. Unity 비의존.
    //# 진열 시드 = runSeed ^ (방문 x 15485863) ^ (새로고침 x 32749) ^ 0x5350 — 카드 시드·유물 상인 시드와 상수가 다르다. 영입 칸은 상수 0x5243 의 별도 난수라 일반 칸 진열을 바꾸지 않는다.
    public sealed class RunShop : IRunShop
    {
        private readonly RunDatabase _db;
        private readonly RunShopDatabase _shop;
        private readonly IRunSession _session;
        private readonly int _visit;
        private readonly List<RunShopSlot> _items = new List<RunShopSlot>();
        private readonly List<RunRecruitSlot> _recruits = new List<RunRecruitSlot>();
        private int _refreshCount;
        private bool _boughtAnything;
        private bool _closed;

        public RunShop(RunDatabase db, IRunSession session)
        {
            _db = db;
            _shop = db.Shop;
            _session = session;
            _visit = session.BeginShopVisit();
            RunMerchantRoll? recorded = session.MerchantRollOf(_visit);
            RunMerchantRoll roll;
            if (recorded.HasValue)
            {
                roll = recorded.Value;
            }
            else
            {
                roll = RunRelicMerchant.Roll(db, session, _visit);
                session.RecordMerchantRoll(_visit, roll.Appeared, roll.RelicId);
            }
            RunRelicDef relic = roll.Appeared ? _shop.GetRelic(roll.RelicId) : null;
            if (relic != null)
            {
                MerchantRelic = new RunShopRelicSlot(relic, OwnsRelic(relic.Id));
            }
            DrawRecruits();
            DrawGeneral();
        }

        public IReadOnlyList<RunShopSlot> Items => _items;
        public IReadOnlyList<RunRecruitSlot> Recruits => _recruits;
        public RunShopRelicSlot MerchantRelic { get; }
        public int RefreshCost => RunShopRules.RefreshCost(_shop.Shop, _refreshCount);

        public bool TryBuy(int index, int nestIndex)
        {
            RunShopSlot slot = SlotAt(index);
            if (slot == null || slot.Item.Kind == ERunShopKind.TierUp || CanApply(slot, nestIndex) == false)
                return false;
            if (_session.TrySpendCoins(slot.Price) == false)
                return false;
            Apply(slot, nestIndex);
            slot.MarkBought();
            _boughtAnything = true;
            return true;
        }

        public bool TryRecruit(int index, int nestIndex)
        {
            if (CanRecruit(index, nestIndex) == false)
                return false;
            RunRecruitSlot slot = _recruits[index];
            if (_session.TrySpendCoins(slot.Price) == false)
                return false;
            if (_session.RecruitNest(nestIndex, slot.Race) == false)
                return false;
            slot.MarkBought();
            _boughtAnything = true;
            return true;
        }

        public bool CanRecruit(int index, int nestIndex)
        {
            if (_closed || index < 0 || index >= _recruits.Count || _recruits[index].Bought)
                return false;
            return IsNestIndex(nestIndex) && _session.NestRace[nestIndex] != _recruits[index].Race;
        }

        public bool TryBuyTier(int index)
        {
            RunShopSlot slot = SlotAt(index);
            if (slot == null || slot.Item.Kind != ERunShopKind.TierUp || slot.Race.HasValue == false)
                return false;
            if (_session.TierOf(slot.Race.Value) + 1 != slot.NextTier || _session.TrySpendCoins(slot.Price) == false)
                return false;
            _session.AdvanceTier(slot.Race.Value);
            slot.MarkBought();
            _boughtAnything = true;
            return true;
        }

        public bool TryBuyRelic()
        {
            if (MerchantRelic == null || MerchantRelic.Bought)
                return false;
            if (_session.TrySpendCoins(MerchantRelic.Relic.Price) == false)
                return false;
            _session.AddRelic(MerchantRelic.Relic.Id);
            MerchantRelic.MarkBought();
            _boughtAnything = true;
            return true;
        }

        public bool CanBuy(int index, int nestIndex)
        {
            RunShopSlot slot = SlotAt(index);
            return slot != null && slot.Item.Kind != ERunShopKind.TierUp && CanApply(slot, nestIndex);
        }

        //# 새로고침은 구매가 아니다(빈손 연속에 영향 없음). 유물 칸은 그대로 둔다.
        public bool TryRefresh()
        {
            if (_session.TrySpendCoins(RefreshCost) == false)
                return false;
            ++_refreshCount;
            DrawRecruits();
            DrawGeneral();
            return true;
        }

        public void Close()
        {
            if (_closed)
                return;
            _closed = true;
            _session.CloseShopVisit(_boughtAnything);
        }

        private RunShopSlot SlotAt(int index)
        {
            if (_closed || index < 0 || index >= _items.Count || _items[index].Bought)
                return null;
            return _items[index];
        }

        private bool OwnsRelic(string relicId)
        {
            foreach (string owned in _session.OwnedRelicIds)
            {
                if (owned == relicId)
                    return true;
            }
            return false;
        }

        //# 구매 시점 재검증 — 둥지 한도·강화 카드 자격.
        private bool CanApply(RunShopSlot slot, int nestIndex)
        {
            switch (slot.Item.Kind)
            {
                case ERunShopKind.NestOutput:
                    return IsNestIndex(nestIndex) && _session.NestOutputBonus[nestIndex] < slot.Item.MaxPerNest * (int)slot.Item.Value;
                case ERunShopKind.NestHaste:
                    return IsNestIndex(nestIndex) && _session.NestHasteCount[nestIndex] < slot.Item.MaxPerNest;
                case ERunShopKind.BoostCard:
                    return RunCardRules.IsEligible(_db.Cards.GetCard(slot.CardId), slot.Race, _session, _db.Cards);
                default:
                    return true;
            }
        }

        private void Apply(RunShopSlot slot, int nestIndex)
        {
            switch (slot.Item.Kind)
            {
                case ERunShopKind.NestOutput:
                    _session.AddNestOutput(nestIndex, (int)slot.Item.Value);
                    break;
                case ERunShopKind.NestHaste:
                    _session.AddNestHaste(nestIndex);
                    break;
                case ERunShopKind.BoostCard:
                    _session.RecordPick(slot.CardId, slot.Race, _db.Slot.neutralGrade);
                    break;
                case ERunShopKind.SoulShard:
                    _session.AddShards((int)slot.Item.Value);
                    break;
                case ERunShopKind.Reroll:
                    _session.AddRerolls((int)slot.Item.Value);
                    break;
            }
        }

        private bool IsNestIndex(int nestIndex) => nestIndex >= 0 && nestIndex < _session.NestRace.Count;

        //# 영입 칸을 서로 다른 몬스터로 가중 추첨한다(출전 중 recruitOwnedWeight, 아닌 몬스터 recruitNewWeight). 둥지 전부를 차지한 몬스터는 후보가 아니다.
        private void DrawRecruits()
        {
            _recruits.Clear();
            RunShopRow rule = _shop.Shop;
            if (rule.recruitSlotCount <= 0)
                return;
            Random rng = new Random(_session.RunSeed ^ (_visit * 15485863) ^ (_refreshCount * 32749) ^ 0x5243);
            List<ERace> pool = new List<ERace>();
            foreach (ERace race in _db.Races)
            {
                if (_session.NestCountOf(race) < _session.NestRace.Count)
                {
                    pool.Add(race);
                }
            }
            while (_recruits.Count < rule.recruitSlotCount && pool.Count > 0)
            {
                int total = 0;
                foreach (ERace race in pool)
                {
                    total += _session.NestCountOf(race) > 0 ? rule.recruitOwnedWeight : rule.recruitNewWeight;
                }
                int roll = rng.Next(total);
                int picked = pool.Count - 1;
                for (int i = 0; i < pool.Count; ++i)
                {
                    roll -= _session.NestCountOf(pool[i]) > 0 ? rule.recruitOwnedWeight : rule.recruitNewWeight;
                    if (roll < 0)
                    {
                        picked = i;
                        break;
                    }
                }
                _recruits.Add(new RunRecruitSlot(pool[picked], rule.recruitPrice));
                pool.RemoveAt(picked);
            }
        }

        //# 일반 칸을 가중 추첨(중복 없음)으로 채운다. 대상이 없는 상품은 후보에서 뺀다.
        private void DrawGeneral()
        {
            _items.Clear();
            Random rng = new Random(_session.RunSeed ^ (_visit * 15485863) ^ (_refreshCount * 32749) ^ 0x5350);
            List<ERace> active = ActiveRaces();
            List<RunCardChoice> boostChoices = BoostChoices(active);
            List<ERace> tierTargets = TierTargets(active);
            List<RunShopItemDef> pool = new List<RunShopItemDef>();
            foreach (RunShopItemDef item in _shop.Items)
            {
                if (HasTarget(item, boostChoices, tierTargets))
                {
                    pool.Add(item);
                }
            }
            while (_items.Count < _shop.Shop.generalSlotCount && pool.Count > 0)
            {
                int total = 0;
                foreach (RunShopItemDef item in pool)
                {
                    total += item.Weight;
                }
                int roll = rng.Next(total);
                int picked = 0;
                for (int i = 0; i < pool.Count; ++i)
                {
                    roll -= pool[i].Weight;
                    if (roll < 0)
                    {
                        picked = i;
                        break;
                    }
                }
                RunShopItemDef chosen = pool[picked];
                pool.RemoveAt(picked);
                _items.Add(CreateSlot(chosen, rng, boostChoices, tierTargets));
            }
        }

        private bool HasTarget(RunShopItemDef item, List<RunCardChoice> boostChoices, List<ERace> tierTargets)
        {
            switch (item.Kind)
            {
                case ERunShopKind.NestOutput:
                    return AnyNestBelow(item, true);
                case ERunShopKind.NestHaste:
                    return AnyNestBelow(item, false);
                case ERunShopKind.BoostCard:
                    return boostChoices.Count > 0;
                case ERunShopKind.TierUp:
                    return tierTargets.Count > 0;
                default:
                    return true;
            }
        }

        private bool AnyNestBelow(RunShopItemDef item, bool isOutput)
        {
            for (int i = 0; i < _session.NestRace.Count; ++i)
            {
                bool below = isOutput
                    ? _session.NestOutputBonus[i] < item.MaxPerNest * (int)item.Value
                    : _session.NestHasteCount[i] < item.MaxPerNest;
                if (below)
                    return true;
            }
            return false;
        }

        private RunShopSlot CreateSlot(RunShopItemDef item, Random rng, List<RunCardChoice> boostChoices, List<ERace> tierTargets)
        {
            if (item.Kind == ERunShopKind.BoostCard)
            {
                //# 몬스터를 균등하게 고른 뒤 그 몬스터의 자격 강화 카드를 균등하게 고른다.
                List<ERace> races = new List<ERace>();
                foreach (RunCardChoice choice in boostChoices)
                {
                    if (races.Contains(choice.Race.Value) == false)
                    {
                        races.Add(choice.Race.Value);
                    }
                }
                ERace race = races[rng.Next(races.Count)];
                List<RunCardChoice> ofRace = boostChoices.FindAll(choice => choice.Race.Value == race);
                RunShopSlot boost = new RunShopSlot(item, item.Price);
                boost.Race = race;
                boost.CardId = ofRace[rng.Next(ofRace.Count)].Card.Id;
                return boost;
            }
            if (item.Kind == ERunShopKind.TierUp)
            {
                ERace race = tierTargets[rng.Next(tierTargets.Count)];
                int nextTier = _session.TierOf(race) + 1;
                _shop.TryGetTierStep(nextTier, out RunTierStep step);
                _shop.TryGetStrike(race, nextTier, out RunStrikeRule strike);
                RunShopSlot tier = new RunShopSlot(item, step.Price);
                tier.Race = race;
                tier.NextTier = nextTier;
                tier.Strike = strike;
                return tier;
            }
            return new RunShopSlot(item, item.Price);
        }

        //# 출전 중(둥지 1곳 이상)인 몬스터 — 둥지 순서 기준 중복 제거.
        private List<ERace> ActiveRaces()
        {
            List<ERace> active = new List<ERace>();
            foreach (ERace race in _session.NestRace)
            {
                if (active.Contains(race) == false)
                {
                    active.Add(race);
                }
            }
            return active;
        }

        //# 출전 몬스터의 자격 있는 강화(Boost) 카드 — race 는 항상 값이 있다.
        private List<RunCardChoice> BoostChoices(List<ERace> active)
        {
            List<RunCardChoice> list = new List<RunCardChoice>();
            foreach (RunCard card in _db.Cards.Cards)
            {
                if (card.Category != ERunCardCategory.Boost)
                    continue;
                if (card.Target == ERunTarget.EachSpecies)
                {
                    foreach (ERace race in active)
                    {
                        AddBoost(list, card, race);
                    }
                }
                else if (card.Target == ERunTarget.Species && card.Races.Count == 1 && active.Contains(card.Races[0]))
                {
                    AddBoost(list, card, card.Races[0]);
                }
            }
            return list;
        }

        private void AddBoost(List<RunCardChoice> list, RunCard card, ERace race)
        {
            if (RunCardRules.IsEligible(card, race, _session, _db.Cards))
            {
                list.Add(new RunCardChoice(card, race));
            }
        }

        //# 출전 중이고 다음 티어가 남은 몬스터.
        private List<ERace> TierTargets(List<ERace> active)
        {
            List<ERace> targets = new List<ERace>();
            foreach (ERace race in active)
            {
                if (_session.TierOf(race) < RunShopDatabase.MaxTier)
                {
                    targets.Add(race);
                }
            }
            return targets;
        }
    }
}

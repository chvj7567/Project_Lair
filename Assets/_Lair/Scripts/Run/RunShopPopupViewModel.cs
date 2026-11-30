using System;
using System.Collections.Generic;
using Lair.Battle;
using Lair.Data;

namespace Lair.RunMode
{
    //# 상점 칸 상태 — 가격은 엽전 잔액과 비교해 VM 이 확정한다.
    public enum ERunShopSlotState
    {
        Buyable,
        Poor,
        Sold,
    }

    //# 티어 단계 칩 상태 — 이미 얻은 단계 / 이번에 사는 단계 / 아직 먼 단계.
    public enum ERunTierStepState
    {
        Done,
        Next,
        Future,
    }

    //# 상점 칸(일반·유물 공통) 표시 확정값 — View 는 그대로 표시만 한다(Rule 02 §6).
    public sealed class RunShopSlotViewData
    {
        public string NameText;
        public string DescText;
        public string TagText;              //# 강화 카드 "{몬스터}: {카드}" / 유물 "유물 상인 · 이번 런 끝까지" — 없으면 빈 문자열
        public string PriceText;            //# "엽전 80"
        public string ShortageText;         //# 엽전 부족일 때만 "엽전 N 부족"
        public ERunShopSlotState State;
        public bool NeedsNest;              //# 증원·가속 — 구매 버튼이 둥지 선택으로 이어진다
        public bool IsSelected;
        public bool IsTier;
        public ERace? IconRace;             //# 티어 칸의 대상 몬스터
        public IReadOnlyList<ERunTierStepState> TierSteps;   //# 티어 칸만 — T1~T3 순서
        public string StrikeText;           //# 티어 칸만 — "가위눌림: 5번째 적중마다 추가 피해 +140%"
    }

    //# 영입 선택 중 둥지를 바꾼 뒤 출전 종류 수의 변화 — 추가 줄 색의 근거. 영입 중이 아니면 None.
    public enum ERunNestChange
    {
        None,
        Increase,
        Same,
        Decrease,
    }

    //# 둥지 한 곳 표시 확정값.
    public sealed class RunShopNestViewData
    {
        public ERace Race;
        public string PositionText;         //# "위 왼쪽" (번호 대신 위치 이름)
        public string RaceText;
        public string ExtraText;            //# "증원 +1 · 가속 2" / 영입 중 "바꾸면 4종"·"이미 도깨비불" — 없으면 빈 문자열
        public ERunNestChange Change;       //# 영입 선택 중 선택 가능한 둥지의 종류 수 변화
        public bool Selectable;             //# 선택한 상품을 이 둥지에 쓸 수 있다
        public bool Dimmed;                 //# 영입 중 이미 그 몬스터인 둥지 — 알파 0.45
    }

    //# 런 상점 팝업 ViewModel (run-roguelike-build §5, §6.6, run-2b-ui-and-art §4) — 진열·잔액·선택을 표시값으로 가공하고 구매·영입·새로고침·다음 전투를 노출. View 를 모른다.
    //# 칸 인덱스는 하나로 통일한다 — 영입 칸(Recruits) 먼저, 일반 칸(Items) 다음(§4.3 진열 순서).
    public sealed class RunShopPopupViewModel
    {
        private const string TeamNumberColor = "F3C08B";
        private const string TeamNextColor = "C5B0CD";

        private readonly IRunShop _shop;
        private readonly IRunSession _session;
        private readonly RunDatabase _db;
        private readonly Func<int, string> _text;
        private readonly Func<ERace, string> _speciesName;
        private readonly Action _onNextBattle;
        private int _selected = -1;
        private string _message;
        private bool _nextRequested;

        //# onNextBattle = [다음 전투] 에서 한 번만 불린다(방문 닫기·스테이지 진행·씬 재로드는 호출부 소유).
        public RunShopPopupViewModel(
            IRunShop shop, IRunSession session, RunDatabase db,
            Func<int, string> text, Func<ERace, string> speciesName, Action onNextBattle)
        {
            _shop = shop;
            _session = session;
            _db = db;
            _text = text;
            _speciesName = speciesName;
            _onNextBattle = onNextBattle;
            _message = text(RunStrings.ShopHint);
        }

        public event Action Changed;

        public int SlotCount => _shop.Recruits.Count + _shop.Items.Count;
        public int NestCount => _session.NestRace.Count;
        public bool HasMerchantRelic => _shop.MerchantRelic != null;
        public string MerchantBadgeText => _text(RunStrings.ShopMerchant);
        public string NestHeaderText => _text(RunStrings.ShopNestHeader);
        public string MessageText => _message;
        public string NextBattleText => _text(RunStrings.ShopNextBattle);
        public string CoinsText => string.Format(_text(RunStrings.ShopCoins), _session.Coins);
        public string RefreshText => string.Format(_text(RunStrings.ShopRefresh), _shop.RefreshCost);
        public bool RefreshInteractable => _session.Coins >= _shop.RefreshCost && _nextRequested == false;
        public bool NextBattleInteractable => _nextRequested == false;

        //# 방금 클리어한 스테이지 "1-1".
        public string TitleText => string.Format(_text(RunStrings.ShopTitle), StageText(_session.StageLinear));

        //# "다음 상대 1-2 기사 (성스러운 샘)" — 챕터 데이터가 없으면 빈 문자열.
        public string NextOpponentText
        {
            get
            {
                ChapterDatabase chapters = ChapterDatabase.Current;
                if (chapters == null)
                    return string.Empty;
                int next = _session.StageLinear + 1;
                StageRow stage = chapters.GetStageByLinear(next);
                HeroArchetypeRow hero = chapters.GetHeroOfLinear(next);
                if (stage == null || hero == null)
                    return string.Empty;
                return string.Format(_text(RunStrings.ShopNextOpponent), StageText(next), _text(hero.nameKey), _text(stage.nameKey));
            }
        }

        //# "출전 {k}종 · 팀 +{b}%" + 다음 보너스가 있으면 " ({n}종이면 +{nb}%)" (§4.2). 숫자 k 굵게, b 금색, 괄호 회색(TMP 태그).
        public string TeamBonusText
        {
            get
            {
                int count = _session.ActiveRaceCount;
                RunTeamBonus bonus = RunSpeciesBonusRules.Resolve(_db, count);
                string text = string.Format(_text(RunStrings.ShopTeamBand), "<b>" + count + "</b>", "<color=#" + TeamNumberColor + ">" + Percent(bonus.HpMul) + "</color>");
                RunSpeciesBonusRow next = RunSpeciesBonusRules.Next(_db, count);
                if (next == null)
                    return text;
                return text + " <color=#" + TeamNextColor + ">" + string.Format(_text(RunStrings.ShopTeamNext), next.speciesCount, Percent(next.hpMul)) + "</color>";
            }
        }

        public RunShopSlotViewData Slot(int index)
        {
            if (IsRecruit(index))
                return RecruitSlot(index);
            RunShopSlot slot = _shop.Items[index - _shop.Recruits.Count];
            RunShopSlotViewData data = new RunShopSlotViewData
            {
                NameText = _text(slot.Item.NameKey),
                DescText = _text(slot.Item.DescKey),
                TagText = string.Empty,
                NeedsNest = slot.Item.Kind == ERunShopKind.NestOutput || slot.Item.Kind == ERunShopKind.NestHaste,
                IsSelected = _selected == index,
            };
            ApplyPrice(data, slot.Price, slot.Bought);
            if (slot.Item.Kind == ERunShopKind.BoostCard)
            {
                RunCard card = _db.Cards.GetCard(slot.CardId);
                if (slot.Race.HasValue && card != null)
                {
                    string cardName = _text(card.NameKey);
                    if (card.Target == ERunTarget.EachSpecies)
                    {
                        cardName = string.Format(cardName, _speciesName(slot.Race.Value));
                    }
                    data.TagText = string.Format(_text(RunStrings.ShopPair), _speciesName(slot.Race.Value), cardName);
                }
            }
            else if (slot.Item.Kind == ERunShopKind.TierUp && slot.Race.HasValue)
            {
                ApplyTier(data, slot);
            }
            return data;
        }

        //# 유물 칸 — 상인이 오지 않았으면 null.
        public RunShopSlotViewData RelicSlot()
        {
            RunShopRelicSlot slot = _shop.MerchantRelic;
            if (slot == null)
                return null;
            RunShopSlotViewData data = new RunShopSlotViewData
            {
                NameText = _text(slot.Relic.NameKey),
                DescText = _text(slot.Relic.DescKey),
                TagText = _text(RunStrings.ShopMerchantTag),
            };
            ApplyPrice(data, slot.Relic.Price, slot.Bought);
            return data;
        }

        public RunShopNestViewData Nest(int index)
        {
            ERace race = _session.NestRace[index];
            RunShopNestViewData data = new RunShopNestViewData
            {
                Race = race,
                PositionText = PositionName(index),
                RaceText = _speciesName(race),
                ExtraText = NestExtras(index),
                Change = ERunNestChange.None,
            };
            if (_selected < 0)
                return data;
            if (IsRecruit(_selected))
            {
                ApplyRecruitChange(data, _shop.Recruits[_selected].Race, race, _shop.CanRecruit(_selected, index));
            }
            else
            {
                data.Selectable = _shop.CanBuy(_selected - _shop.Recruits.Count, index);
            }
            return data;
        }

        //# 칸 구매 버튼 — 영입·증원·가속은 둥지 선택으로 넘기고(같은 칸을 다시 누르면 취소), 나머지는 바로 산다.
        public void PressSlot(int index)
        {
            if (index < 0 || index >= SlotCount || _nextRequested)
                return;
            if (IsRecruit(index))
            {
                PressRecruit(index);
                return;
            }
            int item = index - _shop.Recruits.Count;
            RunShopSlot slot = _shop.Items[item];
            if (slot.Bought)
                return;
            ERunShopKind kind = slot.Item.Kind;
            if (kind == ERunShopKind.NestOutput || kind == ERunShopKind.NestHaste)
            {
                _selected = _selected == index ? -1 : index;
                _message = _selected >= 0 ? string.Format(_text(RunStrings.ShopPickNest), _text(slot.Item.NameKey)) : _text(RunStrings.ShopHint);
                Notify();
                return;
            }
            bool bought = kind == ERunShopKind.TierUp ? _shop.TryBuyTier(item) : _shop.TryBuy(item, -1);
            Finish(bought, _text(slot.Item.NameKey), -1);
        }

        private void PressRecruit(int index)
        {
            RunRecruitSlot slot = _shop.Recruits[index];
            if (slot.Bought)
                return;
            _selected = _selected == index ? -1 : index;
            _message = _selected >= 0 ? string.Format(_text(RunStrings.ShopPickRecruit), RecruitName(slot)) : _text(RunStrings.ShopHint);
            Notify();
        }

        public void PressRelic()
        {
            RunShopRelicSlot slot = _shop.MerchantRelic;
            if (slot == null || _nextRequested)
                return;
            Finish(_shop.TryBuyRelic(), _text(slot.Relic.NameKey), -1);
        }

        //# 둥지 선택 — 선택한 영입(그 둥지의 몬스터 교체)·증원·가속 상품을 그 둥지에 쓴다.
        public void PressNest(int nestIndex)
        {
            if (_selected < 0 || _nextRequested)
                return;
            if (IsRecruit(_selected))
            {
                RunRecruitSlot recruit = _shop.Recruits[_selected];
                Finish(_shop.TryRecruit(_selected, nestIndex), RecruitName(recruit), nestIndex);
                return;
            }
            int item = _selected - _shop.Recruits.Count;
            RunShopSlot slot = _shop.Items[item];
            Finish(_shop.TryBuy(item, nestIndex), _text(slot.Item.NameKey), nestIndex);
        }

        public void Refresh()
        {
            if (_nextRequested)
                return;
            _selected = -1;
            _message = _shop.TryRefresh() ? _text(RunStrings.ShopHint) : _text(RunStrings.ShopFailed);
            Notify();
        }

        //# [다음 전투] — 한 번만. 연타해도 호출부 콜백은 한 번이다.
        public void NextBattle()
        {
            if (_nextRequested)
                return;
            _nextRequested = true;
            Notify();
            _onNextBattle?.Invoke();
        }

        //# nestIndex >= 0 이면(둥지 상품) 구매 안내 앞에 "{위치} 둥지 · " 를 붙인다.
        private void Finish(bool bought, string name, int nestIndex)
        {
            _selected = -1;
            if (bought == false)
            {
                _message = _text(RunStrings.ShopFailed);
            }
            else
            {
                string done = string.Format(_text(RunStrings.ShopDone), name);
                _message = nestIndex >= 0 ? string.Format(_text(RunStrings.ShopDoneAt), PositionName(nestIndex), done) : done;
            }
            Notify();
        }

        private bool IsRecruit(int index) => index >= 0 && index < _shop.Recruits.Count;

        private string PositionName(int nestIndex)
        {
            int id = RunStrings.ShopPos(nestIndex);
            return id > 0 ? _text(id) : string.Empty;
        }

        private string RecruitName(RunRecruitSlot slot) => string.Format(_text(RunStrings.ShopRecruitName), _speciesName(slot.Race));

        private static string Percent(float mul) => ((int)Math.Round((mul - 1f) * 100f)).ToString();

        private RunShopSlotViewData RecruitSlot(int index)
        {
            RunRecruitSlot slot = _shop.Recruits[index];
            int owned = _session.NestCountOf(slot.Race);
            RunShopSlotViewData data = new RunShopSlotViewData
            {
                NameText = RecruitName(slot),
                DescText = owned > 0 ? _text(RunStrings.ShopRecruitOwned) : string.Format(_text(RunStrings.ShopRecruitNew), _session.ActiveRaceCount + 1),
                TagText = owned > 0 ? string.Format(_text(RunStrings.ShopRecruitNests), owned) : _text(RunStrings.ShopRecruitNone),
                NeedsNest = true,
                IsSelected = _selected == index,
                IconRace = slot.Race,
            };
            ApplyPrice(data, slot.Price, slot.Bought);
            return data;
        }

        //# 증원·가속 현황 "증원 +1 · 가속 2" — 없으면 빈 문자열.
        private string NestExtras(int index)
        {
            List<string> extras = new List<string>();
            if (_session.NestOutputBonus[index] > 0)
            {
                extras.Add(string.Format(_text(RunStrings.ShopNestOutput), _session.NestOutputBonus[index]));
            }
            if (_session.NestHasteCount[index] > 0)
            {
                extras.Add(string.Format(_text(RunStrings.ShopNestHaste), _session.NestHasteCount[index]));
            }
            return string.Join(" · ", extras);
        }

        //# 영입 중 둥지 한 곳 — 이미 그 몬스터면 "이미 {몬스터}" + 어둡게, 아니면 바꾼 뒤 출전 종류 수 n 을 지금 k 와 비교한 문구(§4.5).
        private void ApplyRecruitChange(RunShopNestViewData data, ERace recruit, ERace current, bool canRecruit)
        {
            if (current == recruit)
            {
                data.Dimmed = true;
                data.ExtraText = string.Format(_text(RunStrings.ShopNestAlready), _speciesName(current));
                return;
            }
            if (canRecruit == false)
                return;
            int before = _session.ActiveRaceCount;
            int after = before;
            if (_session.NestCountOf(current) == 1)
            {
                --after;
            }
            if (_session.NestCountOf(recruit) == 0)
            {
                ++after;
            }
            data.Selectable = true;
            if (after > before)
            {
                data.Change = ERunNestChange.Increase;
                data.ExtraText = string.Format(_text(RunStrings.ShopNestGain), after);
            }
            else if (after < before)
            {
                data.Change = ERunNestChange.Decrease;
                data.ExtraText = string.Format(_text(RunStrings.ShopNestLose), after);
            }
            else
            {
                data.Change = ERunNestChange.Same;
                data.ExtraText = string.Format(_text(RunStrings.ShopNestSame), after);
            }
        }

        private void Notify()
        {
            Changed?.Invoke();
        }

        private void ApplyPrice(RunShopSlotViewData data, int price, bool bought)
        {
            data.PriceText = bought ? _text(RunStrings.ShopBought) : string.Format(_text(RunStrings.ShopCoins), price);
            data.ShortageText = string.Empty;
            if (bought)
            {
                data.State = ERunShopSlotState.Sold;
            }
            else if (_session.Coins < price)
            {
                data.State = ERunShopSlotState.Poor;
                data.ShortageText = string.Format(_text(RunStrings.ShopShort), price - _session.Coins);
            }
            else
            {
                data.State = ERunShopSlotState.Buyable;
            }
        }

        private void ApplyTier(RunShopSlotViewData data, RunShopSlot slot)
        {
            int to = slot.NextTier;
            data.IsTier = true;
            data.IconRace = slot.Race;
            data.NameText = string.Format(_text(RunStrings.ShopTierName), _speciesName(slot.Race.Value), to - 1, to);
            data.DescText = _text(RunStrings.ShopTierDesc);
            data.StrikeText = string.Format(_text(RunStrings.ShopStrike), _text(slot.Strike.NameKey), slot.Strike.Hits, (int)Math.Round(slot.Strike.ExtraRatio * 100f));
            List<ERunTierStepState> steps = new List<ERunTierStepState>();
            for (int tier = 1; tier <= RunShopDatabase.MaxTier; ++tier)
            {
                steps.Add(tier < to ? ERunTierStepState.Done : tier == to ? ERunTierStepState.Next : ERunTierStepState.Future);
            }
            data.TierSteps = steps;
        }

        private static string StageText(int linear)
        {
            return StageProgress.ChapterOf(linear) + "-" + StageProgress.IndexOf(linear);
        }
    }
}

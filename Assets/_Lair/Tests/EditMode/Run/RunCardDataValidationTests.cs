using System;
using System.Collections.Generic;
using System.Linq;
using Lair.Data;
using NUnit.Framework;

namespace Lair.Tests.EditMode
{
    //# 런 카드·숨은 능력 데이터 로드 검증 (run-roguelike-build §9.3, RB1 의 슬라이스 1 범위). 상점·상한·6종 전용 규칙은 해당 슬라이스 소관.
    public class RunCardDataValidationTests
    {
        private static T[] Add<T>(T[] rows, T row) => rows.Concat(new[] { row }).ToArray();

        private static T[] Without<T>(T[] rows, Func<T, bool> match) => rows.Where(r => match(r) == false).ToArray();

        private static RunCardRow Card(RunTestData d, string id) => d.Cards.Cards.First(r => r.cardId == id);

        private static RunCard_OpRow Op(RunTestData d, string id) => d.Cards.Ops.First(r => r.cardId == id && r.opIndex == 0);

        private static TestCaseData Case(string name, string fragment, Action<RunTestData> mutate)
            => new TestCaseData(mutate, fragment).SetName("RB1_" + name);

        private static IEnumerable<TestCaseData> Violations()
        {
            yield return Case("카드ID_중복", "RunCard.json cardId", d => d.Cards.Cards = Add(d.Cards.Cards, d.Cards.Cards[0]));
            yield return Case("알수없는_분류", "알 수 없는 값", d => Card(d, "Boost_Hp").category = "Nope");
            yield return Case("알수없는_대상방식", "알 수 없는 값", d => Card(d, "Boost_Hp").targetKind = "Nope");
            yield return Case("분류_행_누락", "RunCardCategory.json 에", d => d.Cards.Categories = Without(d.Cards.Categories, r => r.category == "Combo"));
            yield return Case("분류_음수_가중치", "offerWeight", d => d.Cards.Categories[0].offerWeight = -1);
            yield return Case("문구_ID_없음", "Strings_Ko", d => Card(d, "Boost_Hp").nameKey = 987654);
            yield return Case("공통강화_이름_자리표시자_없음", "하나만", d => Card(d, "Boost_Hp").nameKey = Card(d, "Filler_Hp").nameKey);
            yield return Case("효과줄_없음", "RunCard_Op 행이 없음", d => d.Cards.Ops = Without(d.Cards.Ops, r => r.cardId == "Boost_Hp"));
            yield return Case("효과줄_번호_불연속", "0부터 연속", d => Op(d, "Boost_Hp").opIndex = 1);
            yield return Case("알수없는_효과", "알 수 없는 값", d => Op(d, "Boost_Hp").op = "Nope");
            yield return Case("배율_0", "맞지 않음", d => Op(d, "Boost_Hp").value = 0f);
            yield return Case("배율_음수", "맞지 않음", d => Op(d, "Boost_Hp").value = -1.3f);
            yield return Case("마릿수_소수", "맞지 않음", d => d.Cards.Ops.First(r => r.op == "OutputAdd").value = 1.5f);
            yield return Case("엽전_0", "맞지 않음", d => Op(d, "Filler_Coin").value = 0f);
            yield return Case("강화에_마릿수", "배율 효과만", d => Op(d, "Boost_Hp").op = "OutputAdd");
            yield return Case("강화에_엽전", "배율 효과만", d => Op(d, "Boost_Hp").op = "Coin");
            yield return Case("Species카드_대상행_없음", "Species 카드만", d => d.Cards.Species = Without(d.Cards.Species, r => r.cardId == "Boost_WraithShell"));
            yield return Case("공통카드에_대상행", "Species 카드만",
                d => d.Cards.Species = Add(d.Cards.Species, new RunCard_SpeciesRow { cardId = "Boost_Hp", race = "Nox" }));
            yield return Case("대상행_중복", "RunCard_Species.json", d => d.Cards.Species = Add(d.Cards.Species, d.Cards.Species[0]));
            yield return Case("대상행_모르는_몬스터", "RunCard_Species.json", d => d.Cards.Species[0].race = "Nope");
            yield return Case("조합_대상_1종", "대상 몬스터 수",
                d => d.Cards.Species = Without(d.Cards.Species, r => r.cardId == "Combo_WallCurse" && r.race == "Hexia"));
            yield return Case("변신_대상_2종", "대상 몬스터 수",
                d => d.Cards.Species = Add(d.Cards.Species, new RunCard_SpeciesRow { cardId = "Evolve_WraithSplit", race = "Nox" }));
            yield return Case("변신_상한행_없음", "RunCard_Limit", d => d.Cards.Limits = Without(d.Cards.Limits, r => r.cardId == "Evolve_WraithSplit"));
            yield return Case("채움에_상한행", "RunCard_Limit",
                d => d.Cards.Limits = Add(d.Cards.Limits, new RunCard_LimitRow { cardId = "Filler_Hp", maxStack = 1 }));
            yield return Case("상한_0", "maxStack", d => d.Cards.Limits[0].maxStack = 0);
            yield return Case("채움_수_부족", "Filler 카드 수", d => d.Config.offerCount = 4);
            yield return Case("효과_지정몬스터가_대상밖", "RunCard_Op_Race", d => d.Cards.OpRaces[0].race = "Nox");
            yield return Case("모르는_연출", "RunCard_ShotFx", d => d.Cards.ShotFx[0].fx = "Nope");
            yield return Case("강화_아이콘행_없음", "아이콘 관계", d => d.Cards.Icons = Without(d.Cards.Icons, r => r.cardId == "Boost_Hp"));
            yield return Case("채움_기호아이콘_없음", "아이콘 관계", d => d.Cards.IconSymbols = Without(d.Cards.IconSymbols, r => r.cardId == "Filler_Hp"));
            yield return Case("채움에_아이콘행", "아이콘 관계",
                d => d.Cards.Icons = Add(d.Cards.Icons, new RunCard_IconRow { cardId = "Filler_Hp", icon = "RunCardIconBoostHp" }));
            yield return Case("두_아이콘_관계", "아이콘 관계",
                d => d.Cards.IconSymbols = Add(d.Cards.IconSymbols, new RunCard_IconSymbolRow { cardId = "Boost_WraithShell", symbol = "Coin" }));
            yield return Case("채움_아닌_카드가_기호만", "아이콘 관계", d =>
            {
                d.Cards.Icons = Without(d.Cards.Icons, r => r.cardId == "Boost_WraithShell");
                d.Cards.IconSymbols = Add(d.Cards.IconSymbols, new RunCard_IconSymbolRow { cardId = "Boost_WraithShell", symbol = "Coin" });
            });
            yield return Case("아이콘_모르는_카드", "RunCard_Icon.json", d => d.Cards.Icons[0].cardId = "Nope");
            yield return Case("아이콘_모르는_값", "RunCard_Icon.json", d => d.Cards.Icons[0].icon = "Nope");
            yield return Case("아이콘_cardId_중복", "RunCard_Icon.json", d => d.Cards.Icons = Add(d.Cards.Icons, d.Cards.Icons[0]));
            yield return Case("바탕색_형식", "iconBgHex", d => d.Races[0].iconBgHex = "2F7D8C");
            yield return Case("바탕색_없음", "iconBgHex", d => d.Races[0].iconBgHex = null);
            yield return Case("대상_몬스터가_런_종족_밖", "아이콘 바탕색이 없음", d => d.UseSixRaces().Races.RemoveAll(r => r.race == "Hexia"));

            yield return Case("능력ID_중복", "RunSecret.json secretId", d => d.Cards.Secrets = Add(d.Cards.Secrets, d.Cards.Secrets[0]));
            yield return Case("능력_문구_없음", "Strings_Ko", d => d.Cards.Secrets[0].descKey = 987654);
            yield return Case("조건_없음", "각각 1행 이상", d =>
            {
                d.Cards.Conditions = new RunSecret_ConditionRow[0];
                d.Cards.ConditionCards = new RunSecret_Condition_CardRow[0];
            });
            yield return Case("보상_없음", "각각 1행 이상", d => d.Cards.Rewards = new RunSecret_RewardRow[0]);
            yield return Case("조건_번호_불연속", "RunSecret_Condition.json", d => d.Cards.Conditions[0].conditionIndex = 5);
            yield return Case("조건_모르는_종류", "RunSecret_Condition.json", d => d.Cards.Conditions[0].kind = "Nope");
            yield return Case("조건_값_0", "1 이상", d => d.Cards.Conditions[0].value = 0);
            yield return Case("조건_카드행_없음", "RunSecret_Condition_Card", d => d.Cards.ConditionCards = new RunSecret_Condition_CardRow[0]);
            yield return Case("조건_카드가_대상_불가", "RunSecret_Condition_Card", d => d.Cards.ConditionCards[0].cardId = "Filler_Hp");
            yield return Case("조건_없는_카드행", "대응하는 조건 줄", d => d.Cards.ConditionCards = Add(d.Cards.ConditionCards,
                new RunSecret_Condition_CardRow { secretId = d.Cards.Secrets[0].secretId, conditionIndex = 9, cardId = "Boost_Hp" }));
            yield return Case("보상_번호_불연속", "RunSecret_Reward.json", d => d.Cards.Rewards[0].rewardIndex = 5);
            yield return Case("보상에_엽전", "쓸 수 없음", d => d.Cards.Rewards[0].op = "Coin");
            yield return Case("특성_4단계", "쓸 수 없음", d => d.Cards.Rewards.First(r => r.op == "TraitTier").value = 4f);

            yield return Case("제한시간_0", "battleSeconds", d => d.Config.battleSeconds = 0f);
            yield return Case("영웅_배율_0", "영웅 배율", d => d.Config.heroHpBase = 0f);
            yield return Case("성장_임계값_3개", "growthCardCounts", d => d.Config.growthCardCounts = new[] { 2, 4, 6 });
            yield return Case("성장_임계값_비오름차순", "growthCardCounts", d => d.Config.growthCardCounts = new[] { 2, 4, 4, 8 });
            yield return Case("카드_시점_오름차순", "cardHpThresholds", d => d.Config.cardHpThresholds = new[] { 1f, 0.25f, 0.6f });
            yield return Case("카드_시점_1초과", "cardHpThresholds", d => d.Config.cardHpThresholds = new[] { 1.2f, 0.25f });
            yield return Case("카드_시점_1.0이_뒤에", "cardHpThresholds", d => d.Config.cardHpThresholds = new[] { 0.6f, 1f });
            yield return Case("카드_시점_0이하", "cardHpThresholds", d => d.Config.cardHpThresholds = new[] { 1f, 0f });
            yield return Case("카드_시점_음수", "cardHpThresholds", d => d.Config.cardHpThresholds = new[] { 1f, -0.1f });
            yield return Case("카드_시점_1.0_중복", "cardHpThresholds", d => d.Config.cardHpThresholds = new[] { 1f, 1f, 0.25f });
            yield return Case("카드_시점_없음", "cardHpThresholds", d => d.Config.cardHpThresholds = new float[0]);
            yield return Case("카드_시점이_스킬_해금과_겹침", "스킬 해금 비율", d => d.Config.cardHpThresholds = new[] { 1f, 0.85f, 0.25f });
            yield return Case("카드_시점_1점0없이_스킬_해금과_겹침", "스킬 해금 비율", d => d.Config.cardHpThresholds = new[] { 0.85f, 0.25f });
            yield return Case("카드_시점이_규칙_트리거와_겹침", "규칙 트리거", d => d.Config.cardHpThresholds = new[] { 1f, 0.55f, 0.25f });
        }

        [TestCaseSource(nameof(Violations))]
        public void 위반은_해당_항목을_알리며_로드에_실패한다(Action<RunTestData> mutate, string fragment)
        {
            RunTestData data = RunTestData.Shipped();
            mutate(data);

            ChapterDataException e = Assert.Throws<ChapterDataException>(() => data.Build());

            StringAssert.Contains(fragment, e.Message);
        }

        [Test]
        public void 카드_시점_1점0이_없어도_유효하고_시작_제시는_없다()
        {
            RunTestData data = RunTestData.Shipped();
            data.Config.cardHpThresholds = new[] { 0.9f, 0.6f, 0.25f };

            Assert.DoesNotThrow(() => data.Build());
            Assert.IsFalse(RunDatabase.HasStartCard(data.Config.cardHpThresholds));
            Assert.IsTrue(RunDatabase.HasStartCard(new[] { 1f, 0.6f, 0.25f }));
            Assert.IsFalse(RunDatabase.HasStartCard(new float[0]));
        }

        [Test]
        public void RB1_여러_위반은_한_번에_모아_보고한다()
        {
            RunTestData data = RunTestData.Shipped();
            Op(data, "Boost_Hp").value = 0f;
            data.Cards.Conditions[0].value = 0;
            data.Config.battleSeconds = 0f;

            ChapterDataException e = Assert.Throws<ChapterDataException>(() => data.Build());

            StringAssert.Contains("RunCard_Op", e.Message);
            StringAssert.Contains("RunSecret_Condition", e.Message);
            StringAssert.Contains("battleSeconds", e.Message);
        }

        [Test]
        public void 출하_숨은_능력_보상의_특성은_성장_데이터와_대조해도_통과한다()
        {
            RunTestData data = RunTestData.Shipped();

            Assert.DoesNotThrow(() => RunDatabase.Build(data.ToSet(), FormationTestKit.ShippedDb(), WorldMapTestSupport.ShippedCards(),
                growth: GrowthTestKit.Shipped(), text: WorldMapTestSupport.Text));
        }

        [Test]
        public void 출하_데이터는_2B_6종과_분류별_장수를_갖는다()
        {
            RunDatabase db = RunTestKit.ShippedDb();

            int Count(ERunCardCategory category) => db.Cards.Cards.Count(c => c.Category == category);

            Assert.AreEqual(9, Count(ERunCardCategory.Boost), "공통 3 + 고유 6");
            Assert.AreEqual(12, Count(ERunCardCategory.Evolve));
            Assert.AreEqual(6, Count(ERunCardCategory.Combo));
            Assert.AreEqual(3, Count(ERunCardCategory.Filler));
            CollectionAssert.AreEquivalent(RunSliceKit.Races.Concat(RunSliceKit.NewRaces).ToArray(), db.Races.ToArray());
            foreach (ERace race in db.Races)
            {
                Assert.AreEqual(2, db.Cards.Cards.Count(c => c.Category == ERunCardCategory.Evolve && c.Races.Contains(race)), race + " 변신 두 갈래");
                Assert.AreEqual(2, db.Cards.Cards.Count(c => c.Category == ERunCardCategory.Combo && c.Races.Contains(race)), race + " 조합 2");
            }
        }
    }
}

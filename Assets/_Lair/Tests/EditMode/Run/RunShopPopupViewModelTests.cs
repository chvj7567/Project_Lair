using System;
using System.Linq;
using System.Text.RegularExpressions;
using Lair.Data;
using Lair.RunMode;
using NUnit.Framework;

namespace Lair.Tests.EditMode
{
    //# 런 상점 팝업 VM 2B 표시값 — 팀 보너스 띠·영입 칸·둥지별 변경 표시·위치 이름 (run-2b-ui-and-art §4, 게이트 UI1~UI3). View 없이 VM 만 테스트한다(Rule 02 §6).
    public class RunShopPopupViewModelTests
    {
        private static readonly ERace L = ERace.Lemur;    //# 망령
        private static readonly ERace N = ERace.Nox;      //# 사신
        private static readonly ERace H = ERace.Hexia;    //# 저주술사
        private static readonly ERace I = ERace.Ignis;    //# 도깨비불
        private static readonly ERace M = ERace.Miar;     //# 역병귀
        private static readonly ERace P = ERace.Phantas;  //# 환령

        private RunDatabase _db;
        private FormationDatabase _formation;

        [OneTimeSetUp]
        public void 출하_데이터를_한_번_로드한다()
        {
            _db = RunShopKit.BuildRawShipped();
            _formation = FormationTestKit.ShippedDb();
        }

        private string SpeciesName(ERace race) => SpeciesVisual.SpeciesName(_formation.MonstersOf(race)[0]);

        private static string Plain(string rich) => Regex.Replace(rich, "<[^>]+>", string.Empty);

        private static string Text(int id) => WorldMapTestSupport.Text(id);

        //# nests(둥지 인덱스 0~5 의 종족)에 맞는 세션 + 상점. recruit 이 영입 칸에 진열되는 시드를 찾는다(recruit 이 null 이면 첫 시드).
        private RunShopPopupViewModel Build(ERace[] nests, ERace? recruit, int coins, out RunSession session, out int recruitIndex)
        {
            ERace[] selected = nests.Distinct().Take(3).ToArray();
            for (int seed = 1; seed <= 3000; ++seed)
            {
                RunSession candidate = new RunSession(selected, nests, 0, 1, _db.Cards, seed);
                candidate.AddCoins(coins);
                RunShop shop = new RunShop(_db, candidate);
                int found = recruit.HasValue ? Array.FindIndex(shop.Recruits.ToArray(), r => r.Race == recruit.Value) : 0;
                if (found < 0)
                    continue;
                session = candidate;
                recruitIndex = found;
                return new RunShopPopupViewModel(shop, candidate, _db, Text, SpeciesName, () => { });
            }
            throw new InvalidOperationException("조건에 맞는 영입 진열 시드를 찾지 못함");
        }

        //# 둥지 인덱스(0~5)로 쓰는 6곳 — 슬라이스 기본 배치(사신 0·3, 망령 1·2, 저주술사 4·5).
        private static readonly ERace[] Slice = { N, L, L, N, H, H };

        [Test]
        public void UI2_팀_보너스_띠는_k종에_따라_보너스와_다음_보너스를_보여주고_6종은_괄호가_없다()
        {
            ERace[][] layouts =
            {
                new[] { L, L, L, N, N, N },
                Slice,
                new[] { L, L, N, N, H, I },
                new[] { L, L, N, H, I, M },
                new[] { L, N, H, I, M, P },
            };
            string[] expected =
            {
                "출전 2종 · 팀 +0% (4종이면 +12%)",
                "출전 3종 · 팀 +0% (4종이면 +12%)",
                "출전 4종 · 팀 +12% (5종이면 +22%)",
                "출전 5종 · 팀 +22% (6종이면 +35%)",
                "출전 6종 · 팀 +35%",
            };
            for (int i = 0; i < layouts.Length; ++i)
            {
                RunShopPopupViewModel vm = Build(layouts[i], null, 0, out RunSession session, out int recruit);

                Assert.AreEqual(expected[i], Plain(vm.TeamBonusText), "k=" + (i + 2));
            }
            Assert.IsFalse(Plain(Build(layouts[4], null, 0, out RunSession s6, out int r6).TeamBonusText).Contains("("), "6종은 다음 보너스가 없어 괄호 전체 생략");
        }

        [Test]
        public void 영입_칸은_새_몬스터면_종류_증가_출전_중이면_둥지_증가를_안내하고_가격은_엽전이다()
        {
            RunShopPopupViewModel fresh = Build(Slice, I, 200, out RunSession s1, out int iIndex);
            RunShopSlotViewData freshData = fresh.Slot(iIndex);

            Assert.AreEqual("도깨비불 영입", freshData.NameText);
            Assert.AreEqual("새 몬스터면 4종", freshData.DescText);
            Assert.AreEqual("아직 출전하지 않았어요", freshData.TagText);
            Assert.AreEqual(I, freshData.IconRace);
            Assert.IsTrue(freshData.NeedsNest);
            Assert.AreEqual("엽전 80", freshData.PriceText);
            Assert.AreEqual(ERunShopSlotState.Buyable, freshData.State);

            RunShopPopupViewModel owned = Build(Slice, L, 200, out RunSession s2, out int lIndex);
            RunShopSlotViewData ownedData = owned.Slot(lIndex);

            Assert.AreEqual("출전 중 · 둥지가 하나 늘어요", ownedData.DescText);
            Assert.AreEqual("지금 둥지 2곳", ownedData.TagText);
            Assert.AreEqual(4, fresh.SlotCount, "영입 2 + 일반 2");
        }

        [Test]
        public void UI3_영입_선택_중_둥지는_바꾼_뒤_종류_수를_k와_비교해_늘면_바꾸면_같으면_유지_줄면_감소로_표시된다()
        {
            //# k=3 (사신·망령·저주술사), 도깨비불 영입 — 둥지 2곳인 사신 둥지를 바꾸면 4종.
            RunShopPopupViewModel gain = Build(Slice, I, 200, out RunSession s1, out int iIndex);
            gain.PressSlot(iIndex);
            RunShopNestViewData gainNest = gain.Nest(0);
            Assert.AreEqual("바꾸면 4종", gainNest.ExtraText);
            Assert.AreEqual(ERunNestChange.Increase, gainNest.Change);
            Assert.IsTrue(gainNest.Selectable);

            //# k=4 (망령 2·사신 2·저주술사 1·도깨비불 1), 역병귀 영입 — 단독 둥지를 바꾸면 종류 수 유지, 2곳인 둥지는 5종.
            ERace[] four = { L, L, N, N, H, I };
            RunShopPopupViewModel same = Build(four, M, 200, out RunSession s2, out int mIndex);
            same.PressSlot(mIndex);
            Assert.AreEqual("4종 유지", same.Nest(4).ExtraText);
            Assert.AreEqual(ERunNestChange.Same, same.Nest(4).Change);
            Assert.AreEqual("바꾸면 5종", same.Nest(0).ExtraText);

            //# 감소 — k=6 → 5종, k=5 → 4종, k=4 → 3종.
            AssertDecrease(new[] { L, N, H, I, M, P }, L, 1, "5종으로 감소");
            AssertDecrease(new[] { L, L, N, H, I, M }, L, 2, "4종으로 감소");
            AssertDecrease(four, N, 4, "3종으로 감소");
        }

        private void AssertDecrease(ERace[] nests, ERace recruit, int nestIndex, string expected)
        {
            RunShopPopupViewModel vm = Build(nests, recruit, 200, out RunSession session, out int index);
            vm.PressSlot(index);

            RunShopNestViewData data = vm.Nest(nestIndex);

            Assert.AreEqual(expected, data.ExtraText);
            Assert.AreEqual(ERunNestChange.Decrease, data.Change);
            Assert.IsTrue(data.Selectable, "감소여도 선택은 가능(경고만)");
        }

        [Test]
        public void UI3_이미_그_몬스터인_둥지는_이미_몬스터로_어두워지고_선택_불가이며_눌러도_구매되지_않는다()
        {
            RunShopPopupViewModel vm = Build(Slice, L, 200, out RunSession session, out int index);
            vm.PressSlot(index);

            RunShopNestViewData already = vm.Nest(1);

            Assert.AreEqual("이미 " + SpeciesName(L), already.ExtraText);
            Assert.IsTrue(already.Dimmed);
            Assert.IsFalse(already.Selectable);
            Assert.AreEqual(ERunNestChange.None, already.Change);
            Assert.IsFalse(vm.Nest(0).Dimmed, "다른 몬스터 둥지는 어둡지 않다");

            vm.PressNest(1);

            Assert.AreEqual(200, session.Coins, "엽전 차감 없음");
            StringAssert.Contains(Text(RunStrings.ShopFailed), vm.MessageText);
        }

        [Test]
        public void 영입_구매는_위치_이름이_붙은_안내와_함께_둥지를_바꾸고_팀_보너스_띠가_바로_갱신된다()
        {
            RunShopPopupViewModel vm = Build(new[] { L, L, N, N, H, I }, M, 200, out RunSession session, out int index);
            Assert.AreEqual("출전 4종 · 팀 +12% (5종이면 +22%)", Plain(vm.TeamBonusText));

            vm.PressSlot(index);
            StringAssert.Contains("바꿀 둥지를 고르세요", vm.MessageText);
            vm.PressNest(0);

            Assert.AreEqual(M, session.NestRace[0]);
            Assert.AreEqual(120, session.Coins);
            StringAssert.Contains("오른쪽 둥지 · 역병귀 영입", vm.MessageText);
            Assert.AreEqual("출전 5종 · 팀 +22% (6종이면 +35%)", Plain(vm.TeamBonusText));
            Assert.AreEqual(ERunShopSlotState.Sold, vm.Slot(index).State);
            Assert.IsFalse(vm.Nest(1).Selectable, "선택은 구매와 함께 해제");
        }

        [Test]
        public void 같은_영입_칸을_다시_누르면_선택이_취소되고_힌트로_돌아간다()
        {
            RunShopPopupViewModel vm = Build(Slice, I, 200, out RunSession session, out int index);

            vm.PressSlot(index);
            Assert.IsTrue(vm.Slot(index).IsSelected);
            vm.PressSlot(index);

            Assert.IsFalse(vm.Slot(index).IsSelected);
            Assert.AreEqual(Text(RunStrings.ShopHint), vm.MessageText);
            Assert.AreEqual(ERunNestChange.None, vm.Nest(0).Change);
        }

        [Test]
        public void UI1_위치_이름_6개는_둥지_인덱스마다_기획서_2_1_표와_같다()
        {
            string[] expected = { "오른쪽", "위 오른쪽", "위 왼쪽", "왼쪽", "아래 왼쪽", "아래 오른쪽" };
            RunShopPopupViewModel vm = Build(Slice, null, 0, out RunSession session, out int index);

            for (int i = 0; i < 6; ++i)
            {
                Assert.AreEqual(expected[i], Text(RunStrings.ShopPos(i)), "둥지 인덱스 " + i);
                Assert.AreEqual(expected[i], vm.Nest(i).PositionText);
            }
            Assert.AreEqual(0, RunStrings.ShopPos(6));
            Assert.AreEqual(0, RunStrings.ShopPos(-1));
        }
    }
}

using Lair.Data;

namespace Lair.RunMode
{
    //# 런 전투 승리 → 상점 → 다음 전투 흐름의 진입점 (run-roguelike-build §6.3, §6.4). 전투 컨트롤러와 상점 UI 가 함께 쓴다.
    public static class RunShopFlow
    {
        //# 상점 UI 단계가 부팅 시 등록한다. null 이면 상점 흐름 전체를 건너뛴다(기존 동작).
        public static IRunShopPresenter Presenter { get; set; }

        //# 다음 스테이지 데이터(스테이지·영웅)가 있는가. 시험판 상한(RunConfig_StageCap)은 아직 코드에 없어 데이터 끝까지 이어진다.
        public static bool HasNextStage(ChapterDatabase chapters, int stageLinear)
        {
            return chapters != null && chapters.GetStageByLinear(stageLinear + 1) != null && chapters.GetHeroOfLinear(stageLinear + 1) != null;
        }

        //# 클리어 엽전을 한 번 지급하고 지급액을 돌려준다. 상점 데이터가 없으면 지급 없이 0.
        public static int GrantClearCoins(RunDatabase db, IRunSession session, float remainingSeconds)
        {
            if (db == null || db.Shop == null || session == null)
                return 0;
            int coins = RunShopRules.ClearReward(db.Shop.Shop, remainingSeconds);
            session.AddCoins(coins);
            return coins;
        }

        //# 상점 방문을 열어 진열한다(생성자가 방문 열기·유물 상인 판정까지). 상점 데이터가 없으면 null.
        public static IRunShop CreateShop(RunDatabase db, IRunSession session)
        {
            if (db == null || db.Shop == null || session == null)
                return null;
            return new RunShop(db, session);
        }

        //# [다음 전투] — 방문을 닫아 빈손 연속을 기록하고 스테이지 번호를 올린다. 전투 씬 재로드는 호출부.
        public static void Finish(IRunShop shop, IRunSession session)
        {
            shop.Close();
            session.AdvanceStage();
        }
    }
}

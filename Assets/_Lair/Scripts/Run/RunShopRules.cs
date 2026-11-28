using System;
using Lair.Data;

namespace Lair.RunMode
{
    //# 런 상점 순수 산식 (run-roguelike-build §5.2, §5.3). Unity 비의존.
    public static class RunShopRules
    {
        //# 클리어 엽전 = clearCoins + floor(남은 초 / 10) x coinsPer10Sec. 남은 시간이 0 이하면 기본만.
        public static int ClearReward(RunShopRow shop, float remainingSeconds)
        {
            int tens = remainingSeconds > 0f ? (int)Math.Floor(remainingSeconds / 10f) : 0;
            return shop.clearCoins + tens * shop.coinsPer10Sec;
        }

        //# refreshCount = 이 방문에서 이미 새로고침한 횟수. 30 -> 50 -> 70.
        public static int RefreshCost(RunShopRow shop, int refreshCount)
        {
            return shop.refreshBaseCost + shop.refreshStepCost * refreshCount;
        }
    }
}

using System.Collections.Generic;
using ChvjUnityInfra;
using Lair.Data;
using Lair.Meta;
using Lair.RunMode;
using Lair.UI;
using UnityEditor;

namespace Lair.EditorTools
{
    //# Play 중 결과창(ResultPopup) 미리보기 진입점 — 표시용 Arg 만 만들며 MetaProfile 은 건드리지 않는다. 인자 없음.
    public static partial class PlayDriver
    {
        public static string ShowResultWinPreview()
        {
            if (EditorApplication.isPlaying == false)
                return NotPlaying;

            CHMUI.Instance.ShowUI(EUI.ResultPopup, new ResultPopupArg
            {
                Result = BattleResult.Win,
                HasMeta = true,
                SoulsGained = 180,
                XpGained = 60,
                ClearTime = 222.1f,
                IsNewBest = true,
                Difficulty = 2,
                CurrencyGains = new List<CurrencyGain>
                {
                    new CurrencyGain { Currency = ECurrency.AwakenStone, Amount = 25 },
                },
                HasRelicDrop = true,
                RelicId = ERelic.HeartOfStone.ToString(),
                RelicIsNew = true,
                RelicAutoEquipped = true,
            });
            return "OK result win";
        }

        public static string ShowResultLosePreview()
        {
            if (EditorApplication.isPlaying == false)
                return NotPlaying;

            CHMUI.Instance.ShowUI(EUI.ResultPopup, new ResultPopupArg
            {
                Result = BattleResult.Lose,
                HasMeta = true,
                SoulsGained = 40,
                XpGained = 15,
                ClearTime = 150f,
                HeroHpRatio = 0.18f,
                Difficulty = 1,
                HasRelicDrop = false,
            });
            return "OK result lose";
        }

        //# 런 결과 미리보기 3종 — 문구가 가장 긴 상태를 직접 적는다. 런 세션은 만들지도 바꾸지도 않는다.
        //# [상점으로] 는 누르면 아무 일도 하지 않는다.
        public static string ShowRunResultWinPreview()
        {
            return ShowRunPreview(BattleResult.Win, false, "1-1", () => { }, 5, 1, "OK run result win");
        }

        public static string ShowRunResultLosePreview()
        {
            return ShowRunPreview(BattleResult.Lose, false, "1-1", null, 0, 0, "OK run result lose");
        }

        public static string ShowRunResultClearPreview()
        {
            return ShowRunPreview(BattleResult.Win, true, "1-3", null, 12, 6, "OK run result clear");
        }

        private static string ShowRunPreview(BattleResult result, bool cleared, string stage, System.Action onRunShop, int cards, int secrets, string ok)
        {
            if (EditorApplication.isPlaying == false)
                return NotPlaying;

            RunResultData run = new RunResultData { IsRunCleared = cleared, StageText = stage, CardHeaderText = $"획득한 카드 {cards}장" };
            for (int i = 0; i < cards; ++i)
            {
                run.CardCells.Add(i % 2 == 0 ? "저주술사 날 갈기 <color=#ffb13d>[최상급]</color> x3" : "낫 던지기");
            }
            for (int i = 0; i < secrets; ++i)
            {
                run.SecretCells.Add("저주술사: 빈손의 저주");
            }
            CHMUI.Instance.ShowUI(EUI.ResultPopup, new ResultPopupArg
            {
                Result = result,
                IsRun = true,
                Run = run,
                OnRunShop = onRunShop,
                ClearTime = 101.4f,
                HeroHpRatio = 0.18f,
            });
            return ok;
        }
    }
}

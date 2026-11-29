using System;
using System.Collections.Generic;
using Lair.Battle;
using Lair.Data;

namespace Lair.RunMode
{
    //# 런 결과창에 보여 줄 확정 문구 (run-roguelike-build §6.7).
    public sealed class RunResultData
    {
        public bool IsRunCleared;
        public string StageText;           //# "1-3"
        public string CardHeaderText;      //# "획득한 카드 N장" (합치기 전 총 장수)
        public List<string> CardCells = new List<string>();     //# 최대 RunResultBuilder.CardCellCount, 등급은 리치 텍스트
        public List<string> SecretCells = new List<string>();   //# 깨어난 순 "{몬스터}: {이름}"
    }

    //# 세션 기록 → 결과창 문구. Unity 비의존 순수 함수.
    public static class RunResultBuilder
    {
        public const int CardCellCount = 12;

        public static RunResultData Build(RunDatabase db, IRunSession session, bool isRunCleared, Func<int, string> text, Func<ERace, string> speciesName)
        {
            RunResultData data = new RunResultData
            {
                IsRunCleared = isRunCleared,
                StageText = StageLabels.Number(session.StageLinear),
                CardHeaderText = string.Format(text(RunStrings.ResultCardHeader), session.Picks.Count),
            };
            AddCardCells(data.CardCells, db, session, text, speciesName);
            foreach (string secretId in session.AwakenedSecrets)
            {
                RunSecret secret = db.Cards.GetSecret(secretId);
                if (secret != null)
                {
                    data.SecretCells.Add(string.Format(text(RunStrings.ShopPair), speciesName(secret.Race), text(secret.NameKey)));
                }
            }
            return data;
        }

        //# (카드, 대상, 표시 등급)이 같으면 한 칸 — 순서는 칸이 처음 생긴 획득 순. 등급은 룰렛이 적용된 획득에만 있다.
        private static void AddCardCells(List<string> cells, RunDatabase db, IRunSession session, Func<int, string> text, Func<ERace, string> speciesName)
        {
            List<(string, ERace?, int?)> keys = new List<(string, ERace?, int?)>();
            Dictionary<(string, ERace?, int?), int> counts = new Dictionary<(string, ERace?, int?), int>();
            foreach (RunPick pick in session.Picks)
            {
                (string, ERace?, int?) key = (pick.CardId, pick.Race, pick.Rolled ? pick.Grade : (int?)null);
                if (counts.TryGetValue(key, out int count) == false)
                {
                    keys.Add(key);
                }
                counts[key] = count + 1;
            }

            //# 칸을 넘으면 마지막 칸을 "외 N장" 에 쓴다.
            int shown = keys.Count > CardCellCount ? CardCellCount - 1 : keys.Count;
            int rest = session.Picks.Count;
            for (int i = 0; i < shown; ++i)
            {
                (string cardId, ERace? race, int? grade) = keys[i];
                int count = counts[keys[i]];
                rest -= count;
                RunCard card = db.Cards.GetCard(cardId);
                string cell = card != null ? RunCardText.Name(card, race, text, speciesName) : cardId;
                SoulGradeRow row = grade.HasValue ? db.GradeRow(grade.Value) : null;
                if (row != null)
                {
                    cell += " <color=" + row.colorHex + ">" + string.Format(text(RunStrings.ResultGrade), text(row.nameKey)) + "</color>";
                }
                cells.Add(count > 1 ? string.Format(text(RunStrings.ResultCardCount), cell, count) : cell);
            }
            if (shown < keys.Count)
            {
                cells.Add(string.Format(text(RunStrings.ResultCardMore), rest));
            }
        }
    }
}

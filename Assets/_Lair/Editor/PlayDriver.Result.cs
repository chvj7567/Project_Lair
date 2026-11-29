using System.Collections.Generic;
using System.Linq;
using ChvjUnityInfra;
using Lair.Data;
using Lair.Meta;
using Lair.RunMode;
using Lair.UI;
using UnityEditor;

namespace Lair.EditorTools
{
    //# Play 중 결과창(ResultPopup) 미리보기 진입점 — 표시용 Arg(런은 메모리 RunSession 도)만 만들며 MetaProfile 은 건드리지 않는다. 인자 없음.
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

        private const int RunResultSecretCells = 6;

        //# 런 결과 미리보기 4종 — 던져 쓰는 메모리 RunSession(Current 에 세우지 않는다)을 실제 RunResultBuilder.Build 에 태운다.
        //# 데이터·문구는 Play 중 부팅 뒤에만 있다. 승리(다음 있음)의 [상점으로] 는 팝업을 닫기만 한다.
        public static string ShowRunResultWinPreview()
        {
            //# 12칸 만석 — 이름이 긴 강화 카드부터 등급 7종(첫 칸 x3), 나머지는 등급 없는 카드. 숨은 능력 6칸.
            return ShowRunPreview("OK run result win", BattleResult.Win, false, RunResultSecretCells, (session, db, cards) =>
            {
                List<(RunCard Card, ERace? Race)> boosts = cards.Where(c => c.Card.Category == ERunCardCategory.Boost).ToList();
                //# 긴 등급 이름이 긴 카드 이름과 만나게 한다.
                List<SoulGradeRow> grades = db.Grades.OrderByDescending(g => CHText.StringProvider.GetString(g.nameKey).Length).ThenByDescending(g => g.grade).ToList();
                int rolled = System.Math.Min(grades.Count, boosts.Count);
                for (int i = 0; i < rolled; ++i)
                {
                    RecordPicks(session, boosts[i], i == 0 ? 3 : 1, grades[i].grade);
                }
                foreach ((RunCard Card, ERace? Race) card in cards.Except(boosts.Take(rolled)).Take(RunResultBuilder.CardCellCount - rolled))
                {
                    RecordPicks(session, card, 1);
                }
                MarkSecrets(session, db, db.Cards.Secrets.Count);
            });
        }

        public static string ShowRunResultLosePreview()
        {
            //# 카드 0장, 숨은 능력 0개.
            return ShowRunPreview("OK run result lose", BattleResult.Lose, false, 0, (session, db, cards) => { });
        }

        public static string ShowRunResultClearPreview()
        {
            //# 보통 분량 — 같은 카드의 중복·등급 있음/없음이 섞인 7칸, 숨은 능력 2개.
            return ShowRunPreview("OK run result clear", BattleResult.Win, true, 0, (session, db, cards) =>
            {
                List<(RunCard Card, ERace? Race)> boosts = cards.Where(c => c.Card.Category == ERunCardCategory.Boost).ToList();
                RecordPicks(session, boosts[0], 2);
                RecordPicks(session, boosts[0], 1, db.Slot.neutralGrade);
                RecordPicks(session, boosts[1], 3);
                RecordPicks(session, boosts[1], 1, db.MaxGrade);
                foreach ((RunCard Card, ERace? Race) card in cards.Except(boosts).Take(3))
                {
                    RecordPicks(session, card, 1);
                }
                MarkSecrets(session, db, 2);
            });
        }

        public static string ShowRunResultOverflowPreview()
        {
            //# 후보 전부(12칸 초과) — 11칸 + "외 N장".
            return ShowRunPreview("OK run result overflow", BattleResult.Win, true, 0, (session, db, cards) =>
            {
                for (int i = 0; i < cards.Count; ++i)
                {
                    bool boost = cards[i].Card.Category == ERunCardCategory.Boost;
                    RecordPicks(session, cards[i], 1 + i % 2, boost && i % 2 == 0 ? db.MaxGrade : (int?)null);
                }
                MarkSecrets(session, db, 2);
            });
        }

        //# padSecrets > 깨울 수 있는 능력 수면 배치 확인용으로 같은 줄을 반복해 채운다.
        private static string ShowRunPreview(string ok, BattleResult result, bool cleared, int padSecrets,
            System.Action<RunSession, RunDatabase, List<(RunCard Card, ERace? Race)>> fill)
        {
            if (EditorApplication.isPlaying == false)
                return NotPlaying;
            RunDatabase db = RunDatabase.Current;
            if (db == null || FormationDatabase.Current == null || CHText.StringProvider == null)
                return "NO RunDatabase/strings";

            System.Func<int, string> text = CHText.StringProvider.GetString;
            System.Func<ERace, string> speciesName = race => SpeciesVisual.SpeciesName(FormationDatabase.Current.MonstersOf(race)[0]);
            //# (카드, 대상) 후보 — 화면 이름이 긴 순.
            List<(RunCard Card, ERace? Race)> cards = db.Cards.Cards
                .SelectMany(card => card.Target == ERunTarget.EachSpecies
                    ? db.Races.Select(race => (Card: card, Race: (ERace?)race))
                    : new[] { (Card: card, Race: card.Races.Count == 1 ? card.Races[0] : (ERace?)null) })
                .OrderByDescending(c => RunCardText.Name(c.Card, c.Race, text, speciesName).Length)
                .ToList();

            int stage = cleared && db.LastStageLinear.HasValue ? db.LastStageLinear.Value : db.Config.startStageLinear;
            //# 둥지 배치는 결과창 문구에 쓰이지 않아 출전 종족 목록을 그대로 넘긴다.
            RunSession session = new RunSession(db.Races, db.Races, 0, stage, db.Cards);
            fill(session, db, cards);

            RunResultData run = RunResultBuilder.Build(db, session, cleared, text, speciesName);
            for (int i = 0; run.SecretCells.Count > 0 && run.SecretCells.Count < padSecrets; ++i)
            {
                run.SecretCells.Add(run.SecretCells[i]);
            }
            System.Action close = () => CHMUI.Instance.CloseUI(EUI.ResultPopup);
            CHMUI.Instance.ShowUI(EUI.ResultPopup, new ResultPopupArg
            {
                Result = result,
                IsRun = true,
                Run = run,
                OnRunShop = result == BattleResult.Win && cleared == false ? close : null,
                ClearTime = 101.4f,
                HeroHpRatio = 0.18f,
            });
            return $"{ok} (cards={run.CardCells.Count}, secrets={run.SecretCells.Count})";
        }

        //# grade 가 있으면 룰렛이 적용된 획득으로 기록한다.
        private static void RecordPicks(RunSession session, (RunCard Card, ERace? Race) card, int count, int? grade = null)
        {
            for (int i = 0; i < count; ++i)
            {
                session.RecordPick(card.Card.Id, card.Race, grade ?? RunDatabase.Current.Slot.neutralGrade, grade.HasValue);
            }
        }

        private static void MarkSecrets(RunSession session, RunDatabase db, int count)
        {
            foreach (RunSecret secret in db.Cards.Secrets.Take(count))
            {
                session.MarkAwakened(secret.Id);
            }
        }
    }
}

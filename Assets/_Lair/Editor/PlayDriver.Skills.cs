using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using ChvjUnityInfra;
using Lair.Battle;
using Lair.Character;
using Lair.Data;
using Lair.Meta;
using Lair.Net;
using Lair.Village;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Lair.EditorTools
{
    //# 영웅 스킬 발동 확인 — 챕터 N 의 x-1 전투를 열고(잠긴 챕터 포함) HP 를 낮춰 해금시킨 뒤 시전 횟수·에러·캡처를 남긴다.
    //# 진입점(인자 없음): StartSkillSweep(10종) / StartSkillBattle(Temp/PlayDriverArg.txt 의 1~10, 쉼표 나열 가능) / SkillSweepStatus / StopSkillSweep / SkillSweepReport.
    //# 시전 감지는 런타임 훅 없이 CombatSkillRuntime._cooldownRemain 이 다시 커지는 순간을 본다.
    public static partial class PlayDriver
    {
        private const string SkillReportFile = "Temp/PlayDriverSkillReport.txt";
        private const string SkillShotDir = "Temp/skillshots";
        private const double SkillHeroLimitSec = 180;
        private const float SkillScale = 2f;
        private const float SkillHealFloor = 0.3f;
        private const float ShotPeakSec = 0.25f;   //# 0.6초 one-shot 이펙트의 정점 부근(게임 초)
        private static readonly float[] SkillStageRatios = { 0.84f, 0.64f, 0.44f };
        //# 첫 두 구간은 새 스킬 1회, 마지막 구간은 셋 모두 2회가 목표 — 값은 구간별 게임 시간 상한(초).
        private static readonly float[] SkillStageSeconds = { 25f, 25f, 80f };
        //# 두 번째 캡처 지연(예고·도약·비행이 끝난 뒤의 모양)에 쓰는 paramKey.
        private static readonly string[] SkillDelayKeys = { "warningSec", "chargeSec", "aimSec", "leapDurationSec", "throwDurationSec", "travelSec", "pullDurationSec" };

        private static readonly FieldInfo RunnerField = typeof(BattleController).GetField("_skillRunner", BindingFlags.NonPublic | BindingFlags.Instance);
        private static readonly FieldInfo ActiveField = typeof(HeroSkillRunner).GetField("_active", BindingFlags.NonPublic | BindingFlags.Instance);
        private static readonly FieldInfo PhasesField = typeof(HeroSkillRunner).GetField("_phases", BindingFlags.NonPublic | BindingFlags.Instance);
        private static readonly FieldInfo CooldownField = typeof(CombatSkillRuntime).GetField("_cooldownRemain", BindingFlags.NonPublic | BindingFlags.Instance);

        private sealed class SkillStat
        {
            public EHeroSkill Id;
            public float UnlockAt = -1f;
            public float FirstCastAt = -1f;
            public int Casts;
            public float ImpactDelay;   //# 0 = 즉발
            public bool Shot;
        }

        private sealed class SkillShot
        {
            public float At;
            public string Path;
        }

        private static bool _skillRunning;
        private static string _skillState = "idle";
        private static string _skillStep = string.Empty;
        private static string _skillBody = string.Empty;
        private static double _skillStart;
        private static double _skillLimit;
        private static int _skillErrors;
        private static readonly Stack<IEnumerator> SkillRoutine = new Stack<IEnumerator>();
        private static readonly List<string> SkillLines = new List<string>();
        private static readonly List<SkillStat> SkillStats = new List<SkillStat>();
        private static readonly Dictionary<Type, SkillStat> SkillByType = new Dictionary<Type, SkillStat>();
        private static readonly Dictionary<object, float> SkillCooldowns = new Dictionary<object, float>();
        private static readonly List<SkillShot> SkillShots = new List<SkillShot>();

        //# ---------------- 진입점 ----------------

        public static string StartSkillSweep() => StartSkills(Enumerable.Range(1, 10).ToList());

        public static string StartSkillBattle()
        {
            List<int> heroes = new List<int>();
            foreach (string part in ReadArg().Split(','))
            {
                if (int.TryParse(part.Trim(), out int hero) == false || hero < 1 || hero > 10)
                    return "ARG NOT 1..10: " + ReadArg();

                heroes.Add(hero);
            }

            return StartSkills(heroes);
        }

        public static string SkillSweepStatus() =>
            $"running={_skillRunning} state={_skillState} step={_skillStep} errors={_skillErrors} elapsed={(_skillRunning ? Now - _skillStart : 0):F0}s";

        public static string StopSkillSweep()
        {
            if (_skillRunning == false)
                return "NOT RUNNING";

            FinishSkills("사용자 중단");
            return "STOPPED";
        }

        public static string SkillSweepReport() => File.Exists(SkillReportFile) ? File.ReadAllText(SkillReportFile) : "NO REPORT";

        //# ---------------- 실행 ----------------

        private static string StartSkills(List<int> heroes)
        {
            if (_skillRunning || _running)
                return "ALREADY RUNNING";

            if (Application.isPlaying == false)
                return NotPlaying;

            if (RunnerField == null || ActiveField == null || PhasesField == null || CooldownField == null)
                return "REFLECTION FIELD MISSING (HeroSkillRunner/CombatSkillRuntime 변경 확인)";

            KeepRunning();
            BackupSave();
            _netStub = new OfflineApiClient();
            InstallNetStub();
            Directory.CreateDirectory(SkillShotDir);
            SkillLines.Clear();
            SkillRoutine.Clear();
            ClearSkillHero();
            _skillErrors = 0;
            _skillState = "RUNNING";
            _skillStep = "starting";
            _skillStart = Now;
            _skillLimit = 240 + heroes.Count * SkillHeroLimitSec;
            _skillRunning = true;
            Application.logMessageReceived += OnSkillLog;
            EditorApplication.update += SkillTick;
            SkillRoutine.Push(SkillScenario(heroes));
            WriteSkillReport();
            return "STARTED heroes=" + string.Join(",", heroes);
        }

        private static void SkillTick()
        {
            if (Application.isPlaying == false)
            {
                FinishSkills("Play 종료됨");
                return;
            }

            if (MetaSession.Api != _netStub)
            {
                InstallNetStub();
                SkillLine("net: 실서버 클라이언트가 설치돼 스텁을 다시 설치함 — 서버 쓰기 0 보장 불가");
            }

            if (Now - _skillStart > _skillLimit)
            {
                FinishSkills("전체 시간 상한");
                return;
            }

            if (SkillRoutine.Count == 0)
            {
                FinishSkills("완료");
                return;
            }

            try
            {
                IEnumerator top = SkillRoutine.Peek();
                if (top.MoveNext() == false)
                    SkillRoutine.Pop();
                else if (top.Current is IEnumerator sub)
                    SkillRoutine.Push(sub);
            }
            catch (Exception e)
            {
                SkillLine($"도구 내부 예외 [{_skillStep}]: {e}");
                if (SkillRoutine.Count <= 1)
                {
                    FinishSkills("내부 예외");
                    return;
                }

                //# 그 영웅만 버리고 다음 영웅으로 — 시나리오(맨 아래)만 남긴다.
                DumpSkillStats();
                ClearSkillHero();
                while (SkillRoutine.Count > 1)
                {
                    SkillRoutine.Pop();
                }
            }
        }

        private static void FinishSkills(string reason)
        {
            if (_skillRunning == false)
                return;

            _skillRunning = false;
            _skillState = "DONE";
            EditorApplication.update -= SkillTick;
            Application.logMessageReceived -= OnSkillLog;
            SkillRoutine.Clear();
            if (SkillStats.Count > 0)
            {
                SkillLine($"== (중단) {_skillStep}: {reason}");
                DumpSkillStats();
                ClearSkillHero();
            }

            _skillStep = reason;
            WriteSkillReport();
            if (Application.isPlaying)
            {
                Time.timeScale = 1f;
                EditorApplication.isPlaying = false;   //# EnteredEditMode 에서 SweepBoot 가 세이브를 복원
            }
        }

        private static void OnSkillLog(string condition, string stackTrace, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert)
                return;

            _skillErrors++;
            if (_skillErrors > 100)
                return;

            //# LogError 의 첫 프레임은 늘 Debug:LogError 라 건너뛴다.
            string frame = (stackTrace ?? string.Empty).Split('\n').FirstOrDefault(l => l.StartsWith("UnityEngine.Debug") == false) ?? string.Empty;
            SkillLine($"  {type} [{_skillStep}/{SceneManager.GetActiveScene().name} t={Time.timeSinceLevelLoad:F1}s] {condition.Split('\n')[0]} @ {frame.Trim()}");
        }

        private static IEnumerator SkillScenario(List<int> heroes)
        {
            //# 로딩 — 정적 데이터(스킬 DB 등)가 올라와야 전투에 들어갈 수 있다.
            double loadEnd = Now + 180;
            while (SceneManager.GetActiveScene().name == SceneLoading && Now < loadEnd)
            {
                List<Button> buttons = HudButtons();
                if (buttons.Count > 0)
                    buttons[0].onClick.Invoke();

                yield return Wait(1f);
            }

            foreach (int hero in heroes)
            {
                yield return SkillHeroRun(hero);
            }
        }

        private static IEnumerator SkillHeroRun(int hero)
        {
            EHero heroId = (EHero)(hero - 1);
            _skillStep = heroId.ToString();
            ClearSkillHero();

            //# 마을로 — 전투 중이면 포기 경로(저장·랭킹 제출 없음)를 그대로 쓴다.
            LeaveSkillBattle();

            yield return WaitUntil(() => SceneManager.GetActiveScene().name == SceneVillage
                && UnityEngine.Object.FindFirstObjectByType<VillageController>() != null && FindUI("VillageHud") != null, 60f);
            if (_waitOk == false)
            {
                SkillLine($"== {hero} {heroId}: 마을 진입 실패 (scene={SceneManager.GetActiveScene().name})");
                yield break;
            }

            yield return Wait(2f);

            //# 출격 게이트(ChapterGate)는 UI 에만 있다 — 선택 스테이지를 메모리에서 바꿔 바로 진입. 편성은 기본 6둥지.
            MetaProfile profile = MetaSession.GetOrLoad();
            profile.SelectedStage = (hero - 1) * 5 + 1;
            profile.SelectedDifficulty = 0;
            profile.HasCustomFormation = false;
            MetaSession.BattleMode = EBattleMode.Chapter;
            MetaSession.DailyContext = null;
            _skillBody = UseStandInBody(hero, heroId);
            VillageController village = UnityEngine.Object.FindFirstObjectByType<VillageController>();
            typeof(VillageController).GetMethod("EnterBattle", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(village, null);

            HeroSkillRunner runner = null;
            BattleController battle = null;
            yield return WaitUntil(() =>
            {
                if (SceneManager.GetActiveScene().name != SceneBattle)
                    return false;

                battle = UnityEngine.Object.FindFirstObjectByType<BattleController>();
                //# 카드 팝업 대신 "고르지 않음" — 트리거가 생기기 전에 걸어 둔다.
                if (battle != null)
                    battle.DebugAutoPicker = (choices, source) => null;

                runner = battle == null ? null : (HeroSkillRunner)RunnerField.GetValue(battle);
                return runner != null && PhasesField.GetValue(runner) != null;
            }, 60f);
            if (_waitOk == false)
            {
                SkillLine($"== {hero} {heroId}{_skillBody}: 전투 진입 실패");
                yield break;
            }

            Health health = runner.GetComponent<Health>();
            foreach (HeroSkillPhase phase in (IReadOnlyList<HeroSkillPhase>)PhasesField.GetValue(runner))
            {
                CombatSkillData data = (CombatSkillData)phase.Skill;
                float delay = SkillDelayKeys.Where(data.Params.Values.ContainsKey).Select(data.Params.Get).FirstOrDefault();
                //# 회오리는 당김이 끝난 뒤에 예고 시간이 흐른다.
                if (data.Id == EHeroSkill.Whirlwind)
                    delay += data.Params.Get("pullDurationSec");
                SkillStat stat = new SkillStat { Id = data.Id, ImpactDelay = delay };
                SkillStats.Add(stat);
                SkillByType[data.CreateRuntime().GetType()] = stat;
            }

            int minMonsters = int.MaxValue;
            int maxMonsters = 0;
            double realEnd = Now + SkillHeroLimitSec;
            string endReason = "정상";
            yield return Wait(3f);

            for (int stage = 0; stage < SkillStageRatios.Length && endReason == "정상"; stage++)
            {
                float stageEnd = float.MaxValue;
                while (true)
                {
                    if (runner == null || health == null || health.IsAlive == false || FindUI("ResultPopup") != null)
                    {
                        endReason = $"전투가 먼저 끝남 (구간 {stage + 1})";
                        break;
                    }

                    if (Now > realEnd)
                    {
                        endReason = $"영웅당 실시간 상한 (구간 {stage + 1}, timeScale={Time.timeScale})";
                        break;
                    }

                    if (health.Ratio >= SkillStageRatios[stage] && stageEnd == float.MaxValue)
                    {
                        //# 한 번에 10% 미만씩 — 무적·감쇄가 있으면 다음 틱에 이어서 깎는다.
                        health.TakeDamage(Mathf.Max(1, health.Max / 20));
                    }
                    else if (stageEnd == float.MaxValue)
                    {
                        stageEnd = Time.time + SkillStageSeconds[stage];
                    }

                    if (health.Ratio < SkillHealFloor)
                        health.Heal(health.Max / 10);

                    SampleSkills(runner, heroId);

                    //# 정지(컷인)는 건드리지 않는다. 캡처 대기 중에는 1배속 + 프레임당 게임 시간 고정 —
                    //# PNG 쓰기로 프레임이 길어져도 다음 캡처 시점(과 0.6초 이펙트)이 지나가 버리지 않는다.
                    bool capturing = SkillShots.Count > 0;
                    if (Time.timeScale > 0f)
                        Time.timeScale = capturing ? 1f : SkillScale;
                    Time.captureDeltaTime = capturing ? 1f / 60f : 0f;

                    TakeSkillShots();
                    int monsters = CharacterRegistry.Monsters.Count;
                    minMonsters = Mathf.Min(minMonsters, monsters);
                    maxMonsters = Mathf.Max(maxMonsters, monsters);

                    bool goalMet = stage < 2
                        ? SkillStats.Count > stage && SkillStats[stage].Casts >= 1
                        : SkillStats.All(s => s.Casts >= 2);
                    if (stageEnd != float.MaxValue && (Time.time > stageEnd || (goalMet && SkillShots.Count == 0)))
                        break;

                    yield return null;
                }
            }

            SkillLine($"== {hero} {heroId}{_skillBody} (stage{(hero - 1) * 5 + 1}): {endReason}, 몬스터 {(maxMonsters == 0 ? 0 : minMonsters)}~{maxMonsters}, 전투 {Time.timeSinceLevelLoad:F0}s");
            DumpSkillStats();
            ClearSkillHero();
            WriteSkillReport();
            Time.timeScale = 1f;
            LeaveSkillBattle();
            yield return Wait(1f);
        }

        private static void DumpSkillStats()
        {
            foreach (SkillStat s in SkillStats)
            {
                string result = s.UnlockAt < 0f ? "NOT UNLOCKED"
                    : s.Casts == 0 ? $"NO CAST (해금 t={s.UnlockAt:F1}s)"
                    : $"casts={s.Casts} (해금 t={s.UnlockAt:F1}s, 첫 시전 t={s.FirstCastAt:F1}s){(s.Shot ? string.Empty : " 캡처 없음")}";
                SkillLine($"  {s.Id}: {result}");
            }
        }

        private static void SampleSkills(HeroSkillRunner runner, EHero hero)
        {
            foreach (object runtime in (IEnumerable)ActiveField.GetValue(runner))
            {
                if (SkillByType.TryGetValue(runtime.GetType(), out SkillStat stat) == false)
                    continue;

                float cooldown = (float)CooldownField.GetValue(runtime);
                if (SkillCooldowns.TryGetValue(runtime, out float previous) == false)
                {
                    stat.UnlockAt = Time.timeSinceLevelLoad;
                }
                else if (cooldown > previous)
                {
                    stat.Casts++;
                    if (stat.FirstCastAt < 0f)
                        stat.FirstCastAt = Time.timeSinceLevelLoad;

                    //# 스킬당 한 번 — cast+0.25(이펙트 정점), 지연형은 착탄+0.25 를 _2 로 한 장 더. 정지 중이면 다음 시전에 찍는다.
                    if (stat.Shot == false && Time.timeScale > 0f)
                    {
                        stat.Shot = true;
                        string basePath = $"{SkillShotDir}/{hero}_{stat.Id}";
                        //# 이전 실행의 그림이 남아 이번 것으로 보이지 않게 지운다.
                        File.Delete(basePath + ".png");
                        File.Delete(basePath + "_2.png");
                        SkillShots.Add(new SkillShot { At = Time.time + ShotPeakSec, Path = basePath + ".png" });
                        if (stat.ImpactDelay > 0f)
                            SkillShots.Add(new SkillShot { At = Time.time + stat.ImpactDelay + ShotPeakSec, Path = basePath + "_2.png" });
                    }
                }

                SkillCooldowns[runtime] = cooldown;
            }
        }

        //# CaptureScreenshot 은 프레임당 1장 — 때가 된 것 하나만 찍는다.
        private static void TakeSkillShots()
        {
            if (Time.timeScale <= 0f)
                return;

            SkillShot due = SkillShots.FirstOrDefault(s => Time.time >= s.At);
            if (due == null)
                return;

            SkillShots.Remove(due);
            ScreenCapture.CaptureScreenshot(Path.GetFullPath(due.Path));
        }

        //# 프리팹이 아직 없는 동방 영웅(6~10)은 AI 종류가 같은 서방 영웅(번호 -5)의 몸을 빌린다.
        //# 리소스 주소표만 메모리에서 바꾸므로 Play 를 끄면(도메인 리로드) 사라진다.
        private static string UseStandInBody(int hero, EHero heroId)
        {
            if (hero <= 5 || AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Lair/Art/Characters/{heroId}.prefab") != null)
                return string.Empty;

            EHero donor = (EHero)(hero - 6);
            FieldInfo field = typeof(CHMResource).GetField("_dicAssetInfo", BindingFlags.NonPublic | BindingFlags.Instance);
            IDictionary locations = (IDictionary)field.GetValue(CHMResource.Instance);
            locations[heroId.ToString()] = locations[donor.ToString()];
            return $" [대체 몸: {donor}]";
        }

        private static void LeaveSkillBattle()
        {
            if (SceneManager.GetActiveScene().name != SceneBattle)
                return;

            //# 진입이 중간에 끊긴 전투는 ExitToVillage 가 던진다 — 그때는 씬을 직접 연다.
            try
            {
                BattleController battle = UnityEngine.Object.FindFirstObjectByType<BattleController>();
                typeof(BattleController).GetMethod("ExitToVillage", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(battle, null);
            }
            catch (Exception e)
            {
                SkillLine("전투 나가기 실패, 마을 씬 직접 로드: " + (e.InnerException ?? e).GetType().Name);
                Time.timeScale = 1f;
                SceneManager.LoadScene(SceneVillage);
            }
        }

        private static void ClearSkillHero()
        {
            SkillStats.Clear();
            SkillByType.Clear();
            SkillCooldowns.Clear();
            SkillShots.Clear();
            Time.captureDeltaTime = 0f;
        }

        private static void SkillLine(string line)
        {
            SkillLines.Add(line);
        }

        private static void WriteSkillReport()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("=== PlayDriver Skill Report ===");
            sb.AppendLine($"state={_skillState} step={_skillStep} errors={_skillErrors} elapsed={Now - _skillStart:F0}s");
            sb.AppendLine("net: 오프라인 스텁 — 차단한 쓰기 " + (_netStub == null ? "-" : _netStub.BlockedSummary));
            sb.AppendLine("save: Temp/PlayDriverSaveBackup 백업, Edit 모드 복귀 때 복원 / 캡처: " + SkillShotDir);
            foreach (string line in SkillLines)
            {
                sb.AppendLine(line);
            }

            Directory.CreateDirectory("Temp");
            File.WriteAllText(SkillReportFile, sb.ToString());
        }
    }
}

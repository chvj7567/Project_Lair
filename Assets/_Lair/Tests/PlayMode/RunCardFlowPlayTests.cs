using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Lair.Battle;
using Lair.Character;
using Lair.Data;
using Lair.Meta;
using Lair.RunMode;
using Lair.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Lair.Tests.PlayMode
{
    //# 런 전투 통합 (run-roguelike-build §6.4·§6.6, RB10·RB12) — 전투 씬에서 첫 카드 창·정지·첫 소환·비오염까지.
    public class RunCardFlowPlayTests : BattlePlayTestBase
    {
        private const string BoostHp = "Boost_Hp";

        private EBattleMode _previousMode;
        private RunSession _previousSession;

        [SetUp]
        public void 정적_상태를_저장한다()
        {
            _previousMode = MetaSession.BattleMode;
            _previousSession = RunSession.Current;
        }

        [UnityTearDown]
        public IEnumerator 전투_씬을_비우고_원복한다()
        {
            MetaSession.BattleMode = _previousMode;
            RunSession.Current = _previousSession;
            Scene battle = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("RunCardFlowCleanup" + Time.frameCount));
            yield return SceneManager.UnloadSceneAsync(battle);
            CharacterRegistry.Monsters.Clear();
            CharacterRegistry.Heroes.Clear();
            Time.timeScale = 1f;
        }

        private static IEnumerator WaitRealtime(Func<bool> done, float timeout)
        {
            float elapsed = 0f;
            while (done() == false && elapsed < timeout)
            {
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        private static T Field<T>(object target, string name)
        {
            FieldInfo info = target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(info, target.GetType().Name + "." + name);
            return (T)info.GetValue(target);
        }

        //# 다시 뽑은 3장에 체력 강화가 있는 시드의 세션 — 첫 소환의 기대 체력을 확정하기 위해.
        private static RunSession SessionWithHpBoostAfterReroll(RunDatabase db)
        {
            ERace[] selected = db.Races.Take(db.Config.pickCount).ToArray();
            ERace[] nests = RunSession.Start(selected, db).NestRace.ToArray();
            for (int seed = 1; seed < 10000; ++seed)
            {
                RunSession session = new RunSession(selected, nests, db.Slot.startShards, db.Config.startStageLinear, db.Cards, seed);
                if (RunCardOffer.Draw(db, session, 0, 1).Any(c => c.Card.Id == BoostHp))
                {
                    session.AddRerolls(1);
                    return session;
                }
            }
            throw new InvalidOperationException("체력 강화가 나오는 시드를 찾지 못함");
        }

        [UnityTest]
        public IEnumerator 첫_카드를_고르기_전에는_멈춰_있고_한_번_고르면_첫_소환에_반영되며_프로필은_그대로다()
        {
            yield return EnsureCHMReady();
            Task<ChapterDatabase> load = RunDatabase.Current == null ? ChapterDatabaseLoader.LoadAsync() : ChapterDatabaseLoader.EnsureLoadedAsync();
            yield return new WaitUntil(() => load.IsCompleted);
            RunDatabase db = RunDatabase.Current;
            Assert.IsNotNull(db, "런 데이터 로드");

            RunSession session = SessionWithHpBoostAfterReroll(db);
            RunSession.Current = session;
            MetaSession.BattleMode = EBattleMode.Run;
            string profileBefore = JsonUtility.ToJson(MetaSession.GetOrLoad());
            CharacterRegistry.Monsters.Clear();
            CharacterRegistry.Heroes.Clear();

            yield return SceneManager.LoadSceneAsync("Battle");
            RunCardSelectionPopup popup = null;
            yield return WaitRealtime(() => (popup = Object.FindFirstObjectByType<RunCardSelectionPopup>()) != null, 30f);
            Assert.IsNotNull(popup, "전투 시작 카드 창");

            //# 30초를 기다려도 자동 선택·소환 없음.
            float waited = 0f;
            yield return WaitRealtime(() => (waited += Time.unscaledDeltaTime) > 30f, 35f);
            Assert.Greater(waited, 30f);
            Assert.IsTrue(popup != null && popup.isActiveAndEnabled);
            Assert.AreEqual(0f, Time.timeScale);
            Assert.IsFalse(popup.CanCloseByEsc);
            Assert.AreEqual(0, session.Picks.Count);
            Assert.AreEqual(0, CharacterRegistry.Monsters.Count, "1번째 카드 전에는 필드 몬스터 0");
            Assert.IsNull(Object.FindFirstObjectByType<CardSelectionPopup>(), "런은 기존 카드 창을 쓰지 않는다");

            BattleHud hud = Object.FindFirstObjectByType<BattleHud>();
            Assert.IsNotNull(hud);
            foreach (string panel in new[] { "_activeCountdown", "_buildPanel", "_synergyPanel" })
            {
                Assert.IsFalse(Field<Component>(hud, panel).gameObject.activeSelf, panel + " 는 런에서 숨김");
            }

            //# 다시 뽑은 뒤 같은 줄을 한 프레임에 두 번 누른다.
            string[] offered = RunCardOffer.Draw(db, session, 0, 1).Select(c => c.Card.Id).ToArray();
            int index = Array.IndexOf(offered, BoostHp);
            ERace race = RunCardOffer.Draw(db, session, 0, 1)[index].Race.Value;
            Field<Component>(popup, "_rerollButton").GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual(0, session.Rerolls);
            Assert.AreEqual(0, session.Picks.Count);
            CardView[] slots = Field<CardView[]>(popup, "_slots");
            Button pick = Field<Component>(slots[index], "_pickButton").GetComponent<Button>();

            pick.onClick.Invoke();
            pick.onClick.Invoke();

            Assert.AreEqual(1, session.Picks.Count, "획득 1회");
            Assert.AreEqual(BoostHp, session.Picks[0].CardId);
            Assert.AreEqual(race, session.Picks[0].Race);
            Assert.AreEqual(1, session.OfferCount);
            Assert.AreEqual(db.Slot.startShards, session.SoulShards);

            yield return WaitRealtime(() => Time.timeScale > 0f, 5f);
            Assert.AreEqual(1f, Time.timeScale, 0.001f);

            EMonster monster = FormationDatabase.Current.MonstersOf(race)[0];
            CharacterRegistry.Entry spawned = null;
            Time.timeScale = 4f;
            yield return WaitRealtime(() => (spawned = CharacterRegistry.Monsters.FirstOrDefault(
                e => e.Transform != null && e.Transform.GetComponent<MonsterTag>().Key == monster)) != null, 20f);
            Assert.IsNotNull(spawned, monster + " 첫 소환");
            float cardMul = db.Cards.GetCard(BoostHp).Ops[0].Value;
            Assert.AreEqual(Mathf.RoundToInt(BalanceConfig.Current.GetMonster(monster).Hp * cardMul), spawned.Transform.GetComponent<Health>().Max);

            //# 카드 시점 통과와 처치가 같은 타격 — 선택창 없이 끝나고, 런은 프로필을 쓰지 않는다.
            IHealth hero = CharacterRegistry.Heroes[0].Health;
            hero.TakeDamage(1000000);
            yield return WaitRealtime(() => Object.FindFirstObjectByType<ResultPopup>() != null, 20f);
            Assert.IsNotNull(Object.FindFirstObjectByType<ResultPopup>(), "결과창");
            Assert.IsNull(Object.FindFirstObjectByType<RunCardSelectionPopup>());
            Assert.AreEqual(1, session.Picks.Count);
            Assert.AreEqual(profileBefore, JsonUtility.ToJson(MetaSession.GetOrLoad()), "런 전후 MetaProfile 동일");
        }
    }
}

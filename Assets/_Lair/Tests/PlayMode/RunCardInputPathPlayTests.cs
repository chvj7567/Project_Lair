using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using ChvjUnityInfra;
using Lair.Battle;
using Lair.Data;
using Lair.RunMode;
using Lair.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Lair.Tests.PlayMode
{
    //# 런 카드 선택창의 실제 입력 경로 (run-card-icons §9.2 IC7) — 화면 좌표 레이캐스트 → ExecuteHierarchy.
    //# onClick.Invoke 는 부모로 올라가는 클릭을 재현하지 못해 쓰지 않는다. 전투 씬 없이 Canvas·EventSystem·팝업만 띄운다.
    public class RunCardInputPathPlayTests : BattlePlayTestBase
    {
        private GameObject _canvas;
        private GameObject _eventSystem;
        private RunCardSelectionPopup _popup;
        private RunSession _session;
        private RunCardPopupViewModel _vm;
        private int _acquired;
        private int _closed;

        [UnityTearDown]
        public IEnumerator 팝업과_캔버스를_정리한다()
        {
            //# 열려 있을 때만 닫는다 — 열리지 않은 팝업의 CloseUI 는 다음 ShowUI 를 바로 닫게 만든다.
            if (_popup != null && _popup.gameObject.activeSelf)
            {
                _popup.Close(reuse: false);
            }
            _popup = null;
            CHMUI.Instance.SetRoot(null);
            if (_canvas != null)
            {
                Object.Destroy(_canvas);
            }
            if (_eventSystem != null)
            {
                Object.Destroy(_eventSystem);
            }
            yield return null;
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

        private CardView[] Rows => Field<CardView[]>(_popup, "_slots");

        private GameObject Roulette(int index) => Field<RunRouletteSlotView[]>(_popup, "_rouletteSlots")[index].gameObject;

        private GameObject PickButton(int index) => Field<CHButton>(Rows[index], "_pickButton").gameObject;

        private RectTransform PickVisual(int index)
        {
            Transform visual = PickButton(index).transform.Find("PickVisual");
            Assert.IsNotNull(visual, "PickVisual " + index);
            return (RectTransform)visual;
        }

        //# 강화 2줄 + 강화 아닌 1줄 — 룰렛 상태 5종이 한 제시에서 모두 나온다.
        private static RunSession TwoBoostOneOtherSession(RunDatabase db)
        {
            ERace[] selected = db.Races.Take(db.Config.pickCount).ToArray();
            ERace[] nests = RunSession.Start(selected, db).NestRace.ToArray();
            for (int seed = 1; seed < 20000; ++seed)
            {
                RunSession session = new RunSession(selected, nests, db.Slot.startShards, db.Config.startStageLinear, db.Cards, seed);
                foreach (ERace race in selected)
                {
                    session.RecordPick("Boost_Hp", race, db.Slot.neutralGrade);
                }
                List<RunCardChoice> offer = RunCardOffer.Draw(db, session, 0, 0);
                if (offer.Count == 3 && offer.Count(c => c.Card.Category == ERunCardCategory.Boost) == 2)
                    return session;
            }
            throw new InvalidOperationException("강화 2장 + 비강화 1장 제시를 만드는 시드를 찾지 못함");
        }

        private IEnumerator OpenPopup()
        {
            yield return EnsureCHMReady();
            Task<ChapterDatabase> load = RunDatabase.Current == null ? ChapterDatabaseLoader.LoadAsync() : ChapterDatabaseLoader.EnsureLoadedAsync();
            yield return new WaitUntil(() => load.IsCompleted);
            RunDatabase db = RunDatabase.Current;
            Assert.IsNotNull(db, "런 데이터 로드");

            _canvas = new GameObject("RunCardInputCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = _canvas.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30000;
            CanvasScaler scaler = _canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            //# Expand — Game 창 비율과 무관하게 1280x720 전체가 화면 안에 든다.
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            if (EventSystem.current == null)
            {
                //# 입력 모듈은 붙이지 않는다 — 실제 마우스 입력이 섞이지 않게.
                _eventSystem = new GameObject("RunCardInputEventSystem", typeof(EventSystem));
            }
            CHMUI.Instance.SetRoot(_canvas.transform);

            _session = TwoBoostOneOtherSession(db);
            _acquired = 0;
            _closed = 0;
            _vm = new RunCardPopupViewModel(_session, db, new SystemSoulRandom(1), 0, "부제",
                id => id.ToString(), race => race.ToString(), (choice, grade) => ++_acquired);
            Task<UIBase> show = CHMUI.Instance.ShowUIAsync(EUI.RunCardSelectionPopup,
                new RunCardSelectionArg { ViewModel = _vm, OnClosed = () => ++_closed });
            yield return WaitRealtime(() => show.IsCompleted, 10f);
            Assert.IsTrue(show.IsCompleted, "팝업 로드 시간 초과");
            _popup = show.Result as RunCardSelectionPopup;
            Assert.IsNotNull(_popup, "RunCardSelectionPopup 로드");

            //# 레이캐스트는 캔버스가 한 번 그려져야 잡힌다.
            List<RaycastResult> hits = new List<RaycastResult>();
            for (int frame = 0; frame < 30 && hits.Count == 0; ++frame)
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                PointerEventData probe = new PointerEventData(EventSystem.current) { position = CenterOf((RectTransform)Roulette(0).transform) };
                EventSystem.current.RaycastAll(probe, hits);
            }
            Assert.IsNotEmpty(hits, "레이캐스트 준비 실패 — Game 창이 그려지는지 확인");
        }

        private static Vector2 CenterOf(RectTransform target)
        {
            return RectTransformUtility.WorldToScreenPoint(null, target.TransformPoint(target.rect.center));
        }

        //# 대상 중심의 화면 좌표에서 최상위 히트를 구한다.
        private static GameObject TopHit(RectTransform target, out PointerEventData data)
        {
            Vector2 point = CenterOf(target);
            Assert.IsTrue(point.x >= 0f && point.x <= Screen.width && point.y >= 0f && point.y <= Screen.height,
                target.name + " 중심 " + point + " 이 화면 " + Screen.width + "x" + Screen.height + " 밖");
            data = new PointerEventData(EventSystem.current) { position = point, button = PointerEventData.InputButton.Left };
            List<RaycastResult> hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(data, hits);
            Assert.IsNotEmpty(hits, target.name + " 위치에 히트 없음");
            data.pointerCurrentRaycast = hits[0];
            data.pointerPressRaycast = hits[0];
            return hits[0].gameObject;
        }

        //# 칸 중심 누름 — 칸이 입력을 먼저 받아 획득·줄 눌림이 없어야 한다.
        private void PressRouletteAndAssertNothingPicked(int index, ERunRouletteState expected)
        {
            string context = "줄 " + index + " " + expected;
            Assert.AreEqual(expected, _vm.Card(index).Roulette, context + " 준비 상태");
            int picks = _session.Picks.Count;
            GameObject slot = Roulette(index);

            GameObject top = TopHit((RectTransform)slot.transform, out PointerEventData data);
            Assert.AreSame(slot, top, context + " 최상위 히트 " + top.name);
            Assert.AreSame(slot, ExecuteEvents.GetEventHandler<IPointerClickHandler>(top), context + " 클릭 대상");

            Assert.AreSame(slot, ExecuteEvents.ExecuteHierarchy(top, data, ExecuteEvents.pointerDownHandler), context + " 누름 처리 대상");
            Assert.IsFalse(Rows.Any(r => r.IsPressed), context + " 누르는 동안 줄 눌림");
            ExecuteEvents.ExecuteHierarchy(top, data, ExecuteEvents.pointerUpHandler);
            Assert.AreSame(slot, ExecuteEvents.ExecuteHierarchy(top, data, ExecuteEvents.pointerClickHandler), context + " 클릭 처리 대상");

            Assert.IsFalse(Rows.Any(r => r.IsPressed), context + " 줄 눌림");
            Assert.AreEqual(picks, _session.Picks.Count, context + " 획득 0");
            Assert.AreEqual(0, _acquired, context);
            Assert.AreEqual(0, _closed, context);
            Assert.IsFalse(_vm.IsCommitted, context);
            Assert.IsTrue(_popup != null && _popup.gameObject.activeInHierarchy, context + " 팝업 유지");
        }

        private int[] BoostRows() => Enumerable.Range(0, 3).Where(i => _vm.Card(i).Category == ERunCardCategory.Boost).ToArray();

        [UnityTest]
        public IEnumerator IC7_룰렛_칸은_5상태_모두에서_눌러도_획득이_없고_팝업과_줄이_그대로다()
        {
            yield return OpenPopup();
            int[] boosts = BoostRows();
            int a = boosts[0];
            int b = boosts[1];
            int c = Enumerable.Range(0, 3).Single(i => boosts.Contains(i) == false);
            int shards = _session.SoulShards;

            PressRouletteAndAssertNothingPicked(c, ERunRouletteState.Blocked);
            Assert.IsFalse(Enumerable.Range(0, 3).Any(i => _vm.Card(i).IsTarget), "제한 칸은 대상 지정도 없음");

            PressRouletteAndAssertNothingPicked(a, ERunRouletteState.Idle);
            Assert.IsTrue(_vm.Card(a).IsTarget, "입력이 칸에 실제로 전달됨");
            yield return null;

            PressRouletteAndAssertNothingPicked(a, ERunRouletteState.Targeted);
            PressRouletteAndAssertNothingPicked(c, ERunRouletteState.Blocked);
            Assert.IsTrue(_vm.Card(a).IsTarget);
            Assert.AreEqual(shards, _session.SoulShards, "칸 입력은 조각을 쓰지 않는다");

            _vm.Spin();
            Assert.IsTrue(_vm.IsSpinning);
            int spent = _session.SoulShards;
            //# 회전 중 — 대상 칸(누를 수 없음)과 다른 강화 칸(Locked).
            PressRouletteAndAssertNothingPicked(a, ERunRouletteState.Targeted);
            PressRouletteAndAssertNothingPicked(b, ERunRouletteState.Locked);

            yield return WaitRealtime(() => _vm.IsSpinning == false, 5f);
            Assert.IsFalse(_vm.IsSpinning, "릴 연출 종료");
            yield return null;

            PressRouletteAndAssertNothingPicked(a, ERunRouletteState.Revealed);
            PressRouletteAndAssertNothingPicked(b, ERunRouletteState.Locked);
            PressRouletteAndAssertNothingPicked(c, ERunRouletteState.Blocked);
            Assert.IsTrue(_vm.Card(a).IsTarget, "공개 뒤에는 대상이 바뀌지 않는다");
            Assert.AreEqual(spent, _session.SoulShards);
        }

        [UnityTest]
        public IEnumerator IC7_칸을_누른_뒤_PickVisual을_누르면_그_카드가_정확히_한_번_획득된다()
        {
            yield return OpenPopup();
            int row = Enumerable.Range(0, 3).First(i => _vm.Card(i).Category != ERunCardCategory.Boost);
            PressRouletteAndAssertNothingPicked(row, ERunRouletteState.Blocked);
            int picks = _session.Picks.Count;
            string cardId = _vm.Card(row).CardId;
            CardView view = Rows[row];
            GameObject pick = PickButton(row);

            GameObject top = TopHit(PickVisual(row), out PointerEventData data);
            Assert.IsTrue(top.transform.IsChildOf(pick.transform), "최상위 히트 " + top.name);
            Assert.IsFalse(top.transform.IsChildOf(Roulette(row).transform), "선택 버튼 위치가 룰렛 칸에 가림");

            //# 대조 — 같은 방식의 누름이 선택 버튼에서는 줄을 눌림 상태로 만든다.
            Assert.AreSame(pick, ExecuteEvents.ExecuteHierarchy(top, data, ExecuteEvents.pointerDownHandler));
            Assert.IsTrue(view.IsPressed, "PickVisual 누름");
            ExecuteEvents.ExecuteHierarchy(top, data, ExecuteEvents.pointerUpHandler);
            Assert.IsFalse(view.IsPressed, "뗌");

            Assert.AreSame(pick, ExecuteEvents.ExecuteHierarchy(top, data, ExecuteEvents.pointerClickHandler));
            //# 같은 프레임의 두 번째 클릭.
            ExecuteEvents.ExecuteHierarchy(top, data, ExecuteEvents.pointerClickHandler);

            Assert.AreEqual(picks + 1, _session.Picks.Count, "획득 정확히 1회");
            Assert.AreEqual(cardId, _session.Picks[picks].CardId);
            Assert.AreEqual(1, _acquired);
            Assert.AreEqual(1, _closed);
            yield return null;
            Assert.IsTrue(_popup == null, "획득 뒤 팝업 파괴");
            Assert.AreEqual(picks + 1, _session.Picks.Count);
        }
    }
}

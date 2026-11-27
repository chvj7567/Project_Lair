using System.Collections;
using ChvjUnityInfra;
using Lair.RunMode;
using UnityEngine;
using UnityEngine.UI;

namespace Lair.UI
{
    //# Rule 03 §5 — UIArg 는 페어 UIBase 와 같은 파일.
    public class RunCardPanelArg : UIArg
    {
        public RunCardPanelViewModel ViewModel;
        //# 부제 입력 — 종류·트리거 근거("패시브 · 영웅 HP 60% 도달" / "액티브 · N초 주기").
        public bool IsPassive = true;
        public int TriggerHpPercent;
        public int ActivePeriodSeconds;
        //# 패널이 오른쪽을 덮는 화면 비율(0~1) 통지 — 열릴 때 비율, 닫힐 때 0. 전장 카메라·HUD 를 왼쪽 영역에 맞추는 호출자 몫.
        public System.Action<float> OnDock;
        //# 대기 상태 표시값 공급(0.25초 폴링) — ViewModel 이 없는 열기 상태에서 쓴다.
        public System.Func<RunIdleInfo> IdleProvider;
    }

    //# Run 전투 오른쪽 카드 선택 패널 (run-start-formation-soul-slot §6) — 위: 영혼 슬롯(조각·대상·릴·돌리기), 아래: 카드 3장([룰렛 대상] [획득]).
    //# 표시·입력만 한다. 상태·규칙은 RunCardPanelViewModel/SoulSlotService (Rule 02 §6). 릴 연출은 unscaled time — 카드 선택 중 완전 정지(PauseService)에서도 돈다.
    public class RunCardPanel : UIBase
    {
        private const float ReelStepSeconds = 0.07f;
        private const float ReelTravel = 7f;
        private const float ReferenceCanvasWidth = 1280f;
        private const float MaximumDockFraction = 0.38f;
        private static readonly Color ReelIdleColor = new Color32(0xE4, 0xD5, 0xF3, 0xFF);

        //# 패널 최대 폭(기준 해상도 px) — CHMUI 가 UI 루트를 전체 스트레치로 초기화한 뒤 오른쪽에 맞춘다.
        [SerializeField] private float _panelWidth = 486f;
        [SerializeField] private CHText _subtitleText;
        [SerializeField] private GameObject _choicePauseNotice;
        [SerializeField] private CHText _shardText;
        [SerializeField] private CHText _targetText;
        [SerializeField] private CHText _reelText;          //# 릴 — 흐르는 등급 이름 / 멈추면 결과
        [SerializeField] private Image _reelFrame;          //# 릴 테두리(등급색)
        [SerializeField] private string _idleReelLabel = "대기 중";
        [SerializeField] private string _readyReelLabel = "룰렛 대기";
        [SerializeField] private string _activeReelLabel = "카드 선택";
        [SerializeField] private CHButton _spinButton;
        [SerializeField] private CHText _spinHintText;
        [SerializeField] private RunCardSlotView[] _slots = new RunCardSlotView[3];

        [SerializeField] private CHText _waitText;          //# 대기 상태 안내(다음 트리거·직전 획득) — 카드 영역. 카드 선택 중엔 숨김

        private RunCardPanelViewModel _vm;
        private Coroutine _reelRoutine;
        private RectTransform _reelRect;
        private Vector2 _reelRestPosition;
        private RectTransform _dockRect;
        private System.Action<float> _onDock;
        private float _lastCanvasWidth;
        private readonly CompositeDisposable _choiceDisposable = new CompositeDisposable();
        private System.Func<RunIdleInfo> _idleProvider;
        private float _nextIdleRefresh;

        //# 3택1 강제 — ESC 로 닫히면 픽 대기가 풀리지 않아 전투가 영구 정지된다.
        public override bool CanCloseByEsc => false;

        //# 전투 시작 시 한 번 열려 전투 종료까지 상주한다. ViewModel 이 없으면 대기 상태로 시작.
        public override void InitUI(UIArg arg)
        {
            RunCardPanelArg panelArg = arg as RunCardPanelArg;
            if (panelArg == null)
                return;

            System.Action<float> onDock = panelArg.OnDock;
            _dockRect = transform as RectTransform;
            _lastCanvasWidth = -1f;
            _onDock = onDock;
            UpdateDock();
            closeDisposable.Add(() =>
            {
                _dockRect = null;
                _onDock = null;
                onDock?.Invoke(0f);
            });

            _reelRect = _reelText != null ? _reelText.transform as RectTransform : null;
            _reelRestPosition = _reelRect != null ? _reelRect.anchoredPosition : Vector2.zero;
            _idleProvider = panelArg.IdleProvider;
            closeDisposable.Add(() => _choiceDisposable.Clear());
            if (panelArg.ViewModel != null)
            {
                BeginChoice(panelArg);
                return;
            }
            ShowIdle();
        }

        //# 트리거 도착 — 같은 영역에서 카드 3장·룰렛 조작을 연다. 이전 선택은 먼저 정리한다.
        public void BeginChoice(RunCardPanelArg panelArg)
        {
            if (panelArg == null || panelArg.ViewModel == null)
                return;

            EndChoice();
            CHMSound.Instance?.Play(Lair.Data.EAudio.CardSelect);
            _vm = panelArg.ViewModel;
            if (_choicePauseNotice != null)
            {
                _choicePauseNotice.SetActive(true);
            }
            if (_waitText != null)
            {
                _waitText.gameObject.SetActive(false);
            }
            if (_subtitleText != null)
            {
                _subtitleText.SetText(CardSelectionPopup.BuildSubtitle(panelArg.IsPassive, panelArg.TriggerHpPercent, panelArg.ActivePeriodSeconds));
                _subtitleText.SetColor(UiDotPalette.CardSelectKind(panelArg.IsPassive));
            }

            for (int i = 0; i < _slots.Length; ++i)
            {
                if (_slots[i] == null)
                    continue;
                bool used = i < _vm.ChoiceCount;
                _slots[i].gameObject.SetActive(used);
                if (used)
                {
                    _slots[i].Bind(i, OnTarget, OnAcquire, _choiceDisposable);
                }
            }
            if (_spinButton != null)
            {
                _spinButton.OnClick(OnSpin, _choiceDisposable);
            }

            RunCardPanelViewModel vm = _vm;
            vm.Changed += Refresh;
            _choiceDisposable.Add(() =>
            {
                vm.Changed -= Refresh;
                vm.Detach();
                StopReel();
                if (_vm == vm)
                {
                    _vm = null;
                }
            });
            Refresh();
        }

        //# 선택을 끝내고(리스너·구독 해제) 대기 상태로 돌아간다. 패널은 닫지 않는다.
        public void EndChoice()
        {
            bool wasChoosing = _vm != null;
            _choiceDisposable.Clear();
            if (wasChoosing)
            {
                ShowIdle();
            }
        }

        private void ShowIdle()
        {
            for (int i = 0; i < _slots.Length; ++i)
            {
                if (_slots[i] != null)
                {
                    _slots[i].gameObject.SetActive(false);
                }
            }
            if (_spinButton != null)
            {
                _spinButton.gameObject.SetActive(false);
            }
            if (_waitText != null && _spinHintText != null)
            {
                _spinHintText.SetText(string.Empty);
            }
            if (_choicePauseNotice != null)
            {
                _choicePauseNotice.SetActive(false);
            }
            ShowReel(null, _idleReelLabel);
            if (_waitText != null)
            {
                _waitText.gameObject.SetActive(true);
            }
            _nextIdleRefresh = 0f;
            RefreshIdle();
        }

        private void Update()
        {
            UpdateDock();
            if (_vm != null || _idleProvider == null || Time.unscaledTime < _nextIdleRefresh)
                return;
            _nextIdleRefresh = Time.unscaledTime + 0.25f;
            RefreshIdle();
        }

        private void RefreshIdle()
        {
            RunIdleInfo info = _idleProvider != null ? _idleProvider() : null;
            if (info == null)
                return;
            if (_subtitleText != null)
            {
                _subtitleText.SetText(info.SubtitleText);
                _subtitleText.SetColor(Color.white);
            }
            if (_shardText != null)
            {
                _shardText.SetText(info.ShardText);
            }
            if (_targetText != null)
            {
                _targetText.SetText(info.TargetText);
            }
            //# _waitText 미배선 프리팹이면 스핀 힌트 위젯(대기 중 비어 있음)에 대신 표시.
            CHText wait = _waitText != null ? _waitText : _spinHintText;
            if (wait != null)
            {
                wait.SetText(info.WaitText);
            }
        }

        //# 화면이 좁아질 때 실폭과 카메라에 통지하는 비율을 함께 줄인다.
        private void UpdateDock()
        {
            if (_dockRect == null)
                return;

            float parentWidth = (_dockRect.parent as RectTransform)?.rect.width ?? 0f;
            float canvasWidth = parentWidth > 0f ? parentWidth : ReferenceCanvasWidth;
            if (Mathf.Approximately(canvasWidth, _lastCanvasWidth))
                return;

            _lastCanvasWidth = canvasWidth;
            float panelWidth = Mathf.Clamp(_panelWidth, 0f, canvasWidth * MaximumDockFraction);
            _dockRect.anchorMin = new Vector2(1f, 0f);
            _dockRect.anchorMax = new Vector2(1f, 1f);
            _dockRect.pivot = new Vector2(1f, 0.5f);
            _dockRect.sizeDelta = new Vector2(panelWidth, 0f);
            _dockRect.anchoredPosition = Vector2.zero;
            _onDock?.Invoke(ComputeDockFraction(panelWidth, canvasWidth));
        }

        //# 패널 폭 / 캔버스 폭 — 캔버스 폭을 모르면(<=0) 기준 해상도 1280 으로 계산. 0~0.9 로 클램프.
        public static float ComputeDockFraction(float panelWidth, float canvasWidth)
        {
            float width = canvasWidth > 0f ? canvasWidth : ReferenceCanvasWidth;
            return Mathf.Clamp(panelWidth / width, 0f, 0.9f);
        }

        private void OnTarget(int index) => _vm?.SelectTarget(index);

        private void OnSpin() => _vm?.Spin();

        //# 획득이 확정되면(VM 이 콜백을 이미 호출) 대기 상태로 돌아간다 — 연타는 서비스가 거절하므로 1회.
        private void OnAcquire(int index)
        {
            if (_vm == null)
                return;
            _vm.Acquire(index);
            if (_vm != null && _vm.IsCommitted)
            {
                EndChoice();
            }
        }

        private void Refresh()
        {
            if (_vm == null)
                return;
            for (int i = 0; i < _slots.Length && i < _vm.ChoiceCount; ++i)
            {
                if (_slots[i] != null)
                {
                    _slots[i].Show(_vm.Slot(i));
                }
            }
            if (_shardText != null)
            {
                _shardText.SetText(_vm.ShardText);
            }
            if (_targetText != null)
            {
                _targetText.SetText(_vm.TargetText);
            }
            if (_spinButton != null)
            {
                _spinButton.gameObject.SetActive(_vm.IsSlotEnabled);
                _spinButton.SetText(_vm.SpinButtonText);
                _spinButton.Interactable = _vm.SpinInteractable;
            }
            if (_spinHintText != null)
            {
                _spinHintText.SetText(_vm.SpinHintText);
            }
            if (_vm.IsSpinning)
            {
                if (_reelRoutine == null && isActiveAndEnabled)
                {
                    _reelRoutine = StartCoroutine(PlayReel());
                }
                return;
            }
            ShowReel(_vm.RevealedEntry, _vm.IsSlotEnabled ? _readyReelLabel : _activeReelLabel);
        }

        //# 릴 연출 — 결과는 이미 확정돼 있고(SoulSlotService.TrySpin), 이 코루틴은 보여 주기만 한다. 끝나면 결과를 공개한다.
        private IEnumerator PlayReel()
        {
            RunCardPanelViewModel vm = _vm;
            int gradeCount = vm.Reel.Count;
            float duration = vm.ReelSeconds;
            float elapsed = 0f;
            int previousStep = -1;

            yield return null;
            while (gradeCount > 0 && elapsed < duration)
            {
                int step = Mathf.FloorToInt(elapsed / ReelStepSeconds);
                if (step != previousStep)
                {
                    ShowReel(vm.Reel[step % gradeCount]);
                    previousStep = step;
                }
                if (_reelRect != null)
                {
                    float progress = Mathf.Repeat(elapsed, ReelStepSeconds) / ReelStepSeconds;
                    _reelRect.anchoredPosition = _reelRestPosition + Vector2.up * Mathf.Lerp(ReelTravel, -ReelTravel, progress);
                }
                yield return null;
                elapsed += Time.unscaledDeltaTime;
            }
            _reelRoutine = null;
            ResetReelPosition();
            vm.CompleteSpin();
        }

        private void OnEnable()
        {
            Refresh();
        }

        private void OnDisable()
        {
            StopReel();
        }

        private void StopReel()
        {
            if (_reelRoutine != null)
            {
                StopCoroutine(_reelRoutine);
                _reelRoutine = null;
            }
            ResetReelPosition();
        }

        private void ResetReelPosition()
        {
            if (_reelRect != null)
            {
                _reelRect.anchoredPosition = _reelRestPosition;
            }
        }

        private void ShowReel(RunReelEntry entry, string emptyLabel = "")
        {
            Color gradeColor = entry != null && ColorUtility.TryParseHtmlString(entry.ColorHex, out Color parsed) ? parsed : Color.white;
            if (_reelText != null)
            {
                _reelText.SetText(entry != null ? entry.NameText : emptyLabel);
                _reelText.SetColor(entry != null ? gradeColor : ReelIdleColor);
            }
            if (_reelFrame != null)
            {
                _reelFrame.color = gradeColor;
            }
        }
    }
}

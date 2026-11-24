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
    }

    //# Run 전투 오른쪽 카드 선택 패널 (run-start-formation-soul-slot §6) — 위: 영혼 슬롯(조각·대상·릴·돌리기), 아래: 카드 3장([룰렛 대상] [획득]).
    //# 표시·입력만 한다. 상태·규칙은 RunCardPanelViewModel/SoulSlotService (Rule 02 §6). 릴 연출은 unscaled time — 카드 선택 중 완전 정지(PauseService)에서도 돈다.
    public class RunCardPanel : UIBase
    {
        private const float ReelStepSeconds = 0.07f;

        [SerializeField] private CHText _subtitleText;
        [SerializeField] private CHText _shardText;
        [SerializeField] private CHText _targetText;
        [SerializeField] private CHText _reelText;          //# 릴 — 흐르는 등급 이름 / 멈추면 결과
        [SerializeField] private Image _reelFrame;          //# 릴 테두리(등급색)
        [SerializeField] private CHButton _spinButton;
        [SerializeField] private CHText _spinHintText;
        [SerializeField] private RunCardSlotView[] _slots = new RunCardSlotView[3];

        private RunCardPanelViewModel _vm;
        private Coroutine _reelRoutine;

        //# 3택1 강제 — ESC 로 닫히면 픽 대기가 풀리지 않아 전투가 영구 정지된다.
        public override bool CanCloseByEsc => false;

        public override void InitUI(UIArg arg)
        {
            RunCardPanelArg panelArg = arg as RunCardPanelArg;
            if (panelArg == null || panelArg.ViewModel == null)
                return;

            CHMSound.Instance?.Play(Lair.Data.EAudio.CardSelect);
            _reelRoutine = null;
            _vm = panelArg.ViewModel;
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
                    _slots[i].Bind(i, OnTarget, OnAcquire, closeDisposable);
                }
            }
            if (_spinButton != null)
            {
                _spinButton.OnClick(OnSpin, closeDisposable);
            }

            RunCardPanelViewModel vm = _vm;
            vm.Changed += Refresh;
            closeDisposable.Add(() =>
            {
                vm.Changed -= Refresh;
                vm.Detach();
                if (_reelRoutine != null)
                {
                    StopCoroutine(_reelRoutine);
                    _reelRoutine = null;
                }
                _vm = null;
            });
            Refresh();
        }

        private void OnTarget(int index) => _vm?.SelectTarget(index);

        private void OnSpin() => _vm?.Spin();

        //# 획득이 확정되면(VM 이 콜백을 이미 호출) 패널을 닫는다 — 연타는 서비스가 거절하므로 닫힘은 1회.
        private void OnAcquire(int index)
        {
            if (_vm == null)
                return;
            _vm.Acquire(index);
            if (_vm != null && _vm.IsCommitted)
            {
                //# reuse=false — 매번 새 인스턴스로 띄워 CHButton listener 누적 방지.
                Close(reuse: false);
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
            ShowReel(_vm.RevealedEntry);
        }

        //# 릴 연출 — 결과는 이미 확정돼 있고(SoulSlotService.TrySpin), 이 코루틴은 보여 주기만 한다. 끝나면 결과를 공개한다.
        private IEnumerator PlayReel()
        {
            RunCardPanelViewModel vm = _vm;
            float elapsed = 0f;
            int index = 0;
            while (vm != null && elapsed < vm.ReelSeconds)
            {
                ShowReel(vm.Reel[index % vm.Reel.Count]);
                ++index;
                yield return new WaitForSecondsRealtime(ReelStepSeconds);
                elapsed += ReelStepSeconds;
            }
            _reelRoutine = null;
            vm?.CompleteSpin();
        }

        private void ShowReel(RunReelEntry entry)
        {
            if (_reelText == null)
                return;
            _reelText.SetText(entry != null ? entry.NameText : string.Empty);
            Color color = entry != null && ColorUtility.TryParseHtmlString(entry.ColorHex, out Color parsed) ? parsed : Color.white;
            _reelText.SetColor(color);
            if (_reelFrame != null)
            {
                _reelFrame.color = color;
            }
        }
    }
}

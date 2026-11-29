using System;
using System.Collections;
using ChvjUnityInfra;
using Lair.Data;
using Lair.RunMode;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Lair.UI
{
    //# Rule 03 §5 — UIArg 는 페어 UIBase 와 같은 파일.
    public class RunCardSelectionArg : UIArg
    {
        public RunCardPopupViewModel ViewModel;
        //# 팝업이 닫힌 뒤 1회(획득 확정 또는 외부에서 닫힘) — 호출부가 숨은 능력 판정·재개를 잇는다.
        public Action OnClosed;
    }

    //# 런 카드 선택 모달 (run-roguelike-build §6.6) — CardSelectionPopup 의 Prefab Variant 에 붙는다. 가로 3줄(합성 아이콘 + 줄 안 룰렛 칸) + 영혼 슬롯 바 + 다시 뽑기.
    //# 표시·입력만 한다. 상태·규칙은 RunCardPopupViewModel (Rule 02 §6). 릴 연출은 unscaled time — 카드 선택 중 완전 정지에서도 돈다.
    public class RunCardSelectionPopup : UIBase
    {
        private const float ReelStepSeconds = 0.07f;
        private const float ReelTravel = 7f;
        //# 부제 글로우·칩 틴트에서 제외하는 앞쪽 컬러 아트 수 — CardSelectionPopup 과 같은 프리팹 순서.
        private const int UntintedLeadingCount = 3;
        private static readonly Color ReelIdleColor = new Color32(0xE4, 0xD5, 0xF3, 0xFF);
        //# 버튼 배경 전환이 없어 비활성은 라벨로 구별한다 — 다시 뽑기는 알파, 돌리기는 꺼진 배경(프리팹)에 맞춘 색.
        private const float DisabledLabelAlpha = 0.45f;
        private static readonly Color SpinDisabledLabelColor = new Color32(0xE4, 0xD5, 0xC0, 0xFF);
        private static readonly Color MarkerPendingColor = new Color(1f, 0.97f, 0.75f);   //# 등급 공개 전 줄 금색 틀

        [SerializeField] private CardView[] _slots = new CardView[3];
        [SerializeField] private CHText _subtitleText;
        [SerializeField] private Image[] _kindTintImages;
        [SerializeField] private Sprite[] _raceIcons = new Sprite[6];     //# 인덱스 = (int)ERace
        [SerializeField] private Sprite[] _symbolIcons = new Sprite[3];   //# 인덱스 = (int)ERunCardSymbol
        [SerializeField] private Sprite[] _cardIcons = new Sprite[27];    //# 인덱스 = (int)ERunCardIcon
        //# 줄마다 하나 — 인덱스 = _slots 와 같다.
        [SerializeField] private RunCardIconView[] _iconViews = new RunCardIconView[3];
        [SerializeField] private RunRouletteSlotView[] _rouletteSlots = new RunRouletteSlotView[3];
        [SerializeField] private Image[] _targetMarkers = new Image[3];
        //# 영혼 슬롯 바
        [SerializeField] private CHText _shardText;
        [SerializeField] private CHText _guideText;
        [SerializeField] private CHText _reelText;
        [SerializeField] private Image _reelFrame;
        [SerializeField] private string _idleReelLabel = "룰렛 대기";
        [SerializeField] private CHButton _spinButton;
        [SerializeField] private CHButton _rerollButton;

        private RunCardPopupViewModel _vm;
        //# 줄마다 마지막으로 BindRun 한 내용 — 인덱스 = _slots. 같으면 다시 바인딩하지 않아 hover 가 유지된다.
        private string[] _boundKeys;
        private Coroutine _reelRoutine;
        private RectTransform _reelRect;
        private Vector2 _reelRestPosition;
        //# 버튼 라벨과 프리팹 원래 색 — Awake 에서 1회 캐싱.
        private TMP_Text _spinLabel;
        private Color _spinLabelColor;
        private TMP_Text _rerollLabel;
        private Color _rerollLabelColor;

        private void Awake()
        {
            _spinLabel = _spinButton != null ? _spinButton.GetComponentInChildren<TMP_Text>(true) : null;
            _spinLabelColor = _spinLabel != null ? _spinLabel.color : Color.white;
            _rerollLabel = _rerollButton != null ? _rerollButton.GetComponentInChildren<TMP_Text>(true) : null;
            _rerollLabelColor = _rerollLabel != null ? _rerollLabel.color : Color.white;
        }

        //# 3택1 강제 — ESC 로 닫히면 선택 대기가 풀리지 않는다.
        public override bool CanCloseByEsc => false;

        public override void InitUI(UIArg arg)
        {
            RunCardSelectionArg popupArg = arg as RunCardSelectionArg;
            if (popupArg == null || popupArg.ViewModel == null)
                return;

            CHMSound.Instance?.Play(EAudio.CardSelect);
            _vm = popupArg.ViewModel;
            _boundKeys = new string[_slots.Length];
            _reelRect = _reelText != null ? _reelText.transform as RectTransform : null;
            _reelRestPosition = _reelRect != null ? _reelRect.anchoredPosition : Vector2.zero;

            RunCardPopupViewModel vm = _vm;
            Action onClosed = popupArg.OnClosed;
            vm.Changed += Refresh;
            closeDisposable.Add(() =>
            {
                vm.Changed -= Refresh;
                StopReel();
                _vm = null;
                onClosed?.Invoke();
            });

            for (int i = 0; i < _rouletteSlots.Length; ++i)
            {
                if (_rouletteSlots[i] == null)
                    continue;
                int index = i;
                _rouletteSlots[i].OnClick(() => _vm?.SelectTarget(index), closeDisposable);
            }
            if (_spinButton != null)
            {
                _spinButton.OnClick(() => _vm?.Spin(), closeDisposable);
            }
            if (_rerollButton != null)
            {
                _rerollButton.OnClick(() => _vm?.Reroll(), closeDisposable);
            }
            foreach (CardView slot in _slots)
            {
                if (slot == null)
                    continue;
                CardView view = slot;
                view.PressChanged += OnSlotPressChanged;
                closeDisposable.Add(() => view.PressChanged -= OnSlotPressChanged);
            }
            if (_subtitleText != null)
            {
                _subtitleText.SetText(vm.SubtitleText);
                _subtitleText.SetColor(UiDotPalette.CardSelectKind(true));
            }
            CardView.TintRgb(_kindTintImages, UiDotPalette.CardSelectKind(true), UntintedLeadingCount);
            Refresh();
        }

        private void HandleAcquire(int index)
        {
            if (_vm == null)
                return;
            _vm.Acquire(index);
            if (_vm != null && _vm.IsCommitted)
            {
                //# reuse=false — 매번 새 인스턴스(리스너 누적 방지). 닫히면서 OnClosed 가 불린다.
                Close(reuse: false);
            }
        }

        private void Refresh()
        {
            if (_vm == null)
                return;
            for (int i = 0; i < _slots.Length; ++i)
            {
                bool used = i < _vm.ChoiceCount;
                RunCardViewData data = used ? _vm.Card(i) : null;
                if (_slots[i] != null)
                {
                    _slots[i].gameObject.SetActive(used);
                    if (used)
                    {
                        BindRow(i, data);
                        ShowIcon(i, data);
                        _slots[i].SetInteractable(data.CanAcquire);
                    }
                }
                ShowRoulette(i, data);
            }
            if (_shardText != null)
            {
                _shardText.SetText(_vm.ShardText);
            }
            if (_guideText != null)
            {
                _guideText.SetText(_vm.GuideText);
            }
            if (_spinButton != null)
            {
                _spinButton.SetText(_vm.SpinButtonText);
                _spinButton.Interactable = _vm.SpinInteractable;
                if (_spinLabel != null)
                {
                    _spinLabel.color = _vm.SpinInteractable ? _spinLabelColor : SpinDisabledLabelColor;
                }
            }
            if (_rerollButton != null)
            {
                _rerollButton.SetText(_vm.RerollButtonText);
                _rerollButton.Interactable = _vm.RerollInteractable;
                if (_rerollLabel != null)
                {
                    _rerollLabel.color = WithEnabledAlpha(_rerollLabelColor, _vm.RerollInteractable);
                }
            }
            if (_vm.IsSpinning)
            {
                if (_reelRoutine == null && isActiveAndEnabled)
                {
                    _reelRoutine = StartCoroutine(PlayReel());
                }
                return;
            }
            ShowReel(_vm.RevealedEntry, _idleReelLabel);
        }

        //# BindRun 은 hover·눌림을 지우므로 줄 내용이 바뀔 때만 부른다(룰렛 칸 클릭 때 줄이 풀리지 않게).
        //# 키에 없는 표시값(이름 색·분류·상한)은 CardId·Race 에서 정해지고, 클릭이 잡는 index 는 줄마다 고정이다.
        private void BindRow(int index, RunCardViewData data)
        {
            string key = data.CardId + "|" + data.Race + "|" + data.Stack + "|" + data.DescriptionText;
            if (_boundKeys[index] == key)
                return;

            _boundKeys[index] = key;
            //# 축 아이콘은 끄고(null) 합성 아이콘은 RunCardIconView 가 그린다.
            _slots[index].BindRun(data, null, () => HandleAcquire(index));
        }

        private void ShowRoulette(int index, RunCardViewData data)
        {
            if (data != null && index < _rouletteSlots.Length && _rouletteSlots[index] != null)
            {
                _rouletteSlots[index].Show(data);
            }
            if (index < _targetMarkers.Length && _targetMarkers[index] != null)
            {
                bool marked = data != null && data.IsTarget;
                _targetMarkers[index].gameObject.SetActive(marked);
                if (marked)
                {
                    _targetMarkers[index].color = data.TargetColorHex != null ? ParseColor(data.TargetColorHex) : MarkerPendingColor;
                }
            }
        }

        private void ShowIcon(int index, RunCardViewData data)
        {
            if (index >= _iconViews.Length || _iconViews[index] == null)
                return;

            RunCardIconView view = _iconViews[index];
            if (data.IconSymbol.HasValue)
            {
                view.ShowSymbol(SpriteAt(_symbolIcons, (int)data.IconSymbol.Value));
                return;
            }
            Sprite art = data.Icon.HasValue ? SpriteAt(_cardIcons, (int)data.Icon.Value) : null;
            Color? bg2 = data.BgColor2Hex != null ? ParseColor(data.BgColor2Hex) : (Color?)null;
            view.ShowCard(art, ParseColor(data.CategoryColorHex), ParseColor(data.BgColorHex), bg2, FaceOf(data, 0), FaceOf(data, 1));
        }

        private Sprite FaceOf(RunCardViewData data, int order)
        {
            return order < data.FaceRaces.Count ? SpriteAt(_raceIcons, (int)data.FaceRaces[order]) : null;
        }

        private static Sprite SpriteAt(Sprite[] sprites, int index)
        {
            return index >= 0 && index < sprites.Length ? sprites[index] : null;
        }

        private static Color WithEnabledAlpha(Color color, bool enabled)
        {
            if (enabled == false)
            {
                color.a = DisabledLabelAlpha;
            }
            return color;
        }

        //# 눌린 줄이 있으면 눌리지 않은 줄을 어둡게.
        private void OnSlotPressChanged(CardView changed, bool pressed)
        {
            bool anyPressed = false;
            foreach (CardView slot in _slots)
            {
                anyPressed |= slot != null && slot.gameObject.activeSelf && slot.IsPressed;
            }
            foreach (CardView slot in _slots)
            {
                if (slot != null && slot.gameObject.activeSelf)
                {
                    slot.SetDimmed(anyPressed && slot.IsPressed == false);
                }
            }
        }

        //# 릴 연출 — 결과는 이미 확정돼 있고(SoulSlotService.TrySpin), 이 코루틴은 보여 주기만 한다. 끝나면 결과를 공개한다.
        private IEnumerator PlayReel()
        {
            RunCardPopupViewModel vm = _vm;
            int gradeCount = vm.Reel.Count;
            float elapsed = 0f;
            int previousStep = -1;

            yield return null;
            while (gradeCount > 0 && elapsed < vm.ReelSeconds)
            {
                int step = Mathf.FloorToInt(elapsed / ReelStepSeconds);
                if (step != previousStep)
                {
                    ShowReel(vm.Reel[step % gradeCount], _idleReelLabel);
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

        //# InitUI 가 활성화 전에 불리면 코루틴을 못 시작하므로 활성화 때 다시 그린다.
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

        private void ShowReel(RunReelEntry entry, string emptyLabel)
        {
            Color gradeColor = ParseColor(entry?.ColorHex);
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

        private static Color ParseColor(string hex)
        {
            return hex != null && ColorUtility.TryParseHtmlString(hex, out Color color) ? color : Color.white;
        }
    }
}

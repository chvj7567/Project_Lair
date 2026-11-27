using System.Collections.Generic;
using ChvjUnityInfra;
using Lair.Battle;
using Lair.Character;
using Lair.Data;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Lair.UI
{
    //# Rule 13 — UIArg 는 페어 UIBase 와 같은 파일.
    public class BattleHudArg : UIArg
    {
        public BattleViewModel ViewModel;
        public Sprite HeroPortrait;
        //# 시너지·빌드 패널 접힘 상태 VM.
        public HudLayoutViewModel HudLayout;
        //# 스포너 상태 UI — 진행 바 폴링용 ISpawnerProgress 6개.
        public IReadOnlyList<Spawner> Spawners;
        //# 상태 아이콘 — ECardId→Sprite 해석 dict. BattleController 가 카드 풀 1회 스캔으로 채워 주입.
        public IReadOnlyDictionary<ECardId, Sprite> CardIcons;
        //# 스포너 칸 표시 순서(표시 위치 -> 스포너 인덱스). null 이면 기본(인덱스) 순서.
        public IReadOnlyList<int> SpawnerDisplayOrder;
        //# 오른쪽 열(시너지·빌드)이 화면 오른쪽에서 차지하는 비율 통지 — 값이 바뀔 때만. null 이면 측정하지 않는다(Run).
        public System.Action<float> OnRightColumnChanged;
        //# 런 — 액티브 카드·4축 시너지가 없어 카운트다운·빌드·시너지 패널을 숨긴다. 거짓(기본)이면 현행.
        public bool IsRun;
    }

    //# CHMUI 로 띄워지는 HUD. UIArg 통해 ViewModel 주입받아 구독.
    //# 구독 해제는 UIBase.closeDisposable 활용 (Close 시 자동 정리).
    public class BattleHud : UIBase
    {
        [SerializeField] private CHText _timerText;
        //# 타이머 평상시 색(txt). 30초 이하면 UiDotPalette.TimerWarn 붉은 글씨로 바뀐다.
        [SerializeField] private Color _timerNormalColor = new Color32(0xEE, 0xF1, 0xF6, 0xFF);
        //# 상단 보스 바 — 내부 위젯은 BossHpBarView 가 캡슐화. HUD 는 의도 API 만 호출(scene-2d-conversion §4.3).
        [SerializeField] private BossHpBarView _bossBar;
        [SerializeField] private Image _bossPortrait;
        //# 보스 바 오른쪽 "액티브 카드" 카운트다운(§4.4)
        [SerializeField] private ActiveCountdownView _activeCountdown;
        [SerializeField] private BuildPanel _buildPanel;
        //# 스포너 상태 UI — 화면 하단 6셀 패널 (기획서 §2.1).
        [SerializeField] private SpawnerStatusPanel _spawnerStatusPanel;

        //# 카드 리뉴얼 v0.6 — 좌측 빌드 시너지 패널 (롤토체스 스타일).
        //# 사용자가 BattleHud prefab 안에 BuildSynergyPanel.prefab 자식으로 배치 + 인스펙터에서 본 필드에 드래그.
        [SerializeField] private BuildSynergyPanel _synergyPanel;

        //# 비주얼 폴리시 — 남은 30초 이하 경고 글로우(DecoTimerWarnGlow)와 타이머 숫자 맥동.
        [SerializeField] private GameObject _timerWarnGlow;
        [SerializeField] private UILoopMotion _timerWarnTextMotion;
        //# 좌상단 뒤로가기 — 클릭은 VM.RequestExit 로만 올린다.
        [SerializeField] private CHButton _exitButton;
        //# 좌상단 2배속 토글(relics §5.4) — 가속 모래시계 보유 시에만 표시. 상태·저장은 VM/컨트롤러가 담당, 여기는 표시·입력만.
        [SerializeField] private Toggle _speedToggle;
        [SerializeField] private CHText _speedLabel;
        [SerializeField] private GameObject _speedOnFrame;   //# On 상태의 금색 테두리

        private BattleViewModel _vm;
        //# 타이머 경고 색 적용 상태 — -1 미적용 / 0 평상시 / 1 경고. 변할 때만 SetColor.
        private int _timerWarnState = -1;
        //# 상태 아이콘 — ECardId→Sprite 해석 dict (BattleHudArg 로 주입).
        private IReadOnlyDictionary<ECardId, Sprite> _cardIcons;

        //# 전투 베이스 HUD — ESC 는 BattleController 가 뒤로가기로 처리한다.
        public override bool CanCloseByEsc => false;

        public override void InitUI(UIArg arg)
        {
            if (arg is BattleHudArg ba && ba.ViewModel != null)
                Bind(ba);
        }

        private bool _insetApplied;
        private Vector2 _baseOffsetMax;
        private bool _hidBuild;
        private bool _hidSynergy;
        private bool _runHidCountdown;
        private bool _runHidBuild;
        private bool _runHidSynergy;
        private readonly HudInsetFitter _insetFitter = new HudInsetFitter();

        private System.Action<float> _onRightColumnChanged;
        private RectTransform _canvasRect;
        private float _rightColumnFraction;
        private readonly Vector3[] _corners = new Vector3[4];

        //# 오른쪽 열이 area 오른쪽 끝에서 차지하는 폭 비율(열 폭 + 오른쪽 여백). 접힘은 높이만 바꿔 값은 펼침 기준과 같다. 측정 불가·열 없음이면 0.
        public float RightColumnFraction(RectTransform area)
        {
            if (area == null || area.rect.width <= 0f)
                return 0f;
            float left = Mathf.Min(LeftEdgeIn(area, _synergyPanel), LeftEdgeIn(area, _buildPanel));
            return RunCardPanel.ComputeDockFraction(area.rect.xMax - left, area.rect.width);
        }

        private float LeftEdgeIn(RectTransform area, Component panel)
        {
            RectTransform rect = panel != null ? panel.transform as RectTransform : null;
            if (rect == null)
                return area.rect.xMax;
            rect.GetWorldCorners(_corners);
            return area.InverseTransformPoint(_corners[0]).x;
        }

        //# 레이아웃(CanvasScaler·Safe Area) 확정 시점과 화면 크기 변화를 따라가려고 매 프레임 재측정, 바뀔 때만 통지.
        private void Update()
        {
            if (_onRightColumnChanged == null || _canvasRect == null)
                return;

            float fraction = RightColumnFraction(_canvasRect);
            if (Mathf.Abs(fraction - _rightColumnFraction) < 0.001f)
                return;
            _rightColumnFraction = fraction;
            _onRightColumnChanged.Invoke(fraction);
        }

        //# Run 카드 패널이 오른쪽을 덮는 동안 HUD 를 왼쪽 영역으로 좁히고, 겹치는 오른쪽 열(빌드·시너지)은 숨긴다. 0 이면 복구.
        public void SetRightInset(float fraction)
        {
            RectTransform rect = transform as RectTransform;
            if (rect == null)
                return;
            bool on = fraction > 0f;
            if (on && _insetApplied == false)
            {
                _baseOffsetMax = rect.offsetMax;
            }
            else if (on == false && _insetApplied == false)
                return;

            //# 현재 폭에 직전 인셋을 되돌려 화면이 바뀐 경우에도 실제 캔버스 폭을 구한다.
            float baseWidth = rect.rect.width + _baseOffsetMax.x - rect.offsetMax.x;
            _insetApplied = on;
            rect.offsetMax = on ? _baseOffsetMax + new Vector2(-baseWidth * fraction, 0f) : _baseOffsetMax;
            if (on)
            {
                _insetFitter.Apply(rect, rect.rect.width);
            }
            else
            {
                _insetFitter.Restore();
            }
            _hidBuild = SetHidden(_buildPanel != null ? _buildPanel.gameObject : null, on, _hidBuild);
            _hidSynergy = SetHidden(_synergyPanel != null ? _synergyPanel.gameObject : null, on, _hidSynergy);
        }

        //# hide 면 켜져 있던 오브젝트만 끄고 기억, 복구 시 우리가 끈 것만 다시 켠다.
        private static bool SetHidden(GameObject target, bool hide, bool wasHidden)
        {
            if (target == null)
                return false;
            if (hide)
            {
                if (target.activeSelf == false)
                    return wasHidden;
                target.SetActive(false);
                return true;
            }
            if (wasHidden)
            {
                target.SetActive(true);
            }
            return false;
        }

        private void Bind(BattleHudArg ba)
        {
            BattleViewModel vm = ba.ViewModel;
            _vm = vm;
            _cardIcons = ba.CardIcons;
            _onRightColumnChanged = ba.OnRightColumnChanged;
            _rightColumnFraction = 0f;
            closeDisposable.Add(() => _onRightColumnChanged = null);
            //# CHMUI 는 부모 없이 생성(OnEnable 선행) → SetParent → InitUI 순서라 캔버스는 여기서 캐싱한다. 재사용 시 InitUI 는 비활성 상태.
            Canvas canvas = GetComponentInParent<Canvas>(true);
            _canvasRect = canvas != null ? canvas.rootCanvas.transform as RectTransform : null;
            if (_bossPortrait != null)
            {
                _bossPortrait.sprite = ba.HeroPortrait;
                _bossPortrait.enabled = ba.HeroPortrait != null;
            }
            vm.OnTimerChanged        += HandleTimer;
            vm.OnHeroHpValuesChanged += HandleHpValues;
            vm.OnBattleEnded         += HandleEnded;
            vm.OnStatusIconAdded     += HandleStatusIconAdded;
            vm.OnStatusIconRemoved   += HandleStatusIconRemoved;
            vm.OnStatusIconCountChanged += HandleStatusIconCount;
            vm.OnActiveCountdownChanged += HandleCountdown;
            vm.OnPassiveTickAcquired    += HandleTickAcquired;
            vm.OnExitAvailableChanged   += HandleExitAvailable;

            //# Close 시 자동 해제
            closeDisposable.Add(() => vm.OnTimerChanged        -= HandleTimer);
            closeDisposable.Add(() => vm.OnHeroHpValuesChanged -= HandleHpValues);
            closeDisposable.Add(() => vm.OnBattleEnded         -= HandleEnded);
            closeDisposable.Add(() => vm.OnStatusIconAdded     -= HandleStatusIconAdded);
            closeDisposable.Add(() => vm.OnStatusIconRemoved   -= HandleStatusIconRemoved);
            closeDisposable.Add(() => vm.OnStatusIconCountChanged -= HandleStatusIconCount);
            closeDisposable.Add(() => vm.OnActiveCountdownChanged -= HandleCountdown);
            closeDisposable.Add(() => vm.OnPassiveTickAcquired    -= HandleTickAcquired);
            closeDisposable.Add(() => vm.OnExitAvailableChanged   -= HandleExitAvailable);
            if (_exitButton != null)
            {
                _exitButton.OnClick(vm.RequestExit, closeDisposable);
            }
            HandleExitAvailable(vm.IsExitAvailable);
            BindSpeedToggle(vm);

            //# 빌드 패널 바인딩 (Close 시 자동 해제)
            if (_buildPanel != null)
            {
                _buildPanel.Bind(vm, ba.HudLayout);
                closeDisposable.Add(() => _buildPanel.Unbind());
            }

            //# 카드 리뉴얼 v0.6 — 시너지 패널 바인딩 (Close 시 자동 해제).
            if (_synergyPanel != null)
            {
                _synergyPanel.Bind(vm, ba.HudLayout);
                closeDisposable.Add(() => _synergyPanel.Unbind());
            }

            _runHidCountdown = SetHidden(_activeCountdown != null ? _activeCountdown.gameObject : null, ba.IsRun, _runHidCountdown);
            _runHidBuild = SetHidden(_buildPanel != null ? _buildPanel.gameObject : null, ba.IsRun, _runHidBuild);
            _runHidSynergy = SetHidden(_synergyPanel != null ? _synergyPanel.gameObject : null, ba.IsRun, _runHidSynergy);

            //# 스포너 상태 패널 바인딩 (Close 시 자동 해제)
            if (_spawnerStatusPanel != null)
            {
                _spawnerStatusPanel.Bind(vm, ba.Spawners, ba.SpawnerDisplayOrder);
                closeDisposable.Add(() => _spawnerStatusPanel.Unbind());
            }

            //# 보스 바 초기 동기화 — 제목·눈금 위치·이미 획득한 눈금
            if (_bossBar != null)
            {
                _bossBar.SetTitle(vm.HeroTitle);
                _bossBar.SetTicks(vm.PassiveThresholds);
                for (int i = 0; i < vm.PassiveTriggerTotal; i++)
                {
                    _bossBar.SetTickAcquired(i, vm.IsPassiveTickAcquired(i));
                }
            }
            HandleCountdown(BattleViewModel.ComputeActiveCountdown(vm.ActiveThresholds, vm.ElapsedSeconds));

            //# 초기 동기화
            HandleTimer(vm.ElapsedSeconds, vm.TotalSeconds);
            HandleHpValues(vm.HeroHp, vm.HeroMaxHp);
        }

        private void HandleTimer(float elapsed, float total)
        {
            if (_timerText == null) return;
            //# ceil 표시 — elapsed=30.001 처럼 직후 시점에도 잔량 270 으로 올림 → "4:30" 유지.
            //# 액티브 트리거 (elapsed=30, 60, ...) 가 발동하는 순간 HUD 가 정확히 4:30, 4:00 표시.
            float remain = Mathf.Max(0f, total - elapsed);
            int totalSec = Mathf.CeilToInt(remain);
            _timerText.SetText($"{totalSec / 60}:{totalSec % 60:00}");

            int warnState = BattleViewModel.IsTimerWarning(elapsed, total) ? 1 : 0;
            if (warnState == _timerWarnState)
                return;
            _timerWarnState = warnState;
            if (_timerWarnGlow != null)
            {
                _timerWarnGlow.SetActive(warnState == 1);
            }
            if (_timerWarnTextMotion != null)
            {
                _timerWarnTextMotion.SetRunning(warnState == 1);
            }
            _timerText.SetColor(warnState == 1 ? UiDotPalette.TimerWarn : _timerNormalColor);
        }

        private void HandleHpValues(int current, int max)
        {
            if (_bossBar != null) _bossBar.SetHp(current, max);
        }

        private void HandleCountdown(ActiveCountdown c)
        {
            if (_activeCountdown != null) _activeCountdown.Show(c);
        }

        private void HandleTickAcquired(int index)
        {
            if (_bossBar != null) _bossBar.SetTickAcquired(index, true);
        }

        //# 상태 아이콘 — ECardId→Sprite 해석 후 영웅 HP바 아이콘 행에 추가.
        //# dict 매핑 누락 시 icon null → HpBarView 가 슬롯 미표시(graceful).
        private void HandleStatusIconAdded(object key, ECardId iconId)
        {
            if (_bossBar == null) return;
            Sprite icon = null;
            _cardIcons?.TryGetValue(iconId, out icon);
            _bossBar.AddStatusIcon(key, icon);
        }

        private void HandleStatusIconCount(object key, int count)
        {
            if (_bossBar == null)
                return;
            _bossBar.SetStatusIconCount(key, count);
        }

        private void HandleStatusIconRemoved(object key)
        {
            if (_bossBar != null) _bossBar.RemoveStatusIcon(key);
        }

        private void HandleExitAvailable(bool available)
        {
            if (_exitButton == null)
                return;
            _exitButton.gameObject.SetActive(available);
        }

        //# 2배속 토글 — 입력은 VM.SetBattleSpeedOn 으로만 올리고, VM 상태 변화를 표시에 반영한다.
        private void BindSpeedToggle(BattleViewModel vm)
        {
            if (_speedToggle == null)
                return;
            _speedToggle.gameObject.SetActive(vm.BattleSpeedAvailable);
            _speedToggle.SetIsOnWithoutNotify(vm.BattleSpeedOn);
            RefreshSpeedVisual(vm.BattleSpeedOn);

            UnityAction<bool> onToggle = vm.SetBattleSpeedOn;
            _speedToggle.onValueChanged.AddListener(onToggle);
            closeDisposable.Add(() => _speedToggle.onValueChanged.RemoveListener(onToggle));

            System.Action<bool> onChanged = HandleSpeedChanged;
            vm.OnBattleSpeedChanged += onChanged;
            closeDisposable.Add(() => vm.OnBattleSpeedChanged -= onChanged);
        }

        private void HandleSpeedChanged(bool on)
        {
            if (_speedToggle != null)
            {
                _speedToggle.SetIsOnWithoutNotify(on);
            }
            RefreshSpeedVisual(on);
        }

        private void RefreshSpeedVisual(bool on)
        {
            if (_speedOnFrame != null)
            {
                _speedOnFrame.SetActive(on);
            }
            if (_speedLabel != null)
            {
                _speedLabel.SetColor(on ? UiDotPalette.Gold : SpeedOffLabelColor);
            }
        }

        //# Off 상태 라벨 — 회색(#8e98ad).
        private static readonly Color SpeedOffLabelColor = new Color32(0x8E, 0x98, 0xAD, 0xFF);

        private void HandleEnded(BattleResult result)
        {
            //# HUD 는 자기 표시만 — ResultPopup 은 BattleController 가 직접 띄움
        }
    }
}

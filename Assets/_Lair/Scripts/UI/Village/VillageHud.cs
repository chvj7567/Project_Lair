using System;
using ChvjUnityInfra;
using Lair.Data;
using Lair.Village;
using UnityEngine;
using UnityEngine.UI;

namespace Lair.UI
{
    //# Rule 03 §5 — UIArg 는 페어 UIBase 와 같은 파일.
    public class VillageHudArg : UIArg
    {
        public VillageViewModel Vm;
        public Action<EUI> OnOpenMenu;
        public Action OnSortie;
        //# 스테이지 카드 초상 — 선형 스테이지 번호 → 초상 스프라이트. null 이면 초상을 숨긴다.
        public Func<int, Sprite> PortraitOf;
    }

    //# 마을 상단바(소울/이름/영주 Lv+게이지) + 좌우 메뉴 6종 + 하단 출격. 표시·입력만 (Rule 02 §6).
    public class VillageHud : UIBase
    {
        [SerializeField] private CHText _displayNameText; //# 상단 — 플레이어 닉네임(표시명)
        [SerializeField] private CHText _soulText;        //# 좌 — "1,234 소울"
        [SerializeField] private CHText _lordLevelText;   //# 우 — "영주 Lv 3"
        [SerializeField] private Image _lordXpFill;       //# 우 — XP 게이지 fill
        [SerializeField] private CHButton _shopButton;
        [SerializeField] private CHButton _codexButton;
        [SerializeField] private CHButton _recordsButton;
        [SerializeField] private CHButton _heroButton;
        [SerializeField] private CHButton _questButton;
        [SerializeField] private CHButton _lordButton;
        [SerializeField] private CHButton _rankingButton;       //# v0.3 — 랭킹
        [SerializeField] private CHButton _cloudButton;         //# v0.3 — 계정(클라우드 세이브)
        [SerializeField] private CHButton _relicButton;         //# v0.3 — 유물 도감 (relics §7.1)
        [SerializeField] private CHButton _towerButton;         //# v0.3 — 무한의 탑 (infinite-tower §6.1). 잠겨도 눌려야 한다 — 컨트롤러가 잠김 토스트를 띄운다.
        [SerializeField] private GameObject _towerLockOverlay;  //# 탑 잠김 겹침(회색 + 자물쇠)
        [SerializeField] private CHButton _dailyButton;         //# v0.3 — 데일리 (daily-challenge §9.1). 잠겨도 눌려야 한다 — 컨트롤러가 잠김 토스트를 띄운다.
        [SerializeField] private GameObject _dailyLockOverlay;  //# 데일리 잠김 겹침(흐림 + 자물쇠)
        [SerializeField] private GameObject _dailyNewFrame;     //# 오늘 도전 남음 금색 테두리
        [SerializeField] private CHButton _runStartButton;      //# 런 시작 종족 편성 (run-start-formation-soul-slot §3.1) — 데이터가 없어도 눌려야 한다(컨트롤러가 준비 중 토스트).
        [SerializeField] private GameObject _cloudConflictDot;  //# v0.3 — 클라우드 충돌 배지(기획서 §3)
        [SerializeField] private CHButton _sortieButton;
        [SerializeField] private GameObject _sortieGlow;        //# 방어하기 붉은 맥동 글로우 — 잠금이면 숨김
        [SerializeField] private GameObject _sortieGloss;       //# 방어하기 상단 광택 — 잠금이면 숨김

        //# hero-stage-variant v2 캐러셀 (기획서 §4.2·§5) — 중앙 쇼케이스 영웅을 감싸는 스테이지 선택 위젯.
        [SerializeField] private CHButton _stagePrevButton;     //# ◀ 이전 스테이지
        [SerializeField] private CHButton _stageNextButton;     //# ▶ 다음 스테이지
        [SerializeField] private CHText _stageIndicatorText;    //# "STAGE {N}"
        [SerializeField] private CHText _stageThreatText;       //# 위협도 ★×N + ☆×(5-N)
        [SerializeField] private GameObject _stageLockOverlay;  //# 잠금 오버레이 그룹 루트(켜고/끔)
        [SerializeField] private Image _stageLockDim;           //# 검정 반투명(α0.72) — 프리팹 값, 참조만 보유
        [SerializeField] private CHText _stageLockLabel;        //# 중앙 "잠금"
        [SerializeField] private CHText _stageLockHintText;     //# "스테이지 {N-1} 클리어 필요"

        //# UI 리디자인 전적 패널(제안 1) — 위젯 연결은 프리팹 단계. 미할당이면 건너뛴다.
        //# 스테이지 카드 — 침입자 초상 + 5칸 점(선택 스테이지까지 금색). 위젯 연결은 프리팹 단계.
        [SerializeField] private Image _stageHeroPortrait;
        [SerializeField] private Image[] _stageDots = new Image[0];
        [SerializeField] private Sprite _stageDotOn;            //# 클리어 점 스프라이트 — 색 틴트 대신 스프라이트로 구분
        [SerializeField] private Sprite _stageDotOff;           //# 미클리어 점 스프라이트

        [SerializeField] private CHText _recordIntruderText;    //# "기사 · 3단계"
        [SerializeField] private CHText _recordBestText;        //# "3:42.1" / "-"
        [SerializeField] private CHText _recordWinsText;        //# "7승 · 11판"

        private VillageViewModel _vm;
        private Func<int, Sprite> _portraitOf;

        //# 마을 베이스 HUD — ESC(뒤로가기)로 닫히지 않는다. 팝업만 닫히게 한다.
        public override bool CanCloseByEsc => false;

        public override void InitUI(UIArg arg)
        {
            VillageHudArg hudArg = arg as VillageHudArg;
            if (hudArg == null)
                return;

            _vm = hudArg.Vm;
            _portraitOf = hudArg.PortraitOf;
            if (_vm != null)
            {
                Action refresh = RefreshTop;
                _vm.OnChanged += refresh;
                VillageViewModel vmRef = _vm;
                closeDisposable.Add(() => vmRef.OnChanged -= refresh);
                closeDisposable.Add(() => _vm = null);
                RefreshTop();
            }

            BindMenuButton(_shopButton,        hudArg, EUI.ShopPopup);
            BindMenuButton(_codexButton,       hudArg, EUI.CodexPopup);
            BindMenuButton(_recordsButton,     hudArg, EUI.RecordsPopup);
            BindMenuButton(_heroButton,        hudArg, EUI.WorldMapPopup);   //# 라벨 "지도" — 챕터 월드맵(HeroSelectPopup 대체)
            BindMenuButton(_questButton,       hudArg, EUI.QuestPopup);
            BindMenuButton(_lordButton,        hudArg, EUI.LordLevelPopup);
            BindMenuButton(_rankingButton,     hudArg, EUI.RankingPopup);
            BindMenuButton(_cloudButton,       hudArg, EUI.CloudPopup);
            BindMenuButton(_relicButton,       hudArg, EUI.RelicPopup);
            BindMenuButton(_towerButton,       hudArg, EUI.TowerPopup);
            BindMenuButton(_dailyButton,       hudArg, EUI.DailyPopup);
            BindMenuButton(_runStartButton,    hudArg, EUI.RunStartPopup);

            RefreshCloudConflictDot();

            if (_sortieButton != null)
            {
                _sortieButton.OnClick(() => hudArg.OnSortie?.Invoke(), closeDisposable);
            }

            BindStageCarousel();
        }

        //# 캐러셀 — ◀/▶ 는 VM.MoveStage 만 호출(로직 없음, Rule 02 §6). VM.OnStageChanged 구독으로 표시 갱신.
        private void BindStageCarousel()
        {
            if (_stagePrevButton != null)
            {
                _stagePrevButton.OnClick(() => _vm?.MoveStage(-1), closeDisposable);
            }
            if (_stageNextButton != null)
            {
                _stageNextButton.OnClick(() => _vm?.MoveStage(1), closeDisposable);
            }
            if (_vm != null)
            {
                Action stageRefresh = RefreshStage;
                _vm.OnStageChanged += stageRefresh;
                VillageViewModel vmRef = _vm;
                closeDisposable.Add(() => vmRef.OnStageChanged -= stageRefresh);
            }
            RefreshStage();
        }

        //# 인디케이터/위협도/화살표·출격 활성/잠금 오버레이 갱신 — 표시만(상태 판정은 VM). 기획서 §4.2·§4.3·§4.5.
        private void RefreshStage()
        {
            if (_vm == null)
                return;
            int stage = _vm.SelectedStage;
            bool unlocked = _vm.IsCurrentStageUnlocked;

            if (_stageIndicatorText != null)
            {
                _stageIndicatorText.SetText(_vm.StageIndicatorText);
            }
            if (_stageThreatText != null)
            {
                _stageThreatText.SetText(_vm.StageThreatText);
            }
            if (_stagePrevButton != null)
            {
                _stagePrevButton.Interactable = _vm.CanMovePrev;
            }
            if (_stageNextButton != null)
            {
                _stageNextButton.Interactable = _vm.CanMoveNext;
            }
            if (_sortieButton != null)
            {
                _sortieButton.Interactable = unlocked;
            }
            if (_sortieGlow != null)
            {
                _sortieGlow.SetActive(unlocked);
            }
            if (_sortieGloss != null)
            {
                _sortieGloss.SetActive(unlocked);
            }
            if (_stageLockOverlay != null)
            {
                _stageLockOverlay.SetActive(unlocked == false);
            }
            if (_stageLockLabel != null)
            {
                _stageLockLabel.SetText("잠금");
            }
            if (_stageLockHintText != null)
            {
                _stageLockHintText.SetText(_vm.StageLockHintText);
            }
            RefreshStageCard(stage, _vm.SelectedStageIndex);
            RefreshRecordPanel();
        }

        //# 침입자 초상 + 점 5칸 — 선택 스테이지까지 On 스프라이트, 그 뒤는 Off. 표시만(Rule 02 §6).
        private void RefreshStageCard(int stage, int stageIndex)
        {
            if (_stageHeroPortrait != null)
            {
                Sprite portrait = _portraitOf != null ? _portraitOf(stage) : null;
                _stageHeroPortrait.sprite = portrait;
                _stageHeroPortrait.enabled = portrait != null;
            }
            for (int i = 0; i < _stageDots.Length; ++i)
            {
                if (_stageDots[i] != null)
                {
                    _stageDots[i].sprite = i < stageIndex ? _stageDotOn : _stageDotOff;
                }
            }
        }

        //# 전적 패널 — 문구 조립은 VM, 여기선 표시만(Rule 02 §6). 스테이지 이동·프로필 변경 때 호출.
        private void RefreshRecordPanel()
        {
            if (_vm == null)
                return;
            if (_recordIntruderText != null)
            {
                _recordIntruderText.SetText(_vm.IntruderText);
            }
            if (_recordBestText != null)
            {
                _recordBestText.SetText(_vm.BestDefenseText);
            }
            if (_recordWinsText != null)
            {
                _recordWinsText.SetText(_vm.StageRecordText);
            }
        }

        //# 클라우드 충돌 배지(기획서 §3) — pending 이면 빨간 dot 표시. HUD 표시·재오픈마다 갱신.
        private void RefreshCloudConflictDot()
        {
            if (_cloudConflictDot != null)
                _cloudConflictDot.SetActive(Meta.MetaSession.CloudConflictPending);
        }

        private void BindMenuButton(CHButton button, VillageHudArg arg, EUI ui)
        {
            if (button == null)
                return;
            button.OnClick(() => arg.OnOpenMenu?.Invoke(ui), closeDisposable);
        }

        //# 소울 표기 규칙 — 잔액 "N 소울" (천 단위 콤마), 레벨 "영주 Lv N" (기획서 §7).
        private void RefreshTop()
        {
            if (_vm == null)
                return;
            if (_displayNameText != null)
            {
                _displayNameText.SetText(_vm.DisplayName);
            }
            if (_soulText != null)
            {
                _soulText.SetText($"{_vm.Souls:N0} 소울");
            }
            if (_lordLevelText != null)
            {
                _lordLevelText.SetText($"영주 Lv {_vm.LordLevel}");
            }
            if (_lordXpFill != null)
            {
                _lordXpFill.fillAmount = _vm.LordProgress;
            }
            RefreshRecordPanel();
            RefreshTowerLock();
            RefreshDaily();
        }

        //# 데일리 타일 — 데이터 없으면 숨김(E-9), 잠김 겹침, 오늘 도전 남음 금색 테두리. 판정은 VM.
        private void RefreshDaily()
        {
            if (_vm == null)
                return;
            if (_dailyButton != null)
            {
                _dailyButton.gameObject.SetActive(_vm.IsDailyVisible);
            }
            if (_dailyLockOverlay != null)
            {
                _dailyLockOverlay.SetActive(_vm.IsDailyLocked);
            }
            if (_dailyNewFrame != null)
            {
                _dailyNewFrame.SetActive(_vm.IsDailyHighlighted);
            }
        }

        //# 탑 잠금 겹침 — 판정은 VM (클라우드 복원 등으로 프로필이 바뀌면 NotifyProfileChanged 로 다시 호출된다).
        private void RefreshTowerLock()
        {
            if (_towerLockOverlay != null && _vm != null)
            {
                _towerLockOverlay.SetActive(_vm.IsTowerLocked);
            }
        }
    }
}

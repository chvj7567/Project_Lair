using System;
using System.Collections.Generic;
using System.Globalization;
using ChvjUnityInfra;
using Lair.Battle;
using Lair.Data;
using Lair.Meta;
using Lair.Village;
using UnityEngine;
using UnityEngine.UI;

namespace Lair.UI
{
    //# 화면 하단 6셀 패널의 1셀 — 색칩·종명·×N·진행 바·강화 아이콘 row.
    //# Bind(snapshot, progress, onClick) 로 받아, 스냅샷은 이벤트 수신 시 교체하고
    public class SpawnerStatusCell : MonoBehaviour
    {
        //# 진행 바 채움색 = 종족 발광색(몬스터 강화 발광·제단과 같은 색, scene-2d-conversion §4.5). Cool/Warm 2색 규칙은 폐기.
        public static Color GaugeColor(EMonster type) => SpeciesVisual.SpeciesGlowColor(type);

        //# 남은 초 — 정수 올림 "Ns"(좁은 칸에서 글자 폭이 흔들리지 않게).
        public static string RemainingText(float seconds) => $"{Mathf.CeilToInt(Mathf.Max(0f, seconds))}s";

        //# 왼쪽 색띠 = 그 종이 속한 빌드 축 색(BuildSynergyPanel.AxisColor).
        public static Color ChipColor(EMonster type) => BuildSynergyPanel.AxisColor[SpeciesVisual.SpeciesAxis(type)];

        //# 셀 배경 테두리 기본 색 — 투명 (종색은 RebindSnapshot 에서 설정).
        public static readonly Color InactiveBorderColor = new Color(0f, 0f, 0f, 0f);

        //# ×N 노랑 (#FBBF24).
        public static readonly Color CountTextColor = new Color(0.984f, 0.749f, 0.141f, 1f);

        [SerializeField] private Image _border;          //# 셀 테두리 — 종 대표색 프레임 (종색 적용)
        [SerializeField] private Image _colorChip;       //# 종 색칩 (정사각형) — v1.1 중앙 아이콘으로 역할 이관, 숨김
        [SerializeField] private Image _icon;            //# 셀 중앙 몬스터 아이콘
        [SerializeField] private CHText _speciesText;    //# 종명 한글 (SpeciesVisual.SpeciesName SoT)
        [SerializeField] private CHText _countText;      //# ×N (N≥2 일 때만 노출)
        [SerializeField] private Image _progressFill;    //# 진행 바 Fill (fillAmount)
        [SerializeField] private CHText _periodText;     //# 다음 스폰까지 남은 초 (Ns)
        [SerializeField] private CHButton _button;       //# 셀 클릭 — Panel 콜백

        //# 강화 4채널 표현 위젯 (도감과 동일, EnhanceLevelVisual 공유 SoT). 프리팹 배선 Task 3. 미배선이어도 null 가드.
        [SerializeField] private Image _glowOverlay;      //# 아이콘 뒤 종족색 발광 아우라 (기획서 §3, UISoftGlow)
        [SerializeField] private CHText _levelBadge;      //# 우상단 "Lv N" 배지 텍스트 (기획서 §4)
        //# 배지 칩 루트(다크 칩 Image = 텍스트의 부모). Apply 는 _levelBadge(자식 텍스트)만 토글하므로
        //# lv0 에서 칩까지 통째로 숨기려면 이 부모를 셀이 직접 토글한다(기획서 §10 "칩 배경 + 자식 CHText").
        [SerializeField] private GameObject _levelBadgeRoot;
        [SerializeField] private RectTransform _iconRect; //# 스케일 대상 = 중앙 Icon 의 RectTransform (기획서 §5)
        //# UI 리디자인 — 최대 레벨(Lv5) 금테. 미할당이면 건너뛴다.
        [SerializeField] private Image _maxLevelRing;
        //# 봉인 중에만 켜지는 자물쇠 아이콘(기본 비활성). 미할당이면 건너뛴다.
        [SerializeField] private Image _sealLockIcon;

        //# 종 → 중앙 아이콘 스프라이트. 인스펙터 직접 참조 (CardData._icon·시너지축 관례, Addressables 키 아님).
        [SerializeField] private Sprite _wispIcon;
        [SerializeField] private Sprite _wraithIcon;
        [SerializeField] private Sprite _reaperIcon;
        [SerializeField] private Sprite _hexIcon;
        [SerializeField] private Sprite _plagueIcon;
        [SerializeField] private Sprite _phantomIcon;

        //# 봉인 중 셀 하단 문구 id — "탭하여 확인" (Strings_Ko 1691). 해제 조건 상세는 팝업이 보여 준다.
        private const int SealTextStringId = 1691;

        //# 봉인 표현(sealed-nest-lock §2.1·§2.2).
        public static readonly Color SealTintColor = new Color(0.40f, 0.40f, 0.44f, 1f);   //# #666670
        public static readonly Color SealTextColor = new Color(0.969f, 0.776f, 0.290f, 1f); //# #F7C64A
        //# 하단 문구 평상시 색 — 프리팹 txtSpawnTime 의 글자색과 같다.
        private static readonly Color NormalPeriodColor = new Color(0.8f, 0.86f, 0.95f, 1f);
        private const float UnlockAnimSeconds = 0.45f;
        private const float UnlockLockScale = 1.35f;

        //# 클릭 리스너 수명 관리 (BuildIconCell 선례 패턴).
        private readonly CompositeDisposable _disposable = new CompositeDisposable();

        //# 매 프레임 폴링 대상.
        private ISpawnerProgress _progressSource;
        //# 봉인 상태 폴링 소스 — progress 가 같은 객체(Spawner)면 함께 확보, 아니면 null(봉인 표기 없음).
        private ISpawnerLockState _lockSource;
        //# 현재 표시 스냅샷 캐시 (이벤트 갱신 시 RebindSnapshot 만 호출).
        private BattleViewModel.SpawnerSnapshot _snapshot;
        //# 마지막으로 반영한 봉인 상태 / 하단 문구 금색 적용 여부 / 해제 연출 경과(<0 = 비재생).
        private bool _sealApplied;
        private bool _periodSealColor;
        private float _unlockElapsed = -1f;

        //# 풀 재사용 시 리스너 누적 / 이전 상태 잔존 방지 (Rule 12).
        private void OnEnable()
        {
            _disposable.Clear();
            if (_countText != null) _countText.gameObject.SetActive(false);
            if (_progressFill != null) _progressFill.fillAmount = 0f;
            if (_periodText != null) _periodText.SetText("");
            //# 중앙 아이콘 리셋 — 직전 셀 스프라이트/틴트 잔존 방지 (Rule 03 §4 풀 재사용).
            if (_icon != null)
            {
                _icon.sprite = null;
                _icon.color = Color.white;
                _icon.gameObject.SetActive(false);
            }
            //# 색칩은 리디자인에서 왼쪽 종색 띠로 부활 — 바인드 전엔 숨겨 잔존 방지 (Rule 03 §4).
            if (_colorChip != null) _colorChip.gameObject.SetActive(false);
            if (_maxLevelRing != null) _maxLevelRing.gameObject.SetActive(false);
            //# 테두리 색은 RebindSnapshot 에서 종색으로 설정 — 기본 투명으로 초기화.
            if (_border != null) _border.color = InactiveBorderColor;

            //# 강화 4채널 방어적 리셋 — 실제 재설정 소유권은 RebindSnapshot 의 Apply (기획서 §9), 여기선 바인드 전 잔상만 차단.
            if (_glowOverlay != null)
            {
                _glowOverlay.gameObject.SetActive(false);
            }
            if (_levelBadgeRoot != null)
            {
                _levelBadgeRoot.SetActive(false);
            }
            if (_iconRect != null)
            {
                _iconRect.localScale = Vector3.one;
            }

            //# 봉인 상태 리셋 — 자물쇠 숨김·버튼 끔·문구색 복귀·연출 중단(Rule 03 §4).
            _sealApplied = false;
            _periodSealColor = false;
            _unlockElapsed = -1f;
            _lockSource = null;
            if (_sealLockIcon != null)
            {
                _sealLockIcon.gameObject.SetActive(false);
            }
            if (_button != null)
            {
                _button.Interactable = false;
            }
            if (_periodText != null)
            {
                _periodText.SetColor(NormalPeriodColor);
            }
        }

        //# Panel 이 셀 생성·바인딩 시 호출 — snapshot + progress + onClick 3 인자 (기획서 §4.6).
        //# onClick 인자: 현재 인덱스 (Panel 의 콜백이 토글 동작을 결정).
        public void Bind(BattleViewModel.SpawnerSnapshot snapshot, ISpawnerProgress progress, Action<int> onClick)
        {
            _progressSource = progress;
            _lockSource = progress as ISpawnerLockState;
            RebindSnapshot(snapshot);
            PollSeal();

            if (_button != null && onClick != null)
            {
                int idx = snapshot != null ? snapshot.Index : -1;
                _button.OnClick(() => onClick(idx), _disposable);
            }
        }

        //# 같은 셀(같은 인덱스) 에서 스냅샷만 갱신 (Output type/count, AppliedBuffs 변경).
        public void RebindSnapshot(BattleViewModel.SpawnerSnapshot snapshot)
        {
            _snapshot = snapshot;
            if (snapshot == null) return;

            //# 테두리 — 종 대표색 프레임 (v1.1). 색칩 대신 셀 외곽이 종색을 담당.
            if (_border != null)
            {
                _border.color = snapshot.IsEmpty ? NormalPeriodColor : SpeciesColor(snapshot.CurrentType);
            }

            //# 색칩 — 왼쪽 종색 띠(리디자인). 종 대표색으로 칠해 표시한다.
            if (_colorChip != null)
            {
                _colorChip.color = ChipColor(snapshot.CurrentType);
                _colorChip.gameObject.SetActive(snapshot.IsEmpty == false);
            }

            //# 중앙 아이콘 — 종 스프라이트. 누락 시 숨김 (테두리 색만으로 종 식별 fallback).
            Sprite iconSprite = snapshot.IsEmpty ? null : SpeciesSprite(snapshot.CurrentType);
            if (_icon != null)
            {
                _icon.sprite = iconSprite;
                _icon.gameObject.SetActive(iconSprite != null);
            }

            //# 종명 한글 — SpeciesVisual 단일 SoT (인게임 표기 통일).
            if (_speciesText != null)
            {
                _speciesText.SetText(snapshot.IsEmpty ? LookupText(FormationViewModel.StrEmpty) :
                    SpeciesVisual.MonsterNameTwoLine(snapshot.CurrentType, FormationDatabase.Current, LookupText));
            }

            //# ×N — N≥2 일 때만 노출.
            if (_countText != null)
            {
                bool showCount = snapshot.OutputCount >= 2;
                _countText.gameObject.SetActive(showCount);
                if (showCount)
                {
                    _countText.SetText($"×{snapshot.OutputCount}");
                    _countText.SetColor(CountTextColor);
                }
            }

            //# 강화 4채널 — 도감과 동일 표현(EnhanceLevelVisual 공유 SoT). 매 바인드마다 전부 재설정(잔상 방지 §9).
            //# 아이콘 스프라이트 미해결이면 강화 표현도 off(§9·§10 가드) — lv0 취급해 발광/배지만 뜨는 상태 방지.
            int lv = 0;
            //# 런은 메타 중립 — 상점 강화 레벨을 읽지 않고 항상 기본 티어(Lv0)로 표시한다(run-start-formation-soul-slot §5.4).
            if (iconSprite != null && MetaSession.BattleMode != EBattleMode.Run)
            {
                lv = Mathf.Clamp(MetaSession.GetOrLoad().GetShopLevel("Enhance_" + MonsterGrades.BaseOf(snapshot.CurrentType)), 0, EnhanceLevelVisual.MaxLevel);
            }
            EnhanceLevelVisual.Apply(lv, snapshot.CurrentType, _icon, _glowOverlay, _levelBadge, _iconRect, Color.white);
            //# Apply 는 _levelBadge(자식 텍스트)만 토글 — 다크 칩 부모까지 lv0 에 통째 숨기려 셀이 부모를 토글(§10).
            if (_levelBadgeRoot != null)
            {
                _levelBadgeRoot.SetActive(lv > 0);
            }
            if (_maxLevelRing != null)
            {
                _maxLevelRing.gameObject.SetActive(lv >= EnhanceLevelVisual.MaxLevel);
                _maxLevelRing.color = new Color(0.969f, 0.776f, 0.290f, 1f);
            }

            //# 봉인 표현은 Apply 가 되돌린 틴트·발광 위에 다시 덧씌운다(sealed-nest-lock §2.1, SL11).
            if (_sealApplied)
            {
                ApplySealVisual();
            }
        }

        //# 봉인 중 시각 — 자물쇠 on, 아이콘 어둡게, 발광 off. 해제 연출 중이 아닐 때만 호출.
        private void ApplySealVisual()
        {
            if (_sealLockIcon != null)
            {
                _sealLockIcon.gameObject.SetActive(true);
                _sealLockIcon.rectTransform.localScale = Vector3.one;
                _sealLockIcon.color = Color.white;
            }
            if (_icon != null)
            {
                _icon.color = SealTintColor;
            }
            if (_glowOverlay != null)
            {
                _glowOverlay.gameObject.SetActive(false);
            }
        }

        //# IsLocked 에지 감지 — false→true 즉시 표현, true→false 해제 연출 시작. 버튼은 봉인 중에만 눌림.
        private void PollSeal()
        {
            bool locked = _lockSource != null && _lockSource.IsLocked;
            if (_button != null)
            {
                _button.Interactable = IsSealLabel();
            }
            if (locked == _sealApplied)
                return;

            _sealApplied = locked;
            if (locked)
            {
                _unlockElapsed = -1f;
                ApplySealVisual();
            }
            else
            {
                _unlockElapsed = 0f;
            }
        }

        //# 해제 연출 0.45초 — unscaled 라 컷인·팝업 정지 중에도 끝까지 재생. 끝나면 정상 강화 표현 복원.
        private void TickUnlockAnim()
        {
            if (_unlockElapsed < 0f)
                return;

            _unlockElapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(_unlockElapsed / UnlockAnimSeconds);
            if (_sealLockIcon != null)
            {
                _sealLockIcon.rectTransform.localScale = Vector3.one * Mathf.Lerp(1f, UnlockLockScale, t);
                _sealLockIcon.color = new Color(1f, 1f, 1f, 1f - t);
            }
            if (_icon != null)
            {
                _icon.color = Color.Lerp(SealTintColor, Color.white, t);
            }

            if (t < 1f)
                return;
            _unlockElapsed = -1f;
            if (_sealLockIcon != null)
            {
                _sealLockIcon.gameObject.SetActive(false);
            }
            RebindSnapshot(_snapshot);
        }

        //# 매 프레임 Progress 폴링 — VM 이벤트 우회 (기획서 §4.3·§4.6).
        private void Update()
        {
            PollSeal();
            TickUnlockAnim();
            if (_progressSource == null || _progressFill == null) return;
            float p = _progressSource.Progress;
            _progressFill.fillAmount = p;
            if (_snapshot != null)
            {
                _progressFill.color = _snapshot.IsEmpty ? Color.clear : GaugeColor(_snapshot.CurrentType);
            }
            if (_periodText != null)
            {
                _periodText.SetText(PeriodLabel());
                bool sealLabel = IsSealLabel();
                if (sealLabel != _periodSealColor)
                {
                    _periodSealColor = sealLabel;
                    _periodText.SetColor(sealLabel ? SealTextColor : NormalPeriodColor);
                }
            }
        }

        //# 봉인 중이고 봉인 규칙(해제 HP%)이 있는 판이면 하단 문구가 "탭하여 확인"(스테이지 규칙 SealedNest, chapter-system §3.4).
        private bool IsSealLabel()
        {
            bool sealedNow = _lockSource != null && _lockSource.IsLocked;
            return sealedNow && _snapshot != null && _snapshot.SealUnlockHpPercent > 0 && CHText.StringProvider != null;
        }

        private string PeriodLabel()
        {
            if (IsSealLabel())
            {
                return CHText.StringProvider.GetString(SealTextStringId);
            }
            if (_snapshot != null && _snapshot.IsEmpty)
                return string.Empty;
            return RemainingText(_progressSource.RemainingSeconds);
        }

        private static string LookupText(int id)
        {
            return CHText.StringProvider != null ? CHText.StringProvider.GetString(id) : string.Empty;
        }

        //# 종 → 중앙 아이콘 스프라이트 매핑 (인스펙터 직접 참조). 미할당이면 null → 아이콘 숨김.
        private Sprite SpeciesSprite(EMonster type) => MonsterGrades.BaseOf(type) switch
        {
            EMonster.Wisp    => _wispIcon,
            EMonster.Wraith  => _wraithIcon,
            EMonster.Reaper  => _reaperIcon,
            EMonster.Hex     => _hexIcon,
            EMonster.Plague  => _plagueIcon,
            EMonster.Phantom => _phantomIcon,
            _                => null,
        };

        //# 종 색상 매핑 (기획서 §2.4 · 컨셉 §11.4).
        public static Color SpeciesColor(EMonster type) => MonsterGrades.BaseOf(type) switch
        {
            EMonster.Wisp    => new Color(0.133f, 0.773f, 0.369f, 1f),   //# #22C55E
            EMonster.Wraith  => new Color(0.420f, 0.447f, 0.502f, 1f),   //# #6B7280
            EMonster.Reaper  => new Color(0.937f, 0.267f, 0.267f, 1f),   //# #EF4444
            EMonster.Hex     => new Color(0.918f, 0.702f, 0.031f, 1f),   //# #EAB308
            EMonster.Plague  => new Color(0.659f, 0.333f, 0.969f, 1f),   //# #A855F7
            EMonster.Phantom => new Color(0.122f, 0.161f, 0.216f, 1f),   //# #1F2937
            _                => Color.white,
        };

        //# 카드 ID → 아이콘 글자·배경·글자색 매핑 (기획서 §2.3.3).
        //# Enhance 6: H/D/S/R/M/P. Spawn 5: '+' (종 색 배경). Hex 종은 SpawnHex 카드 부재 → 자연 fallback.
        public static (char letter, Color bgColor, Color fgColor) IconLetterFor(ECardId id) => id switch
        {
            //# Enhance 카드.
            ECardId.WispHpBoost            => ('H', new Color(0.133f, 0.773f, 0.369f, 1f), Color.black),
            ECardId.WraithDamageBoost      => ('D', new Color(0.420f, 0.447f, 0.502f, 1f), Color.black),
            ECardId.ReaperAtkSpeed         => ('S', new Color(0.937f, 0.267f, 0.267f, 1f), Color.black),
            ECardId.HexRangeBoost          => ('R', new Color(0.918f, 0.702f, 0.031f, 1f), Color.black),
            ECardId.PhantomMoveSpeedBoost  => ('M', new Color(0.122f, 0.161f, 0.216f, 1f), Color.white),
            ECardId.PlagueSlowBoost        => ('P', new Color(0.659f, 0.333f, 0.969f, 1f), Color.black),
            //# v1.0 — Spawn 카드. 글자 '+', 배경색은 종 색 (§2.3.3 v1.0).
            ECardId.SpawnWisps             => ('+', new Color(0.133f, 0.773f, 0.369f, 1f), Color.black),   //# Wisp 초록
            ECardId.SpawnWraith            => ('+', new Color(0.420f, 0.447f, 0.502f, 1f), Color.black),   //# Wraith 회색
            ECardId.SpawnReapers           => ('+', new Color(0.937f, 0.267f, 0.267f, 1f), Color.black),   //# Reaper 빨강
            ECardId.SpawnPlagues           => ('+', new Color(0.659f, 0.333f, 0.969f, 1f), Color.black),   //# Plague 보라
            ECardId.SpawnPhantoms          => ('+', new Color(0.122f, 0.161f, 0.216f, 1f), Color.white),   //# Phantom 검정
            _                              => (' ', Color.gray, Color.white),
        };
    }
}

using UnityEngine;

namespace Lair.Character
{
    //# 몬스터 2D 비주얼 루트(Rule 02 §10) — 카메라 정면 빌보드 + 좌우 반전 + 오버레이 프레임 순서를 소유.
    //# 하위(_body 스프라이트·_tierOverlay)는 private 소유, 외부는 이 컴포넌트가 매 프레임 갱신을 총괄(기획서 §5.8·§6.3.6).
    [RequireComponent(typeof(SpriteRenderer))]
    public class MonsterVisual2D : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer _body;
        //# 강화 오버레이 — 강화 Lv0 몬스터는 없을 수 있음(null 허용).
        [SerializeField] private MonsterTierOverlay _tierOverlay;
        //# forward.x 데드존 — 세로 이동 중 좌우 깜빡임 방지(기획서 §5.8).
        [SerializeField] private float _flipDeadZone = 0.1f;

        //# 강화 전신 시트(monster-tier-sheets §6) — 있으면 몸 스프라이트를 같은 인덱스의 티어 스프라이트로 치환. null = 풋내기 그대로.
        private MonsterTierSheetSet _tierSheet;
        private Transform _root;
        private Transform _cam;
        private Vector3 _baseScale;
        private float _displayScale = 1f;
        private bool _facingRight = true;

        internal float DisplayScale => _displayScale;

        private void Awake()
        {
            _root = transform.parent != null ? transform.parent : transform;
            _baseScale = transform.localScale;
            if (_body == null) _body = GetComponent<SpriteRenderer>();
        }

        //# 풀 재사용 — 카메라 재캐시 + 기본 방향(오른쪽) 복귀(Rule 03 §4).
        private void OnEnable()
        {
            Camera mainCam = Camera.main;
            _cam = mainCam != null ? mainCam.transform : null;
            _facingRight = true;
            _tierSheet = null;
            ApplyFacing();
        }

        //# 풀 재사용 시 MonsterEnhancementVisual 이 레벨에 맞춰 지정/해제한다.
        public void SetTierSheet(MonsterTierSheetSet sheet) => _tierSheet = sheet;

        //# 프리팹의 표시 자식 기준 배율에 전투 표시 크기와 등급을 합성한다.
        public void SetDisplayScale(float displayScale, float gradeScale = 1f)
        {
            _displayScale = displayScale;
            transform.localScale = _baseScale * (displayScale * gradeScale);
        }

        private void OnDisable() => SetDisplayScale(1f);

        //# 빌보드 평면의 위쪽을 기준으로, 확대된 모습 위에 피해 숫자를 배치한다.
        public bool TryGetEnlargedTop(out Vector3 top)
        {
            top = default;
            if (_displayScale <= 1f)
                return false;
            if (_body != null && _body.enabled && _body.sprite != null)
            {
                top = transform.TransformPoint(0f, _body.sprite.bounds.max.y, 0f);
                return true;
            }
            return _tierOverlay != null && _tierOverlay.TryGetVisibleTop(out top);
        }

        //# 프레임 순서 소유 — 빌보드 회전 → 방향 판정 → 오버레이 동기(같은 프레임 안에서 Animator 갱신 이후).
        private void LateUpdate()
        {
            if (_cam != null) transform.rotation = _cam.rotation;

            UpdateFacing();
            ApplyFacing();

            ApplyTierSheet();
            if (_tierOverlay != null && _body != null) _tierOverlay.Tick(_body.sprite, _body.flipX);
        }

        //# Animator 가 쓴 풋내기 스프라이트의 이름 끝 숫자(인덱스)로 티어 세트의 같은 칸을 대입.
        private void ApplyTierSheet()
        {
            if (_tierSheet == null || _body == null || _body.sprite == null)
                return;
            int index = ParseFrameIndex(_body.sprite.name);
            Sprite frame = _tierSheet.GetFrame(index);
            if (frame != null)
            {
                _body.sprite = frame;
            }
        }

        private static int ParseFrameIndex(string spriteName)
        {
            int underscore = spriteName.LastIndexOf('_');
            if (underscore < 0 || underscore == spriteName.Length - 1)
                return -1;
            return int.TryParse(spriteName.Substring(underscore + 1), out int index) ? index : -1;
        }

        private void UpdateFacing()
        {
            float x = _root.forward.x;
            if (x > _flipDeadZone)
            {
                _facingRight = true;
            }
            else if (x < -_flipDeadZone)
            {
                _facingRight = false;
            }
        }

        private void ApplyFacing()
        {
            if (_body != null) _body.flipX = _facingRight == false;
        }

#if UNITY_EDITOR || UNITY_INCLUDE_TESTS
        public void SetBodyForTest(SpriteRenderer body) => _body = body;
        public void SetTierOverlayForTest(MonsterTierOverlay overlay) => _tierOverlay = overlay;
        public bool FacingRightForTest => _facingRight;
        public MonsterTierSheetSet TierSheetForTest => _tierSheet;
#endif
    }
}

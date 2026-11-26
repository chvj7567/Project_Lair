using UnityEngine;

namespace Lair.Battle
{
    //# Main Camera 에 부착. 마우스 휠로 카메라를 forward 축 방향으로 이동시켜 줌 효과를 낸다.
    //# Perspective + 하향 틸트 카메라에서 FOV 변경 대신 position translate 를 사용하는 이유:
    [RequireComponent(typeof(Camera))]
    public class BattleCamera : MonoBehaviour, ICameraShake, IBattleViewInset
    {
        //# 최소 줌 거리 (카메라가 앵커 기준 forward 로 이동하는 최솟값).
        //# 기본값 = 현재 씬 설정과 동일한 거리 → Inspector 에서 맵 크기에 맞게 조정.
        [Tooltip("카메라가 앵커에서 forward 방향으로 떨어지는 최소 거리 (줌인 한계)")]
        [SerializeField] private float _minZoomDistance = 20f;
        //# 최대 줌 거리 — 이 값에서 스포너(맵 밖)가 보이는 범위까지 커버.
        [Tooltip("카메라가 앵커에서 forward 방향으로 떨어지는 최대 거리 (줌아웃 한계)")]
        [SerializeField] private float _maxZoomDistance = 50f;
        //# 마우스 휠 한 칸 당 줌 이동량.
        [Tooltip("마우스 휠 한 스크롤당 줌 이동 거리 (클수록 민감)")]
        [SerializeField] private float _zoomSpeed = 5f;
        //# 목표 줌 거리에 수렴하는 Lerp 속도 (단위: 1/s).
        [Tooltip("줌 스무딩 속도 (Lerp rate). 클수록 즉각 반응")]
        [SerializeField] private float _smoothSpeed = 10f;

        //# 카메라가 바라보는 월드 앵커 지점 (Awake 시 한 번 계산).
        //# 앵커 = 카메라 forward 방향 레이가 y=0 평면과 만나는 지점.
        private Vector3 _worldAnchor;
        //# forward 단위벡터 (Awake 시 캐싱 — 런타임 변하지 않음).
        private Vector3 _forward;
        //# 현재 줌 거리 (부드럽게 보간 중인 실제 거리).
        private float _currentDist;
        //# 목표 줌 거리 (휠 입력으로 갱신).
        private float _targetDist;

        //# 쉐이크 상태 — 남은 시간/총 시간/세기. 활성 시 매 프레임 base 위치에 랜덤 오프셋 합성.
        private float _shakeRemain;
        private float _shakeDuration;
        private float _shakeMagnitude;

        //# 오른쪽 가림 비율(0 = 없음). 직교 카메라만 지원 — 전장을 왼쪽 (1 - 비율) 영역에 맞춘다(Run 패널).
        [SerializeField] private Camera _camera;
        private float _insetFraction;
        private float _baseOrthoSize;

        //# 오른쪽 fraction 이 가려질 때 원래 보이던 영역이 왼쪽 나머지에 들어오는 직교 크기와 카메라 오른쪽 이동량.
        public static void ComputeInsetView(float baseSize, float aspect, float fraction, out float size, out float rightShift)
        {
            float f = Mathf.Clamp(fraction, 0f, 0.9f);
            size = baseSize / (1f - f);
            rightShift = f * size * aspect;
        }

        //# IBattleViewInset — UI 캔버스는 이 카메라에 붙어 크기·이동을 그대로 따라가므로 UI 는 영향받지 않는다.
        public void SetRightInset(float fraction)
        {
            if (_camera == null || _camera.orthographic == false)
                return;
            //# 적용한 적 없는 상태의 해제 — 저장한 기본 크기가 없어 건드리면 안 된다.
            if (fraction <= 0f && _insetFraction <= 0f)
                return;
            if (fraction > 0f && _insetFraction <= 0f)
            {
                _baseOrthoSize = _camera.orthographicSize;
            }
            _insetFraction = Mathf.Max(0f, fraction);
            if (_insetFraction > 0f)
            {
                ComputeInsetView(_baseOrthoSize, _camera.aspect, _insetFraction, out float size, out float _);
                _camera.orthographicSize = size;
            }
            else
            {
                _camera.orthographicSize = _baseOrthoSize;
            }
            transform.position = BasePosition();
        }

        private Vector3 BasePosition()
        {
            Vector3 pos = _worldAnchor + (-_forward) * _currentDist;
            if (_insetFraction <= 0f)
                return pos;
            ComputeInsetView(_baseOrthoSize, _camera.aspect, _insetFraction, out float _, out float shift);
            return pos + transform.right * shift;
        }

        private void Awake()
        {
            if (_camera == null)
            {
                _camera = GetComponent<Camera>();
            }

            //# 앵커는 Awake 에서 확정 — SetRightInset 이 어느 Start 보다 먼저 불려도 위치 계산이 성립한다.
            _forward = transform.forward;

            //# 앵커 = 카메라 forward 가 y=0 과 만나는 지점.
            //# forward.y < 0 이어야 지면과 교차 — 틸트 없이 수평이면 fallback 으로 origin 사용.
            if (_forward.y < 0f)
            {
                float t = transform.position.y / (-_forward.y);
                _worldAnchor = transform.position + _forward * t;
            }
            else
            {
                _worldAnchor = Vector3.zero;
            }

            //# 기본 줌 = 최대 줌인으로 강제 시작 — 스포너가 화면 밖인 상태.
            _currentDist = _minZoomDistance;
            _targetDist = _minZoomDistance;
            transform.position = BasePosition();
        }

        private void Update()
        {
            HandleScrollInput();
            ApplyZoom();
            if (_insetFraction > 0f && _shakeRemain <= 0f)
            {
                transform.position = BasePosition();   //# 해상도·종횡비 변화 추종
            }
            ApplyShake();   //# 줌 여부와 무관하게 매 프레임 — early-return 함정 회피
        }

        //# 도트 격자(PPU 48) 양자화 — Round(v × 48) / 48
        public static float QuantizeToDot(float value)
        {
            return Mathf.Round(value * DotPpu) / DotPpu;
        }

        private const float DotPpu = 48f;

        //# ICameraShake — duration 동안 magnitude 세기로 흔든다. 중첩 호출 시 더 센/긴 쪽으로 갱신.
        public void Shake(float duration, float magnitude)
        {
            if (duration <= 0f || magnitude <= 0f)
                return;
            _shakeDuration  = Mathf.Max(_shakeDuration, duration);
            _shakeRemain    = Mathf.Max(_shakeRemain, duration);
            _shakeMagnitude = Mathf.Max(_shakeMagnitude, magnitude);
        }

        //# base 위치(앵커 기준 줌) 위에 감쇠 랜덤 오프셋. 남은 시간 0 이면 오프셋 0 으로 복원.
        private void ApplyShake()
        {
            if (_shakeRemain <= 0f)
                return;

            Vector3 basePos = BasePosition();
            _shakeRemain -= Time.unscaledDeltaTime;
            float k = _shakeDuration > 0f ? Mathf.Clamp01(_shakeRemain / _shakeDuration) : 0f;
            float amp = _shakeMagnitude * k;   //# 선형 감쇠
            //# 도트 단위 흔들림(scene-2d-conversion §3.6) — 카메라 right/up 성분을 1/48u 배수로 양자화해 배경 도트가 번지지 않게
            float rx = QuantizeToDot((Random.value * 2f - 1f) * amp);
            float ry = QuantizeToDot((Random.value * 2f - 1f) * amp);
            transform.position = basePos + transform.right * rx + transform.up * ry;

            if (_shakeRemain <= 0f)
            {
                _shakeRemain = 0f;
                _shakeMagnitude = 0f;
                transform.position = basePos;   //# 복원 — 드리프트 방지
            }
        }

        //# 마우스 휠 입력을 목표 거리에 반영.
        //# 휠 업 = 줌인 (거리 감소), 휠 다운 = 줌아웃 (거리 증가).
        private void HandleScrollInput()
        {
            float scroll = Input.GetAxis("Mouse ScrollWheel");
            if (scroll == 0f) return;

            _targetDist -= scroll * _zoomSpeed;
            _targetDist = Mathf.Clamp(_targetDist, _minZoomDistance, _maxZoomDistance);
        }

        //# 현재 거리를 목표 거리로 스무딩 후 카메라 위치 적용.
        private void ApplyZoom()
        {
            if (Mathf.Approximately(_currentDist, _targetDist)) return;

            _currentDist = Mathf.Lerp(_currentDist, _targetDist, Time.unscaledDeltaTime * _smoothSpeed);

            //# 앵커에서 -forward 방향(카메라 뒤쪽)으로 distance 만큼 이동.
            transform.position = BasePosition();
        }
    }
}

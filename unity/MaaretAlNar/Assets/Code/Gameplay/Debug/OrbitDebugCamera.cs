using MaN.Map.Georeference;
using UnityEngine;

namespace MaN.Gameplay.DebugTools
{
    /// <summary>
    /// كاميرا استكشاف مؤقتة للمرحلة 1 (ستُستبدل بـ RtsCameraRig في المرحلة 4).
    ///
    /// تتحكم بـ:
    ///   - RMB مع سحب: دوران مداري.
    ///   - عجلة الماوس: تقريب/تبعيد.
    ///   - WASD: تحريك أفقي (على مستوى الخريطة).
    ///   - Q/E: ارتفاع.
    ///   - R: إعادة التمركز (floating origin).
    ///
    /// تنبيه: تستخدم UnityEngine.Input القديم؛ Input System الجديد مضاف لكنه غير مُفعّل
    /// لهذه الكاميرا المؤقتة (activeInputHandler = Both).
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class OrbitDebugCamera : MonoBehaviour
    {
        [SerializeField] private Vector3 _focusPoint = Vector3.zero;
        [SerializeField] private float _distance = 1200f;
        [SerializeField] private float _minDistance = 20f;
        [SerializeField] private float _maxDistance = 12000f;
        [SerializeField] private float _yawDeg = 45f;
        [SerializeField] private float _pitchDeg = 55f;
        [SerializeField] private float _minPitch = 5f;
        [SerializeField] private float _maxPitch = 89f;
        [SerializeField] private float _moveSpeed = 400f;
        [SerializeField] private float _verticalSpeed = 200f;
        [SerializeField] private float _rotateSensitivity = 3f;
        [SerializeField] private float _zoomSensitivity = 900f;

        [SerializeField] private MapOrigin _origin;
        [SerializeField] private float _originShiftCheckInterval = 0.5f;

        private float _nextOriginCheck;
        private Vector3 _dragOrigin;
        private bool _dragging;

        private void LateUpdate()
        {
            HandleInput();
            UpdateTransform();
        }

        private void HandleInput()
        {
            Vector3 forward = Quaternion.Euler(0f, _yawDeg, 0f) * Vector3.forward;
            Vector3 right = Quaternion.Euler(0f, _yawDeg, 0f) * Vector3.right;

            float speed = _moveSpeed * Mathf.Max(0.2f, _distance / 1200f);
            Vector3 move = Vector3.zero;

            if (Input.GetKey(KeyCode.W)) move += forward;
            if (Input.GetKey(KeyCode.S)) move -= forward;
            if (Input.GetKey(KeyCode.D)) move += right;
            if (Input.GetKey(KeyCode.A)) move -= right;
            if (Input.GetKey(KeyCode.E)) move += Vector3.up * (_verticalSpeed / _moveSpeed);
            if (Input.GetKey(KeyCode.Q)) move -= Vector3.up * (_verticalSpeed / _moveSpeed);

            _focusPoint += move * (speed * Time.deltaTime);

            if (Input.GetMouseButtonDown(1))
            {
                _dragging = true;
                _dragOrigin = Input.mousePosition;
            }

            if (Input.GetMouseButtonUp(1)) _dragging = false;

            if (_dragging && Input.GetMouseButton(1))
            {
                Vector3 delta = Input.mousePosition - _dragOrigin;
                _yawDeg += delta.x * _rotateSensitivity * 0.1f;
                _pitchDeg = Mathf.Clamp(_pitchDeg + delta.y * _rotateSensitivity * 0.1f, _minPitch, _maxPitch);
                _dragOrigin = Input.mousePosition;
            }

            float scroll = Input.mouseScrollDelta.y;
            if (Mathf.Abs(scroll) > 0.01f)
                _distance = Mathf.Clamp(_distance - scroll * _zoomSensitivity, _minDistance, _maxDistance);

            if (Input.GetKeyDown(KeyCode.R))
            {
                _focusPoint = Vector3.zero;
                _distance = 1200f;
                Debug.Log("[OrbitDebugCamera] إعادة تمركز الكاميرا.");
            }
        }

        private void UpdateTransform()
        {
            Quaternion rot = Quaternion.Euler(_pitchDeg, _yawDeg, 0f);
            Vector3 offset = rot * Vector3.back * _distance;
            transform.position = _focusPoint + offset;
            transform.rotation = Quaternion.LookRotation(_focusPoint - transform.position, Vector3.up);
        }

        private void FixedUpdate()
        {
            if (_origin == null || Time.time < _nextOriginCheck) return;
            _nextOriginCheck = Time.time + _originShiftCheckInterval;
            _origin.UpdateFloatingOrigin(transform.position);
        }

        /// <summary>يُزاح مع WorldRoot حتى تبقى الكاميرا فوق نفس النقطة.</summary>
        private void OnFloatingOriginShifted(Vector3 shift)
        {
            _focusPoint -= shift;
        }

        private void OnEnable()
        {
            if (_origin != null) _origin.FloatingOriginShifted += OnFloatingOriginShifted;
        }

        private void OnDisable()
        {
            if (_origin != null) _origin.FloatingOriginShifted -= OnFloatingOriginShifted;
        }

        public void SetOrigin(MapOrigin origin)
        {
            if (_origin != null) _origin.FloatingOriginShifted -= OnFloatingOriginShifted;
            _origin = origin;
            if (_origin != null) _origin.FloatingOriginShifted += OnFloatingOriginShifted;
        }
    }
}

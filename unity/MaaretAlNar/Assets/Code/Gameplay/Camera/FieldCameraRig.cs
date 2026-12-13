using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MaN.Gameplay.CameraRig
{
    /// <summary>
    /// كاميرا شخص ثالث (Third-Person) — «تجسيد» القائد على الأرض.
    ///
    /// الغرض التكتيكي (GDD §8): اللاعب يقف داخل الميدان ليرى الوحدات بحجمها الحقيقي،
    /// ويستخدمها أساسًا في:
    ///   - تقييم التضاريس قبل إصدار الأمر.
    ///   - مشاهدة الاشتباك من زاوية الجندي.
    ///   - تصوير مقاطع (المرحلة 8).
    ///
    /// السلوك:
    ///   - يتبع هدفًا (Transform) أو نقطة ثابتة.
    ///   - WASD للحركة، Shift للعدو، Space للقفز (رمزي — لا فيزياء ثقيلة).
    ///   - حركة الماوس لتدوير الكاميرا حول الهدف (pitch/yaw).
    ///   - عجلة الماوس لتقريب المسافة.
    ///   - C لتبديل منظور الكتف (أيمن/أيسر).
    ///
    /// لا تستخدم CharacterController: الوحدة قد تكون «القائد» غير المرئي.
    /// الارتفاع يُثبّت على التضاريس (Terrain.SampleHeight) عبر <see cref="IGroundProvider"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FieldCameraRig : MonoBehaviour
    {
        public interface IGroundProvider
        {
            /// <summary>ارتفاع الأرض عند نقطة أفقية (y المطلوب).</summary>
            float SampleHeight(float eastMeters, float northMeters);
        }

        [Header("الهدف")]
        [SerializeField] private Transform _followTarget;
        [SerializeField] private Vector3 _manualPivot = Vector3.zero;

        [SerializeField, Tooltip("إزاحة الهدف عن الأرض (م).")]
        private float _pivotHeight = 1.7f;

        [Header("الكاميرا")]
        [SerializeField] private float _distance = 4.5f;
        [SerializeField] private float _minDistance = 1.5f;
        [SerializeField] private float _maxDistance = 12f;
        [SerializeField, Range(-30f, 80f)] private float _pitchDegrees = 12f;
        [SerializeField] private float _yawDegrees = 0f;
        [SerializeField] private Vector3 _shoulderOffset = new Vector3(0.55f, 0f, 0f);

        [Header("الحركة")]
        [SerializeField] private float _moveSpeedMps = 4.2f;
        [SerializeField] private float _sprintMultiplier = 2.1f;
        [SerializeField] private float _mouseSensitivity = 0.12f;
        [SerializeField] private float _smoothing = 14f;
        [SerializeField] private float _gravity = -18f;

        [Header("التكامل")]
        [SerializeField] private MapOriginBridge _originBridge;

        [SerializeField] private bool _useInput = true;

        // ── حالة ──
        private Vector3 _pivot;
        private float _verticalVelocity;
        private float _currentDistance;
        private bool _leftShoulder;
        private IGroundProvider _ground;

        public Vector3 Pivot => _pivot;
        public Transform FollowTarget { get => _followTarget; set => _followTarget = value; }
        public bool UseInput { get => _useInput; set => _useInput = value; }
        public float YawDegrees => _yawDegrees;
        public bool IsActive => isActiveAndEnabled;

        /// <summary>يُرفَع عند تحرك القائد — المرحلة 7 تستخدمه لربط «موقع القائد» بالمستشار.</summary>
        public event Action<Vector3> Moved;
        public event Action<bool> ShoulderChanged;

        private void Awake()
        {
            _currentDistance = _distance;
            _pivot = _followTarget != null ? _followTarget.position + Vector3.up * _pivotHeight : _manualPivot;
        }

        private void OnEnable() => _originBridge?.Subscribe(OnFloatingOriginShifted);
        private void OnDisable() => _originBridge?.Unsubscribe(OnFloatingOriginShifted);

        private void LateUpdate()
        {
            if (_useInput) HandleInput();

            UpdatePivot();
            ApplyTransform();
        }

        private void HandleInput()
        {
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;

            if (mouse != null)
            {
                // عند إلغاء قفل المؤشر (المشهد يُفعّله) تدور الكاميرا بحرية
                if (Cursor.lockState == CursorLockMode.Locked)
                {
                    Vector2 delta = mouse.delta.ReadValue();
                    _yawDegrees += delta.x * _mouseSensitivity;
                    _pitchDegrees = Mathf.Clamp(
                        _pitchDegrees - delta.y * _mouseSensitivity,
                        -30f, 80f);
                }

                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f)
                    _currentDistance = Mathf.Clamp(
                        _currentDistance - (scroll / 120f) * 0.5f,
                        _minDistance, _maxDistance);
            }

            if (keyboard == null) return;

            float speed = _moveSpeedMps;
            if (keyboard.leftShiftKey.isPressed) speed *= _sprintMultiplier;

            Vector3 forward = Quaternion.Euler(0f, _yawDegrees, 0f) * Vector3.forward;
            Vector3 right = Quaternion.Euler(0f, _yawDegrees, 0f) * Vector3.right;

            Vector3 move = Vector3.zero;
            if (keyboard.wKey.isPressed) move += forward;
            if (keyboard.sKey.isPressed) move -= forward;
            if (keyboard.dKey.isPressed) move += right;
            if (keyboard.aKey.isPressed) move -= right;

            if (move.sqrMagnitude > 0f)
            {
                Vector3 before = _pivot;
                _pivot += move.normalized * (speed * Time.unscaledDeltaTime);

                // ارفع/أنزل على الأرض
                float groundY = _ground != null
                    ? _ground.SampleHeight(_pivot.x, _pivot.z)
                    : _pivot.y;

                _pivot.y = Mathf.MoveTowards(_pivot.y, groundY, 6f * Time.unscaledDeltaTime);

                if ((_pivot - before).sqrMagnitude > 0.0001f)
                    Moved?.Invoke(_pivot);
            }

            if (keyboard.cKey.wasPressedThisFrame)
            {
                _leftShoulder = !_leftShoulder;
                ShoulderChanged?.Invoke(_leftShoulder);
            }
        }

        private void UpdatePivot()
        {
            if (_followTarget != null)
            {
                Vector3 targetPos = _followTarget.position + Vector3.up * _pivotHeight;
                _pivot = Vector3.Lerp(_pivot, targetPos,
                    1f - Mathf.Exp(-_smoothing * Time.unscaledDeltaTime));
            }
            else if (_ground != null)
            {
                float groundY = _ground.SampleHeight(_pivot.x, _pivot.z);
                _pivot.y = Mathf.SmoothDamp(_pivot.y, groundY, ref _verticalVelocity, 0.2f);
            }
        }

        private void ApplyTransform()
        {
            Quaternion rot = Quaternion.Euler(_pitchDegrees, _yawDegrees, 0f);

            Vector3 shoulder = rot * new Vector3(
                _leftShoulder ? -_shoulderOffset.x : _shoulderOffset.x,
                _shoulderOffset.y,
                _shoulderOffset.z);

            Vector3 desiredPos = _pivot + shoulder - rot * Vector3.forward * _currentDistance;

            transform.position = desiredPos;
            transform.rotation = Quaternion.LookRotation(_pivot - transform.position, Vector3.up);
        }

        // ── واجهة برمجية ──

        public void SetGroundProvider(IGroundProvider provider) => _ground = provider;

        public void BindOrigin(MapOriginBridge bridge) => _originBridge = bridge;

        public void SetInputEnabled(bool enabled) => _useInput = enabled;

        /// <summary>يضع القائد في موقع محدد (يُستدعى عند التبديل للكاميرا الميدانية).</summary>
        /// <summary>
        /// يضع القائد في موقع محدد. **لا يُعيد ضبط الميل** — لو أردت ميلًا محددًا
        /// فاستدعِ <see cref="SetPitch"/> بعده (السلوك الافتراضي محفوظ في الحقل).
        /// </summary>
        public void PlaceAt(Vector3 worldPosition, float yawDegrees = 0f)
        {
            _pivot = worldPosition;
            _yawDegrees = yawDegrees;
            _currentDistance = _distance;

            if (_ground != null)
                _pivot.y = _ground.SampleHeight(_pivot.x, _pivot.z);

            ApplyTransform();
            Moved?.Invoke(_pivot);
        }

        public void SetPitch(float degrees) => _pitchDegrees = Mathf.Clamp(degrees, -30f, 80f);

        private void OnFloatingOriginShifted(Vector3 shift) => _pivot -= shift;
    }
}

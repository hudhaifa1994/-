using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MaN.Gameplay.CameraRig
{
    /// <summary>
    /// كاميرا استراتيجية (RTS) — تحكم كامل باللوحة والمفاتيح:
    ///
    ///   - WASD / أسهم: تحريك البؤرة أفقيًا.
    ///   - Q/E أو PageUp/PageDown: ارتفاع الطيران.
    ///   - عجلة الماوس: تقريب/تبعيد (يغيّر المسافة والزاوية معًا).
    ///   - RMB سحب: دوران مداري (Yaw/Pitch).
    ///   - Shift: تسريع ×3.
    ///   - R: إعادة تمركز على أصل الساحة.
    ///   - F: توسيط على الكائن المحدد (يُستدعى من نظام التحديد).
    ///   - حافة الشاشة: تمرير (اختياري، يُفعَّل في GDD §8).
    ///
    /// لماذا Input System الجديد وليس UnityEngine.Input؟
    ///   المشروع مُهيّأ على Both (activeInputHandler = 2)، لكن Input System يُمكّن
    ///   ربط لوحات المفاتيح والأسماء القابلة للتخصيص لاحقًا (المرحلة 8). هذه الكاميرا
    ///   تستخدم Input System صراحة، وتبقى تعمل بالوضع القديم لأن كلا النظامين مفعّل.
    ///
    /// التكامل مع Floating Origin:
    ///   تسجّل نفسها في MapOrigin.FloatingOriginShifted وتزحزح البؤرة بنفس المتجه،
    ///   فتبقى الكاميرا فوق نفس النقطة الأرضية بعد كل إعادة تمركز.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class RtsCameraRig : MonoBehaviour
    {
        [Header("البؤرة")]
        [SerializeField] private Vector3 _focusPoint = Vector3.zero;

        [Header("المدى")]
        [SerializeField] private float _distance = 900f;
        [SerializeField] private float _minDistance = 40f;
        [SerializeField] private float _maxDistance = 9000f;

        [Header("الزاوية")]
        [SerializeField, Range(15f, 89f)] private float _pitchDegrees = 55f;
        [SerializeField] private float _yawDegrees = 45f;
        [SerializeField] private float _minPitch = 20f;
        [SerializeField] private float _maxPitch = 85f;

        [Header("السرعة")]
        [SerializeField] private float _panSpeedMps = 350f;
        [SerializeField] private float _zoomSpeed = 0.15f;
        [SerializeField] private float _rotateSensitivity = 0.25f;
        [SerializeField] private float _boostMultiplier = 3f;
        [SerializeField] private float _smoothing = 12f;

        [Header("حدود الساحة")]
        [SerializeField, Tooltip("نصف عرض الميدان (م). 0 = بلا حدود.")]
        private float _fieldHalfWidth = 0f;
        [SerializeField, Tooltip("نصف عمق الميدان (م).")]
        private float _fieldHalfDepth = 0f;

        [Header("التكامل")]
        [SerializeField, Tooltip("MapOrigin — يُزاح البؤرة عند Floating Origin.")]
        private MapOriginBridge _originBridge;

        [SerializeField] private bool _useInput = true;

        // ── حالة داخلية ──
        private Vector3 _desiredFocus;
        private float _desiredDistance;
        private float _desiredYaw;
        private float _desiredPitch;
        private Vector2 _dragAnchor;
        private bool _dragging;

        public Vector3 FocusPoint => _focusPoint;

        /// <summary>البؤرة المطلوبة (قبل التنعيم) — تستخدمها الاختبارات وتشخيص HUD.</summary>
        public Vector3 DesiredFocus => _desiredFocus;

        /// <summary>يضبط البؤرة المطلوبة مباشرة (بلا تنعيم) — للاختبار وتحميل الخريطة.</summary>
        public void SetDesiredFocus(Vector3 focus) => _desiredFocus = focus;
        public float Distance => _distance;
        public float Yaw => _yawDegrees;
        public float Pitch => _pitchDegrees;
        public bool UseInput { get => _useInput; set => _useInput = value; }

        /// <summary>يُرفَع عند تحرّك البؤرة (للـ Minimap/HUD).</summary>
        public event Action<Vector3> FocusMoved;

        private void Awake()
        {
            _desiredFocus = _focusPoint;
            _desiredDistance = _distance;
            _desiredYaw = _yawDegrees;
            _desiredPitch = _pitchDegrees;
        }

        private void OnEnable() => _originBridge?.Subscribe(OnFloatingOriginShifted);
        private void OnDisable() => _originBridge?.Unsubscribe(OnFloatingOriginShifted);

        private void LateUpdate()
        {
            if (_useInput) HandleInput();

            float t = 1f - Mathf.Exp(-_smoothing * Time.unscaledDeltaTime);

            _focusPoint = Vector3.Lerp(_focusPoint, _desiredFocus, t);
            _distance = Mathf.Lerp(_distance, _desiredDistance, t);
            _yawDegrees = Mathf.LerpAngle(_yawDegrees, _desiredYaw, t);
            _pitchDegrees = Mathf.Lerp(_pitchDegrees, _desiredPitch, t);

            ApplyTransform();
        }

        // ── الإدخال ──

        private void HandleInput()
        {
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            if (keyboard == null) return;

            float boost = (keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed)
                ? _boostMultiplier : 1f;

            // سرعة التحريك تتناسب مع المسافة (تبعد = تحرّك أسرع)
            float speed = _panSpeedMps * boost * Mathf.Clamp(_distance / 900f, 0.25f, 4f) * Time.unscaledDeltaTime;

            Vector3 forward = Quaternion.Euler(0f, _yawDegrees, 0f) * Vector3.forward;
            Vector3 right = Quaternion.Euler(0f, _yawDegrees, 0f) * Vector3.right;

            Vector3 move = Vector3.zero;

            if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) move += forward;
            if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) move -= forward;
            if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) move += right;
            if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) move -= right;

            if (move.sqrMagnitude > 0f)
                _desiredFocus += move.normalized * speed;

            // ارتفاع الطيران — يتغيّر عبر المسافة/الميل لا عبر y
            if (keyboard.eKey.isPressed || keyboard.pageUpKey.isPressed)
                _desiredFocus += Vector3.up * (speed * 0.5f);
            if (keyboard.qKey.isPressed || keyboard.pageDownKey.isPressed)
                _desiredFocus -= Vector3.up * (speed * 0.5f);

            if (keyboard.rKey.wasPressedThisFrame)
                Recenter();

            // حدود الساحة
            if (_fieldHalfWidth > 0f && _fieldHalfDepth > 0f)
            {
                _desiredFocus.x = Mathf.Clamp(_desiredFocus.x, -_fieldHalfWidth, _fieldHalfWidth);
                _desiredFocus.z = Mathf.Clamp(_desiredFocus.z, -_fieldHalfDepth, _fieldHalfDepth);
                _desiredFocus.y = Mathf.Clamp(_desiredFocus.y, 0f, 400f);
            }

            if (mouse == null) return;

            // تقريب/تبعيد
            float scroll = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > 0.01f)
            {
                float factor = 1f - (scroll / 120f) * _zoomSpeed;
                _desiredDistance = Mathf.Clamp(_desiredDistance * factor, _minDistance, _maxDistance);

                // كلما اقتربنا نرفع الزاوية (تبدو طبيعية)
                float t = Mathf.InverseLerp(_minDistance, _maxDistance, _desiredDistance);
                _desiredPitch = Mathf.Lerp(_minPitch, _maxPitch, t);
            }

            // دوران مداري بزر الفأرة الأيمن
            if (mouse.rightButton.wasPressedThisFrame)
            {
                _dragging = true;
                _dragAnchor = mouse.position.ReadValue();
            }

            if (mouse.rightButton.wasReleasedThisFrame) _dragging = false;

            if (_dragging && mouse.rightButton.isPressed)
            {
                Vector2 current = mouse.position.ReadValue();
                Vector2 delta = current - _dragAnchor;

                _desiredYaw += delta.x * _rotateSensitivity;
                _desiredPitch = Mathf.Clamp(
                    _desiredPitch - delta.y * _rotateSensitivity,
                    _minPitch,
                    _maxPitch);

                _dragAnchor = current;
            }
        }

        // ── واجهة برمجية ──

        /// <summary>إعادة التمركز على الأصل (أو نقطة محددة).</summary>
        public void Recenter(Vector3? target = null)
        {
            _desiredFocus = target ?? Vector3.zero;
            _focusPoint = _desiredFocus;
            _desiredDistance = 900f;
            _desiredPitch = 55f;
            ApplyTransform();
            FocusMoved?.Invoke(_focusPoint);
        }

        /// <summary>يوسّط الكاميرا على كائن (يُستدعى من نظام التحديد).</summary>
        public void FocusOn(Vector3 worldPosition)
        {
            _desiredFocus = worldPosition;
            FocusMoved?.Invoke(_desiredFocus);
        }

        /// <summary>يضبط حدود الميدان (يُستدعى بعد تحميل الخريطة).</summary>
        public void SetFieldBounds(float halfWidth, float halfDepth)
        {
            _fieldHalfWidth = Mathf.Max(0f, halfWidth);
            _fieldHalfDepth = Mathf.Max(0f, halfDepth);
        }

        /// <summary>القيمة الفورية (للاختبارات بلا إطار).</summary>
        public void ApplyImmediate()
        {
            _focusPoint = _desiredFocus;
            _distance = _desiredDistance;
            _yawDegrees = _desiredYaw;
            _pitchDegrees = _desiredPitch;
            ApplyTransform();
        }

        public void SetInputEnabled(bool enabled) => _useInput = enabled;

        public void BindOrigin(MapOriginBridge bridge) => _originBridge = bridge;

        // ── تنفيذ التحويل ──

        private void ApplyTransform()
        {
            Quaternion rotation = Quaternion.Euler(_pitchDegrees, _yawDegrees, 0f);
            Vector3 back = rotation * Vector3.back * _distance;

            transform.position = _focusPoint + back;
            transform.rotation = Quaternion.LookRotation(_focusPoint - transform.position, Vector3.up);
        }

        private void OnFloatingOriginShifted(Vector3 shift) => _desiredFocus -= shift;

        /// <summary>أفق المسافة الحالي (بالمتر) — للـ Minimap.</summary>
        public float ViewRadiusMeters => _distance * Mathf.Tan(_pitchDegrees * Mathf.Deg2Rad);
    }

    /// <summary>
    /// عقد جسر مبسّط لتجنّب اعتماد RtsCameraRig على MaN.Map.Georeference.MapOrigin مباشرة
    /// (يسمح باختبار الكاميرا بلا MapOrigin، وبتبديل مصدر الأحداث لاحقًا).
    /// تربطها <see cref="CameraModeController"/> بـ MapOrigin الفعلي.
    /// </summary>
    public interface MapOriginBridge
    {
        void Subscribe(Action<Vector3> onShift);
        void Unsubscribe(Action<Vector3> onShift);
    }
}

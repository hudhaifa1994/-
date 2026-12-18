using System;
using System.Diagnostics;
using MaN.Map.Georeference;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace MaN.Gameplay.CameraRig
{
    /// <summary>
    /// يبدّل بين الكاميرا الاستراتيجية (RTS) والشخصية (Field) وأي كاميرا إضافية (Helicopter لاحقًا).
    ///
    /// معيار القبول P4-AC-3: **التبديل < 100ms**. لذلك:
    ///   - التبديل **لا يحمّل أي أصل** ولا ينشئ كائنات.
    ///   - الكاميرتان موجودتان ومهيّأتان مسبقًا؛ التبديل = تعطيل/تفعيل مكوّنات فقط.
    ///   - عند التبديل ننقل حالة «من أين ننظر» (نقطة الاهتمام) إلى الكاميرا الجديدة،
    ///     حتى لا يضيع اللاعب.
    ///
    /// الربط مع MapOrigin يتم هنا مرة واحدة: نُنشئ جسرًا (MapOriginBridge) يلفّ
    /// FloatingOriginShifted. الكاميرتان لا تعرفان MapOrigin مباشرة → قابلتان للاختبار.
    /// </summary>
    public sealed class CameraModeController : MonoBehaviour
    {
        public enum Mode
        {
            /// <summary>الكاميرا الاستراتيجية (الافتراضية في المعركة).</summary>
            Rts = 0,

            /// <summary>كاميرا شخص ثالث — «قائد على الأرض».</summary>
            Field = 1,

            /// <summary>كاميرا حرة/سينمائية (المرحلة 8).</summary>
            Cinematic = 2
        }

        [Header("الكاميرات")]
        [SerializeField] private RtsCameraRig _rtsRig;
        [SerializeField] private FieldCameraRig _fieldRig;
        [SerializeField] private Camera _cinematicCamera;

        [Header("التهيئة")]
        [SerializeField] private Mode _startMode = Mode.Rts;

        [SerializeField, Tooltip("المسافة العمودية عند التبديل (تبقي المشهد بديهيًا).")]
        private float _transitionPivotHeight = 1.8f;

        [Header("التكامل")]
        [SerializeField, Tooltip("MapOrigin — يوصل حدث Floating Origin للكاميرتين.")]
        private MapOrigin _mapOrigin;

        [Header("الحالة")]
        [SerializeField] private Mode _currentMode = Mode.Rts;

        [SerializeField, ReadOnly] private float _lastSwitchMs;
        [SerializeField, ReadOnly] private int _switchCount;

        private MapOriginBridgeAdapter _bridge;
        private bool _applied;

        public Mode CurrentMode => _currentMode;
        public float LastSwitchMilliseconds => _lastSwitchMs;
        public int SwitchCount => _switchCount;
        public RtsCameraRig RtsRig => _rtsRig;
        public FieldCameraRig FieldRig => _fieldRig;

        /// <summary>يُرفَع بعد كل تبديل ناجح (مع المدة بالمللي ثانية) — للـ HUD والتشخيص.</summary>
        public event Action<Mode, float> ModeChanged;

        private void Awake()
        {
            if (_rtsRig == null) _rtsRig = FindFirstObjectByType<RtsCameraRig>(FindObjectsInactive.Include);
            if (_fieldRig == null) _fieldRig = FindFirstObjectByType<FieldCameraRig>(FindObjectsInactive.Include);
        }

        private void Start() => ApplyMode(_startMode);

        private void OnDestroy() => _bridge?.Dispose();

        /// <summary>يُوصِل MapOrigin (يُستدعى بعد تحميل الخريطة).</summary>
        public void BindMapOrigin(MapOrigin origin)
        {
            _mapOrigin = origin;
            _bridge?.Dispose();
            _bridge = origin != null ? new MapOriginBridgeAdapter(origin) : null;

            _rtsRig?.BindOrigin(_bridge);
            _fieldRig?.BindOrigin(_bridge);
        }

        /// <summary>يبدّل الكاميرا. يُرجع مدة التنفيذ بالمللي ثانية.</summary>
        public float SwitchTo(Mode mode)
        {
            // لو الحالة نفسها ومطبَّقة فعلًا → لا عمل
            if (mode == _currentMode && _applied && IsReady(mode))
            {
                _lastSwitchMs = 0f;
                return 0f;
            }

            var sw = Stopwatch.StartNew();

            Vector3 pivot = GetCurrentPivot();

            ApplyMode(mode);

            // ننقل وجهة النظر للكاميرا الجديدة (حتى لا يقفز المشهد)
            switch (mode)
            {
                case Mode.Rts:
                    if (_rtsRig != null)
                    {
                        _rtsRig.FocusOn(new Vector3(pivot.x, 0f, pivot.z));
                        _rtsRig.ApplyImmediate();
                    }
                    break;

                case Mode.Field:
                    if (_fieldRig != null)
                    {
                        _fieldRig.PlaceAt(pivot);
                        _fieldRig.SetPitch(12f);
                    }
                    break;
            }

            sw.Stop();
            _lastSwitchMs = (float)sw.Elapsed.TotalMilliseconds;
            _switchCount++;

            Debug.Log($"[Camera] التبديل إلى {ModeAr(_currentMode)} — {_lastSwitchMs:F2}ms");

            ModeChanged?.Invoke(_currentMode, _lastSwitchMs);
            return _lastSwitchMs;
        }

        /// <summary>تبديل سريع (تبديل بين الاثنين) — زر Tab.</summary>
        public float Toggle() =>
            SwitchTo(_currentMode == Mode.Rts ? Mode.Field : Mode.Rts);

        private void ApplyMode(Mode mode)
        {
            _currentMode = mode;
            _applied = true;

            bool rts = mode == Mode.Rts;
            bool field = mode == Mode.Field;
            bool cinematic = mode == Mode.Cinematic;

            if (_rtsRig != null)
            {
                _rtsRig.gameObject.SetActive(rts);
                _rtsRig.SetInputEnabled(rts);
            }

            if (_fieldRig != null)
            {
                _fieldRig.gameObject.SetActive(field);
                _fieldRig.SetInputEnabled(field);
            }

            if (_cinematicCamera != null)
                _cinematicCamera.gameObject.SetActive(cinematic);

            // مؤشر الماوس: مقفول في الكاميرا الميدانية، ظاهر في RTS
            Cursor.lockState = field ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !field;
        }

        public static string ModeAr(Mode mode) => mode switch
        {
            Mode.Rts => "الاستراتيجية",
            Mode.Field => "الميدانية",
            Mode.Cinematic => "السينمائية",
            _ => mode.ToString()
        };

        private Vector3 GetCurrentPivot()
        {
            return _currentMode switch
            {
                Mode.Rts => _rtsRig != null ? _rtsRig.FocusPoint : Vector3.up * _transitionPivotHeight,
                Mode.Field => _fieldRig != null ? _fieldRig.Pivot : Vector3.up * _transitionPivotHeight,
                _ => Vector3.up * _transitionPivotHeight
            };
        }

        /// <summary>هل طُبِّق وضع الكاميرا فعليًا؟ (يستخدمه الاختبار ويمنع «تبديل» بلا تفعيل)</summary>
        public bool IsApplied => _applied;

        private bool IsReady(Mode mode) => mode switch
        {
            Mode.Rts => _rtsRig != null,
            Mode.Field => _fieldRig != null,
            Mode.Cinematic => _cinematicCamera != null,
            _ => false
        };

        // ── تحويل MapOrigin إلى جسر ──

        /// <summary>
        /// يُغلّف حدث <see cref="MapOrigin.FloatingOriginShifted"/> بواجهة <see cref="MapOriginBridge"/>.
        /// </summary>
        private sealed class MapOriginBridgeAdapter : MapOriginBridge, IDisposable
        {
            private readonly MapOrigin _origin;
            private Action<Vector3> _shiftHandler;

            public MapOriginBridgeAdapter(MapOrigin origin) => _origin = origin;

            public void Subscribe(Action<Vector3> onShift)
            {
                if (_origin == null || onShift == null) return;
                _shiftHandler = onShift;
                _origin.FloatingOriginShifted += onShift;
            }

            public void Unsubscribe(Action<Vector3> onShift)
            {
                if (_origin == null || onShift == null) return;
                _origin.FloatingOriginShifted -= onShift;
                if (_shiftHandler == onShift) _shiftHandler = null;
            }

            public void Dispose()
            {
                if (_origin != null && _shiftHandler != null)
                    _origin.FloatingOriginShifted -= _shiftHandler;
                _shiftHandler = null;
            }
        }
    }
}

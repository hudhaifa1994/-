using System;
using MaN.Foundation.Core;
using UnityEngine;

namespace MaN.Map.Georeference
{
    /// <summary>
    /// جسر وقت التشغيل بين <see cref="MapAnchor"/> (بيانات) و<see cref="UnityEngine.Transform"/> (مواقع).
    ///
    /// نموذج التحويل (نهائي، بلا ازدواج):
    ///
    ///     GeoPoint ──ToLocal──▶ ENU محلي (x=East, y=Up, z=North)   ← فضاء WorldRoot المحلي
    ///     GeoPoint ──ToWorld──▶ موقع عالمي (يطبّق Transform الخاص بـ WorldRoot)
    ///     local   ──LocalToGeo─▶ GeoPoint
    ///     world   ──WorldToGeo─▶ GeoPoint
    ///
    /// - التضاريس والوحدات تُوضع بفضاء **WorldRoot المحلي** (نتائج ToLocal).
    /// - أي جهة تتعامل بمواقع عالمية (مثل الكاميرا) تستخدم WorldToGeo/ToWorld.
    /// - Heading يُطبَّق مرة واحدة على WorldRoot (Initialize/ApplyAnchor)، لا على التحويلات.
    /// - Floating Origin يزحزح **WorldRoot** فقط (كل المحتوى الفرعي يتبعه)؛ الكاميرا
    ///   تُزاح بنفس المقدار عبر حدث FloatingOriginShifted (مسؤولية المستمع).
    /// </summary>
    public sealed class MapOrigin : MonoBehaviour
    {
        [SerializeField, Tooltip("أصل الخريطة (MapAnchor). لا يمكن تركه فارغًا في التشغيل.")]
        private MapAnchor _anchor;

        [SerializeField, Tooltip("جذر العالم الذي يحمل التضاريس والوحدات (يُزاح عند Floating Origin).")]
        private Transform _worldRoot;

        [Header("Floating Origin")]
        [SerializeField, Tooltip("تفعيل إعادة التمركز التلقائي عند تجاوز العتبة.")]
        private bool _useFloatingOrigin = true;

        [SerializeField, Tooltip("المسافة الأفقية (م) التي عندها يُنفَّذ إزاحة (افتراضي 2000).")]
        private float _floatingOriginThresholdMeters = 2000f;

        [Header("تشخيص")]
        [SerializeField, ReadOnly] private Vector3 _accumulatedShift;
        [SerializeField, ReadOnly] private int _shiftCount;

        private bool _initialized;

        /// <summary>يُرفع عند كل إزاحة origin، مع متجه الإزاحة الذي طُبّق على WorldRoot.</summary>
        public event Action<Vector3> FloatingOriginShifted;

        public MapAnchor Anchor => _anchor;
        public Transform WorldRoot => _worldRoot;
        public bool IsInitialized => _initialized;
        public Vector3 AccumulatedShift => _accumulatedShift;
        public int ShiftCount => _shiftCount;

        // ────────────────────────────────────────────────────────────────
        //  التهيئة
        // ────────────────────────────────────────────────────────────────

        public void Initialize(MapAnchor anchor, Transform worldRoot = null)
        {
            if (anchor == null)
                throw new InvalidOperationException("MapOrigin: MapAnchor غير معيّن.");

            if (!anchor.IsValid(out string error))
                throw new InvalidOperationException($"MapOrigin: MapAnchor غير صالح — {error}");

            _anchor = anchor;
            if (worldRoot != null) _worldRoot = worldRoot;
            if (_worldRoot == null) _worldRoot = transform;

            _accumulatedShift = Vector3.zero;
            _shiftCount = 0;

            // الطبّق heading على الجذر مرة واحدة
            if (!Mathf.Approximately(anchor.HeadingDegrees, 0f))
                _worldRoot.localRotation = Quaternion.Euler(0f, anchor.HeadingDegrees, 0f);
            else
                _worldRoot.localRotation = Quaternion.identity;

            _initialized = true;
        }

        /// <summary>يُعيد التهيئة بحيث تصبح الساحة الحالية هي المرجع (يستدعى بعد تحميل خريطة جديدة).</summary>
        public void ApplyAnchor(MapAnchor anchor)
        {
            if (anchor == null) return;

            if (_worldRoot != null)
            {
                _worldRoot.localPosition = Vector3.zero;
                _worldRoot.localRotation = Quaternion.identity;
            }

            Initialize(anchor, _worldRoot);
        }

        // ────────────────────────────────────────────────────────────────
        //  Geo → Unity
        // ────────────────────────────────────────────────────────────────

        /// <summary>
        /// Geo → موضع محلي داخل WorldRoot (x=East, y=Up, z=North). هذا ما تستخدمه الوحدات/العلامات.
        /// </summary>
        public Vector3 ToLocal(GeoPoint geo)
        {
            EnsureInitialized();
            GeoVector3 enu = GeoMath.GeodeticToEnu(
                geo.LatitudeDeg, geo.LongitudeDeg, geo.HeightMeters,
                _anchor.LatitudeDeg, _anchor.LongitudeDeg, _anchor.HeightMeters);

            return new Vector3((float)enu.x, (float)enu.y, (float)enu.z);
        }

        /// <summary>نسخة double من <see cref="ToLocal"/> للحسابات الدقيقة (بدون فقدان float).</summary>
        public GeoVector3 ToLocalDouble(GeoPoint geo)
        {
            EnsureInitialized();
            return GeoMath.GeodeticToEnu(
                geo.LatitudeDeg, geo.LongitudeDeg, geo.HeightMeters,
                _anchor.LatitudeDeg, _anchor.LongitudeDeg, _anchor.HeightMeters);
        }

        /// <summary>Geo → موضع عالمي (يطبّق WorldRoot transform). تُستخدم لوضع كائنات خارج الجذر.</summary>
        public Vector3 ToWorld(GeoPoint geo)
        {
            EnsureInitialized();
            return _worldRoot != null ? _worldRoot.TransformPoint(ToLocal(geo)) : ToLocal(geo);
        }

        // ────────────────────────────────────────────────────────────────
        //  Unity → Geo
        // ────────────────────────────────────────────────────────────────

        /// <summary>موضع محلي داخل WorldRoot → Geo.</summary>
        public GeoPoint LocalToGeo(Vector3 localPosition)
        {
            EnsureInitialized();
            return GeoMath.EnuToGeodetic(
                new GeoVector3(localPosition.x, localPosition.y, localPosition.z),
                _anchor.LatitudeDeg, _anchor.LongitudeDeg, _anchor.HeightMeters);
        }

        /// <summary>موضع عالمي → Geo (يطبّق العكس عبر WorldRoot).</summary>
        public GeoPoint WorldToGeo(Vector3 worldPosition)
        {
            EnsureInitialized();
            Vector3 local = _worldRoot != null ? _worldRoot.InverseTransformPoint(worldPosition) : worldPosition;
            return LocalToGeo(local);
        }

        // ────────────────────────────────────────────────────────────────
        //  Floating Origin
        // ────────────────────────────────────────────────────────────────

        /// <summary>
        /// إذا كانت الكاميرا (عالميًا) أبعد من العتبة أفقيًا عن أصل WorldRoot،
        /// نُزحزح WorldRoot عكسيًا ليقترب المحتوى من الصفر.
        ///
        /// ⚠️ المستمعون على FloatingOriginShifted (الكاميرا) يجب أن يُزاحوا بنفس المتجه.
        /// </summary>
        public void UpdateFloatingOrigin(Vector3 cameraWorldPosition)
        {
            if (!_useFloatingOrigin) return;
            EnsureInitialized();
            if (_worldRoot == null) return;

            Vector3 rootWorld = _worldRoot.position;
            Vector2 horizontal = new Vector2(
                cameraWorldPosition.x - rootWorld.x,
                cameraWorldPosition.z - rootWorld.z);

            if (horizontal.magnitude < _floatingOriginThresholdMeters) return;

            // مقدار الإزاحة = الفرق الأفقي (نُبقي Y)
            Vector3 shift = new Vector3(horizontal.x, 0f, horizontal.y);

            _worldRoot.position -= shift;
            _accumulatedShift += shift;
            _shiftCount++;

            FloatingOriginShifted?.Invoke(shift);
        }

        /// <summary>إعادة ضبط يدوية (عند إعادة تحميل المشهد).</summary>
        public void ResetFloatingOrigin()
        {
            if (_worldRoot != null) _worldRoot.position = Vector3.zero;
            _accumulatedShift = Vector3.zero;
            _shiftCount = 0;
        }

        private void EnsureInitialized()
        {
            if (!_initialized)
                throw new InvalidOperationException("MapOrigin: يجب استدعاء Initialize() قبل أي تحويل.");
        }
    }

    /// <summary>
    /// سمة عرض للقراءة فقط في الـ Inspector (بدون حزمة إضافية).
    /// </summary>
    public sealed class ReadOnlyAttribute : PropertyAttribute
    {
    }
}

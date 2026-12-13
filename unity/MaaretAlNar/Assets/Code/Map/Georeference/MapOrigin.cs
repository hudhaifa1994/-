using System;
using MaN.Foundation.Core;
using UnityEngine;

namespace MaN.Map.Georeference
{
    /// <summary>
    /// جسر وقت التشغيل بين <see cref="MapAnchor"/> (بيانات) و<see cref="UnityEngine.Transform"/> (مواقع).
    ///
    /// يحوّل:
    ///   Geo (lat, lon, height)  →  Unity local (x=East, y=Up, z=North)
    ///   Unity local             →  Geo
    ///
    /// يدعم:
    ///   - FloatingOrigin: إعادة تمركز لتفادي فقدان دقة float على مسافات كبيرة.
    ///   - Heading: دوران الساحة (شمال الخريطة) — ينطبق على التحويل والاتجاهات.
    ///
    /// ⚠️ كل التحويلات تُجرى في double ثم تُختزل إلى float عند الحدود مع Unity.
    /// </summary>
    public sealed class MapOrigin : MonoBehaviour
    {
        [SerializeField, Tooltip("أصل الخريطة (MapAnchor). لا يمكن تركه فارغًا في التشغيل.")]
        private MapAnchor _anchor;

        [SerializeField, Tooltip("أصل المشهد في Unity (غالبًا جذر WorldRoot). يعوّض عنه FloatingOrigin.")]
        private Transform _worldRoot;

        [Header("Floating Origin")]
        [SerializeField, Tooltip("تفعيل إعادة التمركز التلقائي عند تجاوز العتبة.")]
        private bool _useFloatingOrigin = true;

        [SerializeField, Tooltip("المسافة بالأمتار التي عندها يُعاد التمركز (افتراضي 2000م).")]
        private float _floatingOriginThresholdMeters = 2000f;

        [SerializeField, Tooltip("أقصى إزاحة تراكمية قبل إعادة التمركز (لكشف الانحراف).")]
        private float _maxAccumulatedOffsetMeters = 10000f;

        // حالة داخلية
        private Vector3 _originOffsetUnity; // الإزاحة الحالية للمركز بالنسبة للأصل الجغرافي (Unity)
        private GeoVector3 _originOffsetGeo; // الإزاحة الجغرافية المقابلة (للتوثيق والفحص)
        private bool _initialized;

        // أحداث (اختيارية للمراحل اللاحقة)
        public event Action<Vector3> FloatingOriginShifted;

        public MapAnchor Anchor => _anchor;
        public bool IsInitialized => _initialized;
        public Vector3 CurrentOriginShift => _originOffsetUnity;
        public GeoVector3 CurrentOriginShiftGeo => _originOffsetGeo;

        /// <summary>يجب استدعاؤه مرة بعد تحميل المشهد وقبل أي تحويل.</summary>
        public void Initialize(MapAnchor anchor, Transform worldRoot = null)
        {
            _anchor = anchor != null ? anchor : _anchor;
            if (_anchor == null)
                throw new InvalidOperationException("MapOrigin: MapAnchor غير معيّن.");

            if (!_anchor.IsValid(out var error))
                throw new InvalidOperationException($"MapOrigin: MapAnchor غير صالح — {error}");

            _worldRoot = worldRoot != null ? worldRoot : transform;
            _originOffsetUnity = Vector3.zero;
            _originOffsetGeo = new GeoVector3(0, 0, 0);
            _initialized = true;
        }

        /// <summary>
        /// يحوّل نقطة جغرافية إلى موقع Unity محلي (x=East, y=Up, z=North) مع مراعاة heading والإزاحة.
        /// النتيجة float — للعرض فقط؛ لأي حسابات دقيقة استخدم <see cref="ToGeoLocalDouble"/>.
        /// </summary>
        public Vector3 ToUnity(GeoPoint geo)
        {
            EnsureInitialized();
            GeoVector3 local = GeoMath.GeodeticToEnu(
                geo.LatitudeDeg, geo.LongitudeDeg, geo.HeightMeters,
                _anchor.LatitudeDeg,
                _anchor.LongitudeDeg,
                _anchor.HeightMeters);

            // طرح الإزاحة الحالية (floating origin)
            local = new GeoVector3(
                local.x - _originOffsetUnity.x,
                local.y - _originOffsetUnity.y,
                local.z - _originOffsetUnity.z);

            return RotateByHeading(local);
        }

        /// <summary>نسخة double من <see cref="ToUnity"/> للحسابات الدقيقة.</summary>
        public GeoVector3 ToGeoLocalDouble(GeoPoint geo)
        {
            EnsureInitialized();
            GeoVector3 local = GeoMath.GeodeticToEnu(
                geo.LatitudeDeg, geo.LongitudeDeg, geo.HeightMeters,
                _anchor.LatitudeDeg, _anchor.LongitudeDeg, _anchor.HeightMeters);

            local = new GeoVector3(
                local.x - _originOffsetUnity.x,
                local.y - _originOffsetUnity.y,
                local.z - _originOffsetUnity.z);

            return RotateByHeading(local);
        }

        /// <summary>يحوّل موقع Unity محلي إلى نقطة جغرافية.</summary>
        public GeoPoint FromUnity(Vector3 unityPosition)
        {
            EnsureInitialized();
            GeoVector3 unrotated = UnrotateByHeading(new GeoVector3(
                unityPosition.x + _originOffsetUnity.x,
                unityPosition.y + _originOffsetUnity.y,
                unityPosition.z + _originOffsetUnity.z));

            return GeoMath.EnuToGeodetic(unrotated,
                _anchor.LatitudeDeg, _anchor.LongitudeDeg, _anchor.HeightMeters);
        }

        /// <summary>
        /// يُطبّق إعدادات الساحة على المشهد (دوران WorldRoot حسب heading، وضبط أصل الكاميرا لاحقًا).
        /// تُستدعى بعد تحميل Terrain.
        /// </summary>
        public void ApplyToScene(MapAnchor anchor)
        {
            if (anchor == null) return;
            _anchor = anchor;
            _originOffsetUnity = Vector3.zero;
            _originOffsetGeo = new GeoVector3(0, 0, 0);
            _initialized = true;

            if (_worldRoot != null && !Mathf.Approximately(anchor.HeadingDegrees, 0f))
                _worldRoot.localRotation = Quaternion.Euler(0f, -anchor.HeadingDegrees, 0f);
        }

        /// <summary>
        /// يزحزح أصل المشهد بحيث يبقى اللاعب قريبًا من الصفر (Floating Origin).
        /// يجب استدعاؤها من حلقة الكاميرا أو نظام مخصص كل N إطار.
        /// </summary>
        public void MaybeShiftFloatingOrigin(Vector3 cameraPosition)
        {
            if (!_useFloatingOrigin) return;
            EnsureInitialized();

            Vector2 horizontal = new Vector2(cameraPosition.x, cameraPosition.z);
            if (horizontal.magnitude < _floatingOriginThresholdMeters) return;

            Vector3 shift = new Vector3(cameraPosition.x, 0f, cameraPosition.z);

            _originOffsetUnity += shift;

            // تحويل الإزاحة إلى مساحة جغرافية (لأن التحويل يستخدم offsetUnity مباشرة،
            // هذه القيمة تُستخدم للفحص والاختبار فقط).
            _originOffsetGeo = new GeoVector3(_originOffsetUnity.x, _originOffsetUnity.y, _originOffsetUnity.z);

            // إزاحة جذر العالم عكسيًا
            if (_worldRoot != null)
                _worldRoot.position -= shift;

            FloatingOriginShifted?.Invoke(_originOffsetUnity);

            // حماية من الانحراف الكبير (يستدعي إنذارًا في المرحلة 1)
            if (_originOffsetUnity.magnitude > _maxAccumulatedOffsetMeters)
            {
                Debug.LogWarning(
                    $"[MapOrigin] الإزاحة التراكمية تجاوزت {_maxAccumulatedOffsetMeters}م. " +
                    "يُفضّل إعادة تحميل المشهد أو التحقق من الإحداثيات.");
            }
        }

        private GeoVector3 RotateByHeading(GeoVector3 enu)
        {
            float h = _anchor.HeadingDegrees;
            if (Mathf.Approximately(h, 0f)) return enu;
            float rad = h * Mathf.Deg2Rad;
            float cos = Mathf.Cos(rad);
            float sin = Mathf.Sin(rad);

            // دوران حول محور Y: x' = x*cos - z*sin ; z' = x*sin + z*cos
            double x = enu.x * cos - enu.z * sin;
            double z = enu.x * sin + enu.z * cos;
            return new GeoVector3(x, enu.y, z);
        }

        private GeoVector3 UnrotateByHeading(GeoVector3 enu)
        {
            float h = _anchor.HeadingDegrees;
            if (Mathf.Approximately(h, 0f)) return enu;
            float rad = -h * Mathf.Deg2Rad;
            float cos = Mathf.Cos(rad);
            float sin = Mathf.Sin(rad);

            double x = enu.x * cos - enu.z * sin;
            double z = enu.x * sin + enu.z * cos;
            return new GeoVector3(x, enu.y, z);
        }

        private void EnsureInitialized()
        {
            if (!_initialized)
                throw new InvalidOperationException("MapOrigin: يجب استدعاء Initialize() قبل التحويلات.");
        }
    }
}

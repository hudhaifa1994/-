using System;
using MaN.Foundation.Core;
using UnityEngine;

namespace MaN.Map.Georeference
{
    /// <summary>
    /// أصل الإحداثيات الجغرافية لساحة المعركة (Map Anchor).
    ///
    /// هذا الـ ScriptableObject هو المصدر الوحيد للحقيقة لأي موقع جغرافي في اللعبة:
    ///   - نقطة الأصل الجغرافية (lat/lon/height).
    ///   - اتجاه "شمال الخريطة" بالنسبة لمحور +Z في Unity (heading).
    ///   - أبعاد الساحة (sizeKm).
    ///   - العيّنات (samples) الاختيارية التي تُستخدم لمعايرة DEM وتوليد خريطة حرارة.
    ///
    /// ⚠️ لا يوجد hardcode لأي ساحة: تغيير الساحة = تغيير asset واحد.
    /// الساحات اليمنية الجاهزة (ADR-006):
    ///   - الحديدة (افتراضي): 14.7950N, 42.9530E
    ///   - تعز:               13.5790N, 44.0200E
    ///   - مأرب/الجوف:        15.4700N, 45.3300E
    /// </summary>
    [CreateAssetMenu(
        fileName = "MapAnchor",
        menuName = "MaN/Map/Map Anchor",
        order = 100)]
    public sealed class MapAnchor : ScriptableObject
    {
        [Header("المعرّف")]
        [SerializeField, Tooltip("معرّف فريد بصيغة kebab-case (مثال: al-hudaydah).")]
        private string _id = "al-hudaydah";

        [SerializeField, Tooltip("اسم الساحة للعرض (عربي).")]
        private string _displayName = "الحديدة — الساحل الغربي";

        [Header("الإحداثيات الجغرافية")]
        [SerializeField, Tooltip("خط العرض لمركز الساحة (درجات). المدى الصالح: [-90, 90].")]
        private double _latitudeDeg = 14.7950;

        [SerializeField, Tooltip("خط الطول لمركز الساحة (درجات). المدى الصالح: [-180, 180].")]
        private double _longitudeDeg = 42.9530;

        [SerializeField, Tooltip("ارتفاع الأصل فوق الإهليلج WGS84 (متر). 0 = مستوى سطح البحر.")]
        private double _heightMeters = 0.0;

        [Header("اتجاه وأبعاد الساحة")]
        [SerializeField, Range(0f, 360f), Tooltip("اتجاه شمال الخريطة بالنسبة لمحور +Z (درجات). 0 = الشمال لأعلى.")]
        private float _headingDegrees = 0f;

        [SerializeField, Range(2f, 20f), Tooltip("عرض الساحة بالكيلومتر (شرق-غرب).")]
        private float _widthKm = 8f;

        [SerializeField, Range(2f, 20f), Tooltip("طول الساحة بالكيلومتر (شمال-جنوب).")]
        private float _heightKm = 8f;

        [Header("ارتفاعات مرجعية (اختياري)")]
        [SerializeField, Tooltip("أدنى ارتفاع معروف في الساحة (متر). 0 = يُحسب تلقائيًا من DEM.")]
        private float _knownMinElevationMeters = 0f;

        [SerializeField, Tooltip("أقصى ارتفاع معروف في الساحة (متر). 0 = يُحسب تلقائيًا من DEM.")]
        private float _knownMaxElevationMeters = 0f;

        [SerializeField, Tooltip("ملاحظات حرة على الساحة (تظهر في تقرير المرحلة).")]
        [TextArea(2, 5)]
        private string _notes = "ساحلي/حضري، ميناء، كثبان — الافتراضي للمرحلة 1 (ADR-006).";

        // ── خصائص للقراءة فقط (لا تعديل مباشر من خارج الـ asset) ──
        public string Id => _id;
        public string DisplayName => _displayName;
        public double LatitudeDeg => _latitudeDeg;
        public double LongitudeDeg => _longitudeDeg;
        public double HeightMeters => _heightMeters;
        public float HeadingDegrees => _headingDegrees;
        public float WidthKm => _widthKm;
        public float HeightKm => _heightKm;
        public float KnownMinElevationMeters => _knownMinElevationMeters;
        public float KnownMaxElevationMeters => _knownMaxElevationMeters;
        public string Notes => _notes;

        /// <summary>عرض/ارتفاع الساحة بالمتر.</summary>
        public float WidthMeters => _widthKm * 1000f;
        public float HeightMeters_ => _heightKm * 1000f;

        /// <summary>هل قيم الـ asset صالحة؟ (تُستخدم في الـ validators).</summary>
        public bool IsValid(out string error)
        {
            if (string.IsNullOrWhiteSpace(_id))
            {
                error = "MapAnchor.id فارغ.";
                return false;
            }

            if (!GeoMath.IsValidLatLon(_latitudeDeg, _longitudeDeg))
            {
                error = $"إحداثيات غير صالحة: {_latitudeDeg}, {_longitudeDeg}";
                return false;
            }

            if (_widthKm < GeoConstants.MinBattlefieldSizeKm || _widthKm > GeoConstants.MaxBattlefieldSizeKm ||
                _heightKm < GeoConstants.MinBattlefieldSizeKm || _heightKm > GeoConstants.MaxBattlefieldSizeKm)
            {
                error = $"أبعاد الساحة خارج [{GeoConstants.MinBattlefieldSizeKm}, {GeoConstants.MaxBattlefieldSizeKm}] كم.";
                return false;
            }

            if (_headingDegrees < 0f || _headingDegrees >= 360f)
            {
                error = $"headingDegrees خارج [0, 360): {_headingDegrees}";
                return false;
            }

            error = null;
            return true;
        }

        /// <summary>يُعيد GeoPoint لمركز الساحة.</summary>
        public GeoPoint CenterPoint => new GeoPoint(_latitudeDeg, _longitudeDeg, _heightMeters);

        /// <summary>
        /// إحداثيات الزوايا الأربع (SW, SE, NE, NW) بالترتيب — تُستخدم لتحميل DEM
        /// وللتحقق من الحدود البحرية.
        /// </summary>
        public GeoPoint[] GetCornerPoints()
        {
            // نصف الأبعاد بالمتر
            float halfW = WidthMeters * 0.5f;
            float halfH = HeightMeters_ * 0.5f;
            float headingRad = _headingDegrees * Mathf.Deg2Rad;

            // الزوايا في مساحة ENU المحلية ثم تحويلها إلى جغرافيا
            // (نستخدم نصف قطر خط العرض/الطول لتحويل الأمتار إلى درجات).
            double meridianRadius = GeoMath.MeridionalRadiusMeters(_latitudeDeg);
            double primeVerticalRadius = GeoMath.PrimeVerticalRadiusMeters(_latitudeDeg);
            double latPerMeter = 1.0 / meridianRadius * GeoConstants.RadiansToDegrees;
            double lonPerMeter = 1.0 / (primeVerticalRadius * Math.Cos(_latitudeDeg * GeoConstants.DegreesToRadians))
                                  * GeoConstants.RadiansToDegrees;

            // دوران المساحة المحلية (heading): x=East, z=North
            double cosH = Math.Cos(headingRad);
            double sinH = Math.Sin(headingRad);

            GeoPoint Corner(float localEast, float localNorth)
            {
                float eastRot = (float)(localEast * cosH + localNorth * sinH);
                float northRot = (float)(-localEast * sinH + localNorth * cosH);
                return new GeoPoint(
                    _latitudeDeg + northRot * latPerMeter,
                    _longitudeDeg + eastRot * lonPerMeter,
                    _heightMeters);
            }

            return new[]
            {
                Corner(-halfW, -halfH), // SW
                Corner( halfW, -halfH), // SE
                Corner( halfW,  halfH), // NE
                Corner(-halfW,  halfH), // NW
            };
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            // تطبيع سريع في المحرر
            _headingDegrees = GeoMath.NormalizeAzimuthDegrees(_headingDegrees);
            _widthKm = Mathf.Clamp(_widthKm, GeoConstants.MinBattlefieldSizeKm, GeoConstants.MaxBattlefieldSizeKm);
            _heightKm = Mathf.Clamp(_heightKm, GeoConstants.MinBattlefieldSizeKm, GeoConstants.MaxBattlefieldSizeKm);
        }
#endif
    }
}

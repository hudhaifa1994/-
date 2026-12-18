namespace MaN.Foundation.Core
{
    /// <summary>
    /// ثوابت جيوديسية (WGS84). قيم مرجعية معتمدة عالميًا (IUGG/OSGeo).
    /// لا يعدّلها أي كود وقت التشغيل — للنقل الدقيق راجع <see cref="GeoMath"/>.
    /// </summary>
    public static class GeoConstants
    {
        /// <summary>نصف المحور الأكبر (المسافة من المركز إلى خط الاستواء) بالمتر.</summary>
        public const double Wgs84SemiMajorAxis = 6378137.0;

        /// <summary>التفلطح (Flattening) f = 1/298.257223563.</summary>
        public const double Wgs84Flattening = 1.0 / 298.257223563;

        /// <summary>نصف المحور الأصغر b = a(1 - f) بالمتر.</summary>
        public const double Wgs84SemiMinorAxis = 6356752.314245;

        /// <summary>اللامركزية الأولى squared e² = f(2 - f).</summary>
        public const double Wgs84EccentricitySquared = 0.0066943799901413165;

        /// <summary>ثابت الجذب الأرضي للجسم (GM) — م/ث²·م².</summary>
        public const double EarthGravityConstant = 3.986004418e14;

        /// <summary>معدل دوران الأرض rad/s (غير مستخدم في الإسقاط المحلي لكنه مرجعي).</summary>
        public const double EarthRotationRate = 7.292115e-5;

        /// <summary>1 درجة = π/180 راديان.</summary>
        public const double DegreesToRadians = System.Math.PI / 180.0;

        /// <summary>1 راديان = 180/π درجة.</summary>
        public const double RadiansToDegrees = 180.0 / System.Math.PI;

        /// <summary>أقصى ارتفاع نطاق لقبول إحداثيات اللعب (متر).</summary>
        public const double MaxSupportedAltitudeMeters = 9000.0;

        /// <summary>أقصى حجم ساحة معركة مدعوم (كم لكل ضلع).</summary>
        public const float MaxBattlefieldSizeKm = 20.0f;

        /// <summary>أدنى حجم ساحة معركة مدعوم (كم لكل ضلع).</summary>
        public const float MinBattlefieldSizeKm = 2.0f;
    }
}

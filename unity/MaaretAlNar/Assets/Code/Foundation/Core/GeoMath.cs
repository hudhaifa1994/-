using System;

namespace MaN.Foundation.Core
{
    /// <summary>
    /// تحويلات جغرافية دقيقة (WGS84 → ECEF → ENU) — تعتمد double فقط.
    ///
    /// اصطلاح المحاور في المحرك (Unity):
    ///   x = East  (شرق)
    ///   y = Up    (ارتفاع، متر)
    ///   z = North (شمال)
    ///
    /// المرجع: Convert World Geodetic System 1984 (WGS84) to East-North-Up
    /// (https://en.wikipedia.org/wiki/Local_tangent_plane_coordinates)
    ///
    /// كل الدوال static وبدون حالة (stateless) لتكون قابلة للاختبار والتوازي.
    /// </summary>
    public static class GeoMath
    {
        // ────────────────────────────────────────────────────────────────
        //  1) WGS84 Geodetic → ECEF
        // ────────────────────────────────────────────────────────────────

        /// <summary>
        /// تحويل (lat, lon, height) إلى إحداثيات ECEF (Earth-Centered Earth-Fixed).
        /// </summary>
        /// <param name="latitudeDeg">خط العرض بالدرجات [-90, 90].</param>
        /// <param name="longitudeDeg">خط الطول بالدرجات [-180, 180].</param>
        /// <param name="heightMeters">الارتفاع فوق الإهليلج WGS84 (متر).</param>
        /// <returns>متجه ECEF (متر) بترتيب (X, Y, Z).</returns>
        public static GeoVector3 GeodeticToEcef(double latitudeDeg, double longitudeDeg, double heightMeters)
        {
            Guard.InRange(latitudeDeg, -90.0, 90.0, nameof(latitudeDeg));
            Guard.InRange(longitudeDeg, -180.0, 180.0, nameof(longitudeDeg));
            Guard.Finite(heightMeters, nameof(heightMeters));

            double lat = latitudeDeg * GeoConstants.DegreesToRadians;
            double lon = longitudeDeg * GeoConstants.DegreesToRadians;

            double sinLat = Math.Sin(lat);
            double cosLat = Math.Cos(lat);
            double sinLon = Math.Sin(lon);
            double cosLon = Math.Cos(lon);

            double e2 = GeoConstants.Wgs84EccentricitySquared;
            double n = GeoConstants.Wgs84SemiMajorAxis / Math.Sqrt(1.0 - e2 * sinLat * sinLat);

            double x = (n + heightMeters) * cosLat * cosLon;
            double y = (n + heightMeters) * cosLat * sinLon;
            double z = (n * (1.0 - e2) + heightMeters) * sinLat;

            return new GeoVector3(x, y, z);
        }

        /// <summary>
        /// التحويل العكسي: ECEF → (lat, lon, height) باستخدام خوارزمية Bowring
        /// (دقة مليمترية عند ارتفاع اللعب).
        /// </summary>
        public static GeoPoint EcefToGeodetic(GeoVector3 ecef)
        {
            double x = ecef.x, y = ecef.y, z = ecef.z;
            double a = GeoConstants.Wgs84SemiMajorAxis;
            double b = GeoConstants.Wgs84SemiMinorAxis;
            double e2 = GeoConstants.Wgs84EccentricitySquared;
            double ep2 = (a * a - b * b) / (b * b);

            double p = Math.Sqrt(x * x + y * y);
            double lon = Math.Atan2(y, x);

            // حالة القطبين
            if (p < 1e-9)
            {
                double latPole = z >= 0 ? 90.0 : -90.0;
                return new GeoPoint(latPole, lon * GeoConstants.RadiansToDegrees, Math.Abs(z) - b);
            }

            double theta = Math.Atan2(z * a, p * b);
            double sinTheta = Math.Sin(theta);
            double cosTheta = Math.Cos(theta);

            double lat = Math.Atan2(
                z + ep2 * b * sinTheta * sinTheta * sinTheta,
                p - e2 * a * cosTheta * cosTheta * cosTheta);

            double sinLat = Math.Sin(lat);
            double n = a / Math.Sqrt(1.0 - e2 * sinLat * sinLat);
            double h = p / Math.Cos(lat) - n;

            return new GeoPoint(
                lat * GeoConstants.RadiansToDegrees,
                lon * GeoConstants.RadiansToDegrees,
                h);
        }

        // ────────────────────────────────────────────────────────────────
        //  2) Geodetic ↔ ENU محلي حول أصل
        // ────────────────────────────────────────────────────────────────

        /// <summary>
        /// يبني مصفوفة الدوران من ECEF إلى ENU عند نقطة أصل معيّنة.
        /// الصفوف: East, North, Up (في الإحداثيات ECEF).
        /// </summary>
        public static GeoMatrix3x3 EcefToEnuRotation(double originLatDeg, double originLonDeg)
        {
            double lat = originLatDeg * GeoConstants.DegreesToRadians;
            double lon = originLonDeg * GeoConstants.DegreesToRadians;

            double sinLat = Math.Sin(lat), cosLat = Math.Cos(lat);
            double sinLon = Math.Sin(lon), cosLon = Math.Cos(lon);

            // East = (-sinLon, cosLon, 0)
            // North = (-sinLat*cosLon, -sinLat*sinLon, cosLat)
            // Up    = (cosLat*cosLon,  cosLat*sinLon,  sinLat)
            return new GeoMatrix3x3(
                -sinLon, cosLon, 0.0,
                -sinLat * cosLon, -sinLat * sinLon, cosLat,
                cosLat * cosLon, cosLat * sinLon, sinLat);
        }

        /// <summary>
        /// يحوّل نقطة جغرافية إلى إحداثيات محلية ENU (x=East, y=Up, z=North)
        /// حيث الأصل عند (originLat, originLon, originHeight).
        /// </summary>
        public static GeoVector3 GeodeticToEnu(
            double latitudeDeg, double longitudeDeg, double heightMeters,
            double originLatDeg, double originLonDeg, double originHeightMeters)
        {
            GeoVector3 targetEcef = GeodeticToEcef(latitudeDeg, longitudeDeg, heightMeters);
            GeoVector3 originEcef = GeodeticToEcef(originLatDeg, originLonDeg, originHeightMeters);
            GeoVector3 deltaEcef = new GeoVector3(
                targetEcef.x - originEcef.x,
                targetEcef.y - originEcef.y,
                targetEcef.z - originEcef.z);

            GeoMatrix3x3 rot = EcefToEnuRotation(originLatDeg, originLonDeg);
            // ENU = R * ΔECEF  (R صفوفها East/North/Up)
            double east = rot.m00 * deltaEcef.x + rot.m01 * deltaEcef.y + rot.m02 * deltaEcef.z;
            double north = rot.m10 * deltaEcef.x + rot.m11 * deltaEcef.y + rot.m12 * deltaEcef.z;
            double up = rot.m20 * deltaEcef.x + rot.m21 * deltaEcef.y + rot.m22 * deltaEcef.z;

            return new GeoVector3(east, up, north);
        }

        /// <summary>
        /// يحوّل إحداثي ENU محلي إلى نقطة جغرافية (Geodetic).
        /// </summary>
        public static GeoPoint EnuToGeodetic(
            GeoVector3 enu,
            double originLatDeg, double originLonDeg, double originHeightMeters)
        {
            GeoVector3 originEcef = GeodeticToEcef(originLatDeg, originLonDeg, originHeightMeters);
            GeoMatrix3x3 rot = EcefToEnuRotation(originLatDeg, originLonDeg);

            // ΔECEF = Rᵀ * ENU  (R متعامدة)
            double dx = rot.m00 * enu.x + rot.m10 * enu.y + rot.m20 * enu.z;
            double dy = rot.m01 * enu.x + rot.m11 * enu.y + rot.m21 * enu.z;
            double dz = rot.m02 * enu.x + rot.m12 * enu.y + rot.m22 * enu.z;

            GeoVector3 ecef = new GeoVector3(originEcef.x + dx, originEcef.y + dy, originEcef.z + dz);
            return EcefToGeodetic(ecef);
        }

        // ────────────────────────────────────────────────────────────────
        //  3) مسافات وإحداثيات مساعدة
        // ────────────────────────────────────────────────────────────────

        /// <summary>
        /// المسافة الأفقية (Haversine) بالمتر بين نقطتين جغرافيتين.
        /// </summary>
        public static double HorizontalDistanceMeters(
            double lat1Deg, double lon1Deg, double lat2Deg, double lon2Deg)
        {
            double lat1 = lat1Deg * GeoConstants.DegreesToRadians;
            double lat2 = lat2Deg * GeoConstants.DegreesToRadians;
            double dLat = lat2 - lat1;
            double dLon = (lon2Deg - lon1Deg) * GeoConstants.DegreesToRadians;

            double sinDLat = Math.Sin(dLat * 0.5);
            double sinDLon = Math.Sin(dLon * 0.5);
            double a = sinDLat * sinDLat + Math.Cos(lat1) * Math.Cos(lat2) * sinDLon * sinDLon;
            return 2.0 * GeoConstants.Wgs84SemiMajorAxis * Math.Asin(Math.Min(1.0, Math.Sqrt(a)));
        }

        /// <summary>
        /// نصف قطر انحناء خط العرض (meridional radius) عند خط عرض معين — مفيد لتقدير أحجام البكسلات.
        /// </summary>
        public static double MeridionalRadiusMeters(double latitudeDeg)
        {
            double lat = latitudeDeg * GeoConstants.DegreesToRadians;
            double e2 = GeoConstants.Wgs84EccentricitySquared;
            double sinLat = Math.Sin(lat);
            double w = 1.0 - e2 * sinLat * sinLat;
            return GeoConstants.Wgs84SemiMajorAxis * (1.0 - e2) / Math.Pow(w, 1.5);
        }

        /// <summary>
        /// نصف قطر انحناء خط الطول (prime vertical radius).
        /// </summary>
        public static double PrimeVerticalRadiusMeters(double latitudeDeg)
        {
            double lat = latitudeDeg * GeoConstants.DegreesToRadians;
            double e2 = GeoConstants.Wgs84EccentricitySquared;
            double sinLat = Math.Sin(lat);
            return GeoConstants.Wgs84SemiMajorAxis / Math.Sqrt(1.0 - e2 * sinLat * sinLat);
        }

        /// <summary>
        /// التحقق من صحة إحداثي جغرافي (المدى + finiteness).
        /// </summary>
        public static bool IsValidLatLon(double latitudeDeg, double longitudeDeg)
        {
            return !double.IsNaN(latitudeDeg) && !double.IsNaN(longitudeDeg) &&
                   latitudeDeg >= -90.0 && latitudeDeg <= 90.0 &&
                   longitudeDeg >= -180.0 && longitudeDeg <= 180.0;
        }

        /// <summary>
        /// تطبيع خط الطول إلى [-180, 180).
        /// </summary>
        public static double NormalizeLongitude(double longitudeDeg)
        {
            double result = longitudeDeg % 360.0;
            if (result >= 180.0) result -= 360.0;
            if (result < -180.0) result += 360.0;
            return result;
        }

        /// <summary>
        /// تطبيع الزاوية (درجات) إلى [0, 360).
        /// </summary>
        public static float NormalizeAzimuthDegrees(float degrees)
        {
            float r = degrees % 360f;
            if (r < 0f) r += 360f;
            return r;
        }
    }

    /// <summary>
    /// نقطة جغرافية (WGS84) بقيم double. Struct لتفادي التخصيص.
    /// </summary>
    [Serializable]
    public readonly struct GeoPoint
    {
        public readonly double LatitudeDeg;
        public readonly double LongitudeDeg;
        public readonly double HeightMeters;

        public GeoPoint(double latitudeDeg, double longitudeDeg, double heightMeters = 0.0)
        {
            LatitudeDeg = latitudeDeg;
            LongitudeDeg = longitudeDeg;
            HeightMeters = heightMeters;
        }

        public bool IsValid() => GeoMath.IsValidLatLon(LatitudeDeg, LongitudeDeg);

        public override string ToString() =>
            $"{LatitudeDeg:F6}, {LongitudeDeg:F6}, {HeightMeters:F1}m";
    }

    /// <summary>
    /// متجه ثلاثي double (بديل System.Numerics.Vector3 للتحويلات الجغرافية).
    /// </summary>
    [Serializable]
    public readonly struct GeoVector3
    {
        public readonly double x;
        public readonly double y;
        public readonly double z;

        public GeoVector3(double x, double y, double z)
        {
            this.x = x;
            this.y = y;
            this.z = z;
        }

        public double Magnitude => Math.Sqrt(x * x + y * y + z * z);

        public static GeoVector3 operator +(GeoVector3 a, GeoVector3 b) => new GeoVector3(a.x + b.x, a.y + b.y, a.z + b.z);
        public static GeoVector3 operator -(GeoVector3 a, GeoVector3 b) => new GeoVector3(a.x - b.x, a.y - b.y, a.z - b.z);
        public static GeoVector3 operator *(GeoVector3 a, double s) => new GeoVector3(a.x * s, a.y * s, a.z * s);

        public override string ToString() => $"({x:F3}, {y:F3}, {z:F3})";
    }

    /// <summary>
    /// مصفوفة 3×3 للتحويلات الجيوديسية (تبقى double).
    /// </summary>
    [Serializable]
    public readonly struct GeoMatrix3x3
    {
        public readonly double m00, m01, m02;
        public readonly double m10, m11, m12;
        public readonly double m20, m21, m22;

        public GeoMatrix3x3(
            double m00, double m01, double m02,
            double m10, double m11, double m12,
            double m20, double m21, double m22)
        {
            this.m00 = m00; this.m01 = m01; this.m02 = m02;
            this.m10 = m10; this.m11 = m11; this.m12 = m12;
            this.m20 = m20; this.m21 = m21; this.m22 = m22;
        }

        /// <summary>متجه انتقال (transpose) — نستخدمه للتحويل العكسي ENU→ECEF.</summary>
        public GeoMatrix3x3 Transposed() => new GeoMatrix3x3(
            m00, m10, m20,
            m01, m11, m21,
            m02, m12, m22);
    }
}

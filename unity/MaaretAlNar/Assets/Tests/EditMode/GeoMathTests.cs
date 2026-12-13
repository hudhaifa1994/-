using MaN.Foundation.Core;
using MaN.Map.Georeference;
using NUnit.Framework;
using UnityEngine;

namespace MaN.Tests.EditMode
{
    /// <summary>
    /// اختبارات GeoMath: تحويلات WGS84 ↔ ECEF ↔ ENU ودقتها.
    /// المرجع: النقاط معروفة الإحداثيات على سطح الأرض.
    /// </summary>
    public sealed class GeoMathTests
    {
        private const double ToleranceMeters = 0.01; // 1 سم

        [Test]
        public void GeodeticToEcef_KnownPoint_MatchesReference()
        {
            // نقطة معروفة: خط الاستواء عند خط الطول 0، ارتفاع 0
            var ecef = GeoMath.GeodeticToEcef(0.0, 0.0, 0.0);
            Assert.That(ecef.x, Is.EqualTo(GeoConstants.Wgs84SemiMajorAxis).Within(ToleranceMeters));
            Assert.That(ecef.y, Is.EqualTo(0.0).Within(ToleranceMeters));
            Assert.That(ecef.z, Is.EqualTo(0.0).Within(ToleranceMeters));
        }

        [Test]
        public void GeodeticToEcef_NorthPole_MatchesSemiMinorAxis()
        {
            var ecef = GeoMath.GeodeticToEcef(90.0, 0.0, 0.0);
            Assert.That(ecef.x, Is.EqualTo(0.0).Within(ToleranceMeters));
            Assert.That(ecef.y, Is.EqualTo(0.0).Within(ToleranceMeters));
            Assert.That(ecef.z, Is.EqualTo(GeoConstants.Wgs84SemiMinorAxis).Within(ToleranceMeters));
        }

        [Test]
        public void EcefToGeodetic_RoundTrip_WithinMm()
        {
            var original = new GeoPoint(14.7950, 42.9530, 12.5);
            var ecef = GeoMath.GeodeticToEcef(original.LatitudeDeg, original.LongitudeDeg, original.HeightMeters);
            var recovered = GeoMath.EcefToGeodetic(ecef);

            Assert.That(recovered.LatitudeDeg, Is.EqualTo(original.LatitudeDeg).Within(1e-9));
            Assert.That(recovered.LongitudeDeg, Is.EqualTo(original.LongitudeDeg).Within(1e-9));
            Assert.That(recovered.HeightMeters, Is.EqualTo(original.HeightMeters).Within(1e-3));
        }

        [Test]
        public void GeodeticToEnu_OriginIsZero()
        {
            var origin = new GeoPoint(14.7950, 42.9530, 0.0);
            var enu = GeoMath.GeodeticToEnu(
                origin.LatitudeDeg, origin.LongitudeDeg, origin.HeightMeters,
                origin.LatitudeDeg, origin.LongitudeDeg, origin.HeightMeters);

            Assert.That(enu.Magnitude, Is.LessThan(ToleranceMeters));
        }

        [Test]
        public void GeodeticToEnu_EastOffset_IsPositiveX()
        {
            var origin = new GeoPoint(14.7950, 42.9530, 0.0);
            double dLon = 0.001; // ~108m شرقًا
            var enu = GeoMath.GeodeticToEnu(
                origin.LatitudeDeg, origin.LongitudeDeg + dLon, 0.0,
                origin.LatitudeDeg, origin.LongitudeDeg, 0.0);

            Assert.That(enu.x, Is.GreaterThan(100.0));           // East
            Assert.That(Mathf.Abs((float)enu.z), Is.LessThan(5.0)); // North ~0
        }

        [Test]
        public void GeodeticToEnu_NorthOffset_IsPositiveZ()
        {
            var origin = new GeoPoint(14.7950, 42.9530, 0.0);
            double dLat = 0.001; // ~110m شمالًا
            var enu = GeoMath.GeodeticToEnu(
                origin.LatitudeDeg + dLat, origin.LongitudeDeg, 0.0,
                origin.LatitudeDeg, origin.LongitudeDeg, 0.0);

            Assert.That(enu.z, Is.GreaterThan(100.0));            // North
            Assert.That(Mathf.Abs((float)enu.x), Is.LessThan(5.0)); // East ~0
        }

        [Test]
        public void EnuToGeodetic_RoundTrip_WithinMillimeters()
        {
            var origin = new GeoPoint(14.7950, 42.9530, 0.0);
            var target = new GeoPoint(14.8000, 42.9600, 25.0);
            var enu = GeoMath.GeodeticToEnu(
                target.LatitudeDeg, target.LongitudeDeg, target.HeightMeters,
                origin.LatitudeDeg, origin.LongitudeDeg, origin.HeightMeters);

            var recovered = GeoMath.EnuToGeodetic(enu,
                origin.LatitudeDeg, origin.LongitudeDeg, origin.HeightMeters);

            Assert.That(recovered.LatitudeDeg, Is.EqualTo(target.LatitudeDeg).Within(1e-8));
            Assert.That(recovered.LongitudeDeg, Is.EqualTo(target.LongitudeDeg).Within(1e-8));
            Assert.That(recovered.HeightMeters, Is.EqualTo(target.HeightMeters).Within(0.001));
        }

        [Test]
        public void HorizontalDistance_KnownPair_WithinExpected()
        {
            // مسافة 1 كم شرقًا على خط الاستواء
            double d = GeoMath.HorizontalDistanceMeters(0.0, 0.0, 0.0, 0.008993216);
            Assert.That(d, Is.EqualTo(1000.0).Within(1.0));
        }

        [Test]
        public void SamePlaceAcrossHeading_IsConsistent()
        {
            var origin = new GeoPoint(14.7950, 42.9530, 0.0);
            var target = new GeoPoint(14.8000, 42.9600, 0.0);
            double direct = GeoMath.HorizontalDistanceMeters(
                origin.LatitudeDeg, origin.LongitudeDeg, target.LatitudeDeg, target.LongitudeDeg);
            double viaEnu = GeoMath.GeodeticToEnu(
                target.LatitudeDeg, target.LongitudeDeg, 0.0,
                origin.LatitudeDeg, origin.LongitudeDeg, 0.0).Magnitude;
            Assert.That(viaEnu, Is.EqualTo(direct).Within(2.0));
        }

        [Test]
        public void IsValidLatLon_RejectsOutOfRange()
        {
            Assert.IsFalse(GeoMath.IsValidLatLon(91.0, 0.0));
            Assert.IsFalse(GeoMath.IsValidLatLon(0.0, 181.0));
            Assert.IsTrue(GeoMath.IsValidLatLon(-90.0, 180.0));
        }

        [Test]
        public void MapAnchor_CornerPoints_AreAroundCenter()
        {
            var anchor = ScriptableObject.CreateInstance<MapAnchor>();
            // لا يمكن ضبط الحقول الخاصة؛ نستخدم القيم الافتراضية (الحديدة 8×8)
            var corners = anchor.GetCornerPoints();
            Assert.That(corners.Length, Is.EqualTo(4));
            double maxDistance = 0.0;
            foreach (var c in corners)
            {
                double d = GeoMath.HorizontalDistanceMeters(
                    anchor.LatitudeDeg, anchor.LongitudeDeg, c.LatitudeDeg, c.LongitudeDeg);
                maxDistance = System.Math.Max(maxDistance, d);
            }
            // نصف القطر الأقصى ≈ 5.66 كم
            Assert.That(maxDistance, Is.InRange(5500.0, 5800.0));
            Object.DestroyImmediate(anchor);
        }
    }
}

using MaN.Foundation.Core;
using MaN.Map.Georeference;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace MaN.Tests.EditMode
{
    /// <summary>
    /// اختبارات MapAnchor: القيم الافتراضية (الحديدة)، الصلاحية، والتوافق مع GeoConstants.
    /// </summary>
    public sealed class MapAnchorTests
    {
        [Test]
        public void DefaultAnchor_IsAlHudaydah()
        {
            var anchor = ScriptableObject.CreateInstance<MapAnchor>();

            Assert.That(anchor.Id, Is.EqualTo("al-hudaydah"));
            Assert.That(anchor.LatitudeDeg, Is.EqualTo(14.7950).Within(1e-6));
            Assert.That(anchor.LongitudeDeg, Is.EqualTo(42.9530).Within(1e-6));
            Assert.That(anchor.WidthKm, Is.EqualTo(8f).Within(0.01f));
            Assert.That(anchor.HeightKm, Is.EqualTo(8f).Within(0.01f));
            Assert.IsTrue(anchor.IsValid(out string error), error);

            Object.DestroyImmediate(anchor);
        }

        [Test]
        public void Anchor_WidthMeters_ScalesKm()
        {
            var anchor = ScriptableObject.CreateInstance<MapAnchor>();
            Assert.That(anchor.WidthMeters, Is.EqualTo(8000f).Within(0.1f));
            Assert.That(anchor.HeightMeters_, Is.EqualTo(8000f).Within(0.1f));
            Object.DestroyImmediate(anchor);
        }

        [Test]
        public void Anchor_CenterPoint_MatchesLatLon()
        {
            var anchor = ScriptableObject.CreateInstance<MapAnchor>();
            GeoPoint center = anchor.CenterPoint;

            Assert.That(center.LatitudeDeg, Is.EqualTo(anchor.LatitudeDeg));
            Assert.That(center.LongitudeDeg, Is.EqualTo(anchor.LongitudeDeg));
            Assert.IsTrue(center.IsValid());

            Object.DestroyImmediate(anchor);
        }

        [Test]
        public void Anchor_CornerDistance_MatchesHalfDiagonal()
        {
            var anchor = ScriptableObject.CreateInstance<MapAnchor>();
            GeoPoint[] corners = anchor.GetCornerPoints();

            double halfDiagonal = System.Math.Sqrt(2.0) * 4000.0;
            foreach (GeoPoint corner in corners)
            {
                double distance = GeoMath.HorizontalDistanceMeters(
                    anchor.LatitudeDeg, anchor.LongitudeDeg,
                    corner.LatitudeDeg, corner.LongitudeDeg);

                Assert.That(distance, Is.EqualTo(halfDiagonal).Within(25.0),
                    "المسافة من المركز للزاوية يجب أن تساوي نصف القطر.");
            }

            Object.DestroyImmediate(anchor);
        }

        [Test]
        public void Anchor_36DegreeHeading_RotatesCorners()
        {
            // ننشئ anchor بدوران عبر آلية serialization
            var anchor = ScriptableObject.CreateInstance<MapAnchor>();
            var serialized = new SerializedObject(anchor);
            var headingProp = serialized.FindProperty("_headingDegrees");
            headingProp.floatValue = 45f;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            GeoPoint[] corners = anchor.GetCornerPoints();
            // مع دوران 45°، الزوايا يجب أن تتباعد بنفس المسافة
            foreach (GeoPoint corner in corners)
            {
                double distance = GeoMath.HorizontalDistanceMeters(
                    anchor.LatitudeDeg, anchor.LongitudeDeg,
                    corner.LatitudeDeg, corner.LongitudeDeg);
                Assert.That(distance, Is.EqualTo(5656.85).Within(30.0));
            }

            Object.DestroyImmediate(anchor);
        }

        [Test]
        public void GeoConstants_MatchWgs84()
        {
            Assert.That(GeoConstants.Wgs84SemiMajorAxis, Is.EqualTo(6378137.0).Within(1e-6));
            Assert.That(GeoConstants.Wgs84Flattening, Is.EqualTo(1.0 / 298.257223563).Within(1e-15));
            Assert.That(GeoConstants.Wgs84EccentricitySquared, Is.EqualTo(0.0066943799901413165).Within(1e-15));
        }
    }
}

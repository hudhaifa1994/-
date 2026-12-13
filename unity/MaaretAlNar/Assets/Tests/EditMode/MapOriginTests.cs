using MaN.Map.Georeference;
using NUnit.Framework;
using UnityEngine;

namespace MaN.Tests.EditMode
{
    /// <summary>
    /// اختبارات MapOrigin: التحويلات المحلية، الـ heading، والـ floating origin.
    /// </summary>
    public sealed class MapOriginTests
    {
        private GameObject _originGo;
        private MapAnchor _anchor;
        private MapOrigin _origin;

        [SetUp]
        public void SetUp()
        {
            _originGo = new GameObject("TestGeoreference");
            _origin = _originGo.AddComponent<MapOrigin>();
            _anchor = ScriptableObject.CreateInstance<MapAnchor>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_originGo);
            Object.DestroyImmediate(_anchor);
        }

        [Test]
        public void Initialize_WithValidAnchor_Succeeds()
        {
            _origin.Initialize(_anchor);
            Assert.IsTrue(_origin.IsInitialized);
        }

        [Test]
        public void Initialize_WithoutAnchor_Throws()
        {
            Assert.Throws<System.InvalidOperationException>(() => _origin.Initialize(null));
        }

        [Test]
        public void ToUnity_OriginPoint_IsNearZero()
        {
            _origin.Initialize(_anchor);
            Vector3 local = _origin.ToUnity(_anchor.CenterPoint);
            Assert.That(local.magnitude, Is.LessThan(0.01f));
        }

        [Test]
        public void ToUnity_EastPoint_HasPositiveX()
        {
            _origin.Initialize(_anchor);
            var east = new MaN.Foundation.Core.GeoPoint(_anchor.LatitudeDeg, _anchor.LongitudeDeg + 0.01);
            Vector3 local = _origin.ToUnity(east);
            Assert.That(local.x, Is.GreaterThan(500f));
            Assert.That(Mathf.Abs(local.z), Is.LessThan(50f));
        }

        [Test]
        public void FromUnity_RoundTripsGeoPoint()
        {
            _origin.Initialize(_anchor);
            var target = new MaN.Foundation.Core.GeoPoint(14.8000, 42.9600, 15.0);

            Vector3 local = _origin.ToUnity(target);
            MaN.Foundation.Core.GeoPoint recovered = _origin.FromUnity(local);

            Assert.That(recovered.LatitudeDeg, Is.EqualTo(target.LatitudeDeg).Within(1e-6));
            Assert.That(recovered.LongitudeDeg, Is.EqualTo(target.LongitudeDeg).Within(1e-6));
        }

        [Test]
        public void MaybeShiftFloatingOrigin_BeyondThreshold_Shifts()
        {
            _origin.Initialize(_anchor);
            Vector3 before = _origin.ToUnity(new MaN.Foundation.Core.GeoPoint(14.80, 42.96));

            _origin.MaybeShiftFloatingOrigin(new Vector3(2500f, 0f, 2500f));

            Vector3 after = _origin.ToUnity(new MaN.Foundation.Core.GeoPoint(14.80, 42.96));
            Assert.That(after.x, Is.Not.EqualTo(before.x).Within(100f));
            Assert.That(_origin.CurrentOriginShift.magnitude, Is.GreaterThan(2000f));
        }

        [Test]
        public void MaybeShiftFloatingOrigin_BelowThreshold_NoShift()
        {
            _origin.Initialize(_anchor);
            _origin.MaybeShiftFloatingOrigin(new Vector3(500f, 0f, 500f));
            Assert.That(_origin.CurrentOriginShift.magnitude, Is.LessThan(0.01f));
        }
    }
}

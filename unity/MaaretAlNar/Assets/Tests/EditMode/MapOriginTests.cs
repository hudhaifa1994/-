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
        public void ToLocal_OriginPoint_IsNearZero()
        {
            _origin.Initialize(_anchor);
            Vector3 local = _origin.ToLocal(_anchor.CenterPoint);
            Assert.That(local.magnitude, Is.LessThan(0.01f));
        }

        [Test]
        public void ToLocal_EastPoint_HasPositiveX()
        {
            _origin.Initialize(_anchor);
            var east = new MaN.Foundation.Core.GeoPoint(_anchor.LatitudeDeg, _anchor.LongitudeDeg + 0.01);
            Vector3 local = _origin.ToLocal(east);
            Assert.That(local.x, Is.GreaterThan(500f));
            Assert.That(Mathf.Abs(local.z), Is.LessThan(50f));
        }

        [Test]
        public void LocalToGeo_RoundTripsGeoPoint()
        {
            _origin.Initialize(_anchor);
            var target = new MaN.Foundation.Core.GeoPoint(14.8000, 42.9600, 15.0);

            Vector3 local = _origin.ToLocal(target);
            MaN.Foundation.Core.GeoPoint recovered = _origin.LocalToGeo(local);

            Assert.That(recovered.LatitudeDeg, Is.EqualTo(target.LatitudeDeg).Within(1e-6));
            Assert.That(recovered.LongitudeDeg, Is.EqualTo(target.LongitudeDeg).Within(1e-6));
        }

        [Test]
        public void UpdateFloatingOrigin_BeyondThreshold_MovesWorldRoot()
        {
            var worldRoot = new GameObject("WorldRoot").transform;
            _origin.Initialize(_anchor, worldRoot);

            Vector3 beforeWorld = _origin.ToWorld(new MaN.Foundation.Core.GeoPoint(14.80, 42.96));

            _origin.UpdateFloatingOrigin(new Vector3(2500f, 0f, 2500f));

            Assert.That(_origin.ShiftCount, Is.GreaterThan(0));
            Assert.That(_origin.AccumulatedShift.magnitude, Is.GreaterThan(2000f));
            Assert.That(worldRoot.position.magnitude, Is.GreaterThan(2000f));

            // الموقع العالمي للنقطة نفسها لم يتغيّر (تحويل متسق)
            Vector3 afterWorld = _origin.ToWorld(new MaN.Foundation.Core.GeoPoint(14.80, 42.96));
            Assert.That((afterWorld - beforeWorld).magnitude, Is.LessThan(1f));

            Object.DestroyImmediate(worldRoot.gameObject);
        }

        [Test]
        public void UpdateFloatingOrigin_BelowThreshold_NoShift()
        {
            _origin.Initialize(_anchor);
            _origin.UpdateFloatingOrigin(new Vector3(500f, 0f, 500f));
            Assert.That(_origin.ShiftCount, Is.EqualTo(0));
        }

        [Test]
        public void FloatingOriginShifted_EventFires_WithShiftVector()
        {
            var worldRoot = new GameObject("WorldRoot").transform;
            _origin.Initialize(_anchor, worldRoot);

            Vector3 received = Vector3.zero;
            int calls = 0;
            _origin.FloatingOriginShifted += shift => { received += shift; calls++; };

            _origin.UpdateFloatingOrigin(new Vector3(3000f, 0f, 0f));

            Assert.That(calls, Is.EqualTo(1));
            Assert.That(received.magnitude, Is.Above(2500f));

            Object.DestroyImmediate(worldRoot.gameObject);
        }
    }
}

#if CESIUM_PRESENT
using System;
using CesiumForUnity;
using Unity.Mathematics;
using MaN.Foundation.Core;
using MaN.Map.Georeference;
using UnityEngine;

namespace MaN.Map.Cesium
{
    /// <summary>
    /// جسر Cesium for Unity (اختياري) — يُجمَّع فقط عند وجود حزمة com.cesium.unity
    /// (يُعرَّف CESIUM_PRESENT تلقائيًا من versionDefines في asmdef).
    ///
    /// الوظيفة (المرحلة 1):
    ///   - مزامنة MapAnchor (lat/lon/height) مع CesiumGeoreference.
    ///   - تفعيل "Place Origin Here" برمجيًا عند تحميل ساحة جديدة.
    ///   - تحويل بين Unity local و Cesium (lon/lat/height) عبر Ces... APIs.
    ///
    /// ملاحظات ترخيص:
    ///   - Cesium for Unity: Apache-2.0 (مجاني).
    ///   - Cesium ion (بيانات): شروط الخطة (Community = غير تجاري) — ADR-004.
    ///   - Google 3D Tiles: تشغيل عبر Cesium ion فقط؛ لا Google Cloud مباشر في EEA.
    ///
    /// لا يشارك التضاريس مع Terrain العادي: Cesium يبني Globe/Tileset مستقل.
    /// نستخدم Terrain (DEM مفتوح) للتصادم/اللعب، وCesium للعرض البصري عند الحاجة.
    /// </summary>
    [RequireComponent(typeof(CesiumGeoreference))]
    public sealed class CesiumMapBridge : MonoBehaviour
    {
        [SerializeField, Tooltip("Map Anchor المصدر (أو يُقرأ من MapBootstrap).")]
        private MapAnchor _anchor;

        [SerializeField, Tooltip("مزامنة دورية مع CesiumGeoreference (للاختبار).")]
        private bool _syncInEditor = false;

        private CesiumGeoreference _georeference;

        public CesiumGeoreference Georeference => _georeference;

        private void Awake()
        {
            _georeference = GetComponent<CesiumGeoreference>();
        }

        /// <summary>
        /// يضبط أصل Cesium على مركز الساحة (يُستدعى بعد تحميل الخريطة).
        /// </summary>
        public void ApplyAnchor(MapAnchor anchor)
        {
            if (anchor == null) anchor = _anchor;
            if (anchor == null)
            {
                Debug.LogWarning("[CesiumMapBridge] لا يوجد MapAnchor.");
                return;
            }

            if (_georeference == null) _georeference = GetComponent<CesiumGeoreference>();

            _georeference.latitude = anchor.LatitudeDeg;
            _georeference.longitude = anchor.LongitudeDeg;
            _georeference.height = anchor.HeightMeters;

            Debug.Log($"[CesiumMapBridge] Origin → {anchor.DisplayName} " +
                      $"({anchor.LatitudeDeg:F5}, {anchor.LongitudeDeg:F5}, {anchor.HeightMeters:F0}m)");
        }

        /// <summary>
        /// تحويل موقع Unity محلي إلى (lat, lon, height) عند أصل Cesium.
        /// </summary>
        public Unity.Mathematics.double3 UnityToCesium(Vector3 unityPosition)
        {
            if (_georeference == null) throw new InvalidOperationException("CesiumGeoreference غير مهيأ.");
            // Cesium.TransformUnityPositionToEarthCenteredEarthFixed ثم ECEFToLongitudeLatitudeHeight
            double3 ecef = CesiumGeoreference.TransformUnityPositionToEarthCenteredEarthFixed(
                new double3(unityPosition.x, unityPosition.y, unityPosition.z));
            double3 lla = CesiumWgs84Ellipsoid.EarthCenteredEarthFixedToLongitudeLatitudeHeight(ecef);
            return new double3(lla.x, lla.y, lla.z); // lon, lat, height
        }

        /// <summary>
        /// تحويل (lon, lat, height) إلى موقع Unity محلي.
        /// </summary>
        public Vector3 CesiumToUnity(double longitude, double latitude, double height)
        {
            if (_georeference == null) throw new InvalidOperationException("CesiumGeoreference غير مهيأ.");
            var ecef = CesiumWgs84Ellipsoid.LongitudeLatitudeHeightToEarthCenteredEarthFixed(
                new double3(longitude, latitude, height));
            var unity = CesiumGeoreference.TransformEarthCenteredEarthFixedPositionToUnity(ecef);
            return new Vector3((float)unity.x, (float)unity.y, (float)unity.z);
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (_syncInEditor && _anchor != null && TryGetComponent(out CesiumGeoreference geo))
            {
                geo.latitude = _anchor.LatitudeDeg;
                geo.longitude = _anchor.LongitudeDeg;
                geo.height = _anchor.HeightMeters;
            }
        }
#endif
    }
}
#endif

using MaN.Foundation.Core;
using MaN.Map.Georeference;
using MaN.Map.Runtime;
using UnityEngine;

namespace MaN.Gameplay.DebugTools
{
    /// <summary>
    /// HUD تشخيصي بسيط للمرحلة 1 (OnGUI — مؤقت، سيُستبدل بـ UI Toolkit في المرحلة 8).
    ///
    /// يعرض:
    ///   - حالة تحميل الخريطة (المدة، عدد العينات، الارتفاعات).
    ///   - إحداثيات الكاميرا الحالية (lat/lon) → للتحقق من التحويلات.
    ///   - ارتفاع التضاريس تحت الكاميرا.
    ///   - إسناد البيانات (ODbL/Copernicus).
    ///
    /// الاستخدام: ضعه على GameObject في مشهد Battle مع تعيين MapBootstrap + MapOrigin.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class MapDebugHud : MonoBehaviour
    {
        [SerializeField] private MapBootstrap _bootstrap;
        [SerializeField] private MapOrigin _origin;
        [SerializeField] private KeyCode _toggleKey = KeyCode.F1;
        [SerializeField] private bool _visible = true;

        private MapLoadResult _result;

        private void Start()
        {
            if (_bootstrap != null)
            {
                _bootstrap.LoadCompleted += OnLoadCompleted;
                _result = _bootstrap.LastResult;
            }

            if (_origin == null && _bootstrap != null)
                _origin = _bootstrap.Origin;
        }

        private void OnDestroy()
        {
            if (_bootstrap != null) _bootstrap.LoadCompleted -= OnLoadCompleted;
        }

        private void OnLoadCompleted(MapLoadResult result) => _result = result;

        private void Update()
        {
            if (Input.GetKeyDown(_toggleKey)) _visible = !_visible;
        }

        private void OnGUI()
        {
            if (!_visible) return;

            const float width = 520f;
            GUILayout.BeginArea(new Rect(10, 10, width, 260), GUI.skin.box);
            GUILayout.Label("<b>MAP DEBUG — Phase 1</b>", RichLabel());
            GUILayout.Label($"FPS: {(1f / Mathf.Max(1e-5f, Time.smoothDeltaTime)):F1}", RichLabel());

            if (_result == null)
            {
                GUILayout.Label("لا يوجد تحميل بعد...", RichLabel());
            }
            else if (!_result.Success)
            {
                GUILayout.Label($"<color=#ff5555>FAILED: {_result.ErrorMessage}</color>", RichLabel());
            }
            else
            {
                GUILayout.Label($"Map: {_result.MapId} | DEM {_result.DemWidth}×{_result.DemHeight}", RichLabel());
                GUILayout.Label(
                    $"Elev: {_result.MinElevation:F0} .. {_result.MaxElevation:F0} m (mean {_result.MeanElevation:F0})",
                    RichLabel());
                GUILayout.Label(
                    $"Load: {_result.LoadDurationMs:F0} ms (DEM {_result.DemLoadDurationMs:F0} / Terrain {_result.TerrainBuildDurationMs:F0})",
                    RichLabel());
                if (_result.UsedProceduralFallback)
                    GUILayout.Label("<color=#ffcc44>PROCEDURAL FALLBACK (not real terrain)</color>", RichLabel());
            }

            if (_origin != null && _origin.IsInitialized)
            {
                GeoPoint geo = _origin.WorldToGeo(transform.position);
                GUILayout.Label($"Camera: {geo}", RichLabel());

                if (Physics.Raycast(transform.position + Vector3.up * 500f, Vector3.down, out RaycastHit hit, 2000f))
                    GUILayout.Label($"Ground height: {hit.point.y:F1} m", RichLabel());
            }

            if (_result != null && !string.IsNullOrEmpty(_result.Attribution))
                GUILayout.Label($"<i>{_result.Attribution}</i>", RichLabel());

            GUILayout.EndArea();
        }

        private static GUIStyle RichLabel()
        {
            return new GUIStyle(GUI.skin.label) { richText = true, fontSize = 13 };
        }
    }
}

using System;
using System.Threading.Tasks;
using MaN.Map.Georeference;
using UnityEngine;

namespace MaN.Map.Runtime
{
    /// <summary>
    /// نقطة الدخول لتحميل الخريطة في المشهد.
    ///
    /// يسحب MapRegistry + MapDefinition المختار (أو الأول) ويحمّل الخريطة.
    /// في المرحلة 3 سيستبدله SetupWizardController لاختيار الساحة من الواجهة.
    ///
    /// خطوات المشهد (راجع docs/20-Phases/Phase-1-Setup-Guide-ar.md):
    ///   1. WorldRoot (فارغ) → يحتوي Terrain.
    ///   2. MapOrigin (MonoBehaviour) على GameObject "Georeference".
    ///   3. MapBootstrap (MonoBehaviour) على "MapLoader".
    ///   4. تعيين registry/definition في الـ Inspector.
    /// </summary>
    public sealed class MapBootstrap : MonoBehaviour
    {
        [Header("مراجع")]
        [SerializeField] private MapRegistry _registry;
        [SerializeField] private MapDefinition _definitionOverride;

        [SerializeField, Tooltip("الجذر الذي يُوضع تحته Terrain (اختياري — يستخدم transform إن كان فارغًا).")]
        private Transform _worldRoot;

        [SerializeField, Tooltip("MapOrigin للتحويلات (اختياري — ينشئ واحدًا إن كان فارغًا).")]
        private MapOrigin _mapOrigin;

        [Header("خيارات التحميل")]
        [SerializeField, Tooltip("تحميل تلقائي عند Start.")]
        private bool _autoLoadOnStart = true;

        [SerializeField, Tooltip("المعرّف المطلوب (فارغ = Default من registry).")]
        private string _requestedMapId = "al-hudaydah";

        [SerializeField, Tooltip("مسموح توليد DEM إجرائي إن لم يوجد الملف (تطوير فقط).")]
        private bool _allowProceduralFallback = true;

        [Header("حالة للقراءة فقط")]
        [SerializeField] private string _lastLoadSummary = "لم يتم التحميل بعد.";

        private MapLoaderService _service;
        private MapLoadResult _lastResult;

        public event Action<MapLoadResult> LoadCompleted;

        public MapOrigin Origin => _mapOrigin;
        public MapDefinition CurrentDefinition => _definitionOverride != null ? _definitionOverride : _registry?.Default;
        public MapLoadResult LastResult => _lastResult;
        public bool IsLoading { get; private set; }

        private void Start()
        {
            EnsureOrigin();
            if (_autoLoadOnStart)
                _ = LoadAsync(_requestedMapId);
        }

        /// <summary>يحمّل خريطة بالمعرّف أو العرض (id / display name).</summary>
        public async Task LoadAsync(string mapId = null)
        {
            if (IsLoading)
            {
                Debug.LogWarning("[MapBootstrap] تحميل جارٍ بالفعل.");
                return;
            }

            MapDefinition definition = ResolveDefinition(mapId);
            if (definition == null)
            {
                Debug.LogError($"[MapBootstrap] لم يُعثر على تعريف خريطة بالمعرّف: '{mapId}'.");
                _lastLoadSummary = $"Map NOT found: {mapId}";
                return;
            }

            IsLoading = true;
            EnsureOrigin();

            _service ??= new MapLoaderService(msg => Debug.Log(msg));
            _lastResult = await _service.LoadAsync(
                definition,
                _worldRoot != null ? _worldRoot : transform,
                _mapOrigin,
                Application.streamingAssetsPath + "/Dem");

            IsLoading = false;
            _lastLoadSummary = _lastResult.ToString();

            if (_lastResult.Success)
            {
                Debug.Log($"[MapBootstrap] {_lastLoadSummary}");
                if (_mapOrigin != null)
                    _mapOrigin.ApplyToScene(definition.Anchor);
            }
            else
            {
                Debug.LogError($"[MapBootstrap] {_lastLoadSummary}");
            }

            LoadCompleted?.Invoke(_lastResult);
        }

        private MapDefinition ResolveDefinition(string mapId)
        {
            if (_definitionOverride != null && string.IsNullOrEmpty(mapId))
                return _definitionOverride;

            if (!string.IsNullOrEmpty(mapId) && _registry != null)
            {
                var found = _registry.Get(mapId);
                if (found != null) return found;
            }

            if (_registry != null) return _registry.Default;
            return _definitionOverride;
        }

        private void EnsureOrigin()
        {
            if (_mapOrigin == null)
            {
                var go = new GameObject("Georeference");
                go.transform.SetParent(transform.parent, false);
                _mapOrigin = go.AddComponent<MapOrigin>();
            }
        }

        private void OnValidate()
        {
            if (!string.IsNullOrWhiteSpace(_requestedMapId))
                _requestedMapId = _requestedMapId.Trim().ToLowerInvariant();
        }
    }
}

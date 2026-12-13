using MaN.Map.Dem;
using MaN.Map.Georeference;
using UnityEngine;

namespace MaN.Map.Runtime
{
    /// <summary>
    /// تعريف خريطة كامل في asset واحد: الأصل + DEM + إعدادات التضاريس + مزوّد الطبقات.
    ///
    /// هذا هو الملف الوحيد الذي يتغيّر عند تبديل الساحة (الحديدة ↔ تعز ↔ مأرب ↔ أي ساحة).
    /// لا يوجد أي hardcode لساحة معيّنة في الكود.
    /// </summary>
    [CreateAssetMenu(fileName = "MapDefinition", menuName = "MaN/Map/Map Definition", order = 101)]
    public sealed class MapDefinition : ScriptableObject
    {
        [Header("الأصل الجغرافي")]
        [SerializeField] private MapAnchor _anchor;

        [Header("بيانات التضاريس (DEM)")]
        [SerializeField, Tooltip("مسار metadata.json نسبيًا إلى StreamingAssets (مثال: Dem/al-hudaydah.json).")]
        private string _demMetadataRelativePath = "Dem/al-hudaydah.json";

        [SerializeField, Tooltip("هل نستخدم DEM إجرائيًا إن لم يوجد الملف؟ (للتطوير فقط).")]
        private bool _allowProceduralFallback = true;

        [SerializeField, Range(33, HeightmapBuilder.MaxResolution),
         Tooltip("دقة الـ heightmap (513 للعب، 1025 للقطات).")]
        private int _heightmapResolution = HeightmapBuilder.DefaultResolution;

        [Header("إعدادات العرض")]
        [SerializeField, Tooltip("مواد أرضية تُطبّق على Terrain حسب الارتفاع (Sand/Gravel/Rock...).")]
        private TerrainLayer[] _terrainLayers;

        [SerializeField, Tooltip("إضاءة شمسية أولية (درجة ساعة 0-24).")]
        private float _timeOfDayHours = 10f;

        [Header("الطبقات (اختياري — مراحل لاحقة)")]
        [SerializeField, Tooltip("مزوّد الصور الجوية/الطرق (OSM/Cesium/Google/Offline). يعمل لاحقًا.")]
        private string _tileProviderId = "open-street-data";

        [SerializeField, Tooltip("نص الإسناد الواجب عرضه (ODbL / CC-BY / Cesium).")]
        private string _attributionText = "© OpenStreetMap contributors (ODbL) · Copernicus DEM (ESA)";

        public MapAnchor Anchor => _anchor;
        public string DemMetadataRelativePath => _demMetadataRelativePath;
        public bool AllowProceduralFallback => _allowProceduralFallback;
        public int HeightmapResolution => _heightmapResolution;
        public TerrainLayer[] TerrainLayers => _terrainLayers;
        public float TimeOfDayHours => _timeOfDayHours;
        public string TileProviderId => _tileProviderId;
        public string AttributionText => _attributionText;

        public bool IsValid(out string error)
        {
            if (_anchor == null)
            {
                error = "MapDefinition.anchor فارغ.";
                return false;
            }

            if (!_anchor.IsValid(out error)) return false;

            if (string.IsNullOrWhiteSpace(_demMetadataRelativePath) && !_allowProceduralFallback)
            {
                error = "مسار DEM فارغ والبديل الإجرائي معطّل.";
                return false;
            }

            if (_heightmapResolution < 33 || _heightmapResolution > HeightmapBuilder.MaxResolution)
            {
                error = $"heightmapResolution خارج [33, {HeightmapBuilder.MaxResolution}].";
                return false;
            }

            error = null;
            return true;
        }

#if UNITY_EDITOR
        /// <summary>مستخدمة من أدوات المحرر لإنشاء 정의ات برمجيًا.</summary>
        public void EditorConfigure(MapAnchor anchor, string demPath, int resolution, string attribution)
        {
            _anchor = anchor;
            _demMetadataRelativePath = demPath;
            _heightmapResolution = resolution;
            _attributionText = attribution;
        }
#endif
    }
}

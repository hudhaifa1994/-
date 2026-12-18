using System.IO;
using MaN.Map.Dem;
using UnityEditor;
using UnityEngine;

namespace MaN.Editor.Map
{
    /// <summary>
    /// نافذة استيراد SRTM: تحوّل ملف .hgt إلى DEM داخلي مع واجهة اختيار.
    ///
    /// المسار: MaN → Phase 1 → Import SRTM (.hgt)...
    /// </summary>
    public sealed class SrtmImportWindow : EditorWindow
    {
        private string _hgtPath = "";
        private int _sampleCountIndex = 1; // 0=1201, 1=3601
        private string _mapId = "al-hudaydah";
        private double _south = 14.70;
        private double _west = 42.90;
        private double _sizeKmX = 8.0;
        private double _sizeKmY = 8.0;
        private string _attribution = "SRTM 1-arcsec (NASA/USGS) — public domain";

        private static readonly int[] SampleCounts = { 1201, 3601 };
        private static readonly string[] SampleLabels = { "SRTM3 (3-arcsec, 1201)", "SRTM1 (1-arcsec, 3601)" };

        [MenuItem("MaN/Phase 1/Import SRTM (.hgt)...", priority = 5)]
        public static void Open()
        {
            var window = GetWindow<SrtmImportWindow>("SRTM Import");
            window.minSize = new Vector2(520, 420);
        }

        private void OnGUI()
        {
            GUILayout.Label("استيراد SRTM .hgt → DEM داخلي", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "نزّل ملفات SRTM من OpenTopography أو USGS EarthExplorer (مجانية، ملك عام).\n" +
                "مثال: N14E042.hgt يغطي (14..15N, 42..43E).",
                MessageType.Info);

            _hgtPath = EditorGUILayout.TextField("ملف .hgt", _hgtPath);
            if (GUILayout.Button("اختيار ملف..."))
            {
                string picked = EditorUtility.OpenFilePanel("اختر ملف SRTM", "", "hgt");
                if (!string.IsNullOrEmpty(picked)) _hgtPath = picked;
            }

            _sampleCountIndex = EditorGUILayout.Popup("الدقة", _sampleCountIndex, SampleLabels);
            _mapId = EditorGUILayout.TextField("معرّف الخريطة", _mapId);

            EditorGUILayout.Space();
            GUILayout.Label("حدود الساحة (درجات)", EditorStyles.boldLabel);
            _south = EditorGUILayout.DoubleField("جنوب (lat)", _south);
            _west = EditorGUILayout.DoubleField("غرب (lon)", _west);
            _sizeKmX = EditorGUILayout.DoubleField("العرض (كم)", _sizeKmX);
            _sizeKmY = EditorGUILayout.DoubleField("الطول (كم)", _sizeKmY);
            _attribution = EditorGUILayout.TextField("الإسناد", _attribution);

            EditorGUILayout.Space();
            using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(_hgtPath)))
            {
                if (GUILayout.Button("تحويل وحفظ", GUILayout.Height(32f)))
                    Convert();
            }
        }

        private void Convert()
        {
            try
            {
                string outputDir = Path.Combine(Application.streamingAssetsPath, "Dem");
                DemMetadata meta = SrtmHgtConverter.Convert(
                    _hgtPath,
                    SampleCounts[_sampleCountIndex],
                    _south, _west,
                    _sizeKmX, _sizeKmY,
                    outputDir,
                    _mapId,
                    _attribution);

                AssetDatabase.Refresh();
                EditorUtility.DisplayDialog(
                    "تم التحويل",
                    $"DEM: {meta.width}×{meta.height}\n" +
                    $"المركز: {meta.centerLat:F5}, {meta.centerLon:F5}\n" +
                    $"المسار: {outputDir}",
                    "حسنًا");
            }
            catch (System.Exception ex)
            {
                Debug.LogError($"[SrtmImport] {ex}");
                EditorUtility.DisplayDialog("فشل التحويل", ex.Message, "حسنًا");
            }
        }
    }
}

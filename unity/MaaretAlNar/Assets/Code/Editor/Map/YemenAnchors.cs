using System.IO;
using MaN.Map.Dem;
using MaN.Map.Georeference;
using MaN.Map.Runtime;
using UnityEditor;
using UnityEngine;

namespace MaN.Editor.Map
{
    /// <summary>
    /// أداة محرر: تُنشئ أصول الساحات اليمنية الثلاث (ADR-006) + تعريفات الخرائط + السجل.
    ///
    /// المسار: MaN → Phase 1 → Create Yemen Map Assets
    /// </summary>
    public static class YemenAnchors
    {
        private const string DataRoot = "Assets/_Project/Data/Map";
        private const string AnchorsFolder = DataRoot + "/Anchors";
        private const string DefinitionsFolder = DataRoot + "/Definitions";

        private sealed class YemenTheater
        {
            public string Id;
            public string DisplayName;
            public double Lat;
            public double Lon;
            public float SizeKmX;
            public float SizeKmY;
            public string Notes;
            public float MaxElevationReference;
        }

        private static readonly YemenTheater[] Theaters =
        {
            new YemenTheater
            {
                Id = "al-hudaydah",
                DisplayName = "الحديدة — الساحل الغربي",
                Lat = 14.7950, Lon = 42.9530,
                SizeKmX = 8f, SizeKmY = 8f,
                Notes = "ساحلي/حضري، ميناء، كثبان — الافتراضي للمرحلة 1.",
                MaxElevationReference = 120f
            },
            new YemenTheater
            {
                Id = "taiz",
                DisplayName = "تعز — المرتفعات الجنوبية",
                Lat = 13.5790, Lon = 44.0200,
                SizeKmX = 7f, SizeKmY = 7f,
                Notes = "جبلي، مضايق، قرى متراصة — كمائن ودفاع مرن.",
                MaxElevationReference = 2400f
            },
            new YemenTheater
            {
                Id = "marib",
                DisplayName = "مأرب — الصحراء الشرقية",
                Lat = 15.4700, Lon = 45.3300,
                SizeKmX = 10f, SizeKmY = 10f,
                Notes = "صحراوي، كثبان، مدى رؤية طويل — حرب حركة ومدرعات.",
                MaxElevationReference = 1600f
            }
        };

        [MenuItem("MaN/Phase 1/Create Yemen Map Assets", priority = 1)]
        public static void CreateAll()
        {
            EnsureFolder(DataRoot);
            EnsureFolder(AnchorsFolder);
            EnsureFolder(DefinitionsFolder);
            EnsureFolder("Assets/StreamingAssets/Dem");

            var registryPath = DataRoot + "/MapRegistry.asset";
            var registry = AssetDatabase.LoadAssetAtPath<MapRegistry>(registryPath);
            bool registryIsNew = registry == null;
            if (registryIsNew)
            {
                registry = ScriptableObject.CreateInstance<MapRegistry>();
                AssetDatabase.CreateAsset(registry, registryPath);
            }

            var definitionsList = new System.Collections.Generic.List<MapDefinition>();

            foreach (var theater in Theaters)
            {
                MapAnchor anchor = CreateOrUpdateAnchor(theater);
                MapDefinition definition = CreateOrUpdateDefinition(theater, anchor);
                definitionsList.Add(definition);
            }

            // إعادة بناء السجل عبر الـ SerializedObject (لأن القائمة خاصة)
            var registrySo = new SerializedObject(registry);
            var listProp = registrySo.FindProperty("_definitions");
            listProp.ClearArray();
            for (int i = 0; i < definitionsList.Count; i++)
            {
                listProp.InsertArrayElementAtIndex(i);
                listProp.GetArrayElementAtIndex(i).objectReferenceValue = definitionsList[i];
            }
            registrySo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(registry);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[MaN] أُنشئت {definitionsList.Count} ساحة يمنية + MapRegistry في {DataRoot}.");
            Selection.activeObject = registry;
        }

        private static MapAnchor CreateOrUpdateAnchor(YemenTheater theater)
        {
            string path = $"{AnchorsFolder}/{theater.Id}.asset";
            var anchor = AssetDatabase.LoadAssetAtPath<MapAnchor>(path);
            bool isNew = anchor == null;
            if (isNew)
            {
                anchor = ScriptableObject.CreateInstance<MapAnchor>();
                AssetDatabase.CreateAsset(anchor, path);
            }

            var so = new SerializedObject(anchor);
            so.FindProperty("_id").stringValue = theater.Id;
            so.FindProperty("_displayName").stringValue = theater.DisplayName;
            so.FindProperty("_latitudeDeg").doubleValue = theater.Lat;
            so.FindProperty("_longitudeDeg").doubleValue = theater.Lon;
            so.FindProperty("_heightMeters").doubleValue = 0.0;
            so.FindProperty("_headingDegrees").floatValue = 0f;
            so.FindProperty("_widthKm").floatValue = theater.SizeKmX;
            so.FindProperty("_heightKm").floatValue = theater.SizeKmY;
            so.FindProperty("_knownMinElevationMeters").floatValue = 0f;
            so.FindProperty("_knownMaxElevationMeters").floatValue = theater.MaxElevationReference;
            so.FindProperty("_notes").stringValue = theater.Notes;
            so.ApplyModifiedPropertiesWithoutUndo();

            return anchor;
        }

        private static MapDefinition CreateOrUpdateDefinition(YemenTheater theater, MapAnchor anchor)
        {
            string path = $"{DefinitionsFolder}/{theater.Id}.asset";
            var definition = AssetDatabase.LoadAssetAtPath<MapDefinition>(path);
            bool isNew = definition == null;
            if (isNew)
            {
                definition = ScriptableObject.CreateInstance<MapDefinition>();
                AssetDatabase.CreateAsset(definition, path);
            }

            bool proceduralOnly = !File.Exists(
                Path.Combine(Application.streamingAssetsPath, $"Dem/{theater.Id}.json"));

            definition.EditorConfigure(
                anchor,
                $"Dem/{theater.Id}.json",
                HeightmapBuilder.DefaultResolution,
                "© OpenStreetMap contributors (ODbL) · Copernicus DEM GLO-30 (ESA) · SRTM (NASA/USGS)");

            var so = new SerializedObject(definition);
            so.FindProperty("_allowProceduralFallback").boolValue = proceduralOnly;
            so.ApplyModifiedPropertiesWithoutUndo();

            return definition;
        }

        /// <summary>يولّد DEM إجرائيًا للمعاينة السريعة (للتطوير فقط).</summary>
        [MenuItem("MaN/Phase 1/Generate Procedural DEMs (dev only)", priority = 2)]
        public static void GenerateProceduralDems()
        {
            string outputDir = Path.Combine(Application.streamingAssetsPath, "Dem");
            Directory.CreateDirectory(outputDir);

            foreach (var theater in Theaters)
            {
                var options = new DemGenerator.Options
                {
                    Id = theater.Id,
                    DisplayName = theater.DisplayName,
                    Width = 512,
                    Height = 512,
                    CenterLat = theater.Lat,
                    CenterLon = theater.Lon,
                    SizeKmX = theater.SizeKmX,
                    SizeKmY = theater.SizeKmY,
                    MinElevation = 0f,
                    MaxElevation = theater.MaxElevationReference,
                    Seed = theater.Id.GetHashCode(),
                    CoastalGradient = theater.Id == "al-hudaydah"
                };

                DemGenerator.GenerateAndSave(options, outputDir);
                Debug.Log($"[MaN] DEM إجرائي: {theater.Id} → {outputDir}");
            }

            AssetDatabase.Refresh();
            Debug.Log("[MaN] تحذير: هذه تضاريس إجرائية للاختبار فقط. استبدلها بـ Copernicus/SRTM للمرحلة النهائية.");
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            string leaf = Path.GetFileName(path);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
                EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent ?? "Assets", leaf);
        }
    }
}

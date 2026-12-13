using MaN.Map.Georeference;
using MaN.Map.Runtime;
using MaN.Gameplay.DebugTools;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MaN.Editor.Map
{
    /// <summary>
    /// أداة محرر: تبني **مشهد معاينة الخريطة** للمرحلة 1 بضغطة واحدة:
    ///   - WorldRoot (فارغ)
    ///   - Georeference (MapOrigin)
    ///   - MapLoader (MapBootstrap) مربوط بـ MapRegistry
    ///   - Main Camera (OrbitDebugCamera + MapDebugHud)
    ///   - Directional Light + Skybox (URP)
    ///
    /// المسار: MaN → Phase 1 → Build Map Preview Scene
    ///
    /// ⚠️ **لماذا تغيّر المسار؟** في المرحلة 4 أصبح «Battle.unity» ملكًا لمشهد المعركة
    /// الحقيقي (وحدات + كاميرات + محاكاة). مشهد المرحلة 1 بقي معاينة خريطة فقط،
    /// فسُمّي MapPreview.unity لتفادي أن يمحو أحد المشهدين الآخر.
    /// </summary>
    public static class BattleSceneBuilder
    {
        private const string ScenesFolder = "Assets/_Project/Scenes";
        private const string ScenePath = ScenesFolder + "/MapPreview.unity";
        private const string RegistryPath = "Assets/_Project/Data/Map/MapRegistry.asset";

        [MenuItem("MaN/Phase 1/Build Map Preview Scene", priority = 3)]
        public static void BuildScene()
        {
            if (!AssetDatabase.IsValidFolder(ScenesFolder))
                AssetDatabase.CreateFolder("Assets/_Project", "Scenes");

            var registry = AssetDatabase.LoadAssetAtPath<MapRegistry>(RegistryPath);
            if (registry == null)
            {
                EditorUtility.DisplayDialog(
                    "بيانات ناقصة",
                    "لم يُعثر على MapRegistry. نفّذ أولًا:\nMaN → Phase 1 → Create Yemen Map Assets",
                    "حسنًا");
                return;
            }

            var scene = EditorSceneManager.NewScene(
                NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // ── 1. World Root ──
            var worldRoot = new GameObject("WorldRoot");

            // ── 2. Georeference ──
            var georeferenceGo = new GameObject("Georeference");
            var mapOrigin = georeferenceGo.AddComponent<MapOrigin>();

            // ── 3. Map Loader ──
            var loaderGo = new GameObject("MapLoader");
            var bootstrap = loaderGo.AddComponent<MapBootstrap>();
            var bootstrapSo = new SerializedObject(bootstrap);
            bootstrapSo.FindProperty("_registry").objectReferenceValue = registry;
            bootstrapSo.FindProperty("_worldRoot").objectReferenceValue = worldRoot.transform;
            bootstrapSo.FindProperty("_mapOrigin").objectReferenceValue = mapOrigin;
            bootstrapSo.FindProperty("_requestedMapId").stringValue = "al-hudaydah";
            bootstrapSo.FindProperty("_autoLoadOnStart").boolValue = true;
            bootstrapSo.FindProperty("_allowProceduralFallback").boolValue = true;
            bootstrapSo.ApplyModifiedPropertiesWithoutUndo();

            // ── 4. Camera ──
            var cameraGo = new GameObject("Main Camera");
            cameraGo.tag = "MainCamera";
            var camera = cameraGo.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.farClipPlane = 15000f;
            camera.nearClipPlane = 0.3f;
            camera.fieldOfView = 60f;
            cameraGo.AddComponent<AudioListener>();

            var orbit = cameraGo.AddComponent<OrbitDebugCamera>();
            orbit.SetOrigin(mapOrigin);
            cameraGo.transform.position = new Vector3(4000f, 3000f, -4000f);
            cameraGo.transform.rotation = Quaternion.LookRotation(Vector3.zero - cameraGo.transform.position);

            var hud = cameraGo.AddComponent<MapDebugHud>();
            var hudSo = new SerializedObject(hud);
            hudSo.FindProperty("_bootstrap").objectReferenceValue = bootstrap;
            hudSo.FindProperty("_origin").objectReferenceValue = mapOrigin;
            hudSo.ApplyModifiedPropertiesWithoutUndo();

            // ── 5. Directional Light ──
            var lightGo = new GameObject("Sun");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.2f;
            light.color = new Color(1f, 0.96f, 0.88f);
            light.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            // ── 6. إعداد البيئة (اختياري: مشهد خالي) ──
            RenderSettings.skybox = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 3000f;
            RenderSettings.fogEndDistance = 12000f;
            RenderSettings.fogColor = new Color(0.82f, 0.86f, 0.9f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Skybox;

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(ScenePath, true)
            };

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[MaN] مشهد Battle جاهز: {ScenePath} — اضغط Play لتحميل الحديدة او كتابة رقم الساحة: 0=حديدة 1=تعز 2=مأرب");
        }
    }
}

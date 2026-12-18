using System.IO;
using MaN.Gameplay.Battle;
using MaN.Gameplay.CameraRig;
using MaN.Gameplay.Navigation;
using MaN.Map.Georeference;
using MaN.Map.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace MaN.EditorTools.Setup
{
    /// <summary>
    /// يبني مشهد المعركة (المرحلة 4) كاملًا بأمر واحد:
    ///
    ///   MaN → Phase 4 → Build Battle Scene
    ///
    /// ما يُنشأ:
    ///   1. Scene: Assets/_Project/Scenes/Battle.unity
    ///   2. [WorldRoot] — يستضيف التضاريس والوحدات.
    ///   3. [Georeference] — MapOrigin (تحويل Geo ↔ محلي + Floating Origin).
    ///   4. [Battle] — BattleSceneController + BattleBootstrap + BattleHudBridge.
    ///   5. [Cameras] — RTS + Field + CameraModeController.
    ///   6. إضافة المشهد إلى Build Settings (بعد Setup).
    ///
    /// الفائدة: معيار P4-AC-1..4 قابل للتحقق بضغطة واحدة، بلا إعداد يدوي عبر Inspector
    /// (وهو أكبر مصدر أخطاء في مشاريع Unity).
    /// </summary>
    public static class BattleRuntimeSceneBuilder
    {
        private const string BattleScenePath = "Assets/_Project/Scenes/Battle.unity";
        private const string ScenesFolder = "Assets/_Project/Scenes";

        [MenuItem("MaN/Phase 4/Build Battle Scene", priority = 30)]
        public static void BuildBattleScene()
        {
            Directory.CreateDirectory(ScenesFolder);

            var scene = EditorSceneManager.NewScene(
                NewSceneSetup.EmptyScene,
                NewSceneMode.Single);

            // ── 1. الإضاءة ──
            var sunGo = new GameObject("Sun");
            var light = sunGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.15f;
            light.color = new Color(1f, 0.96f, 0.88f);
            light.shadows = LightShadows.Soft;
            sunGo.transform.rotation = Quaternion.Euler(52f, -35f, 0f);

            // ── 2. WorldRoot ──
            var worldRoot = new GameObject("WorldRoot").transform;

            // ── 3. Georeference ──
            var geoGo = new GameObject("Georeference");
            var origin = geoGo.AddComponent<MapOrigin>();

            // ── 4. الكاميرات ──
            var camerasRoot = new GameObject("Cameras").transform;

            var rtsGo = new GameObject("RTS Camera");
            rtsGo.transform.SetParent(camerasRoot, false);
            var rtsCamera = rtsGo.AddComponent<Camera>();
            ConfigureCamera(rtsCamera, depth: 0);
            rtsGo.AddComponent<AudioListener>();
            var rtsRig = rtsGo.AddComponent<RtsCameraRig>();

            var fieldGo = new GameObject("Field Camera");
            fieldGo.transform.SetParent(camerasRoot, false);
            var fieldCamera = fieldGo.AddComponent<Camera>();
            ConfigureCamera(fieldCamera, depth: 1);
            fieldCamera.nearClipPlane = 0.1f;
            fieldCamera.fieldOfView = 65f;
            var fieldRig = fieldGo.AddComponent<FieldCameraRig>();

            var modeGo = new GameObject("Camera Mode");
            modeGo.transform.SetParent(camerasRoot, false);
            var modeController = modeGo.AddComponent<CameraModeController>();

            // ── 5. Battle ──
            var battleGo = new GameObject("Battle");
            var battle = battleGo.AddComponent<BattleSceneController>();
            battleGo.AddComponent<RuntimeNavMeshBuilder>();
            var bootstrap = battleGo.AddComponent<BattleBootstrap>();
            var hud = battleGo.AddComponent<BattleHudBridge>();

            // ── 6. الربط عبر SerializedObject (لا عبر حقول خاصة) ──
            Bind(battle, "_worldRoot", worldRoot);
            Bind(battle, "_mapOrigin", origin);
            Bind(battle, "_navMeshBuilder", battleGo.GetComponent<RuntimeNavMeshBuilder>());
            Bind(battle, "_cameraController", modeController);
            Bind(battle, "_registry", AssetDatabase.LoadAssetAtPath<MapRegistry>(
                "Assets/_Project/Data/Map/MapRegistry.asset"));

            Bind(modeController, "_rtsRig", rtsRig);
            Bind(modeController, "_fieldRig", fieldRig);
            Bind(modeController, "_mapOrigin", origin);

            Bind(hud, "_battle", battle);
            Bind(hud, "_cameras", modeController);

            // الحلقة الإطارية تعتمد على هذا الربط: بلا `_battle` يسقط BattleBootstrap في
            // Awake إلى enabled=false ولا تتحرك الوحدات إطلاقًا. كان هذا الربط غائبًا
            // في المرحلة 4، وUnity لم تُنبّه لأن البحث الاحتياطي (FindFirstObjectByType)
            // يعمل داخل المشهد نفسه فيُخفي المشكلة. الربط الصريح يضمن ترتيبًا حتميًا.
            Bind(bootstrap, "_battle", battle);

            // ── 7. الحفظ في Build Settings ──
            EditorSceneManager.SaveScene(scene, BattleScenePath);
            EnsureInBuildSettings(BattleScenePath);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[MaN] بُني مشهد المعركة: {BattleScenePath} — اضغط Play من هذا المشهد " +
                      "(أو ابدأ من Setup ونفّذ «بدء المعركة»).");
        }

        [MenuItem("MaN/Phase 4/Open Battle Scene", priority = 31)]
        public static void OpenBattleScene()
        {
            if (!File.Exists(BattleScenePath))
            {
                Debug.LogError($"[MaN] مشهد المعركة غير موجود: {BattleScenePath} — نفّذ Build Battle Scene أولًا.");
                return;
            }

            EditorSceneManager.OpenScene(BattleScenePath, OpenSceneMode.Single);
        }

        private static void ConfigureCamera(Camera camera, int depth)
        {
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.farClipPlane = 20000f;
            camera.nearClipPlane = 1f;
            camera.depth = depth;
            camera.allowHDR = true;
            camera.allowMSAA = true;
        }

        private static void Bind(Object target, string fieldName, Object value)
        {
            var so = new SerializedObject(target);
            var property = so.FindProperty(fieldName);

            if (property == null)
            {
                Debug.LogWarning($"[MaN] الحقل '{fieldName}' غير موجود في {target.GetType().Name}.");
                return;
            }

            property.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void EnsureInBuildSettings(string scenePath)
        {
            var scenes = new System.Collections.Generic.List<EditorBuildSettingsScene>(
                EditorBuildSettings.scenes);

            foreach (var existing in scenes)
            {
                if (existing.path == scenePath)
                {
                    existing.enabled = true;
                    EditorBuildSettings.scenes = scenes.ToArray();
                    return;
                }
            }

            // Setup أولًا (المستخدم يبدأ منها)، ثم Battle
            int setupIndex = scenes.FindIndex(s => s.path.EndsWith("/Setup.unity"));
            var entry = new EditorBuildSettingsScene(scenePath, true);

            if (setupIndex >= 0 && setupIndex + 1 < scenes.Count)
                scenes.Insert(setupIndex + 1, entry);
            else
                scenes.Add(entry);

            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}

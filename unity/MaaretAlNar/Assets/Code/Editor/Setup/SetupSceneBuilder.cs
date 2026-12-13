using System.IO;
using MaN.Domain.Definitions;
using MaN.Map.Runtime;
using MaN.Setup.Services;
using MaN.Setup.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

namespace MaN.Editor.Setup
{
    /// <summary>
    /// أداة محرر: تبني مشهد الإعداد بالكامل (Setup.unity) جاهزًا للعب.
    ///
    /// تُنشئ:
    ///   - Camera + UIDocument + SetupWizardController
    ///   - EventSystem (لو احتاج UI Toolkit لاحقًا)
    ///   - تضع المشهد في Build Settings
    ///
    /// المسار: MaN → Phase 3 → Build Setup Scene
    /// </summary>
    public static class SetupSceneBuilder
    {
        private const string ScenesFolder = "Assets/_Project/Scenes";
        private const string SetupScenePath = ScenesFolder + "/Setup.unity";
        private const string UxmlPath = "Assets/UI/Setup/SetupWizard.uxml";
        private const string RegistryPath = "Assets/_Project/Data/Map/MapRegistry.asset";
        private const string StructurePath = "Assets/_Project/Data/Domain/ArmyStructureConfig.asset";

        [MenuItem("MaN/Phase 3/Build Setup Scene", priority = 20)]
        public static void BuildSetupScene()
        {
            EnsureFolder(ScenesFolder);

            var uxml = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(UxmlPath);
            if (uxml == null)
            {
                Debug.LogError($"[MaN] UXML مفقود: {UxmlPath}");
                return;
            }

            var registry = AssetDatabase.LoadAssetAtPath<MapRegistry>(RegistryPath);
            if (registry == null)
                Debug.LogWarning("[MaN] MapRegistry مفقود — ستُحمَّل الساحات تلقائيًا في التشغيل.");

            var structure = AssetDatabase.LoadAssetAtPath<ArmyStructureConfig>(StructurePath);
            if (structure == null)
                Debug.LogError("[MaN] ArmyStructureConfig مفقود — نفّذ Phase 2 → Create Domain Assets.");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // ── الكاميرا ──
            var cameraGo = new GameObject("Setup Camera");
            var camera = cameraGo.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.055f, 0.067f, 0.086f);
            camera.orthographic = true;
            cameraGo.transform.position = new Vector3(0f, 0f, -10f);
            cameraGo.tag = "MainCamera";

            // ── UIDocument + Controller ──
            var uiGo = new GameObject("Setup UI");
            var panelSettings = LoadOrCreatePanelSettings();
            var document = uiGo.AddComponent<UIDocument>();
            document.visualTreeAsset = uxml;
            if (panelSettings != null) document.panelSettings = panelSettings;

            var controller = uiGo.AddComponent<SetupWizardController>();
            var so = new SerializedObject(controller);
            so.FindProperty("_mapRegistry").objectReferenceValue = registry;
            so.FindProperty("_structure").objectReferenceValue = structure;
            so.FindProperty("_layout").objectReferenceValue = uxml;
            so.ApplyModifiedPropertiesWithoutUndo();

            // ── EventSystem (احتياطًا لمكونات UI تفاعلية) ──
            if (Object.FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>() == null)
            {
                var eventGo = new GameObject("EventSystem");
                eventGo.AddComponent<UnityEngine.EventSystems.EventSystem>();
                eventGo.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
            }

            EditorSceneManager.SaveScene(scene, SetupScenePath);
            AddSceneToBuildSettings(SetupScenePath, index: 0);

            Debug.Log($"[MaN] بُني مشهد الإعداد: {SetupScenePath} — اضغط Play من هذا المشهد.");
            Selection.activeObject = controller;
        }

        /// <summary>ينشئ PanelSettings إن لم يوجد (مطلوب لـ UIDocument على Canvas).</summary>
        private static PanelSettings LoadOrCreatePanelSettings()
        {
            const string settingsPath = "Assets/UI/Setup/SetupPanelSettings.asset";

            var existing = AssetDatabase.LoadAssetAtPath<PanelSettings>(settingsPath);
            if (existing != null) return existing;

            EnsureFolder("Assets/UI");
            EnsureFolder("Assets/UI/Setup");

            var settings = ScriptableObject.CreateInstance<PanelSettings>();
            settings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            settings.referenceResolution = new Vector2Int(1600, 900);
            settings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            settings.match = 0.5f;

            AssetDatabase.CreateAsset(settings, settingsPath);
            AssetDatabase.SaveAssets();

            Debug.Log($"[MaN] أُنشئت PanelSettings: {settingsPath} (1600×900، ScaleWithScreenSize).");
            return settings;
        }

        private static void AddSceneToBuildSettings(string scenePath, int index)
        {
            var scenes = new System.Collections.Generic.List<EditorBuildSettingsScene>(
                EditorBuildSettings.scenes);

            foreach (var entry in scenes)
            {
                if (entry.path == scenePath)
                {
                    if (!entry.enabled)
                    {
                        entry.enabled = true;
                        EditorBuildSettings.scenes = scenes.ToArray();
                    }
                    return;
                }
            }

            scenes.Insert(Mathf.Clamp(index, 0, scenes.Count), new EditorBuildSettingsScene(scenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            string leaf = Path.GetFileName(path);
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent ?? "Assets", leaf);
        }

        /// <summary>يفتح مشهد الإعداد إن وُجد.</summary>
        [MenuItem("MaN/Phase 3/Open Setup Scene", priority = 21)]
        public static void OpenSetupScene()
        {
            if (File.Exists(SetupScenePath))
                EditorSceneManager.OpenScene(SetupScenePath);
            else
                Debug.LogWarning("[MaN] مشهد الإعداد غير موجود — نفّذ MaN → Phase 3 → Build Setup Scene.");
        }
    }
}

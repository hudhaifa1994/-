using System.IO;
using MaN.Domain.Definitions;
using UnityEditor;
using UnityEngine;

namespace MaN.Editor.Domain
{
    /// <summary>
    /// أداة محرر: تُنشئ الأصول الأساسية للمرحلة 2:
    ///   - ArmyStructureConfig
    ///   - ScenarioDefinition (الحديدة، سيناريو افتراضي متوازن)
    ///   - MapRegistry (إن لم يوجد)
    ///
    /// المسار: MaN → Phase 2 → Create Domain Assets
    /// </summary>
    public static class DomainSetup
    {
        private const string DomainFolder = "Assets/_Project/Data/Domain";

        [MenuItem("MaN/Phase 2/Create Domain Assets", priority = 12)]
        public static void CreateAll()
        {
            EnsureFolder("Assets/_Project/Data");
            EnsureFolder(DomainFolder);

            CreateStructureConfig();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[MaN] أُنشئت أصول الدومين في " + DomainFolder);
        }

        private static void CreateStructureConfig()
        {
            string path = $"{DomainFolder}/ArmyStructureConfig.asset";
            var config = AssetDatabase.LoadAssetAtPath<ArmyStructureConfig>(path);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<ArmyStructureConfig>();
                AssetDatabase.CreateAsset(config, path);
            }
            EditorUtility.SetDirty(config);
            Selection.activeObject = config;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            string leaf = Path.GetFileName(path);
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent ?? "Assets", leaf);
        }
    }
}

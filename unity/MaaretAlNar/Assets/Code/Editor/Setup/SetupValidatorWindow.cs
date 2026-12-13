using System;
using System.Text;
using MaN.Domain.Definitions;
using MaN.Domain.Services;
using MaN.Map.Runtime;
using MaN.Setup.Model;
using MaN.Setup.Services;
using UnityEditor;
using UnityEngine;

namespace MaN.Editor.Setup
{
    /// <summary>
    /// نافذة محرر: تشغيل الإعداد كاملًا بلا مشهد (Headless) — تُنشئ حالة، تُولّد الجيشين،
    /// تُجمّع السيناريو، وتطبع تقريرًا مفصّلًا.
    ///
    /// الفائدة: اختبار الطبقة كاملة في المحرر بدون Play، وتشخيص أي مشكلة إعداد
    /// (قوالب مفقودة/ميزانية غير كافية/تجارك) بسرعة.
    ///
    /// المسار: MaN → Phase 3 → Setup Validator
    /// </summary>
    public sealed class SetupValidatorWindow : EditorWindow
    {
        private SetupState _state;
        private Vector2 _scroll;
        private string _report = "";
        private int _tab;

        private static readonly string[] TabNames = { "الملخص", "التقرير الكامل", "JSON" };

        [MenuItem("MaN/Phase 3/Setup Validator", priority = 22)]
        public static void Open()
        {
            var window = GetWindow<SetupValidatorWindow>("Setup Validator");
            window.minSize = new Vector2(560, 520);
            window.Initialize();
        }

        private void Initialize()
        {
            _state ??= SetupState.CreateDefault();
            RunValidation();
        }

        private void OnGUI()
        {
            DrawToolbar();

            _tab = GUILayout.Toolbar(_tab, TabNames);
            EditorGUILayout.Space();

            _scroll = EditorGUILayout.BeginScrollView(_scroll);

            switch (_tab)
            {
                case 0: DrawSummary(); break;
                case 1: DrawReport(); break;
                default: DrawJson(); break;
            }

            EditorGUILayout.EndScrollView();
        }

        private void DrawToolbar()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);

            if (GUILayout.Button("إعادة توليد", EditorStyles.toolbarButton, GUILayout.Width(90)))
                RunValidation();

            if (GUILayout.Button("افتح مشهد الإعداد", EditorStyles.toolbarButton, GUILayout.Width(130)))
                SetupSceneBuilder.OpenSetupScene();

            GUILayout.FlexibleSpace();
            GUILayout.Label($"Map: {_state.MapDefinitionId}", EditorStyles.miniLabel);
            EditorGUILayout.EndHorizontal();
        }

        private void DrawSummary()
        {
            if (_state == null)
            {
                EditorGUILayout.HelpBox("لا توجد حالة.", MessageType.Warning);
                return;
            }

            EditorGUILayout.LabelField("الساحة", _state.MapDefinitionId, EditorStyles.boldLabel);
            EditorGUILayout.LabelField("الوضع", _state.Mode.ToString());
            EditorGUILayout.Space();

            EditorGUILayout.LabelField("القوة الزرقاء", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("الاستراتيجية", StrategyDoctrine.DisplayName(_state.BlueStrategy));
            EditorGUILayout.LabelField("الميزانية", $"{_state.BlueBudget:N0}");
            EditorGUILayout.LabelField("البذرة", _state.BlueSeed.ToString());

            if (_state.ArmiesGenerated)
            {
                EditorGUILayout.LabelField("التكلفة", $"{_state.BlueArmy.ComputedCost:N0}");
                EditorGUILayout.LabelField("الأفراد", $"{_state.BlueArmy.TotalPersonnel:N0}");
                EditorGUILayout.LabelField("الفصائل",
                    $"{_state.BlueArmy.NodesAt(EchelonType.Platoon).Count():N0}");
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("القوة الحمراء", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("الاستراتيجية", StrategyDoctrine.DisplayName(_state.RedStrategy));
            EditorGUILayout.LabelField("الميزانية", $"{_state.RedBudget:N0}");

            if (_state.ArmiesGenerated)
            {
                EditorGUILayout.LabelField("التكلفة", $"{_state.RedArmy.ComputedCost:N0}");
                EditorGUILayout.LabelField("الأفراد", $"{_state.RedArmy.TotalPersonnel:N0}");
                EditorGUILayout.LabelField("الفصائل",
                    $"{_state.RedArmy.NodesAt(EchelonType.Platoon).Count():N0}");
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("البيئة", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("الوصف", _state.Environment.Describe(), EditorStyles.wordWrappedLabel);

            EditorGUILayout.Space();
            if (GUILayout.Button("تعديل الساحة/الاستراتيجية/الميزانية"))
            {
                _state.SetStrategies(
                    _state.BlueStrategy == StrategyType.FullAssault
                        ? StrategyType.Envelopment
                        : StrategyType.FullAssault,
                    _state.RedStrategy);
                _state.SetBudget(_state.BlueBudget + 2000, _state.RedBudget + 2000);
                RunValidation();
            }
        }

        private void DrawReport()
        {
            EditorGUILayout.TextArea(_report, EditorStyles.textArea, GUILayout.ExpandHeight(true));
        }

        private void DrawJson()
        {
            if (_state == null) return;

            string json = _state.ToJson();
            EditorGUILayout.TextArea(json, EditorStyles.textArea, GUILayout.ExpandHeight(true));
        }

        // ─────────────────────────────────────────────────────────────
        //  التشغيل
        // ─────────────────────────────────────────────────────────────

        private void RunValidation()
        {
            _report = BuildReport();
            Repaint();
        }

        private string BuildReport()
        {
            var sb = new StringBuilder();

            var structure = AssetDatabase.LoadAssetAtPath<ArmyStructureConfig>(
                "Assets/_Project/Data/Domain/ArmyStructureConfig.asset");
            var registry = AssetDatabase.LoadAssetAtPath<MapRegistry>(
                "Assets/_Project/Data/Map/MapRegistry.asset");

            sb.AppendLine("═══════════ تقرير إعداد المعركة (المرحلة 3) ═══════════");
            sb.AppendLine($"التاريخ: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine();

            if (structure == null)
            {
                sb.AppendLine("✕ ArmyStructureConfig مفقود — نفّذ MaN → Phase 2 → Create Domain Assets.");
                return sb.ToString();
            }

            sb.AppendLine($"✓ ArmyStructureConfig: {structure.name}");
            sb.AppendLine($"✓ MapRegistry: {(registry != null ? registry.name : "مفقود")}");

            var catalog = BattlefieldCatalog.Build(registry);
            sb.AppendLine($"✓ الساحات: {catalog.Count}");
            foreach (var entry in catalog.Entries)
                sb.AppendLine($"    • {entry.Id} — {entry.DisplayName} ({entry.WidthKm:F0}×{entry.DepthKm:F0} كم)");

            if (catalog.Count == 0)
            {
                sb.AppendLine("✕ لا ساحات — نفّذ MaN → Phase 1 → Create Yemen Map Assets.");
                return sb.ToString();
            }

            _state.MapDefinitionId = catalog.Default.Id;
            var anchor = catalog.Default.Definition.Anchor;

            sb.AppendLine();
            sb.AppendLine("── الجيشان ──");
            try
            {
                _state.GenerateArmies(structure, ResolveTemplate);
                sb.AppendLine($"✓ الزرقاء: {_state.BlueArmy.ComputedCost:N0}/{_state.BlueBudget:N0} نقطة، " +
                              $"{_state.BlueArmy.TotalPersonnel:N0} فرد، " +
                              $"{_state.BlueArmy.NodesAt(EchelonType.Platoon).Count()} فصيل");
                sb.AppendLine($"✓ الحمراء: {_state.RedArmy.ComputedCost:N0}/{_state.RedBudget:N0} نقطة، " +
                              $"{_state.RedArmy.TotalPersonnel:N0} فرد، " +
                              $"{_state.RedArmy.NodesAt(EchelonType.Platoon).Count()} فصيل");
            }
            catch (InsufficientBudgetException ex)
            {
                sb.AppendLine($"✕ {ex.Message}");
                return sb.ToString();
            }
            catch (Exception ex)
            {
                sb.AppendLine($"✕ {ex.GetType().Name}: {ex.Message}");
                return sb.ToString();
            }

            sb.AppendLine();
            sb.AppendLine("── التحقق ──");
            var report = new BudgetValidator(structure).ValidateScenario(_state.BlueArmy, _state.RedArmy);
            sb.AppendLine($"errors={report.HasErrors} warnings={report.HasWarnings}");
            foreach (var issue in report.Issues)
                sb.AppendLine($"    {issue}");

            sb.AppendLine();
            sb.AppendLine("── بناء السيناريو ──");
            var assembler = new ScenarioAssembler(structure);
            var result = assembler.Assemble(_state, anchor, ResolveTemplate);

            if (result.Succeeded)
            {
                sb.AppendLine($"✓ نجح: {result.Scenario.DisplayName}");
                sb.AppendLine($"    {result.Scenario.Description}");
                if (!string.IsNullOrEmpty(result.Warning))
                    sb.AppendLine($"    ⚠ {result.Warning}");

                sb.AppendLine();
                sb.AppendLine("── JSON (مختصر) ──");
                string json = result.Scenario.ToJson();
                sb.AppendLine(json.Length > 1200 ? json.Substring(0, 1200) + "…" : json);
            }
            else
            {
                sb.AppendLine($"✕ فشل: {result.Error}");
            }

            return sb.ToString();
        }

        private static UnitTemplate ResolveTemplate(string templateId)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:UnitTemplate"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var template = AssetDatabase.LoadAssetAtPath<UnitTemplate>(path);
                if (template != null && template.Id == templateId) return template;
            }

            return null;
        }
    }
}

using System.Linq;
using MaN.Domain.Definitions;
using MaN.Domain.Model;
using MaN.Domain.Services;
using MaN.Setup.Model;
using MaN.Setup.Services;
using UnityEngine.UIElements;

namespace MaN.Setup.UI
{
    /// <summary>
    /// الخطوة 7 (المراجعة) — ملخص كل الاختيارات + التحقق النهائي + شجرة الجيشين
    /// + زر البدء الحقيقي.
    ///
    /// هذه الصفحة هي **بوابة الجودة**: لا يمكن بدء المعركة إلا بعد نجاح كل الفحوص.
    /// </summary>
    public sealed class ReviewStepPage : SetupWizardController.ISetupStepPage
    {
        private SetupWizardController.StepContext _context;
        private VisualElement _checksContainer;

        public void Attach(SetupWizardController.StepContext context)
        {
            _context = context;
            Build();
        }

        private void Build()
        {
            var container = _context.Container;
            container.Clear();

            var state = _context.Session.State;
            var session = _context.Session;

            container.Add(SetupUiFactory.SectionTitle("✓ · المراجعة والبدء"));
            container.Add(SetupUiFactory.SectionHint(
                "راجع الإعدادات. زر «بدء المعركة» يفعّل البناء الفعلي للجيشين والتحقق النهائي."));

            // ملخص الاختيارات
            container.Add(SetupUiFactory.SubsectionTitle("الملخص"));
            container.Add(SetupUiFactory.StatGrid(
                ("الساحة", state.MapDefinitionId, null),
                ("الزرقاء", StrategyDoctrine.DisplayName(state.BlueStrategy), null),
                ("الحمراء", StrategyDoctrine.DisplayName(state.RedStrategy), null),
                ("الميزانية", $"{state.BlueBudget:N0} / {state.RedBudget:N0}", null),
                ("الأهداف", $"{state.Objectives.Count}", null),
                ("شروط النصر", $"{state.VictoryRules.Count}", null)));

            // التحقق
            container.Add(SetupUiFactory.SubsectionTitle("التحقق"));
            _checksContainer = new VisualElement();
            container.Add(_checksContainer);
            RefreshChecks();

            // توليد وإحصاءات
            if (!state.ArmiesGenerated)
            {
                var generateButton = new Button(() =>
                {
                    if (!_context.Controller.TryGenerate()) return;
                    _context.Changed();
                    Build();
                })
                {
                    text = "⚙ توليد الجيشين الآن"
                };
                generateButton.AddToClassList("footer-button");
                generateButton.AddToClassList("footer-button-primary");
                container.Add(generateButton);
            }
            else
            {
                BuildArmySummary(container, state.BlueArmy, "الزرقاء");
                BuildArmySummary(container, state.RedArmy, "الحمراء");
            }

            // شروط النصر
            container.Add(SetupUiFactory.SubsectionTitle("شروط النصر"));
            foreach (var rule in state.VictoryRules)
                container.Add(SetupUiFactory.CheckRow("▸", rule.Describe(), null));

            // تحذير
            if (!string.IsNullOrEmpty(session.LastWarning))
            {
                container.Add(SetupUiFactory.CheckRow("⚠", session.LastWarning, "warn"));
            }
        }

        private void RefreshChecks()
        {
            _checksContainer.Clear();

            var state = _context.Session.State;
            var structure = _context.Session.Structure;

            // 1) الهيكل
            if (structure != null)
                _checksContainer.Add(Check(structure.IsValid(out _), "إعداد الهيكل صالح"));
            else
                _checksContainer.Add(Check(false, "إعداد الهيكل مفقود"));

            // 2) الجيشان مولّدان
            _checksContainer.Add(Check(state.ArmiesGenerated, "الجيشان مولّدان"));

            // 3) الميزانية
            if (state.ArmiesGenerated && structure != null)
            {
                var validator = new BudgetValidator(structure);
                var report = validator.ValidateScenario(state.BlueArmy, state.RedArmy);

                _checksContainer.Add(Check(!report.HasErrors, "لا أخطاء في الميزانية/الهيكل"));

                foreach (var issue in report.Issues.Take(8))
                {
                    string tone = issue.Severity == BudgetValidator.Severity.Error ? "bad"
                        : issue.Severity == BudgetValidator.Severity.Warning ? "warn"
                        : "ok";

                    _checksContainer.Add(SetupUiFactory.CheckRow(
                        issue.Severity == BudgetValidator.Severity.Error ? "✕"
                        : issue.Severity == BudgetValidator.Severity.Warning ? "⚠"
                        : "ℹ",
                        issue.Message,
                        tone));
                }
            }

            // 4) البيئة
            var env = state.Environment;
            _checksContainer.Add(Check(env.IsValid(out _), "ظروف البيئة صالحة"));
        }

        private static VisualElement Check(bool ok, string text)
        {
            return SetupUiFactory.CheckRow(ok ? "✓" : "✕", text, ok ? "ok" : "bad");
        }

        private void BuildArmySummary(VisualElement container, ArmyModel army, string color)
        {
            if (army == null) return;

            container.Add(SetupUiFactory.SubsectionTitle($"الجيش {color}"));

            container.Add(SetupUiFactory.StatGrid(
                ("الألوية", $"{army.Root.Children.Count:N0}", null),
                ("الكتائب", $"{army.NodesAt(EchelonType.Battalion).Count():N0}", null),
                ("السرايا", $"{army.NodesAt(EchelonType.Company).Count():N0}", null),
                ("الفصائل", $"{army.NodesAt(EchelonType.Platoon).Count():N0}", null),
                ("الأفراد", $"{army.TotalPersonnel:N0}", null),
                ("التكلفة", $"{army.ComputedCost:N0} / {army.BudgetPoints:N0}", null)));

            // شجرة مختصرة (أول 12 عقدة)
            var tree = new VisualElement();
            tree.AddToClassList("army-tree");

            foreach (var node in army.AllNodes.Take(12))
            {
                var row = new VisualElement();
                row.AddToClassList("tree-row");

                var indent = new VisualElement();
                indent.style.width = node.Depth * 14;

                var echelon = new Label(EchelonLabel(node.Echelon));
                echelon.AddToClassList("tree-echelon");

                var name = new Label(node.Name);
                name.AddToClassList("tree-name");

                var strength = new Label($"{node.Personnel.Total:N0}");
                strength.AddToClassList("tree-strength");

                row.Add(indent);
                row.Add(echelon);
                row.Add(name);
                row.Add(strength);
                tree.Add(row);
            }

            container.Add(tree);
        }

        private static string EchelonLabel(EchelonType echelon) => echelon switch
        {
            EchelonType.Army => "جيش",
            EchelonType.Corps => "فيلق",
            EchelonType.Division => "فرقة",
            EchelonType.Brigade => "لواء",
            EchelonType.Battalion => "كتيبة",
            EchelonType.Company => "سرية",
            EchelonType.Platoon => "فصيل",
            EchelonType.Squad => "قسم",
            _ => echelon.ToString()
        };

        public void Detach() => _checksContainer = null;

        public bool CanAdvance(out string reason)
        {
            reason = null;
            return true;
        }

        public void OnLeaving(SetupWizardController.StepContext context) { }
    }
}

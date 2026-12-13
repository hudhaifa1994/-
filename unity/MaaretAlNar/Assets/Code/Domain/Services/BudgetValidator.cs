using System;
using System.Collections.Generic;
using System.Text;
using MaN.Domain.Definitions;
using MaN.Domain.Model;

namespace MaN.Domain.Services
{
    /// <summary>
    /// فاليديتور الميزانية والهيكل (المرحلة 2، يُستخدم في المرحلة 3).
    ///
    /// يتحقق من:
    ///   1. حدود الهيكل التنظيمي (عدد الألوية/الكتائب/السرايا/الفصائل).
    ///   2. الميزانية (التكلفة ≤ المخصص، مع تحذير/خطأ).
    ///   3. التوازن بين الجيشين (≤ 15% فرق).
    ///   4. قواعد الجاهزية (readiness/supply/morale).
    ///
    /// التصميم: نقي (بدون Unity APIs) — قابل للاختبار كليًا.
    /// </summary>
    public sealed class BudgetValidator
    {
        public enum Severity
        {
            Info = 0,
            Warning = 1,
            Error = 2
        }

        public sealed class Issue
        {
            public Severity Severity { get; }
            public string Code { get; }
            public string Message { get; }
            public string Context { get; }

            public Issue(Severity severity, string code, string message, string context = "")
            {
                Severity = severity;
                Code = code;
                Message = message;
                Context = context;
            }

            public override string ToString() =>
                $"[{Severity}] {Code}: {Message}" + (string.IsNullOrEmpty(Context) ? "" : $" ({Context})");
        }

        public sealed class ValidationReport
        {
            public List<Issue> Issues { get; } = new();
            public bool HasErrors { get; private set; }
            public bool HasWarnings { get; private set; }

            public void Add(Issue issue)
            {
                if (issue == null) return;
                Issues.Add(issue);
                if (issue.Severity == Severity.Error) HasErrors = true;
                if (issue.Severity == Severity.Warning) HasWarnings = true;
            }

            public string ToSummaryString()
            {
                var sb = new StringBuilder();
                sb.AppendLine($"Validation: {Issues.Count} issues (errors={HasErrors}, warnings={HasWarnings})");
                foreach (var issue in Issues) sb.AppendLine(" - " + issue);
                return sb.ToString();
            }
        }

        private readonly ArmyStructureConfig _structure;

        public BudgetValidator(ArmyStructureConfig structure)
        {
            _structure = structure ?? throw new ArgumentNullException(nameof(structure));
        }

        // ─────────────────────────────────────────────────────────────
        //  التحقق الرئيسي
        // ─────────────────────────────────────────────────────────────

        public ValidationReport ValidateArmy(ArmyModel army)
        {
            if (army == null) throw new ArgumentNullException(nameof(army));

            var report = new ValidationReport();

            // 1) البنية الهرمية
            if (!army.IsValidEchelonStructure(out string structureError))
                report.Add(new Issue(Severity.Error, "TREE_STRUCTURE", structureError));

            // 2) الألوية
            int brigadeCount = army.Root.Children.Count;
            if (brigadeCount < _structure.MinBrigades)
                report.Add(new Issue(Severity.Error, "BRIGADES_MIN",
                    $"عدد الألوية ({brigadeCount}) أقل من الحد الأدنى ({_structure.MinBrigades})."));
            else if (brigadeCount > _structure.MaxBrigades)
                report.Add(new Issue(Severity.Error, "BRIGADES_MAX",
                    $"عدد الألوية ({brigadeCount}) أكبر من الحد الأقصى ({_structure.MaxBrigades})."));

            // 3) الكتائب لكل لواء
            foreach (var brigade in army.Root.Children)
            {
                ValidateChildrenCount(brigade, "BATTALIONS",
                    _structure.MinBattalionsPerBrigade, _structure.MaxBattalionsPerBrigade, report);

                foreach (var battalion in brigade.Children)
                {
                    ValidateChildrenCount(battalion, "COMPANIES",
                        _structure.MinCompaniesPerBattalion, _structure.MaxCompaniesPerBattalion, report);

                    foreach (var company in battalion.Children)
                    {
                        ValidateChildrenCount(company, "PLATOONS",
                            _structure.MinPlatoonsPerCompany, _structure.MaxPlatoonsPerCompany, report);
                    }
                }
            }

            // 4) الجاهزية والميزانية لكل وحدة
            long computed = army.RecomputeCost();
            foreach (var node in army.AllNodes)
            {
                if (node.Echelon == EchelonType.Army) continue;

                if (node.Readiness < _structure.MinimumReadinessToStart)
                    report.Add(new Issue(Severity.Warning, "LOW_READINESS",
                        $"الوحدة {node.Id} جاهزيتها ({node.Readiness:F0}) أقل من الحد الأدنى.",
                        node.Name));

                if (node.Supply < _structure.MinimumSupplyToStart)
                    report.Add(new Issue(Severity.Warning, "LOW_SUPPLY",
                        $"الوحدة {node.Id} إمدادها ({node.Supply:F0}) أقل من الحد الأدنى.",
                        node.Name));

                if (node.Morale < _structure.MinimumMoraleToStart)
                    report.Add(new Issue(Severity.Warning, "LOW_MORALE",
                        $"الوحدة {node.Id} معنوياتها ({node.Morale:F0}) أقل من الحد الأدنى.",
                        node.Name));
            }

            // 5) الميزانية
            if (computed > army.BudgetPoints)
            {
                report.Add(new Issue(Severity.Error, "BUDGET_EXCEEDED",
                    $"تكلفة الجيش ({computed}) تتجاوز الميزانية ({army.BudgetPoints})."));
            }
            else
            {
                float utilization = army.BudgetPoints > 0 ? (float)computed / army.BudgetPoints : 0f;
                if (utilization < 0.5f)
                    report.Add(new Issue(Severity.Info, "BUDGET_UNDERUSED",
                        $"الجيش يستخدم {utilization:P0} فقط من الميزانية — قد يكون في وضع ضعف."));
            }

            return report;
        }

        /// <summary>التحقق من التوازن بين جيشين (≤ maxImbalancePercent).</summary>
        public ValidationReport ValidateBalance(ArmyModel armyA, ArmyModel armyB)
        {
            var report = new ValidationReport();
            if (armyA == null || armyB == null)
            {
                report.Add(new Issue(Severity.Error, "MISSING_ARMY", "يجب توفير جيشين."));
                return report;
            }

            long a = armyA.RecomputeCost();
            long b = armyB.RecomputeCost();
            long bigger = Math.Max(a, b);
            long smaller = Math.Min(a, b);

            if (bigger <= 0)
            {
                report.Add(new Issue(Severity.Warning, "EMPTY_ARMY", "جيش فارغ."));
                return report;
            }

            float imbalance = (bigger - smaller) / (float)bigger * 100f;

            if (imbalance > _structure.MaxImbalancePercent)
                report.Add(new Issue(Severity.Error, "IMBALANCE_ERROR",
                    $"اختلال التوازن {imbalance:F1}% يتجاوز الحد ({_structure.MaxImbalancePercent}%)."));
            else if (imbalance > _structure.WarningImbalancePercent)
                report.Add(new Issue(Severity.Warning, "IMBALANCE_WARNING",
                    $"اختلال التوازن {imbalance:F1}% يتجاوز عتبة التحذير ({_structure.WarningImbalancePercent}%)."));
            else
                report.Add(new Issue(Severity.Info, "IMBALANCE_OK",
                    $"التوازن مقبول: {imbalance:F1}%."));

            return report;
        }

        /// <summary>التحقق الشامل لجيشين ودمج التقارير.</summary>
        public ValidationReport ValidateScenario(ArmyModel friendly, ArmyModel hostile)
        {
            var merged = new ValidationReport();

            foreach (var issue in ValidateArmy(friendly).Issues)
                merged.Add(issue);

            foreach (var issue in ValidateArmy(hostile).Issues)
                merged.Add(issue);

            foreach (var issue in ValidateBalance(friendly, hostile).Issues)
                merged.Add(issue);

            return merged;
        }

        private void ValidateChildrenCount(
            ArmyNode parent, string codePrefix, int min, int max, ValidationReport report)
        {
            int count = parent.Children.Count;

            if (count < min)
                report.Add(new Issue(Severity.Error, $"{codePrefix}_MIN",
                    $"{parent.Id}: عدد الأبناء ({count}) أقل من {min}.", parent.Name));
            else if (count > max)
                report.Add(new Issue(Severity.Error, $"{codePrefix}_MAX",
                    $"{parent.Id}: عدد الأبناء ({count}) أكبر من {max}.", parent.Name));
        }
    }
}

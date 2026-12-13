using System;
using System.Collections.Generic;
using System.Linq;
using MaN.Domain.Definitions;

namespace MaN.Domain.Model
{
    /// <summary>
    /// جيش كامل: جذر شجرة + استراتيجية + ميزانية + انتماء.
    ///
    /// الفرق عن ArmyNode: ArmyModel هو الحاوية عالية المستوى (معرّف/اسم/استراتيجية/سجل قرارات)،
    /// بينما ArmyNode هو أي عقدة تنظيمية. جذر الشجرة هو ArmyNode من نوع Army.
    /// </summary>
    public sealed class ArmyModel
    {
        public string Id { get; }
        public string DisplayName { get; }
        public Affiliation Affiliation { get; }
        public StrategyType Strategy { get; private set; }
        public StrategyType FallbackStrategy { get; private set; }
        public bool IsPlayerControlled { get; }

        public ArmyNode Root { get; }

        /// <summary>الميزانية المخصصة (نقاط).</summary>
        public int BudgetPoints { get; }

        /// <summary>التكلفة المحسوبة (تُحدّث عند إعادة الحساب).</summary>
        public long ComputedCost { get; private set; }

        /// <summary>سجل قرارات استراتيجية (للـ AAR).</summary>
        public List<DecisionRecord> DecisionLog { get; } = new();

        /// <summary>التوقيت الحالي للمعركة (يُدار من SimulationClock لاحقًا).</summary>
        public TimeSpan ElapsedGameTime { get; set; } = TimeSpan.Zero;

        public ArmyModel(
            string id,
            string displayName,
            Affiliation affiliation,
            StrategyType strategy,
            int budgetPoints,
            bool isPlayerControlled = false)
        {
            if (string.IsNullOrWhiteSpace(id))
                throw new ArgumentException("ArmyModel.id مطلوب.", nameof(id));
            if (budgetPoints < 0)
                throw new ArgumentOutOfRangeException(nameof(budgetPoints));

            Id = id;
            DisplayName = displayName ?? id;
            Affiliation = affiliation;
            Strategy = strategy;
            FallbackStrategy = strategy;
            BudgetPoints = budgetPoints;
            IsPlayerControlled = isPlayerControlled;

            Root = new ArmyNode(
                id: $"{id}-root",
                name: displayName ?? "Army",
                echelon: EchelonType.Army,
                role: UnitRole.Headquarters,
                affiliation: affiliation);
        }

        public void SetStrategy(StrategyType strategy) => Strategy = strategy;
        public void SetFallbackStrategy(StrategyType strategy) => FallbackStrategy = strategy;

        /// <summary>يُعيد حساب التكلفة الكلية من الشجرة.</summary>
        public long RecomputeCost()
        {
            ComputedCost = Root.ComputeBudgetCost();
            return ComputedCost;
        }

        /// <summary>الفارق بين الميزانية والتكلفة (موجب = متبقي).</summary>
        public long RemainingBudget => BudgetPoints - ComputedCost;

        /// <summary>نسبة الاستهلاك (0..1+).</summary>
        public float BudgetUtilization => BudgetPoints > 0 ? (float)ComputedCost / BudgetPoints : 0f;

        /// <summary>يضيف قرارًا إلى السجل.</summary>
        public void LogDecision(DecisionRecord decision)
        {
            if (decision == null) throw new ArgumentNullException(nameof(decision));
            decision.AtGameTime = ElapsedGameTime;
            DecisionLog.Add(decision);
        }

        /// <summary>كل عقد الألوية.</summary>
        public IEnumerable<ArmyNode> Brigades => Root.Children;

        /// <summary>كل العقد في الجيش DFS.</summary>
        public IEnumerable<ArmyNode> AllNodes => Root.TraverseDepthFirst();

        /// <summary>العقد عند مستوى محدد.</summary>
        public IEnumerable<ArmyNode> NodesAt(EchelonType echelon) => Root.NodesAtEchelon(echelon);

        /// <summary>إجمالي الأفراد.</summary>
        public int TotalPersonnel => Root.TotalPersonnelInTree;

        /// <summary>إجمالي العقد.</summary>
        public int TotalNodes => Root.NodeCountInTree;

        /// <summary>متوسط المعنويات المرجّح بالقوة.</summary>
        public float WeightedMorale
        {
            get
            {
                long totalWeight = 0;
                double sum = 0;
                // الأوراق فقط (الفصائل) — الأب قيمته متوسط أبنائه، فوزنه معهم ازدواج حساب
                foreach (var node in AllNodes)
                {
                    if (node.Children.Count > 0) continue;
                    int weight = Math.Max(1, node.Personnel.Total);
                    sum += node.Morale * weight;
                    totalWeight += weight;
                }
                return totalWeight > 0 ? (float)(sum / totalWeight) : 0f;
            }
        }

        /// <summary>متوسط الإمداد المرجّح.</summary>
        public float WeightedSupply
        {
            get
            {
                long totalWeight = 0;
                double sum = 0;
                foreach (var node in AllNodes)
                {
                    if (node.Children.Count > 0) continue;
                    int weight = Math.Max(1, node.Personnel.Total);
                    sum += node.Supply * weight;
                    totalWeight += weight;
                }
                return totalWeight > 0 ? (float)(sum / totalWeight) : 0f;
            }
        }

        public bool IsValid(out string error)
        {
            if (Root == null)
            {
                error = "ArmyModel.root مفقود.";
                return false;
            }

            if (!IsValidEchelonStructure(out error))
                return false;

            if (!Root.IsValid(out error))
                return false;

            return true;
        }

        /// <summary>
        /// تحقق هرمي: ألوية ضمن الحدود، كتائب ضمن الحدود، إلخ.
        /// </summary>
        public bool IsValidEchelonStructure(out string error)
        {
            // الجذر army
            if (Root.Echelon != EchelonType.Army)
            {
                error = "جذر الشجرة يجب أن يكون Army.";
                return false;
            }

            foreach (var brigade in Root.Children)
            {
                if (brigade.Echelon != EchelonType.Brigade)
                {
                    error = $"ابن الجيش يجب أن يكون Brigade، وجدنا {brigade.Echelon} في {brigade.Id}.";
                    return false;
                }

                foreach (var battalion in brigade.Children)
                {
                    if (battalion.Echelon != EchelonType.Battalion)
                    {
                        error = $"ابن اللواء يجب أن يكون Battalion، وجدنا {battalion.Echelon} في {battalion.Id}.";
                        return false;
                    }

                    foreach (var company in battalion.Children)
                    {
                        if (company.Echelon != EchelonType.Company)
                        {
                            error = $"ابن الكتيبة يجب أن يكون Company، وجدنا {company.Echelon} في {company.Id}.";
                            return false;
                        }

                        foreach (var platoon in company.Children)
                        {
                            if (platoon.Echelon != EchelonType.Platoon)
                            {
                                error = $"ابن السرية يجب أن يكون Platoon، وجدنا {platoon.Echelon} في {platoon.Id}.";
                                return false;
                            }
                        }
                    }
                }
            }

            error = null;
            return true;
        }
    }

    /// <summary>سجل قرار استراتيجي (يُستخدم في AAR).</summary>
    public sealed class DecisionRecord
    {
        public string Id { get; }
        public string Actor { get; }
        public string Summary { get; }
        public string Reasoning { get; }
        public TimeSpan AtGameTime { get; set; }
        public string PositionalContext { get; }

        public DecisionRecord(string id, string actor, string summary, string reasoning, string positionalContext = "")
        {
            Id = id;
            Actor = actor;
            Summary = summary;
            Reasoning = reasoning;
            PositionalContext = positionalContext;
        }

        public override string ToString() => $"[{AtGameTime:hh\\:mm\\:ss}] {Actor}: {Summary}";
    }
}

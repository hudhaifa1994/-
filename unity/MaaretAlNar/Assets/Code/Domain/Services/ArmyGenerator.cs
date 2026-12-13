using System;
using System.Collections.Generic;
using System.Linq;
using MaN.Domain.Definitions;
using MaN.Domain.Model;

namespace MaN.Domain.Services
{
    /// <summary>
    /// استثناء صريح: الميزانية لا تكفي الحد الأدنى للهيكل التنظيمي.
    /// يُرمى بدلًا من بناء جيش يتجاوز الميزانية بصمت.
    /// </summary>
    public sealed class InsufficientBudgetException : InvalidOperationException
    {
        public long Required { get; }
        public long Available { get; }

        public InsufficientBudgetException(long required, long available)
            : base($"الميزانية غير كافية: الحد الأدنى للهيكل يكلّف {required} نقطة، المتاح {available}.")
        {
            Required = required;
            Available = available;
        }
    }

    /// <summary>
    /// مُولِّد شجرة جيش كاملة من قوالب وأرقام عشوائية متحكّم بها (Seed).
    ///
    /// الخصائص:
    ///   1. **حتمي**: نفس Seed + نفس القوالب = نفس الشجرة بالضبط.
    ///   2. **محترم للميزانية**: يبني الحد الأدنى للهيكل ثم يوسّع تدريجيًا
    ///      (فصائل ← سرايا ← كتائب) حتى ينفد المال أو تُبلَغ الحدود القصوى.
    ///      النسخة السابقة كانت تتجاهل الميزانية تمامًا وتنتج ~51,000 نقطة في ميزانية 10,000.
    ///   3. **محترم للهيكل**: لا يخرج عن <see cref="ArmyStructureConfig"/>.
    ///
    /// المراحل (M):
    ///   M1 — الحد الأدنى: Min×Min×Min×Min بقالب الفصيل الأساسي.
    ///   M2 — توسيع الفصائل دوريًا حتى MaxPlatoonsPerCompany.
    ///   M3 — إضافة سرايا للكتائب التي لم تبلغ الحد الأقصى، ثم توسيع فصائلها.
    ///   M4 — إضافة كتائب للألوية التي لم تبلغ الحد الأقصى (نادرة).
    ///
    /// التكلفة من <see cref="UnitTemplate.TotalBudgetCost"/> (بشري + أسلحة + ذخيرة).
    /// </summary>
    public sealed class ArmyGenerator
    {
        public sealed class Options
        {
            public int Seed = 12345;
            public int BudgetPoints = 10000;
            public StrategyType Strategy = StrategyType.DefenseInDepth;
            public Affiliation Affiliation = Affiliation.Friendly;
            public bool IsPlayerControlled = false;
            public string ArmyName = "القوة المولّدة";

            /// <summary>قالب الفصيل الأساسي (مشاة/ميكا/مدرعات) — إلزامي.</summary>
            public UnitTemplate PrimaryPlatoonTemplate;

            /// <summary>قوالب داعمة تُمنح احتماليًا لبعض الفصائل (مدفعية/استطلاع/إمداد…).</summary>
            public List<UnitTemplate> SupportTemplates = new();

            /// <summary>احتمال أن يأخذ الفصيل قالبًا داعمًا في مرحلة التوسيع (0..1).</summary>
            public float SupportTemplateChance = 0.2f;

            /// <summary>فرض سقف الميزانية (false للاختبارات فقط: يبني حتى الحد الأقصى للهيكل).</summary>
            public bool EnforceBudget = true;

            public int MinimumPlatoonsPerCompany = 2;
            public int MaxPlatoonsPerCompany = 4;
            public int MaxCompaniesPerBattalion = 5;
            public int MaxBattalionsPerBrigade = 5;
            public int MaxBrigades = 6;

            /// <summary>توزيع عشوائي للحالة ثم اشتقاق تصاعدي للقادة.</summary>
            public bool RandomizeState = true;
        }

        private readonly ArmyStructureConfig _structure;

        public ArmyGenerator(ArmyStructureConfig structure)
        {
            _structure = structure ?? throw new ArgumentNullException(nameof(structure));
        }

        // ─────────────────────────────────────────────────────────────
        //  التوليد
        // ─────────────────────────────────────────────────────────────

        public ArmyModel Generate(Options options)
        {
            if (options == null) throw new ArgumentNullException(nameof(options));
            if (options.PrimaryPlatoonTemplate == null)
                throw new ArgumentException("PrimaryPlatoonTemplate مطلوب.", nameof(options));
            if (options.BudgetPoints < 0)
                throw new ArgumentException("BudgetPoints لا يمكن أن يكون سالبًا.", nameof(options));

            var random = new Random(options.Seed);
            var budget = new Budget(options.EnforceBudget ? options.BudgetPoints : long.MaxValue);

            var army = new ArmyModel(
                id: "army-" + options.Seed.ToString("X8"),
                displayName: options.ArmyName,
                affiliation: options.Affiliation,
                strategy: options.Strategy,
                budgetPoints: options.BudgetPoints,
                isPlayerControlled: options.IsPlayerControlled);

            long primaryCost = options.PrimaryPlatoonTemplate.TotalBudgetCost;

            int minBrigades = Math.Max(1, _structure.MinBrigades);
            int minBattalions = Math.Max(1, _structure.MinBattalionsPerBrigade);
            int minCompanies = Math.Max(1, _structure.MinCompaniesPerBattalion);
            int minPlatoons = Math.Max(1, _structure.MinPlatoonsPerCompany);

            long minRequired = (long)minBrigades * minBattalions * minCompanies * minPlatoons * primaryCost;
            if (!budget.CanAfford(minRequired))
                throw new InsufficientBudgetException(minRequired, options.BudgetPoints);

            // ── M1: الحد الأدنى ──
            for (int b = 0; b < minBrigades; b++)
            {
                var brigade = CreateBrigade(army, b);
                army.Root.AddChild(brigade);

                for (int n = 0; n < minBattalions; n++)
                {
                    var battalion = CreateBattalion(options, random, brigade, n);
                    brigade.AddChild(battalion);

                    for (int c = 0; c < minCompanies; c++)
                    {
                        var company = CreateCompany(battalion, c);
                        battalion.AddChild(company);

                        for (int p = 0; p < minPlatoons; p++)
                        {
                            budget.Charge(primaryCost);
                            company.AddChild(CreatePlatoon(options, random, company, p,
                                options.PrimaryPlatoonTemplate));
                        }
                    }
                }
            }

            int maxPlatoons = Math.Min(options.MaxPlatoonsPerCompany, _structure.MaxPlatoonsPerCompany);
            int maxCompanies = Math.Min(options.MaxCompaniesPerBattalion, _structure.MaxCompaniesPerBattalion);
            int maxBattalions = Math.Min(options.MaxBattalionsPerBrigade, _structure.MaxBattalionsPerBrigade);

            // ── M2: توسيع الفصائل ──
            ExpandPlatoons(army, options, random, budget, maxPlatoons);

            long companyFloor = (long)minPlatoons * primaryCost;

            // ── M3: سرايا إضافية ──
            ExpandCompanies(army, options, random, budget, maxCompanies, maxPlatoons, primaryCost);

            // ── M4: كتائب إضافية ──
            long battalionFloor = (long)minCompanies * companyFloor;
            bool addedBattalion = true;

            while (addedBattalion && budget.CanAfford(battalionFloor))
            {
                addedBattalion = false;

                foreach (var brigade in army.Root.Children)
                {
                    if (brigade.Children.Count >= maxBattalions) continue;
                    if (!budget.CanAfford(battalionFloor)) break;

                    var battalion = CreateBattalion(options, random, brigade, brigade.Children.Count);
                    brigade.AddChild(battalion);

                    for (int c = 0; c < minCompanies; c++)
                    {
                        var company = CreateCompany(battalion, c);
                        battalion.AddChild(company);

                        for (int p = 0; p < minPlatoons; p++)
                        {
                            budget.Charge(primaryCost);
                            company.AddChild(CreatePlatoon(options, random, company, p,
                                options.PrimaryPlatoonTemplate));
                        }
                    }

                    addedBattalion = true;
                }

                if (addedBattalion)
                    ExpandPlatoons(army, options, random, budget, maxPlatoons);
            }

            // ── M5: ألوية إضافية ──
            int maxBrigades = Math.Min(options.MaxBrigades, _structure.MaxBrigades);
            long brigadeFloor = (long)minBattalions * battalionFloor;

            while (army.Root.Children.Count < maxBrigades && budget.CanAfford(brigadeFloor))
            {
                var brigade = CreateBrigade(army, army.Root.Children.Count);
                army.Root.AddChild(brigade);

                for (int n = 0; n < minBattalions; n++)
                {
                    var battalion = CreateBattalion(options, random, brigade, n);
                    brigade.AddChild(battalion);

                    for (int c = 0; c < minCompanies; c++)
                    {
                        var company = CreateCompany(battalion, c);
                        battalion.AddChild(company);

                        for (int p = 0; p < minPlatoons; p++)
                        {
                            budget.Charge(primaryCost);
                            company.AddChild(CreatePlatoon(options, random, company, p,
                                options.PrimaryPlatoonTemplate));
                        }
                    }
                }

                ExpandPlatoons(army, options, random, budget, maxPlatoons);
                ExpandCompanies(army, options, random, budget, maxCompanies, maxPlatoons, primaryCost);
            }

            // ── الحالة ──
            if (options.RandomizeState)
                NormalizeStates(army, random);
            else
                RollUpState(army.Root, 0);

            army.RecomputeCost();
            return army;
        }

        // ─────────────────────────────────────────────────────────────
        //  M3/M5 — توسيع السرايا
        // ─────────────────────────────────────────────────────────────

        private static void ExpandCompanies(
            ArmyModel army, Options options, Random random, Budget budget,
            int maxCompanies, int maxPlatoons, long primaryCost)
        {
            int minPlatoons = Math.Max(1, options.MinimumPlatoonsPerCompany);
            long companyFloor = (long)minPlatoons * primaryCost;

            var battalions = army.NodesAt(EchelonType.Battalion).ToList();
            Shuffle(battalions, random);

            bool addedCompany = true;
            while (addedCompany && budget.CanAfford(companyFloor))
            {
                addedCompany = false;

                foreach (var battalion in battalions)
                {
                    if (battalion.Children.Count >= maxCompanies) continue;
                    if (!budget.CanAfford(companyFloor)) break;

                    var company = CreateCompany(battalion, battalion.Children.Count);
                    battalion.AddChild(company);

                    for (int p = 0; p < minPlatoons; p++)
                    {
                        budget.Charge(primaryCost);
                        company.AddChild(CreatePlatoon(options, random, company, p,
                            options.PrimaryPlatoonTemplate));
                    }

                    addedCompany = true;
                }

                if (addedCompany)
                    ExpandPlatoons(army, options, random, budget, maxPlatoons);
            }
        }

        // ─────────────────────────────────────────────────────────────
        //  M2
        // ─────────────────────────────────────────────────────────────

        private static void ExpandPlatoons(
            ArmyModel army, Options options, Random random, Budget budget, int maxPlatoons)
        {
            var companies = army.NodesAt(EchelonType.Company)
                .Where(c => c.Children.Count < maxPlatoons)
                .ToList();

            bool added = true;
            while (added)
            {
                added = false;

                foreach (var company in companies)
                {
                    if (company.Children.Count >= maxPlatoons) continue;

                    UnitTemplate template = PickTemplate(options, random);
                    long cost = template.TotalBudgetCost;

                    if (!budget.CanAfford(cost))
                    {
                        template = options.PrimaryPlatoonTemplate;
                        cost = template.TotalBudgetCost;
                        if (!budget.CanAfford(cost)) continue;
                    }

                    budget.Charge(cost);
                    company.AddChild(CreatePlatoon(options, random, company, company.Children.Count, template));
                    added = true;
                }
            }
        }

        private static UnitTemplate PickTemplate(Options options, Random random)
        {
            if (options.SupportTemplates.Count > 0 &&
                options.SupportTemplateChance > 0f &&
                random.NextDouble() < options.SupportTemplateChance)
            {
                return options.SupportTemplates[random.Next(options.SupportTemplates.Count)];
            }

            return options.PrimaryPlatoonTemplate;
        }

        // ─────────────────────────────────────────────────────────────
        //  إنشاء العقد
        // ─────────────────────────────────────────────────────────────

        private static ArmyNode CreateBrigade(ArmyModel army, int index) =>
            new ArmyNode(
                id: $"{army.Id}-bde{index + 1:D2}",
                name: $"اللواء {index + 1}",
                echelon: EchelonType.Brigade,
                role: UnitRole.Headquarters,
                affiliation: army.Affiliation);

        private static ArmyNode CreateBattalion(
            Options options, Random random, ArmyNode parent, int index)
        {
            // الدور للعرض فقط؛ التكلفة تُحسب على الفصائل (لا SourceTemplate هنا = بلا احتساب مزدوج)
            UnitTemplate roleSource = options.SupportTemplates.Count > 0 && random.NextDouble() < 0.5
                ? options.SupportTemplates[random.Next(options.SupportTemplates.Count)]
                : options.PrimaryPlatoonTemplate;

            return new ArmyNode(
                id: $"{parent.Id}-bn{index + 1:D2}",
                name: $"الكتيبة {index + 1}",
                echelon: EchelonType.Battalion,
                role: roleSource.Role,
                affiliation: parent.Affiliation);
        }

        private static ArmyNode CreateCompany(ArmyNode parent, int index) =>
            new ArmyNode(
                id: $"{parent.Id}-co{index + 1:D2}",
                name: $"السرية {index + 1}",
                echelon: EchelonType.Company,
                role: parent.Role,
                affiliation: parent.Affiliation);

        private static ArmyNode CreatePlatoon(
            Options options, Random random, ArmyNode parent, int index, UnitTemplate template)
        {
            int nominal = Math.Max(1, template.NominalStrength);
            int variance = Math.Max(0, template.StrengthVariance);
            int actual = variance > 0
                ? Math.Max(1, nominal + random.Next(-variance, variance + 1))
                : nominal;

            var platoon = new ArmyNode(
                id: $"{parent.Id}-plt{index + 1:D2}",
                name: $"{template.DisplayName} {index + 1}",
                echelon: EchelonType.Platoon,
                role: template.Role,
                affiliation: parent.Affiliation,
                sourceTemplate: template);

            platoon.SetPersonnel(new PersonnelConfig(actual, actual));
            platoon.SetTraining(template.Training);

            foreach (var load in template.Weapons)
            {
                if (load?.Weapon == null) continue;
                int rounds = load.Weapon.MagazineSize * 10 * load.Count;
                platoon.AddWeapon(new WeaponLoad(load.Weapon, load.Count, rounds, load.FuelLiters));
            }

            platoon.SetState(template.BaseMorale, template.BaseCohesion, 100f, 100f, 1f);
            return platoon;
        }

        // ─────────────────────────────────────────────────────────────
        //  الحالة
        // ─────────────────────────────────────────────────────────────

        private static void NormalizeStates(ArmyModel army, Random random)
        {
            foreach (var platoon in army.NodesAt(EchelonType.Platoon))
            {
                platoon.SetState(
                    Math.Clamp(platoon.Morale + NextFloat(random, -5f, 5f), 0f, 100f),
                    platoon.Cohesion,
                    Math.Clamp(NextFloat(random, 78f, 100f), 0f, 100f),
                    Math.Clamp(NextFloat(random, 82f, 100f), 0f, 100f),
                    1f);
            }

            RollUpState(army.Root, 0);
        }

        /// <summary>يشتق حالة القادة (وزنيًا بعدد الأفراد) من الأبناء، مع مكافأة معنويات للقيادة.</summary>
        private static void RollUpState(ArmyNode node, int depth)
        {
            if (node.Children.Count == 0) return;

            foreach (var child in node.Children)
                RollUpState(child, depth + 1);

            float morale = 0f, cohesion = 0f, supply = 0f, readiness = 0f;
            int weight = 0;

            foreach (var child in node.Children)
            {
                int w = Math.Max(1, child.Personnel.Total);
                morale += child.Morale * w;
                cohesion += child.Cohesion * w;
                supply += child.Supply * w;
                readiness += child.Readiness * w;
                weight += w;
            }

            if (weight == 0) return;

            node.SetState(
                Math.Clamp(morale / weight + Math.Min(6f, depth * 2f), 0f, 100f),
                Math.Clamp(cohesion / weight, 0f, 1f),
                Math.Clamp(supply / weight, 0f, 100f),
                Math.Clamp(readiness / weight, 0f, 100f),
                1f);
        }

        // ─────────────────────────────────────────────────────────────
        //  أدوات
        // ─────────────────────────────────────────────────────────────

        private static void Shuffle<T>(IList<T> list, Random random)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        private static float NextFloat(Random random, float min, float max) =>
            min + (float)random.NextDouble() * (max - min);

        /// <summary>عدّاد ميزانية بسيط (class لضمان تعديل الحالة بالمرجع).</summary>
        private sealed class Budget
        {
            private readonly long _cap;
            public long Spent { get; private set; }

            public Budget(long cap)
            {
                _cap = cap;
                Spent = 0;
            }

            public bool CanAfford(long amount) => Spent + amount <= _cap;

            public void Charge(long amount) => Spent += amount;

            public long Remaining => _cap - Spent;
        }
    }
}

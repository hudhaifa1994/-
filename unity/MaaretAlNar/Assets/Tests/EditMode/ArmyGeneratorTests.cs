using System.Collections.Generic;
using System.Linq;
using System.Text;
using MaN.Domain.Definitions;
using MaN.Domain.Model;
using MaN.Domain.Services;
using NUnit.Framework;
using UnityEngine;

namespace MaN.Tests.EditMode
{
    /// <summary>
    /// اختبارات ArmyGenerator: الحتمية، احترام الميزانية، احترام الهيكل، والاستثناءات.
    ///
    /// هذه الاختبارات وُلدت من عيب حقيقي في المسودة الأولى: المُولِّد كان يتجاهل الميزانية
    /// وينتج ~51,000 نقطة في ميزانية 10,000.
    /// </summary>
    public sealed class ArmyGeneratorTests
    {
        private ArmyStructureConfig _structure;
        private UnitTemplate _platoon;
        private readonly List<Object> _extra = new();

        [SetUp]
        public void SetUp()
        {
            _structure = DomainTestFactory.Structure(
                minBrigades: 1, maxBrigades: 2,
                minBattalions: 1, maxBattalions: 2,
                minCompanies: 1, maxCompanies: 2,
                minPlatoons: 1, maxPlatoons: 3,
                budget: 6000);

            _platoon = DomainTestFactory.Platoon("inf", strength: 30, baseCost: 200, variance: 5);
        }

        [TearDown]
        public void TearDown()
        {
            if (_structure != null) Object.DestroyImmediate(_structure);
            if (_platoon != null) Object.DestroyImmediate(_platoon);

            foreach (var obj in _extra)
                if (obj != null) Object.DestroyImmediate(obj);
            _extra.Clear();
        }

        private ArmyGenerator.Options Options(int seed = 42, int budget = 6000) => new()
        {
            Seed = seed,
            BudgetPoints = budget,
            Strategy = StrategyType.DefenseInDepth,
            Affiliation = Affiliation.Friendly,
            PrimaryPlatoonTemplate = _platoon,
            MaxBrigades = 2,
            MaxBattalionsPerBrigade = 2,
            MaxCompaniesPerBattalion = 2,
            MaxPlatoonsPerCompany = 3,
            RandomizeState = false
        };

        [Test]
        public void Generate_RespectsBudget()
        {
            var army = new ArmyGenerator(_structure).Generate(Options(budget: 6000));

            Assert.That(army.ComputedCost, Is.LessThanOrEqualTo(6000),
                $"التكلفة {army.ComputedCost} تجاوزت 6000");
        }

        [Test]
        public void Generate_UsesMostOfTheBudget()
        {
            var army = new ArmyGenerator(_structure).Generate(Options(budget: 6000));

            // لا نطلب 100% (قد لا تنقسم بالتساوي) لكن أقل من 50% = عيب تخطيط
            Assert.That(army.BudgetUtilization, Is.GreaterThan(0.5f),
                $"استُخدم {army.BudgetUtilization:P0} فقط من الميزانية");
        }

        [Test]
        public void Generate_RespectsBrigadeBounds()
        {
            var army = new ArmyGenerator(_structure).Generate(Options());
            int brigades = army.Root.Children.Count;

            Assert.That(brigades, Is.InRange(_structure.MinBrigades, _structure.MaxBrigades));
        }

        [Test]
        public void Generate_RespectsBattalionAndCompanyBounds()
        {
            var army = new ArmyGenerator(_structure).Generate(Options());

            foreach (var brigade in army.Root.Children)
            {
                Assert.That(brigade.Children.Count,
                    Is.InRange(_structure.MinBattalionsPerBrigade, _structure.MaxBattalionsPerBrigade),
                    $"لواء {brigade.Id}");

                foreach (var battalion in brigade.Children)
                    Assert.That(battalion.Children.Count,
                        Is.InRange(_structure.MinCompaniesPerBattalion, _structure.MaxCompaniesPerBattalion),
                        $"كتيبة {battalion.Id}");
            }
        }

        [Test]
        public void Generate_RespectsPlatoonBounds()
        {
            var army = new ArmyGenerator(_structure).Generate(Options());

            foreach (var company in army.NodesAt(EchelonType.Company))
                Assert.That(company.Children.Count,
                    Is.InRange(_structure.MinPlatoonsPerCompany, _structure.MaxPlatoonsPerCompany),
                    $"سرية {company.Id}");
        }

        [Test]
        public void Generate_ProducesValidArmy()
        {
            var army = new ArmyGenerator(_structure).Generate(Options());

            Assert.IsTrue(army.IsValidEchelonStructure(out string structureError), structureError);

            var report = new BudgetValidator(_structure).ValidateArmy(army);
            Assert.IsFalse(report.HasErrors, report.ToSummaryString());
        }

        [Test]
        public void Generate_IsDeterministicForSameSeed()
        {
            var a = new ArmyGenerator(_structure).Generate(Options(seed: 777));
            var b = new ArmyGenerator(_structure).Generate(Options(seed: 777));

            Assert.That(Signature(a), Is.EqualTo(Signature(b)));
            Assert.That(a.ComputedCost, Is.EqualTo(b.ComputedCost));
            Assert.That(a.TotalPersonnel, Is.EqualTo(b.TotalPersonnel));
        }

        [Test]
        public void Generate_DifferentSeeds_ProduceDifferentArmies()
        {
            var a = new ArmyGenerator(_structure).Generate(Options(seed: 1));
            var b = new ArmyGenerator(_structure).Generate(Options(seed: 2));

            // ليس مضمونًا 100% لكن احتمال التطابق الكامل ضئيل جدًا في هذا النطاق
            Assert.That(Signature(a), Is.Not.EqualTo(Signature(b)));
        }

        [Test]
        public void Generate_ThrowsWhenBudgetBelowMinimum()
        {
            // الحد الأدنى: 1×1×1×1 × 200 = 200
            Assert.Throws<InsufficientBudgetException>(() =>
                new ArmyGenerator(_structure).Generate(Options(budget: 100)));
        }

        [Test]
        public void InsufficientBudgetException_CarriesNumbers()
        {
            try
            {
                new ArmyGenerator(_structure).Generate(Options(budget: 100));
                Assert.Fail("كان يجب رمي InsufficientBudgetException");
            }
            catch (InsufficientBudgetException ex)
            {
                Assert.That(ex.Required, Is.EqualTo(200));
                Assert.That(ex.Available, Is.EqualTo(100));
                Assert.That(ex.Message, Does.Contain("200"));
            }
        }

        [Test]
        public void Generate_EveryPlatoonHasFullAmmo()
        {
            var weapon = DomainTestFactory.Rifle("rifle", cost: 0, magazine: 30);
            _extra.Add(weapon);

            var template = DomainTestFactory.Platoon(
                "with-weapons", 10, 50,
                new List<WeaponLoad> { new(weapon, 2, 0) });
            _extra.Add(template);

            var options = Options(budget: 400);
            options.PrimaryPlatoonTemplate = template;

            var army = new ArmyGenerator(_structure).Generate(options);
            var platoons = army.NodesAt(EchelonType.Platoon).ToList();

            Assert.That(platoons.Count, Is.GreaterThan(0));

            foreach (var platoon in platoons)
            {
                Assert.That(platoon.Weapons.Count, Is.EqualTo(1));
                // 30 طلقة × 10 مخازن × 2 نسخة = 600
                Assert.That(platoon.Weapons[0].Rounds, Is.EqualTo(600));
            }
        }

        [Test]
        public void Generate_CommandersDeriveStateFromSubordinates()
        {
            var army = new ArmyGenerator(_structure).Generate(Options());

            foreach (var company in army.NodesAt(EchelonType.Company))
            {
                float avg = company.Children.Average(c => c.Morale);
                Assert.That(company.Morale, Is.GreaterThanOrEqualTo(avg - 0.1f),
                    "القيادة لا تقل معنوية عن متوسط أبنائها");
            }
        }

        [Test]
        public void Generate_WithoutBudgetEnforcement_CanBuildMaxStructure()
        {
            var options = Options(budget: 200);
            options.EnforceBudget = false;

            var army = new ArmyGenerator(_structure).Generate(options);

            Assert.That(army.Root.Children.Count, Is.EqualTo(_structure.MaxBrigades));
            Assert.That(army.ComputedCost, Is.GreaterThan(200));
        }

        [Test]
        public void Generate_RejectsNullTemplate()
        {
            var options = Options();
            options.PrimaryPlatoonTemplate = null;

            Assert.Throws<System.ArgumentException>(() =>
                new ArmyGenerator(_structure).Generate(options));
        }

        [Test]
        public void Generate_RejectsNullOptions()
        {
            Assert.Throws<System.ArgumentNullException>(() =>
                new ArmyGenerator(_structure).Generate(null));
        }

        [Test]
        public void Constructor_RejectsNullStructure()
        {
            Assert.Throws<System.ArgumentNullException>(() => new ArmyGenerator(null));
        }

        [Test]
        public void Generate_SupportTemplates_AreUsed()
        {
            var support = DomainTestFactory.Platoon("support", 8, 150,
                role: UnitRole.Recon);
            _extra.Add(support);

            var options = Options(budget: 6000);
            options.SupportTemplates = new List<UnitTemplate> { support };
            options.SupportTemplateChance = 1f; // نجبر استخدام الداعم

            var army = new ArmyGenerator(_structure).Generate(options);
            var reconCount = army.NodesAt(EchelonType.Platoon).Count(p => p.Role == UnitRole.Recon);

            Assert.That(reconCount, Is.GreaterThan(0));
        }

        /// <summary>بصمة بنيوية للمقارنة الحتمية.</summary>
        private static string Signature(ArmyModel army)
        {
            var sb = new StringBuilder();
            foreach (var node in army.AllNodes)
                sb.Append(node.Id).Append('|').Append(node.Role).Append('|')
                  .Append(node.Personnel.Total).Append(';');
            return sb.ToString();
        }
    }
}

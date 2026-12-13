using System.Linq;
using MaN.Domain.Definitions;
using MaN.Domain.Model;
using MaN.Domain.Services;
using NUnit.Framework;
using UnityEngine;

namespace MaN.Tests.EditMode
{
    /// <summary>
    /// اختبارات BudgetValidator: حدود الهيكل، الميزانية، التوازن، والتحذيرات.
    /// </summary>
    public sealed class BudgetValidatorTests
    {
        private ArmyStructureConfig _structure;

        [SetUp]
        public void SetUp() => _structure = DomainTestFactory.Structure();

        [TearDown]
        public void TearDown()
        {
            if (_structure != null) Object.DestroyImmediate(_structure);
        }

        private BudgetValidator Validator => new(_structure);

        [Test]
        public void ValidArmy_ProducesNoErrors()
        {
            var army = DomainTestFactory.MinimalArmy(10000);
            var report = Validator.ValidateArmy(army);

            Assert.IsFalse(report.HasErrors, report.ToSummaryString());
        }

        [Test]
        public void ZeroBrigades_IsError()
        {
            var army = DomainTestFactory.Army();
            var report = Validator.ValidateArmy(army);

            Assert.IsTrue(report.HasErrors);
            Assert.That(report.Issues.Any(i => i.Code == "BRIGADES_MIN"), Is.True);
        }

        [Test]
        public void TooManyBrigades_IsError()
        {
            var army = DomainTestFactory.MinimalArmy();
            // الهيكل يسمح بـ 2 كحد أقصى
            for (int i = 0; i < 2; i++)
            {
                var extra = new ArmyNode($"bde-extra-{i}", "لواء إضافي", EchelonType.Brigade,
                    UnitRole.Headquarters, Affiliation.Friendly);
                army.Root.AddChild(extra);
            }

            var report = Validator.ValidateArmy(army);
            Assert.That(report.Issues.Any(i => i.Code == "BRIGADES_MAX"), Is.True,
                report.ToSummaryString());
        }

        [Test]
        public void TooFewPlatoonsInCompany_IsError()
        {
            Object.DestroyImmediate(_structure);
            _structure = DomainTestFactory.Structure(minPlatoons: 2, maxPlatoons: 2);
            var army = DomainTestFactory.MinimalArmy();

            var report = Validator.ValidateArmy(army);
            Assert.That(report.Issues.Any(i => i.Code == "PLATOONS_MIN"), Is.True,
                report.ToSummaryString());
        }

        [Test]
        public void BudgetExceeded_IsError()
        {
            var template = DomainTestFactory.Platoon("t", 10, 5000);
            var army = DomainTestFactory.MinimalArmy(100, template);

            var report = Validator.ValidateArmy(army);

            Assert.IsTrue(report.HasErrors);
            Assert.That(report.Issues.Any(i => i.Code == "BUDGET_EXCEEDED"), Is.True,
                report.ToSummaryString());

            Object.DestroyImmediate(template);
        }

        [Test]
        public void UnderusedBudget_IsInfo()
        {
            var template = DomainTestFactory.Platoon("t", 1, 1);
            var army = DomainTestFactory.MinimalArmy(10000, template);

            var report = Validator.ValidateArmy(army);

            Assert.That(report.Issues.Any(i => i.Code == "BUDGET_UNDERUSED"), Is.True,
                report.ToSummaryString());
            Assert.IsFalse(report.HasErrors);

            Object.DestroyImmediate(template);
        }

        [Test]
        public void LowReadiness_IsWarning()
        {
            var army = DomainTestFactory.MinimalArmy();
            var platoon = army.Root.NodesAtEchelon(EchelonType.Platoon).First();
            platoon.SetState(70f, 0.8f, supply: 90f, readiness: 10f, commsQuality: 1f);

            var report = Validator.ValidateArmy(army);

            Assert.That(report.Issues.Any(i => i.Code == "LOW_READINESS"), Is.True);
            Assert.IsFalse(report.HasErrors, "الجاهزية المنخفضة تحذير لا خطأ.");
        }

        [Test]
        public void LowSupplyAndMorale_AreWarnings()
        {
            var army = DomainTestFactory.MinimalArmy();
            var platoon = army.Root.NodesAtEchelon(EchelonType.Platoon).First();
            platoon.SetState(morale: 5f, cohesion: 0.8f, supply: 5f, readiness: 90f, commsQuality: 1f);

            var report = Validator.ValidateArmy(army);

            Assert.That(report.Issues.Any(i => i.Code == "LOW_SUPPLY"), Is.True);
            Assert.That(report.Issues.Any(i => i.Code == "LOW_MORALE"), Is.True);
        }

        [Test]
        public void BalancedArmies_ProduceNoImbalanceError()
        {
            var a = DomainTestFactory.MinimalArmy(10000);
            var b = DomainTestFactory.MinimalArmy(10000);

            var report = Validator.ValidateBalance(a, b);

            Assert.IsFalse(report.HasErrors, report.ToSummaryString());
            Assert.That(report.Issues.Any(i => i.Code == "IMBALANCE_OK"), Is.True);
        }

        [Test]
        public void ImbalanceAbove15Percent_IsError()
        {
            var small = DomainTestFactory.MinimalArmy(10000); // تكلفة ≈ 1 فرد
            var bigTemplate = DomainTestFactory.Platoon("t", 10, 1000);
            var big = DomainTestFactory.MinimalArmy(10000, bigTemplate);

            var report = Validator.ValidateBalance(small, big);

            Assert.IsTrue(report.HasErrors);
            Assert.That(report.Issues.Any(i => i.Code == "IMBALANCE_ERROR"), Is.True,
                report.ToSummaryString());

            Object.DestroyImmediate(bigTemplate);
        }

        [Test]
        public void ImbalanceBetween5And15Percent_IsWarning()
        {
            // (100 - 94) / 100 = 6% ⇒ داخل نطاق التحذير (5% < x ≤ 15%)
            var cheaperTemplate = DomainTestFactory.Platoon("t-cheap", 1, 94);
            var priceyTemplate = DomainTestFactory.Platoon("t-pricey", 1, 100);

            var cheaper = DomainTestFactory.MinimalArmy(10000, cheaperTemplate);
            var pricey = DomainTestFactory.MinimalArmy(10000, priceyTemplate);

            var report = Validator.ValidateBalance(cheaper, pricey);

            Assert.IsFalse(report.HasErrors, report.ToSummaryString());
            Assert.That(report.Issues.Any(i => i.Code == "IMBALANCE_WARNING"), Is.True,
                report.ToSummaryString());

            Object.DestroyImmediate(cheaperTemplate);
            Object.DestroyImmediate(priceyTemplate);
        }

        [Test]
        public void NullArmy_IsError()
        {
            var report = Validator.ValidateBalance(null, DomainTestFactory.MinimalArmy());
            Assert.IsTrue(report.HasErrors);
            Assert.That(report.Issues.Any(i => i.Code == "MISSING_ARMY"), Is.True);
        }

        [Test]
        public void EmptyArmy_IsWarning()
        {
            var empty = DomainTestFactory.Army();
            var report = Validator.ValidateBalance(empty, empty);

            Assert.That(report.Issues.Any(i => i.Code == "EMPTY_ARMY"), Is.True);
        }

        [Test]
        public void ValidateScenario_MergesAllReports()
        {
            var a = DomainTestFactory.MinimalArmy(10000);
            var b = DomainTestFactory.MinimalArmy(10000);

            var report = Validator.ValidateScenario(a, b);

            // على الأقل: تقرير ميزانية لكل جيش + التوازن
            Assert.That(report.Issues.Any(i => i.Code == "IMBALANCE_OK"), Is.True);
        }

        [Test]
        public void Constructor_RejectsNullStructure()
        {
            Assert.Throws<System.ArgumentNullException>(() => new BudgetValidator(null));
        }

        [Test]
        public void Report_SummaryIsNonEmpty()
        {
            var report = Validator.ValidateArmy(DomainTestFactory.Army());
            Assert.That(report.ToSummaryString(), Is.Not.Empty);
        }
    }
}

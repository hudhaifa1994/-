using System.Linq;
using MaN.Domain.Definitions;
using MaN.Domain.Model;
using NUnit.Framework;

namespace MaN.Tests.EditMode
{
    /// <summary>
    /// اختبارات ArmyModel: البنية الهرمية، الميزانية، المتوسطات المرجّحة، وسجل القرارات.
    /// </summary>
    public sealed class ArmyModelTests
    {
        [Test]
        public void NewArmy_HasArmyRoot()
        {
            var army = DomainTestFactory.Army();
            Assert.That(army.Root.Echelon, Is.EqualTo(EchelonType.Army));
            Assert.That(army.Root.Children.Count, Is.EqualTo(0));
        }

        [Test]
        public void Constructor_RejectsEmptyId()
        {
            Assert.Throws<System.ArgumentException>(() =>
                new ArmyModel("", "x", Affiliation.Friendly, StrategyType.Attrition, 100));
        }

        [Test]
        public void Constructor_RejectsNegativeBudget()
        {
            Assert.Throws<System.ArgumentOutOfRangeException>(() =>
                new ArmyModel("a", "x", Affiliation.Friendly, StrategyType.Attrition, -1));
        }

        [Test]
        public void RemainingBudget_EqualsBudgetMinusCost()
        {
            var template = DomainTestFactory.Platoon("t", 10, 100);
            var army = DomainTestFactory.MinimalArmy(1000, template);

            Assert.That(army.ComputedCost, Is.EqualTo(100));
            Assert.That(army.RemainingBudget, Is.EqualTo(900));
            Assert.That(army.BudgetUtilization, Is.EqualTo(0.1f).Within(1e-4));

            UnityEngine.Object.DestroyImmediate(template);
        }

        [Test]
        public void ValidEchelonStructure_PassesForMinimalArmy()
        {
            var army = DomainTestFactory.MinimalArmy();
            Assert.IsTrue(army.IsValidEchelonStructure(out string error), error);
        }

        [Test]
        public void WrongChildEchelon_Fails()
        {
            var army = DomainTestFactory.Army();
            // عقدة Company مباشرة تحت Army — خطأ بنيوي
            army.Root.AddChild(new ArmyNode("bad", "x", EchelonType.Company, UnitRole.Infantry,
                Affiliation.Friendly));

            Assert.IsFalse(army.IsValidEchelonStructure(out string error));
            Assert.That(error, Does.Contain("Brigade"));
        }

        [Test]
        public void IsValid_CombinesStructureAndNodeValidation()
        {
            var army = DomainTestFactory.MinimalArmy();
            Assert.IsTrue(army.IsValid(out string error), error);
        }

        [Test]
        public void WeightedMorale_IgnoresCommandNodes()
        {
            var army = DomainTestFactory.MinimalArmy();
            var platoon = army.Root.NodesAtEchelon(EchelonType.Platoon).First();

            platoon.SetPersonnel(new PersonnelConfig(100, 100));
            platoon.SetState(80f, 0.9f, 90f, 90f, 1f);

            // الأب (company) قيمته 10 — يجب ألا تُسحب المتوسط لأسفل
            var company = platoon.Parent;
            company.SetState(10f, 0.5f, 10f, 10f, 1f);

            Assert.That(army.WeightedMorale, Is.EqualTo(80f).Within(1e-3));
            Assert.That(army.WeightedSupply, Is.EqualTo(90f).Within(1e-3));
        }

        [Test]
        public void Strategy_CanBeChanged()
        {
            var army = DomainTestFactory.Army();
            Assert.That(army.Strategy, Is.EqualTo(StrategyType.DefenseInDepth));

            army.SetStrategy(StrategyType.Pincer);
            army.SetFallbackStrategy(StrategyType.ElasticDefense);

            Assert.That(army.Strategy, Is.EqualTo(StrategyType.Pincer));
            Assert.That(army.FallbackStrategy, Is.EqualTo(StrategyType.ElasticDefense));
        }

        [Test]
        public void LogDecision_StampsGameTime()
        {
            var army = DomainTestFactory.Army();
            army.ElapsedGameTime = System.TimeSpan.FromMinutes(12);

            army.LogDecision(new DecisionRecord("d1", "قائد", "انسحاب", "خسائر عالية"));

            Assert.That(army.DecisionLog.Count, Is.EqualTo(1));
            Assert.That(army.DecisionLog[0].AtGameTime, Is.EqualTo(System.TimeSpan.FromMinutes(12)));
        }

        [Test]
        public void LogDecision_RejectsNull()
        {
            var army = DomainTestFactory.Army();
            Assert.Throws<System.ArgumentNullException>(() => army.LogDecision(null));
        }

        [Test]
        public void TotalPersonnel_SumsWholeTree()
        {
            var template = DomainTestFactory.Platoon("t", 36, 36);
            var army = DomainTestFactory.MinimalArmy(1000, template);

            Assert.That(army.TotalPersonnel, Is.EqualTo(36));

            UnityEngine.Object.DestroyImmediate(template);
        }

        [Test]
        public void TotalNodes_CountsRootAndDescendants()
        {
            var army = DomainTestFactory.MinimalArmy();
            // Army + Brigade + Battalion + Company + Platoon
            Assert.That(army.TotalNodes, Is.EqualTo(5));
        }

        [Test]
        public void AllNodes_IsDepthFirstFromRoot()
        {
            var army = DomainTestFactory.MinimalArmy();
            var nodes = army.AllNodes.ToList();

            Assert.That(nodes[0], Is.SameAs(army.Root));
            Assert.That(nodes.Count, Is.EqualTo(army.TotalNodes));
        }
    }
}

using MaN.Domain.Definitions;
using MaN.Setup.Model;
using NUnit.Framework;

namespace MaN.Tests.EditMode
{
    /// <summary>
    /// اختبارات DeploymentPlan: كل استراتيجية تُنتج خطة صالحة ومختلفة عن غيرها.
    /// </summary>
    public sealed class DeploymentPlanTests
    {
        private const float Width = 8000f;
        private const float Depth = 8000f;

        [Test]
        public void AllStrategies_ProduceValidPlans()
        {
            foreach (StrategyType strategy in System.Enum.GetValues(typeof(StrategyType)))
            {
                foreach (Affiliation side in new[] { Affiliation.Friendly, Affiliation.Hostile })
                {
                    var plan = DeploymentPlan.ForStrategy(strategy, side, Width, Depth);

                    Assert.IsTrue(plan.IsValid(Width, Depth, out string error),
                        $"{strategy}/{side}: {error}");
                }
            }
        }

        [Test]
        public void Friendly_AssemblesSouth()
        {
            var plan = DeploymentPlan.ForStrategy(StrategyType.FullAssault, Affiliation.Friendly, Width, Depth);
            Assert.That(plan.AssemblyArea.CenterNorthMeters, Is.LessThan(0f));
        }

        [Test]
        public void Hostile_AssemblesNorth()
        {
            var plan = DeploymentPlan.ForStrategy(StrategyType.FullAssault, Affiliation.Hostile, Width, Depth);
            Assert.That(plan.AssemblyArea.CenterNorthMeters, Is.GreaterThan(0f));
        }

        [Test]
        public void Friendly_AdvancesNorth_AndHostileAdvancesSouth()
        {
            var friendly = DeploymentPlan.ForStrategy(StrategyType.FullAssault, Affiliation.Friendly, Width, Depth);
            var hostile = DeploymentPlan.ForStrategy(StrategyType.FullAssault, Affiliation.Hostile, Width, Depth);

            Assert.That(friendly.LimitOfAdvanceNorth, Is.GreaterThan(0f));
            Assert.That(hostile.LimitOfAdvanceNorth, Is.LessThan(0f));
        }

        [Test]
        public void DefenseInDepth_AddsPhaseLines()
        {
            var plan = DeploymentPlan.ForStrategy(StrategyType.DefenseInDepth, Affiliation.Friendly, Width, Depth);
            Assert.That(plan.PhaseLines.Count, Is.EqualTo(3));
        }

        [Test]
        public void ElasticDefense_AddsPhaseLines()
        {
            var plan = DeploymentPlan.ForStrategy(StrategyType.ElasticDefense, Affiliation.Friendly, Width, Depth);
            Assert.That(plan.PhaseLines.Count, Is.GreaterThanOrEqualTo(2));
        }

        [Test]
        public void Envelopment_AddsFlankCorridor()
        {
            var plan = DeploymentPlan.ForStrategy(StrategyType.Envelopment, Affiliation.Friendly, Width, Depth);
            Assert.That(plan.ApproachCorridors.Count, Is.EqualTo(1));
        }

        [Test]
        public void Pincer_AddsTwoCorridors()
        {
            var plan = DeploymentPlan.ForStrategy(StrategyType.Pincer, Affiliation.Hostile, Width, Depth);
            Assert.That(plan.ApproachCorridors.Count, Is.EqualTo(2));
        }

        [Test]
        public void CenterBreakthrough_AddsSchwerpunkt()
        {
            var plan = DeploymentPlan.ForStrategy(StrategyType.CenterBreakthrough, Affiliation.Friendly, Width, Depth);

            Assert.That(plan.ApproachCorridors.Count, Is.EqualTo(1));
            Assert.That(plan.ApproachCorridors[0].Id, Is.EqualTo("schwerpunkt"));
            Assert.That(plan.ApproachCorridors[0].WidthMeters, Is.LessThan(Width * 0.2f),
                "الاختراق المركزي يحتاج ممرًا ضيقًا.");
        }

        [Test]
        public void ReserveRatios_MatchDoctrine()
        {
            foreach (StrategyType strategy in System.Enum.GetValues(typeof(StrategyType)))
            {
                var plan = DeploymentPlan.ForStrategy(strategy, Affiliation.Friendly, Width, Depth);
                var doctrine = MaN.Setup.Services.StrategyDoctrine.Get(strategy);

                Assert.That(plan.ReserveRatio, Is.EqualTo(doctrine.ReserveRatio).Within(1e-3),
                    strategy.ToString());
            }
        }

        [Test]
        public void DifferentStrategies_ProduceDifferentPlans()
        {
            var assault = DeploymentPlan.ForStrategy(StrategyType.FullAssault, Affiliation.Friendly, Width, Depth);
            var defense = DeploymentPlan.ForStrategy(StrategyType.DefenseInDepth, Affiliation.Friendly, Width, Depth);

            Assert.That(assault.LimitOfAdvanceNorth, Is.Not.EqualTo(defense.LimitOfAdvanceNorth));
            Assert.That(assault.ReserveRatio, Is.Not.EqualTo(defense.ReserveRatio));
        }

        [Test]
        public void InvalidReserveRatio_Fails()
        {
            var plan = DeploymentPlan.ForStrategy(StrategyType.FullAssault, Affiliation.Friendly, Width, Depth);
            plan.ReserveRatio = 0.9f;

            Assert.IsFalse(plan.IsValid(Width, Depth, out string error));
            Assert.That(error, Does.Contain("احتياطي"));
        }

        [Test]
        public void DepartureOutsideField_Fails()
        {
            var plan = DeploymentPlan.ForStrategy(StrategyType.FullAssault, Affiliation.Friendly, Width, Depth);
            plan.DepartureFromEast = 99999f;

            Assert.IsFalse(plan.IsValid(Width, Depth, out string error));
            Assert.That(error, Does.Contain("خط التقدم"));
        }

        [Test]
        public void PhaseLineOutsideField_Fails()
        {
            var plan = DeploymentPlan.ForStrategy(StrategyType.DefenseInDepth, Affiliation.Friendly, Width, Depth);
            plan.PhaseLines[0].NorthMeters = 99999f;

            Assert.IsFalse(plan.IsValid(Width, Depth, out _));
        }

        [Test]
        public void Corridor_InvalidDimensions_Fails()
        {
            var plan = DeploymentPlan.ForStrategy(StrategyType.Pincer, Affiliation.Friendly, Width, Depth);
            plan.ApproachCorridors[0].WidthMeters = 0f;

            Assert.IsFalse(plan.IsValid(Width, Depth, out string error));
            Assert.That(error, Does.Contain("الممر"));
        }

        [Test]
        public void Describe_IsNonEmpty()
        {
            var plan = DeploymentPlan.ForStrategy(StrategyType.Pincer, Affiliation.Hostile, Width, Depth);
            Assert.That(plan.Describe(), Does.Contain("أحمر"));
        }
    }
}

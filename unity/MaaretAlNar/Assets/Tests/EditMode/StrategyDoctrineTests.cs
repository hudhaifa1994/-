using MaN.Domain.Definitions;
using MaN.Setup.Services;
using NUnit.Framework;

namespace MaN.Tests.EditMode
{
    /// <summary>
    /// اختبارات StrategyDoctrine: تغطية الثماني، صحة القيم، وتوصية التضاريس.
    /// </summary>
    public sealed class StrategyDoctrineTests
    {
        [Test]
        public void EveryStrategyHasDoctrine()
        {
            foreach (StrategyType strategy in System.Enum.GetValues(typeof(StrategyType)))
            {
                var doctrine = StrategyDoctrine.Get(strategy);

                Assert.IsNotNull(doctrine);
                Assert.That(doctrine.DisplayName, Is.Not.Empty, strategy.ToString());
                Assert.That(doctrine.Summary, Is.Not.Empty, strategy.ToString());
                Assert.That(doctrine.KeyPoints.Length, Is.GreaterThanOrEqualTo(3), strategy.ToString());
            }
        }

        [Test]
        public void AllDoctrineArrayIsComplete()
        {
            var values = (StrategyType[])System.Enum.GetValues(typeof(StrategyType));
            Assert.That(values.Length, Is.EqualTo(8), "GDD §5 يحدد ثماني استراتيجيات.");
        }

        [Test]
        public void RatiosAreInValidRange()
        {
            foreach (StrategyType strategy in System.Enum.GetValues(typeof(StrategyType)))
            {
                var doctrine = StrategyDoctrine.Get(strategy);
                Assert.That(doctrine.OffensiveRatio, Is.InRange(0f, 1f), strategy.ToString());
                Assert.That(doctrine.ReserveRatio, Is.InRange(0f, 0.4f), strategy.ToString());
            }
        }

        [Test]
        public void FullAssault_HasHighOffenseLowReserve()
        {
            var doctrine = StrategyDoctrine.Get(StrategyType.FullAssault);
            Assert.That(doctrine.OffensiveRatio, Is.GreaterThan(0.8f));
            Assert.That(doctrine.ReserveRatio, Is.LessThanOrEqualTo(0.15f));
        }

        [Test]
        public void DefenseInDepth_HasDeepRequiredDepth()
        {
            var defense = StrategyDoctrine.Get(StrategyType.DefenseInDepth);
            var ambush = StrategyDoctrine.Get(StrategyType.Ambush);

            Assert.That(defense.RequiredDepthMeters, Is.GreaterThan(ambush.RequiredDepthMeters));
            Assert.That(defense.ReserveRatio, Is.GreaterThan(0.2f));
        }

        [Test]
        public void Ambush_HasLowOffenseAndHighReserve()
        {
            var doctrine = StrategyDoctrine.Get(StrategyType.Ambush);
            Assert.That(doctrine.OffensiveRatio, Is.LessThan(0.5f));
            Assert.That(doctrine.ReserveRatio, Is.GreaterThan(0.3f));
        }

        [Test]
        public void FlankStrategies_FavorsFlanks()
        {
            Assert.IsTrue(StrategyDoctrine.Get(StrategyType.Envelopment).FavorsFlanks);
            Assert.IsTrue(StrategyDoctrine.Get(StrategyType.Pincer).FavorsFlanks);
            Assert.IsFalse(StrategyDoctrine.Get(StrategyType.CenterBreakthrough).FavorsFlanks);
        }

        [Test]
        public void RecommendForTerrain_Mountain_IsAmbushOrDefensive()
        {
            var recommended = StrategyDoctrine.RecommendForTerrain("mountainous");
            Assert.That(recommended, Is.EqualTo(StrategyType.Ambush));
        }

        [Test]
        public void RecommendForTerrain_Desert_IsMobile()
        {
            var recommended = StrategyDoctrine.RecommendForTerrain("desert");
            Assert.IsTrue(recommended is StrategyType.Envelopment
                    or StrategyType.Pincer
                    or StrategyType.CenterBreakthrough
                    or StrategyType.FullAssault,
                $"وُصي بـ {recommended} للصحراء — يجب أن تكون استراتيجية حركة.");
        }

        [Test]
        public void RecommendForTerrain_UnknownDefaultsToDefense()
        {
            Assert.That(StrategyDoctrine.RecommendForTerrain("volcanic"),
                Is.EqualTo(StrategyType.DefenseInDepth));
        }

        [Test]
        public void IsRecommendedFor_MatchesTerrainList()
        {
            Assert.IsTrue(StrategyDoctrine.IsRecommendedFor(StrategyType.Ambush, "mountainous"));
            Assert.IsFalse(StrategyDoctrine.IsRecommendedFor(StrategyType.Ambush, "desert"));
        }

        [Test]
        public void IsRecommendedFor_EmptyTerrainIsFalse()
        {
            Assert.IsFalse(StrategyDoctrine.IsRecommendedFor(StrategyType.Ambush, ""));
        }

        [Test]
        public void RecommendedFallback_IsADifferentStrategy()
        {
            foreach (StrategyType strategy in System.Enum.GetValues(typeof(StrategyType)))
            {
                var doctrine = StrategyDoctrine.Get(strategy);
                Assert.That(doctrine.RecommendedFallback, Is.Not.EqualTo(strategy),
                    $"{strategy} لا يمكن أن يكون بديلًا لنفسه.");
            }
        }

        [Test]
        public void DisplayNames_AreUnique()
        {
            var names = new System.Collections.Generic.HashSet<string>();

            foreach (StrategyType strategy in System.Enum.GetValues(typeof(StrategyType)))
                Assert.IsTrue(names.Add(StrategyDoctrine.DisplayName(strategy)),
                    $"اسم مكرر: {StrategyDoctrine.DisplayName(strategy)}");
        }

        [Test]
        public void Describe_ContainsSummary()
        {
            string text = StrategyDoctrine.Describe(StrategyType.Pincer);
            Assert.That(text, Does.Contain("الكمّاشة"));
            Assert.That(text.Length, Is.GreaterThan(40));
        }
    }
}

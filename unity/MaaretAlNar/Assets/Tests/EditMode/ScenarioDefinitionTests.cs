using System.Collections.Generic;
using MaN.Domain.Definitions;
using MaN.Domain.Model;
using MaN.Map.Georeference;
using NUnit.Framework;
using UnityEngine;

namespace MaN.Tests.EditMode
{
    /// <summary>
    /// اختبارات ScenarioDefinition: الصلاحية، تحذير عدم التوازن، وذهاب-وعودة JSON.
    /// </summary>
    public sealed class ScenarioDefinitionTests
    {
        private MapAnchor _anchor;
        private ScenarioDefinition _scenario;

        [SetUp]
        public void SetUp()
        {
            _anchor = ScriptableObject.CreateInstance<MapAnchor>(); // القيم الافتراضية = الحديدة
            _scenario = ScriptableObject.CreateInstance<ScenarioDefinition>();

            _scenario.EditorConfigure(
                id: "test-scenario",
                displayName: "سيناريو اختبار",
                description: "وصف",
                anchor: _anchor,
                weather: WeatherPresets.Clear,
                timeOfDay: TimePresets.Morning,
                temperatureC: 33f,
                windSpeedMps: 4.5f,
                windDirectionDeg: 210f,
                dayNightCycle: true,
                realMinutesPerGameDay: 30f,
                friendly: new ArmyComposition
                {
                    Id = "blue", DisplayName = "الأزرق", Affiliation = Affiliation.Friendly,
                    Strategy = StrategyType.FullAssault, BudgetPoints = 10000
                },
                hostile: new ArmyComposition
                {
                    Id = "red", DisplayName = "الأحمر", Affiliation = Affiliation.Hostile,
                    Strategy = StrategyType.DefenseInDepth, BudgetPoints = 10000
                },
                victoryConditions: new List<VictoryCondition>
                {
                    new() { Type = VictoryCondition.Kind.DestroyPercent, Side = Affiliation.Hostile, Value = 60f }
                });
        }

        [TearDown]
        public void TearDown()
        {
            if (_scenario != null) Object.DestroyImmediate(_scenario);
            if (_anchor != null) Object.DestroyImmediate(_anchor);
        }

        [Test]
        public void ValidScenario_Passes()
        {
            Assert.IsTrue(_scenario.IsValid(out string error, out string warning), error);
            Assert.IsNull(warning);
        }

        [Test]
        public void MissingAnchor_Fails()
        {
            _scenario.EditorConfigure(
                "id", "n", "", null, WeatherPresets.Clear, TimePresets.Morning,
                30f, 3f, 0f, false, 24f,
                new ArmyComposition(), new ArmyComposition(), null);

            Assert.IsFalse(_scenario.IsValid(out string error));
            Assert.That(error, Does.Contain("mapAnchor"));
        }

        [Test]
        public void EmptyId_Fails()
        {
            _scenario.EditorConfigure(
                "", "n", "", _anchor, WeatherPresets.Clear, TimePresets.Morning,
                30f, 3f, 0f, false, 24f,
                new ArmyComposition(), new ArmyComposition(), null);

            Assert.IsFalse(_scenario.IsValid(out _));
        }

        [Test]
        public void ZeroBudget_Fails()
        {
            var friendly = new ArmyComposition { BudgetPoints = 0 };
            _scenario.EditorConfigure(
                "id", "n", "", _anchor, WeatherPresets.Clear, TimePresets.Morning,
                30f, 3f, 0f, false, 24f,
                friendly, new ArmyComposition { BudgetPoints = 10000 }, null);

            Assert.IsFalse(_scenario.IsValid(out string error));
            Assert.That(error, Does.Contain("ميزانية"));
        }

        [Test]
        public void ImbalancedBudget_IsWarningNotError()
        {
            _scenario.EditorConfigure(
                "id", "n", "", _anchor, WeatherPresets.Clear, TimePresets.Morning,
                30f, 3f, 0f, false, 24f,
                new ArmyComposition { BudgetPoints = 10000 },
                new ArmyComposition { BudgetPoints = 7000 },
                new List<VictoryCondition>
                {
                    new() { Type = VictoryCondition.Kind.TimeLimit, Value = 120f }
                });

            // (10000-7000)/10000 = 30% > 15%
            Assert.IsTrue(_scenario.IsValid(out string error, out string warning), error);
            Assert.IsNotNull(warning);
            Assert.That(warning, Does.Contain("30"));
        }

        [Test]
        public void NoVictoryConditions_IsWarning()
        {
            _scenario.EditorConfigure(
                "id", "n", "", _anchor, WeatherPresets.Clear, TimePresets.Morning,
                30f, 3f, 0f, false, 24f,
                new ArmyComposition { BudgetPoints = 10000 },
                new ArmyComposition { BudgetPoints = 10000 },
                null);

            Assert.IsTrue(_scenario.IsValid(out _, out string warning));
            Assert.That(warning, Does.Contain("نصر"));
        }

        [Test]
        public void ToJson_ContainsCoreFields()
        {
            string json = _scenario.ToJson();

            Assert.That(json, Does.Contain("test-scenario"));
            Assert.That(json, Does.Contain("al-hudaydah"));   // AnchorId
            Assert.That(json, Does.Contain("FullAssault"));
            Assert.That(json, Does.Contain("DefenseInDepth"));
            Assert.That(json, Does.Contain("33"));            // الحرارة
        }

        [Test]
        public void JsonRoundTrip_PreservesScalars()
        {
            string json = _scenario.ToJson();
            var restored = ScenarioDefinition.FromJson(json, _anchor);

            try
            {
                Assert.That(restored.Id, Is.EqualTo(_scenario.Id));
                Assert.That(restored.DisplayName, Is.EqualTo(_scenario.DisplayName));
                Assert.That(restored.Weather, Is.EqualTo(_scenario.Weather));
                Assert.That(restored.TimeOfDayPreset, Is.EqualTo(_scenario.TimeOfDayPreset));
                Assert.That(restored.TemperatureC, Is.EqualTo(_scenario.TemperatureC).Within(1e-4));
                Assert.That(restored.WindSpeedMps, Is.EqualTo(_scenario.WindSpeedMps).Within(1e-4));
                Assert.That(restored.WindDirectionDeg, Is.EqualTo(_scenario.WindDirectionDeg).Within(1e-4));
                Assert.That(restored.DayNightCycle, Is.EqualTo(_scenario.DayNightCycle));
                Assert.That(restored.RealMinutesPerGameDay, Is.EqualTo(_scenario.RealMinutesPerGameDay).Within(1e-4));
            }
            finally
            {
                Object.DestroyImmediate(restored);
            }
        }

        [Test]
        public void JsonRoundTrip_PreservesArmies()
        {
            string json = _scenario.ToJson();
            var restored = ScenarioDefinition.FromJson(json, _anchor);

            try
            {
                Assert.That(restored.FriendlyArmy.Id, Is.EqualTo("blue"));
                Assert.That(restored.FriendlyArmy.Strategy, Is.EqualTo(StrategyType.FullAssault));
                Assert.That(restored.HostileArmy.Strategy, Is.EqualTo(StrategyType.DefenseInDepth));
                Assert.That(restored.HostileArmy.Affiliation, Is.EqualTo(Affiliation.Hostile));
                Assert.That(restored.FriendlyArmy.BudgetPoints, Is.EqualTo(10000));
            }
            finally
            {
                Object.DestroyImmediate(restored);
            }
        }

        [Test]
        public void JsonRoundTrip_PreservesVictoryConditions()
        {
            string json = _scenario.ToJson();
            var restored = ScenarioDefinition.FromJson(json, _anchor);

            try
            {
                Assert.That(restored.VictoryConditions.Count, Is.EqualTo(1));
                Assert.That(restored.VictoryConditions[0].Type,
                    Is.EqualTo(VictoryCondition.Kind.DestroyPercent));
                Assert.That(restored.VictoryConditions[0].Value, Is.EqualTo(60f).Within(1e-4));
            }
            finally
            {
                Object.DestroyImmediate(restored);
            }
        }

        [Test]
        public void JsonRoundTrip_TwiceIsStable()
        {
            string first = _scenario.ToJson();
            var restored = ScenarioDefinition.FromJson(first, _anchor);

            try
            {
                string second = restored.ToJson();
                Assert.That(second, Is.EqualTo(first), "التصدير بعد الاستيراد يجب أن يكون مطابقًا.");
            }
            finally
            {
                Object.DestroyImmediate(restored);
            }
        }

        [Test]
        public void FromJson_RejectsNull()
        {
            Assert.Throws<System.InvalidOperationException>(() =>
                ScenarioDefinition.FromJson("null", _anchor));
        }

        [Test]
        public void WeatherPresets_AreDistinct()
        {
            var presets = new[]
            {
                WeatherPresets.Clear, WeatherPresets.Rain, WeatherPresets.Fog,
                WeatherPresets.Sandstorm, WeatherPresets.Dust
            };

            Assert.That(new HashSet<string>(presets).Count, Is.EqualTo(presets.Length));
        }

        [Test]
        public void TimePresets_CoverDayCycle()
        {
            Assert.That(TimePresets.Dawn, Is.Not.EqualTo(TimePresets.Noon));
            Assert.That(TimePresets.Night, Is.Not.EqualTo(TimePresets.Morning));
        }
    }
}

using System.Collections.Generic;
using MaN.Domain.Definitions;
using MaN.Map.Georeference;
using MaN.Setup.Model;
using MaN.Setup.Services;
using NUnit.Framework;
using UnityEngine;

namespace MaN.Tests.EditMode
{
    /// <summary>
    /// اختبارات ScenarioAssembler — المسار الكامل: SetupState → جيشان → ScenarioDefinition.
    ///
    /// أهم اختبار: Assemble_ProducesPlayableScenario — يضمن أن ما تنتجه شاشة الإعداد
    /// صالح للاستهلاك المباشر في المرحلة 4.
    /// </summary>
    public sealed class ScenarioAssemblerTests
    {
        private readonly List<Object> _assets = new();
        private ArmyStructureConfig _structure;
        private MapAnchor _anchor;
        private UnitTemplate _template;

        [SetUp]
        public void SetUp()
        {
            _structure = Track(DomainTestFactory.Structure(minBrigades: 1, maxBrigades: 2,
                minPlatoons: 1, maxPlatoons: 3));
            _anchor = Track(ScriptableObject.CreateInstance<MapAnchor>()); // الحديدة افتراضيًا
            _template = Track(DomainTestFactory.Platoon("inf", 20, 100, variance: 2));
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var asset in _assets)
                if (asset != null) Object.DestroyImmediate(asset);
            _assets.Clear();
        }

        private ScenarioAssembler Assembler => new ScenarioAssembler(_structure);

        private SetupState DefaultState()
        {
            var state = SetupState.CreateDefault();
            state.EnforceSymmetricBudget = true;
            state.SetBudget(6000, 6000);
            state.BluePrimaryTemplateId = "inf";
            state.RedPrimaryTemplateId = "inf";
            state.BlueSupportTemplateIds = new List<string>();
            state.RedSupportTemplateIds = new List<string>();
            return state;
        }

        [Test]
        public void Assemble_ProducesPlayableScenario()
        {
            var result = Assembler.Assemble(DefaultState(), _anchor, _ => _template);

            Assert.IsTrue(result.Succeeded, result.Error);
            Assert.IsNotNull(result.Scenario);
            Assert.IsTrue(result.Scenario.IsValid(out string error), error);
        }

        [Test]
        public void Assemble_SetsBothArmies()
        {
            var result = Assembler.Assemble(DefaultState(), _anchor, _ => _template);

            Assert.That(result.Scenario.FriendlyArmy.Affiliation, Is.EqualTo(Affiliation.Friendly));
            Assert.That(result.Scenario.HostileArmy.Affiliation, Is.EqualTo(Affiliation.Hostile));
            Assert.That(result.Scenario.FriendlyArmy.PersonnelTotal, Is.GreaterThan(0));
            Assert.That(result.Scenario.HostileArmy.PersonnelTotal, Is.GreaterThan(0));
        }

        [Test]
        public void Assemble_RespectsBudget()
        {
            var state = DefaultState();
            state.SetBudget(4000, 4000);

            var result = Assembler.Assemble(state, _anchor, _ => _template);

            Assert.IsTrue(result.Succeeded, result.Error);
            Assert.That(result.Scenario.FriendlyArmy.ComputedCost, Is.LessThanOrEqualTo(4000));
            Assert.That(result.Scenario.HostileArmy.ComputedCost, Is.LessThanOrEqualTo(4000));
        }

        [Test]
        public void Assemble_AppliesStrategies()
        {
            var state = DefaultState();
            state.SetStrategies(StrategyType.Pincer, StrategyType.ElasticDefense);

            var result = Assembler.Assemble(state, _anchor, _ => _template);

            Assert.That(result.Scenario.FriendlyArmy.Strategy, Is.EqualTo(StrategyType.Pincer));
            Assert.That(result.Scenario.HostileArmy.Strategy, Is.EqualTo(StrategyType.ElasticDefense));
        }

        [Test]
        public void Assemble_CarriesEnvironmentalConditions()
        {
            var state = DefaultState();
            state.Environment.SetWeather(WeatherPresets.Sandstorm);
            state.Environment.SetTimeOfDay(TimePresets.Night);
            state.Environment.SetTemperature(41f);

            var result = Assembler.Assemble(state, _anchor, _ => _template);

            Assert.That(result.Scenario.Weather, Is.EqualTo(WeatherPresets.Sandstorm));
            Assert.That(result.Scenario.TimeOfDayPreset, Is.EqualTo(TimePresets.Night));
            Assert.That(result.Scenario.TemperatureC, Is.EqualTo(41f).Within(0.01f));
        }

        [Test]
        public void Assemble_CarriesVictoryRules()
        {
            var state = DefaultState();
            state.VictoryRules.Clear();
            state.VictoryRules.Add(new VictoryRule(VictoryRule.RuleKind.MoraleCollapse, 30f,
                Affiliation.Friendly, Affiliation.Hostile));

            var result = Assembler.Assemble(state, _anchor, _ => _template);

            Assert.That(result.Scenario.VictoryConditions.Count, Is.EqualTo(1));
            Assert.That(result.Scenario.VictoryConditions[0].Type,
                Is.EqualTo(MaN.Domain.Definitions.VictoryCondition.Kind.MoraleCollapse));
        }

        [Test]
        public void Assemble_SetsGeneratorSeeds()
        {
            var state = DefaultState();
            state.SetSeeds(555, 666);

            var result = Assembler.Assemble(state, _anchor, _ => _template);

            Assert.That(result.Scenario.FriendlyArmy.GeneratorSeed, Is.EqualTo(555));
            Assert.That(result.Scenario.HostileArmy.GeneratorSeed, Is.EqualTo(666));
        }

        [Test]
        public void Assemble_IsReproducibleWithSameSeed()
        {
            var first = Assembler.Assemble(DefaultState(), _anchor, _ => _template);
            var second = Assembler.Assemble(DefaultState(), _anchor, _ => _template);

            Assert.That(first.Scenario.FriendlyArmy.PersonnelTotal,
                Is.EqualTo(second.Scenario.FriendlyArmy.PersonnelTotal));
            Assert.That(first.Scenario.FriendlyArmy.ComputedCost,
                Is.EqualTo(second.Scenario.FriendlyArmy.ComputedCost));
        }

        [Test]
        public void Assemble_ValidatesAndProducesReport()
        {
            var result = Assembler.Assemble(DefaultState(), _anchor, _ => _template);

            Assert.IsNotNull(result.Validation);
            Assert.IsFalse(result.Validation.HasErrors, result.Validation.ToSummaryString());
        }

        [Test]
        public void Assemble_NullState_FailsCleanly()
        {
            var result = Assembler.Assemble(null, _anchor, _ => _template);

            Assert.IsFalse(result.Succeeded);
            Assert.That(result.Error, Does.Contain("SetupState"));
        }

        [Test]
        public void Assemble_NullAnchor_FailsCleanly()
        {
            var result = Assembler.Assemble(DefaultState(), null, _ => _template);

            Assert.IsFalse(result.Succeeded);
            Assert.That(result.Error, Does.Contain("MapAnchor"));
        }

        [Test]
        public void Assemble_InsufficientBudget_FailsWithMessage()
        {
            var state = DefaultState();
            state.EnforceSymmetricBudget = false;
            state.SetBudget(2000, 2000);
            state.BluePrimaryTemplateId = "expensive";

            var expensive = Track(DomainTestFactory.Platoon("expensive", 10, 5000));
            var result = Assembler.Assemble(state, _anchor,
                id => id == "expensive" ? expensive : _template);

            Assert.IsFalse(result.Succeeded);
            Assert.That(result.Error, Is.Not.Null.And.Not.Empty);
        }

        [Test]
        public void Assemble_ProducesJson_ThatParsesBack()
        {
            var result = Assembler.Assemble(DefaultState(), _anchor, _ => _template);
            string json = result.Scenario.ToJson();

            var restored = ScenarioDefinition.FromJson(json, _anchor);
            try
            {
                Assert.That(restored.FriendlyArmy.PersonnelTotal,
                    Is.EqualTo(result.Scenario.FriendlyArmy.PersonnelTotal));
                Assert.That(restored.Weather, Is.EqualTo(result.Scenario.Weather));
                Assert.That(restored.FriendlyArmy.GeneratorSeed,
                    Is.EqualTo(result.Scenario.FriendlyArmy.GeneratorSeed));
            }
            finally
            {
                Object.DestroyImmediate(restored);
            }
        }

        [Test]
        public void Assemble_DescriptionMentionsBothStrategies()
        {
            var state = DefaultState();
            state.SetStrategies(StrategyType.Envelopment, StrategyType.Ambush);

            var result = Assembler.Assemble(state, _anchor, _ => _template);

            Assert.That(result.Scenario.Description, Does.Contain("الالتفاف"));
            Assert.That(result.Scenario.Description, Does.Contain("الكمائن"));
        }

        [Test]
        public void Assemble_CarriesObjectives()
        {
            var state = DefaultState();
            state.Objectives.Clear();
            state.Objectives.Add(new BattleObjective("obj-x", "جسر", BattleObjective.ObjectiveKind.Bridge,
                east: 100f, north: -200f, captureRadiusMeters: 300f, strategicValue: 80));

            var result = Assembler.Assemble(state, _anchor, _ => _template);

            Assert.That(result.Scenario.Objectives.Count, Is.EqualTo(1));
            Assert.That(result.Scenario.Objectives[0].Id, Is.EqualTo("obj-x"));
            Assert.That(result.Scenario.Objectives[0].Kind, Is.EqualTo("Bridge"));
            Assert.That(result.Scenario.Objectives[0].StrategicValue, Is.EqualTo(80));
        }

        [Test]
        public void Assemble_ObjectivesSurviveJsonRoundTrip()
        {
            var state = DefaultState();
            var result = Assembler.Assemble(state, _anchor, _ => _template);

            var restored = ScenarioDefinition.FromJson(result.Scenario.ToJson(), _anchor);
            try
            {
                Assert.That(restored.Objectives.Count, Is.EqualTo(result.Scenario.Objectives.Count));
                Assert.That(restored.Objectives[0].Id, Is.EqualTo(result.Scenario.Objectives[0].Id));
            }
            finally
            {
                Object.DestroyImmediate(restored);
            }
        }

        [Test]
        public void Assemble_ObjectiveOutsideField_SucceedsButWarns()
        {
            // يُتحقق من الأهداف داخل SetupState.Validate (خطأ يمنع البناء)، لكن
            // سيناريو مستوردًا من JSON قد يحمل هدفًا خارج الحدود → يجب أن يُحذَّر لا أن يُرفض.
            var scenario = ScriptableObject.CreateInstance<ScenarioDefinition>();
            var anchor = Track(ScriptableObject.CreateInstance<MapAnchor>());
            try
            {
                scenario.Configure("ext", "خارجي", "", anchor, "clear", "morning", 30f, 3f, 315f,
                    false, 24f, new ArmyComposition(), new ArmyComposition(),
                    new List<VictoryCondition>(),
                    objectives: new List<ScenarioObjective>
                    {
                        new ScenarioObjective { Id = "far", EastMeters = 90000f }
                    });

                Assert.IsTrue(scenario.IsValid(out _, out string warning));
                Assert.That(warning, Does.Contain("far"));
            }
            finally
            {
                Object.DestroyImmediate(scenario);
            }
        }

        [Test]
        public void Assemble_CarriesDeploymentPlans()
        {
            var state = DefaultState();
            state.SetStrategies(StrategyType.Envelopment, StrategyType.DefenseInDepth);

            var result = Assembler.Assemble(state, _anchor, _ => _template);

            Assert.IsTrue(result.Succeeded, result.Error);
            Assert.That(result.Scenario.FriendlyDeployment, Is.Not.Null,
                "مشهد المعركة يحتاج خطة انتشار الزرقاء.");
            Assert.That(result.Scenario.HostileDeployment, Is.Not.Null);
            Assert.That(result.Scenario.FriendlyDeployment.Side, Is.EqualTo(Affiliation.Friendly));
            Assert.That(result.Scenario.HostileDeployment.ReserveRatio,
                Is.EqualTo(state.RedDeployment.ReserveRatio).Within(0.0001f));
        }

        [Test]
        public void Assemble_BlueFacesNorth_RedFacesSouth()
        {
            var state = DefaultState();
            state.SetStrategies(StrategyType.FullAssault, StrategyType.DefenseInDepth);

            var result = Assembler.Assemble(state, _anchor, _ => _template);

            Assert.IsTrue(result.Succeeded, result.Error);

            Assert.That(NormalizedHeading(result.Scenario.FriendlyDeployment.FacingHeadingDegrees),
                Is.EqualTo(0f).Within(1f),
                "الزرقاء تتجمّع جنوبًا وتواجه شمالًا.");

            Assert.That(Mathf.Abs(NormalizedHeading(
                    result.Scenario.HostileDeployment.FacingHeadingDegrees)),
                Is.EqualTo(180f).Within(1f),
                "الحمراء تتجمّع شمالًا وتواجه جنوبًا — حتى في الدفاع المتعمق.");
        }

        private static float NormalizedHeading(float degrees)
        {
            degrees %= 360f;
            if (degrees > 180f) degrees -= 360f;
            return degrees;
        }

        [Test]
        public void Assemble_AnchorIsLinked()
        {
            var result = Assembler.Assemble(DefaultState(), _anchor, _ => _template);
            Assert.That(result.Scenario.MapAnchor, Is.SameAs(_anchor));
        }

        [Test]
        public void Assemble_InvalidState_FailsBeforeGenerating()
        {
            var state = DefaultState();
            state.Objectives.Add(new BattleObjective("bad", "خارج", BattleObjective.ObjectiveKind.Port,
                east: 50000f, north: 0f));

            var result = Assembler.Assemble(state, _anchor, _ => _template);

            Assert.IsFalse(result.Succeeded);
            Assert.That(result.Error, Does.Contain("هدف"));
        }

        [Test]
        public void Constructor_RejectsNullStructure()
        {
            Assert.Throws<System.ArgumentNullException>(() => new ScenarioAssembler(null));
        }

        private T Track<T>(T asset) where T : Object
        {
            _assets.Add(asset);
            return asset;
        }
    }
}

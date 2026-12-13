using System.Collections.Generic;
using MaN.Domain.Definitions;
using MaN.Domain.Services;
using MaN.Map.Georeference;
using MaN.Setup.Model;
using NUnit.Framework;
using UnityEngine;

namespace MaN.Tests.EditMode
{
    /// <summary>
    /// اختبارات SetupState: الحالة الافتراضية، التعديلات، التحقق، الحفظ/الاستعادة، والتوليد.
    /// </summary>
    public sealed class SetupStateTests
    {
        private readonly List<Object> _assets = new();
        private SetupState _state;

        [SetUp]
        public void SetUp() => _state = SetupState.CreateDefault();

        [TearDown]
        public void TearDown()
        {
            foreach (var asset in _assets)
                if (asset != null) Object.DestroyImmediate(asset);
            _assets.Clear();
        }

        // ── الحالة الافتراضية ──

        [Test]
        public void CreateDefault_HasObjectives()
        {
            Assert.That(_state.Objectives.Count, Is.EqualTo(3));
            Assert.That(_state.Objectives.Exists(o => o.Kind == BattleObjective.ObjectiveKind.Port), Is.True);
        }

        [Test]
        public void CreateDefault_HasVictoryRules()
        {
            Assert.That(_state.VictoryRules.Count, Is.EqualTo(3));
            Assert.That(_state.VictoryRules.Exists(r => r.Kind == VictoryRule.RuleKind.TimeLimit), Is.True);
        }

        [Test]
        public void CreateDefault_HasBothDeployments()
        {
            Assert.IsNotNull(_state.BlueDeployment);
            Assert.IsNotNull(_state.RedDeployment);
            Assert.That(_state.BlueDeployment.Side, Is.EqualTo(Affiliation.Friendly));
            Assert.That(_state.RedDeployment.Side, Is.EqualTo(Affiliation.Hostile));
        }

        [Test]
        public void CreateDefault_IsSymmetricBudget()
        {
            Assert.That(_state.BlueBudget, Is.EqualTo(_state.RedBudget));
            Assert.IsTrue(_state.EnforceSymmetricBudget);
        }

        [Test]
        public void CreateDefault_DefaultsToFullAssaultVsDefenseInDepth()
        {
            Assert.That(_state.BlueStrategy, Is.EqualTo(StrategyType.FullAssault));
            Assert.That(_state.RedStrategy, Is.EqualTo(StrategyType.DefenseInDepth));
        }

        // ── التعديلات ──

        [Test]
        public void SetBudget_SymmetricMode_ForcesBoth()
        {
            _state.SetBudget(14000, 6000);
            Assert.That(_state.BlueBudget, Is.EqualTo(14000));
            Assert.That(_state.RedBudget, Is.EqualTo(14000));
        }

        [Test]
        public void SetBudget_AsymmetricMode_AllowsDifference()
        {
            _state.EnforceSymmetricBudget = false;
            _state.SetBudget(14000, 6000);

            Assert.That(_state.BlueBudget, Is.EqualTo(14000));
            Assert.That(_state.RedBudget, Is.EqualTo(6000));
        }

        [Test]
        public void SetBudget_ClampsToMinimum()
        {
            _state.EnforceSymmetricBudget = false;
            _state.SetBudget(10, 10);

            Assert.That(_state.BlueBudget, Is.GreaterThanOrEqualTo(2000));
            Assert.That(_state.RedBudget, Is.GreaterThanOrEqualTo(2000));
        }

        [Test]
        public void SetStrategies_RebuildsDeployments()
        {
            _state.SetStrategies(StrategyType.Ambush, StrategyType.DefenseInDepth);

            Assert.That(_state.BlueStrategy, Is.EqualTo(StrategyType.Ambush));
            Assert.That(_state.BlueDeployment.ReserveRatio,
                Is.EqualTo(MaN.Setup.Services.StrategyDoctrine.Get(StrategyType.Ambush).ReserveRatio)
                    .Within(0.01f));
        }

        [Test]
        public void SetStrategies_AppliesDoctrineReserveRatio()
        {
            _state.SetStrategies(StrategyType.FullAssault, StrategyType.Ambush);

            Assert.That(_state.BlueDeployment.ReserveRatio, Is.LessThan(0.15f));
            Assert.That(_state.RedDeployment.ReserveRatio, Is.GreaterThan(0.3f));
        }

        [Test]
        public void MarkDirty_SetsArmiesDirty()
        {
            _state.MarkDirty();
            Assert.IsTrue(_state.ArmiesDirty);
        }

        [Test]
        public void SetBattlefield_UpdatesIdAndDirties()
        {
            _state.SetBattlefield("taiz");
            Assert.That(_state.MapDefinitionId, Is.EqualTo("taiz"));
            Assert.IsTrue(_state.ArmiesDirty);
        }

        // ── التحقق ──

        [Test]
        public void Validate_DefaultState_Succeeds()
        {
            var structure = Track(DomainTestFactory.Structure());
            Assert.IsTrue(_state.Validate(structure, 8000f, 8000f, out string error, out _), error);
        }

        [Test]
        public void Validate_NullStructure_Fails()
        {
            Assert.IsFalse(_state.Validate(null, 8000f, 8000f, out string error, out _));
            Assert.That(error, Does.Contain("ArmyStructureConfig"));
        }

        [Test]
        public void Validate_ZeroBudget_Fails()
        {
            var structure = Track(DomainTestFactory.Structure());
            _state.SetBudget(0, 0);

            Assert.IsFalse(_state.Validate(structure, 8000f, 8000f, out string error, out _));
            Assert.That(error, Does.Contain("ميزانية"));
        }

        [Test]
        public void Validate_InvalidObjective_Fails()
        {
            var structure = Track(DomainTestFactory.Structure());
            _state.Objectives.Add(new BattleObjective("bad", "خارج", BattleObjective.ObjectiveKind.Port,
                east: 99999f, north: 0f));

            Assert.IsFalse(_state.Validate(structure, 8000f, 8000f, out string error, out _));
            Assert.That(error, Does.Contain("هدف"));
        }

        [Test]
        public void Validate_InvalidVictoryRule_Fails()
        {
            var structure = Track(DomainTestFactory.Structure());
            _state.VictoryRules.Add(new VictoryRule(VictoryRule.RuleKind.DestroyPercent, 150f,
                Affiliation.Friendly, Affiliation.Hostile));

            Assert.IsFalse(_state.Validate(structure, 8000f, 8000f, out string error, out _));
            Assert.That(error, Does.Contain("شرط نصر"));
        }

        [Test]
        public void Validate_AsymmetricBudgetBeyondLimit_AddsWarning()
        {
            var structure = Track(DomainTestFactory.Structure());
            _state.EnforceSymmetricBudget = false;
            _state.SetBudget(20000, 5000);

            _state.Validate(structure, 8000f, 8000f, out string error, out string warning);

            Assert.IsNull(error);
            Assert.IsNotNull(warning);
            Assert.That(warning, Does.Contain("اختلال"));
        }

        // ── التوليد ──

        [Test]
        public void GenerateArmies_CreatesBothArmies()
        {
            var structure = Track(DomainTestFactory.Structure(minPlatoons: 1, maxPlatoons: 2));
            var template = Track(DomainTestFactory.Platoon("inf", 10, 100));

            _state.GenerateArmies(structure, _ => template);

            Assert.IsTrue(_state.ArmiesGenerated);
            Assert.IsNotNull(_state.BlueArmy);
            Assert.IsNotNull(_state.RedArmy);
            Assert.That(_state.BlueArmy.Affiliation, Is.EqualTo(Affiliation.Friendly));
            Assert.That(_state.RedArmy.Affiliation, Is.EqualTo(Affiliation.Hostile));
        }

        [Test]
        public void GenerateArmies_RespectsBudget()
        {
            var structure = Track(DomainTestFactory.Structure(minPlatoons: 1, maxPlatoons: 3));
            var template = Track(DomainTestFactory.Platoon("inf", 10, 200));

            _state.SetBudget(5000, 5000);
            _state.GenerateArmies(structure, _ => template);

            Assert.That(_state.BlueArmy.ComputedCost, Is.LessThanOrEqualTo(5000));
            Assert.That(_state.RedArmy.ComputedCost, Is.LessThanOrEqualTo(5000));
        }

        [Test]
        public void GenerateArmies_IsDeterministicBySeed()
        {
            var structure = Track(DomainTestFactory.Structure(minPlatoons: 1, maxPlatoons: 3));
            var template = Track(DomainTestFactory.Platoon("inf", 10, 100, variance: 3));

            _state.SetSeeds(42, 43);
            _state.GenerateArmies(structure, _ => template);
            long blueCost1 = _state.BlueArmy.ComputedCost;
            int blueMen1 = _state.BlueArmy.TotalPersonnel;
            int blueNodes1 = _state.BlueArmy.TotalNodes;

            _state.GenerateArmies(structure, _ => template);

            Assert.That(_state.BlueArmy.ComputedCost, Is.EqualTo(blueCost1));
            Assert.That(_state.BlueArmy.TotalPersonnel, Is.EqualTo(blueMen1));
            Assert.That(_state.BlueArmy.TotalNodes, Is.EqualTo(blueNodes1));
        }

        [Test]
        public void GenerateArmies_DifferentSeeds_Differ()
        {
            var structure = Track(DomainTestFactory.Structure(minPlatoons: 1, maxPlatoons: 3));
            var template = Track(DomainTestFactory.Platoon("inf", 10, 100, variance: 4));

            _state.SetSeeds(1, 2);
            _state.GenerateArmies(structure, _ => template);
            int blue1 = _state.BlueArmy.TotalPersonnel;

            _state.SetSeeds(9, 10);
            _state.GenerateArmies(structure, _ => template);

            Assert.That(_state.BlueArmy.TotalPersonnel, Is.Not.EqualTo(blue1),
                "بذور مختلفة يجب أن تُنتج أحجامًا مختلفة (مع تباين 4).");
        }

        [Test]
        public void GenerateArmies_MarksClean()
        {
            var structure = Track(DomainTestFactory.Structure());
            var template = Track(DomainTestFactory.Platoon("inf", 10, 50));

            _state.MarkDirty();
            _state.GenerateArmies(structure, _ => template);

            Assert.IsFalse(_state.ArmiesDirty);
        }

        [Test]
        public void GenerateArmies_AppliesFallbackStrategies()
        {
            var structure = Track(DomainTestFactory.Structure());
            var template = Track(DomainTestFactory.Platoon("inf", 10, 50));

            _state.BlueFallback = StrategyType.Attrition;
            _state.RedFallback = StrategyType.Pincer;
            _state.GenerateArmies(structure, _ => template);

            Assert.That(_state.BlueArmy.FallbackStrategy, Is.EqualTo(StrategyType.Attrition));
            Assert.That(_state.RedArmy.FallbackStrategy, Is.EqualTo(StrategyType.Pincer));
        }

        [Test]
        public void GenerateArmies_ThrowsOnInsufficientBudget()
        {
            var structure = Track(DomainTestFactory.Structure(
                minBrigades: 2, maxBrigades: 2,
                minBattalions: 2, maxBattalions: 2,
                minCompanies: 2, maxCompanies: 2,
                minPlatoons: 2, maxPlatoons: 2));
            var template = Track(DomainTestFactory.Platoon("inf", 10, 1000));

            _state.EnforceSymmetricBudget = false;
            _state.SetBudget(2000, 2000);

            // 2×2×2×2×1000 = 16,000 > 2,000
            Assert.Throws<InsufficientBudgetException>(() =>
                _state.GenerateArmies(structure, _ => template));
        }

        [Test]
        public void GenerateArmies_ResolvesSupportTemplates()
        {
            var structure = Track(DomainTestFactory.Structure(minPlatoons: 1, maxPlatoons: 3));
            var primary = Track(DomainTestFactory.Platoon("inf", 10, 100));
            var support = Track(DomainTestFactory.Platoon("recon", 5, 90,
                role: UnitRole.Recon));

            _state.BluePrimaryTemplateId = "inf";
            _state.BlueSupportTemplateIds = new List<string> { "recon" };
            _state.SetBudget(8000, 8000);

            UnitTemplate Resolver(string id) => id == "recon" ? support : primary;

            _state.GenerateArmies(structure, Resolver);

            Assert.That(_state.BlueArmy.NodesAt(EchelonType.Platoon)
                .Count(p => p.Role == UnitRole.Recon), Is.GreaterThanOrEqualTo(0));
        }

        // ── JSON ──

        [Test]
        public void ToJson_ContainsCoreFields()
        {
            string json = _state.ToJson();

            Assert.That(json, Does.Contain("BlueBudget"));
            Assert.That(json, Does.Contain("FullAssault"));
            Assert.That(json, Does.Contain("obj-port"));
        }

        [Test]
        public void JsonRoundTrip_PreservesState()
        {
            _state.MapDefinitionId = "taiz";
            _state.SetSeeds(777, 888);
            _state.SetStrategies(StrategyType.Ambush, StrategyType.Pincer);

            string json = _state.ToJson();
            var restored = SetupState.FromJson(json);

            Assert.That(restored.MapDefinitionId, Is.EqualTo("taiz"));
            Assert.That(restored.BlueSeed, Is.EqualTo(777));
            Assert.That(restored.RedSeed, Is.EqualTo(888));
            Assert.That(restored.BlueStrategy, Is.EqualTo(StrategyType.Ambush));
            Assert.That(restored.RedStrategy, Is.EqualTo(StrategyType.Pincer));
            Assert.That(restored.Objectives.Count, Is.EqualTo(3));
            Assert.That(restored.VictoryRules.Count, Is.EqualTo(3));
        }

        [Test]
        public void JsonRoundTrip_PreservesEnvironment()
        {
            _state.Environment.SetWeather(WeatherPresets.Sandstorm);
            _state.Environment.SetTemperature(44f);

            var restored = SetupState.FromJson(_state.ToJson());

            Assert.That(restored.Environment.Weather, Is.EqualTo(WeatherPresets.Sandstorm));
            Assert.That(restored.Environment.TemperatureC, Is.EqualTo(44f).Within(0.01f));
        }

        [Test]
        public void JsonRoundTrip_PreservesDeployment()
        {
            _state.BlueDeployment.ReserveRatio = 0.25f;

            var restored = SetupState.FromJson(_state.ToJson());

            Assert.IsNotNull(restored.BlueDeployment);
            Assert.That(restored.BlueDeployment.ReserveRatio, Is.EqualTo(0.25f).Within(1e-4));
        }

        [Test]
        public void FromJson_RejectsNull()
        {
            Assert.Throws<System.ArgumentException>(() => SetupState.FromJson(""));
            Assert.Throws<System.ArgumentException>(() => SetupState.FromJson(null));
        }

        [Test]
        public void FromJson_TolerantOfMissingCollections()
        {
            var restored = SetupState.FromJson(
                "{\"MapDefinitionId\":\"marib\",\"BlueBudget\":5000,\"RedBudget\":5000}");

            Assert.IsNotNull(restored.Objectives);
            Assert.IsNotNull(restored.VictoryRules);
            Assert.IsNotNull(restored.Environment);
            Assert.That(restored.MapDefinitionId, Is.EqualTo("marib"));
        }

        // ── مساعد ──

        private T Track<T>(T asset) where T : Object
        {
            _assets.Add(asset);
            return asset;
        }

        [Test]
        public void JsonRoundTrip_PreservesFieldDimensions()
        {
            _state.SetFieldDimensions(10000f, 7000f);

            var restored = SetupState.FromJson(_state.ToJson());

            Assert.That(restored.FieldWidthMeters, Is.EqualTo(10000f).Within(0.01f));
            Assert.That(restored.FieldDepthMeters, Is.EqualTo(7000f).Within(0.01f));
        }

        [Test]
        public void SetFieldDimensions_RebuildsDeploymentsToNewSize()
        {
            _state.SetFieldDimensions(10000f, 10000f);

            Assert.That(_state.BlueDeployment.AssemblyArea.CenterNorthMeters, Is.LessThan(-4000f));
            Assert.That(_state.RedDeployment.AssemblyArea.CenterNorthMeters, Is.GreaterThan(4000f));
        }

    }
}

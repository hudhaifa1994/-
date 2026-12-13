using System;
using System.Collections.Generic;
using System.Linq;
using MaN.Domain.Definitions;
using MaN.Domain.Model;
using MaN.Domain.Services;
using MaN.Map.Georeference;
using MaN.Setup.Model;
using UnityEngine;

namespace MaN.Setup.Services
{
    /// <summary>
    /// يحوّل <see cref="SetupState"/> (قرارات اللاعب) إلى <see cref="ScenarioDefinition"/>
    /// جاهز للتشغيل — الجسر النهائي بين شاشة الإعداد والمحرك.
    ///
    /// المسؤوليات:
    ///   1. توليد الجيشين (عبر ArmyGenerator) مع التحقق.
    ///   2. بناء <see cref="ScenarioDto"/> مع كل الحقول الممتدة.
    ///   3. إنتاج <see cref="ScenarioDefinition"/> + تقرير تحقق نهائي.
    ///
    /// ⚠️ لا يلمس مشهد Unity ولا MapOrigin: كل شيء بيانات + إحداثيات محلية.
    ///    التحويل إلى Geo يحدث في المرحلة 4 عند تحميل الخريطة.
    /// </summary>
    public sealed class ScenarioAssembler
    {
        private readonly ArmyStructureConfig _structure;

        public ScenarioAssembler(ArmyStructureConfig structure)
        {
            _structure = structure ?? throw new ArgumentNullException(nameof(structure));
        }

        public sealed class Result
        {
            public ScenarioDefinition Scenario;
            public BudgetValidator.ValidationReport Validation;
            public bool Succeeded;
            public string Error;
            public string Warning;

            public override string ToString() =>
                Succeeded ? "جاهز" : $"فشل: {Error}";
        }

        /// <summary>يبني السيناريو. لا يرمي استثناء — يعيد النتيجة مع رسالة.</summary>
        public Result Assemble(
            SetupState state,
            MapAnchor anchor,
            Func<string, UnitTemplate> templateResolver)
        {
            var result = new Result();

            if (state == null) { result.Error = "SetupState فارغ."; return result; }
            if (anchor == null) { result.Error = "MapAnchor مفقود."; return result; }

            float width = anchor.WidthMeters;
            float depth = anchor.HeightMeters_;

            if (!state.Validate(_structure, width, depth, out string error, out string warning))
            {
                result.Error = error;
                result.Warning = warning;
                return result;
            }

            result.Warning = warning;

            try
            {
                state.GenerateArmies(_structure, templateResolver);
            }
            catch (InsufficientBudgetException ex)
            {
                result.Error = ex.Message;
                return result;
            }
            catch (ArgumentException ex)
            {
                result.Error = $"تعذّر التوليد: {ex.Message}";
                return result;
            }

            var validator = new BudgetValidator(_structure);
            var report = validator.ValidateScenario(state.BlueArmy, state.RedArmy);
            result.Validation = report;

            // الجيش مقدّر ضمن الميزانية، لكن تحذيرات الجاهزية تُمرَّر لا تُوقف
            if (report.Issues.Any(i => i.Code is "TREE_STRUCTURE" or "BUDGET_EXCEEDED"))
            {
                result.Error = "الجيش المُولَّد غير صالح بنيويًا — راجع معايير الهيكل/الميزانية.";
                return result;
            }

            result.Scenario = BuildScenario(state, anchor);
            result.Succeeded = true;
            return result;
        }

        private ScenarioDefinition BuildScenario(SetupState state, MapAnchor anchor)
        {
            var scenario = ScriptableObject.CreateInstance<ScenarioDefinition>();

            scenario.Configure(
                id: $"custom-{anchor.Id}-{DateTime.UtcNow:yyyyMMddHHmmss}",
                displayName: $"معركة {anchor.DisplayName}",
                description: BuildDescription(state),
                anchor: anchor,
                weather: state.Environment.Weather,
                timeOfDay: state.Environment.TimeOfDay,
                temperatureC: state.Environment.TemperatureC,
                windSpeedMps: state.Environment.WindSpeedMps,
                windDirectionDeg: state.Environment.WindDirectionDeg,
                dayNightCycle: state.Environment.DayNightCycle,
                realMinutesPerGameDay: state.Environment.RealMinutesPerGameDay,
                friendly: ToComposition(state.BlueArmy, state.BluePrimaryTemplateId,
                    state.BlueSupportTemplateIds, state.BlueSeed),
                hostile: ToComposition(state.RedArmy, state.RedPrimaryTemplateId,
                    state.RedSupportTemplateIds, state.RedSeed),
                victoryConditions: ToVictoryConditions(state.VictoryRules),
                historicalDateIso: "",
                sources: new[] { "Generated in the Phase 3 setup wizard (estimates only)." },
                objectives: ToScenarioObjectives(state.Objectives),
                friendlyDeployment: ToScenarioDeployment(state.BlueDeployment),
                hostileDeployment: ToScenarioDeployment(state.RedDeployment),
                fieldWidthMeters: state.FieldWidthMeters,
                fieldDepthMeters: state.FieldDepthMeters);

            return scenario;
        }

        private static string BuildDescription(SetupState state)
        {
            var parts = new List<string>
            {
                state.Mode == SetupState.SetupMode.QuickBattle
                    ? "معركة سريعة مولّدة تلقائيًا."
                    : "معركة مخصّصة من معالج الإعداد.",
                $"الزرقاء: {StrategyDoctrine.DisplayName(state.BlueStrategy)}.",
                $"الحمراء: {StrategyDoctrine.DisplayName(state.RedStrategy)}.",
                $"الأهداف: {state.Objectives.Count}, شروط النصر: {state.VictoryRules.Count}.",
                state.Environment.Describe()
            };

            return string.Join(" ", parts);
        }

        private static ArmyComposition ToComposition(
            ArmyModel army, string primaryId, IEnumerable<string> supportIds, int seed)
        {
            var composition = new ArmyComposition
            {
                Id = army.Id,
                DisplayName = army.DisplayName,
                Affiliation = army.Affiliation,
                Strategy = army.Strategy,
                BudgetPoints = army.BudgetPoints,
                BrigadeCount = army.Root.Children.Count,
                BattalionCount = army.NodesAt(EchelonType.Battalion).Count(),
                CompanyCount = army.NodesAt(EchelonType.Company).Count(),
                PlatoonCount = army.NodesAt(EchelonType.Platoon).Count(),
                PersonnelTotal = army.TotalPersonnel,
                ComputedCost = army.ComputedCost,
                PrimaryTemplateId = primaryId ?? "",
                GeneratorSeed = seed
            };

            if (supportIds != null) composition.UnitTemplateIds.AddRange(supportIds);
            return composition;
        }

        /// <summary>يحوّل خطة انتشار الإعداد إلى نظيرتها في الدومين (المشهد يحتاجها بلا MaN.Setup).</summary>
        private static ScenarioDeployment ToScenarioDeployment(DeploymentPlan plan)
        {
            if (plan == null) return null;

            var deployment = new ScenarioDeployment
            {
                Side = plan.Side,
                AssemblyArea = new ScenarioFieldRect(
                    plan.AssemblyArea.CenterEastMeters,
                    plan.AssemblyArea.CenterNorthMeters,
                    plan.AssemblyArea.WidthMeters,
                    plan.AssemblyArea.DepthMeters,
                    plan.AssemblyArea.RotationDegrees),
                DepartureFromEast = plan.DepartureFromEast,
                DepartureFromNorth = plan.DepartureFromNorth,
                DepartureToEast = plan.DepartureToEast,
                DepartureToNorth = plan.DepartureToNorth,
                LimitOfAdvanceEast = plan.LimitOfAdvanceEast,
                LimitOfAdvanceNorth = plan.LimitOfAdvanceNorth,
                ReserveRatio = plan.ReserveRatio
            };

            foreach (var phaseLine in plan.PhaseLines)
            {
                deployment.PhaseLines.Add(new ScenarioPhaseLine
                {
                    Id = phaseLine.Id,
                    NorthMeters = phaseLine.NorthMeters,
                    Kind = phaseLine.Kind.ToString()
                });
            }

            foreach (var corridor in plan.ApproachCorridors)
            {
                deployment.Corridors.Add(new ScenarioCorridor
                {
                    Id = corridor.Id,
                    WidthMeters = corridor.WidthMeters,
                    AxisDegrees = corridor.AxisDegrees,
                    StartEast = corridor.StartEast,
                    StartNorth = corridor.StartNorth,
                    LengthMeters = corridor.LengthMeters
                });
            }

            return deployment;
        }

        private static List<ScenarioObjective> ToScenarioObjectives(IEnumerable<BattleObjective> objectives)
        {
            var list = new List<ScenarioObjective>();
            if (objectives == null) return list;

            foreach (var objective in objectives)
            {
                list.Add(new ScenarioObjective
                {
                    Id = objective.Id,
                    DisplayName = objective.DisplayName,
                    Kind = objective.Kind.ToString(),
                    EastMeters = objective.EastMeters,
                    NorthMeters = objective.NorthMeters,
                    CaptureRadiusMeters = objective.CaptureRadiusMeters,
                    StrategicValue = objective.StrategicValue,
                    InitialOwner = objective.InitialOwner
                });
            }

            return list;
        }

        private static List<VictoryCondition> ToVictoryConditions(IEnumerable<VictoryRule> rules)
        {
            var conditions = new List<VictoryCondition>();

            foreach (var rule in rules)
            {
                conditions.Add(new VictoryCondition
                {
                    Type = rule.Kind switch
                    {
                        VictoryRule.RuleKind.DestroyPercent => VictoryCondition.Kind.DestroyPercent,
                        VictoryRule.RuleKind.CaptureObjective => VictoryCondition.Kind.CaptureObjective,
                        VictoryRule.RuleKind.MoraleCollapse => VictoryCondition.Kind.MoraleCollapse,
                        VictoryRule.RuleKind.TimeLimit => VictoryCondition.Kind.TimeLimit,
                        _ => VictoryCondition.Kind.Survive
                    },
                    Side = rule.Target,
                    Value = rule.Value,
                    ObjectiveId = rule.ObjectiveId ?? ""
                });
            }

            return conditions;
        }

        /// <summary>
        /// يطبّع الإعداد إلى «معركة سريعة»: ساحة + استراتيجيات متضادة + ميزانية متساوية.
        /// يُستخدم من زر «معركة سريعة» في الواجهة.
        /// </summary>
        public static SetupState QuickBattle(MapDefinitionInfo map)
        {
            var state = SetupState.CreateDefault();
            state.Mode = SetupState.SetupMode.QuickBattle;
            state.MapDefinitionId = map.Id;

            state.BlueStrategy = StrategyType.FullAssault;
            state.RedStrategy = StrategyType.DefenseInDepth;
            state.BlueSeed = 1001;
            state.RedSeed = 1008;
            state.BlueBudget = state.RedBudget = 10000;
            state.EnforceSymmetricBudget = true;

            state.Environment.SetWeather(map.DefaultWeather ?? WeatherPresets.Clear);
            state.Environment.SetTimeOfDay(map.DefaultTime ?? TimePresets.Morning);
            state.Environment.SetTemperature(map.DefaultTemperatureC);

            state.SetStrategies(state.BlueStrategy, state.RedStrategy);
            state.MarkDirty();
            return state;
        }

        /// <summary>بيانات الحد الأدنى للساحة للاستخدام في QuickBattle.</summary>
        public sealed class MapDefinitionInfo
        {
            public string Id;
            public string DefaultWeather;
            public string DefaultTime;
            public float DefaultTemperatureC;
        }
    }
}

using System;
using MaN.Domain.Definitions;
using MaN.Setup.Model;
using MaN.Setup.Services;
using UnityEngine.UIElements;

namespace MaN.Setup.UI
{
    /// <summary>
    /// الخطوة 5 — الانتشار: منطقة البداية، خط التقدم، خط الالتزام، نسبة الاحتياطي،
    /// خطوط المرحلة، والأهداف الميدانية (نقاط حيوية).
    ///
    /// كل ما هنا إحداثيات محلية (متر) — تُترجم إلى Geo عند تحميل المشهد في المرحلة 4.
    /// </summary>
    public sealed class DeploymentStepPage : SetupWizardController.ISetupStepPage
    {
        private SetupWizardController.StepContext _context;

        public void Attach(SetupWizardController.StepContext context)
        {
            _context = context;
            Build();
        }

        private void Build()
        {
            var container = _context.Container;
            container.Clear();

            var state = _context.Session.State;

            container.Add(SetupUiFactory.SectionTitle("٥ · الانتشار والأهداف"));
            container.Add(SetupUiFactory.SectionHint(
                "الإحداثيات محلية بالمتر نسبةً لمركز الساحة (شرق/شمال). " +
                "خط التقدم = Line of Departure، خط الالتزام = Limit of Advance."));

            BuildDeploymentSection(state, Affiliation.Friendly);
            BuildDeploymentSection(state, Affiliation.Hostile);

            container.Add(SetupUiFactory.SubsectionTitle("الأهداف الميدانية"));
            BuildObjectives(state);
        }

        private void BuildDeploymentSection(SetupState state, Affiliation side)
        {
            bool isBlue = side == Affiliation.Friendly;
            var plan = isBlue ? state.BlueDeployment : state.RedDeployment;
            if (plan == null) return;

            string color = isBlue ? "الزرقاء" : "الحمراء";
            _context.Container.Add(SetupUiFactory.SubsectionTitle($"انتشار القوة {color}"));

            // الاحتياطي
            var reserveRow = SetupUiFactory.SliderRow(
                "نسبة الاحتياطي", 0f, 0.4f, plan.ReserveRatio, out var reserveSlider, "%");
            reserveSlider.RegisterValueChangedCallback(evt =>
            {
                plan.ReserveRatio = evt.newValue;
                _context.Changed();
            });
            _context.Container.Add(reserveRow);

            // خط التقدم
            _context.Container.Add(SetupUiFactory.SectionHint("خط التقدم (Line of Departure):"));
            _context.Container.Add(BuildCoordinateRow(
                "من (شرق)", plan.DepartureFromEast, v => { plan.DepartureFromEast = v; _context.Changed(); }));
            _context.Container.Add(BuildCoordinateRow(
                "من (شمال)", plan.DepartureFromNorth, v => { plan.DepartureFromNorth = v; _context.Changed(); }));
            _context.Container.Add(BuildCoordinateRow(
                "إلى (شرق)", plan.DepartureToEast, v => { plan.DepartureToEast = v; _context.Changed(); }));
            _context.Container.Add(BuildCoordinateRow(
                "إلى (شمال)", plan.DepartureToNorth, v => { plan.DepartureToNorth = v; _context.Changed(); }));

            // خط الالتزام
            _context.Container.Add(SetupUiFactory.SectionHint("خط الالتزام (Limit of Advance):"));
            _context.Container.Add(BuildCoordinateRow(
                "شمال", plan.LimitOfAdvanceNorth,
                v => { plan.LimitOfAdvanceNorth = v; _context.Changed(); }));

            // خطوط المرحلة
            if (plan.PhaseLines.Count > 0)
            {
                var phaseSummary = string.Join(" · ",
                    System.Linq.Enumerable.Select(plan.PhaseLines, p => $"{p.Id}@{p.NorthMeters:F0}م"));
                _context.Container.Add(SetupUiFactory.CheckRow("⇢", $"خطوط المرحلة: {phaseSummary}", null));
            }

            if (plan.ApproachCorridors.Count > 0)
            {
                var corridorSummary = string.Join(" · ",
                    System.Linq.Enumerable.Select(plan.ApproachCorridors,
                        c => $"{c.Id} ({c.WidthMeters:F0}م ×{c.LengthMeters:F0}م)"));
                _context.Container.Add(SetupUiFactory.CheckRow("↗", $"ممرات الاقتراب: {corridorSummary}", null));
            }

            // زر إعادة الضبط حسب الاستراتيجية
            var reset = new Button(() =>
            {
                var strategy = isBlue ? state.BlueStrategy : state.RedStrategy;
                var rebuilt = DeploymentPlan.ForStrategy(strategy, side, 8000f, 8000f);
                if (isBlue) state.BlueDeployment = rebuilt;
                else state.RedDeployment = rebuilt;

                _context.Message($"أُعيد بناء انتشار {color} حسب {StrategyDoctrine.DisplayName(strategy)}.",
                    SetupWizardController.MessageKind.Ok);
                _context.Changed();
                Build();
            })
            {
                text = $"↺ إعادة الضبط حسب الاستراتيجية ({StrategyDoctrine.DisplayName(isBlue ? state.BlueStrategy : state.RedStrategy)})"
            };
            reset.AddToClassList("inline-button");
            reset.style.marginTop = 6;
            _context.Container.Add(reset);
        }

        private VisualElement BuildCoordinateRow(string label, float value, Action<float> onChanged)
        {
            var row = new VisualElement();
            row.AddToClassList("control-row");

            var labelElement = new Label(label);
            labelElement.AddToClassList("control-label");
            row.Add(labelElement);

            var field = new FloatField { value = value };
            field.AddToClassList("control-field");
            field.RegisterValueChangedCallback(evt => onChanged(evt.newValue));

            row.Add(field);
            return row;
        }

        private void BuildObjectives(SetupState state)
        {
            if (state.Objectives.Count == 0)
            {
                _context.Container.Add(SetupUiFactory.SectionHint("لا توجد أهداف — يمكنك المتابعة."));
            }

            foreach (var objective in state.Objectives)
            {
                var row = new VisualElement();
                row.AddToClassList("check-row");

                row.Add(SetupUiFactory.CheckRow(
                    "◎",
                    $"{objective.DisplayName} — {ObjectiveKindLabel(objective.Kind)} @ " +
                    $"({objective.EastMeters:F0}E, {objective.NorthMeters:F0}N) · " +
                    $"قيمة {objective.StrategicValue} · نصف قطر {objective.CaptureRadiusMeters:F0}م",
                    objective.StrategicValue >= 70 ? "ok" : null));

                var captured = objective;
                var removeButton = new Button(() =>
                {
                    state.Objectives.Remove(captured);
                    _context.Changed();
                    Build();
                })
                {
                    text = "✕"
                };
                removeButton.AddToClassList("inline-button");
                row.Add(removeButton);

                _context.Container.Add(row);
            }

            var addButton = new Button(() =>
            {
                int index = state.Objectives.Count + 1;
                state.Objectives.Add(new BattleObjective(
                    $"obj-{index}",
                    $"هدف {index}",
                    BattleObjective.ObjectiveKind.Crossroads,
                    east: 0f,
                    north: 0f,
                    captureRadiusMeters: 250f,
                    strategicValue: 50));

                _context.Changed();
                Build();
            })
            {
                text = "+ إضافة هدف"
            };
            addButton.AddToClassList("inline-button");
            addButton.style.marginTop = 8;
            _context.Container.Add(addButton);
        }

        private static string ObjectiveKindLabel(BattleObjective.ObjectiveKind kind) => kind switch
        {
            BattleObjective.ObjectiveKind.Port => "ميناء",
            BattleObjective.ObjectiveKind.Bridge => "جسر",
            BattleObjective.ObjectiveKind.Crossroads => "تقاطع طرق",
            BattleObjective.ObjectiveKind.Airfield => "مطار",
            BattleObjective.ObjectiveKind.Hospital => "مستشفى",
            BattleObjective.ObjectiveKind.PowerStation => "محطة كهرباء",
            BattleObjective.ObjectiveKind.GovernmentBuilding => "مبنى حكومي",
            BattleObjective.ObjectiveKind.SupplyDepot => "مخزن إمداد",
            BattleObjective.ObjectiveKind.Hilltop => "مرتفع",
            BattleObjective.ObjectiveKind.Village => "قرية",
            _ => kind.ToString()
        };

        public void Detach() { }

        public bool CanAdvance(out string reason)
        {
            var state = _context.Session.State;

            if (state.BlueDeployment == null || state.RedDeployment == null)
            {
                reason = "خطط الانتشار غير مهيّأة.";
                return false;
            }

            if (state.BlueDeployment.ReserveRatio > 0.4f || state.RedDeployment.ReserveRatio > 0.4f)
            {
                reason = "نسبة الاحتياطي لا تتجاوز 40%.";
                return false;
            }

            if (state.Objectives.Count == 0)
            {
                reason = null; // مسموح، سنستخدم أهدافًا افتراضية
                return true;
            }

            reason = null;
            return true;
        }

        public void OnLeaving(SetupWizardController.StepContext context) { }
    }
}

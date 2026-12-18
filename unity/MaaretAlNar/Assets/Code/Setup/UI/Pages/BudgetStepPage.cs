using MaN.Domain.Definitions;
using MaN.Domain.Services;
using MaN.Setup.Model;
using UnityEngine.UIElements;

namespace MaN.Setup.UI
{
    /// <summary>
    /// الخطوة 3 — الميزانية: تخصيص النقاط لكل جيش، مع توليد فوري ومعاينة حيّة
    /// (عدد الفصائل/الأفراد/التكلفة) وتحذير عند تجاوز/عدم استغلال الميزانية.
    ///
    /// زر «توليد/تحديث» يشغّل ArmyGenerator — فيُرى أثر الميزانية قبل الخطوة التالية.
    /// </summary>
    public sealed class BudgetStepPage : SetupWizardController.ISetupStepPage
    {
        private SetupWizardController.StepContext _context;
        private VisualElement _previewContainer;

        public void Attach(SetupWizardController.StepContext context)
        {
            _context = context;
            var state = context.Session.State;

            context.Container.Add(SetupUiFactory.SectionTitle("٣ · الميزانية"));
            var structure = Structure;
            string minimumText = structure != null
                ? $"{structure.MinBrigades} ألوية × {structure.MinBattalionsPerBrigade} كتائب × " +
                  $"{structure.MinCompaniesPerBattalion} سرايا × {structure.MinPlatoonsPerCompany} فصائل"
                : "غير متاح (أصل الهيكل مفقود)";

            context.Container.Add(SetupUiFactory.SectionHint(
                "الميزانية تُوزَّع كالتالي: 1 نقطة لكل فرد + تكلفة الأسلحة + الذخيرة. " +
                $"الحد الأدنى لتشكيل صالح = {minimumText}."));

            BuildSymmetryRow(state);
            BuildBudgetSlider(state, "القوة الزرقاء", true);
            BuildBudgetSlider(state, "القوة الحمراء", false);

            context.Container.Add(SetupUiFactory.Spacer(8));

            var generateButton = new Button(TryGenerate) { text = "⚙ توليد/تحديث الجيشين" };
            generateButton.AddToClassList("footer-button");
            generateButton.AddToClassList("footer-button-primary");
            generateButton.style.marginTop = 10;
            context.Container.Add(generateButton);

            _previewContainer = new VisualElement();
            context.Container.Add(_previewContainer);

            RefreshPreview();

            if (structure != null)
            {
                context.Container.Add(SetupUiFactory.SectionHint(
                    $"العتبات: اختلال ≤{structure.WarningImbalancePercent}% مقبول، " +
                    $"≤{structure.MaxImbalancePercent}% تحذير، >{structure.MaxImbalancePercent}% خطأ."));
            }
        }

        private ArmyStructureConfig Structure => _context.Session.Structure;

        private void BuildSymmetryRow(SetupState state)
        {
            var row = new VisualElement();
            row.AddToClassList("control-row");

            var checkbox = new Toggle("ميزانية متماثلة للجيشين") { value = state.EnforceSymmetricBudget };
            checkbox.RegisterValueChangedCallback(evt =>
            {
                state.EnforceSymmetricBudget = evt.newValue;
                if (evt.newValue)
                {
                    int shared = state.BlueBudget;
                    state.SetBudget(shared, shared);
                }

                _context.Changed();
                TryGenerate();
            });

            row.Add(checkbox);
            _context.Container.Add(row);
        }

        private void BuildBudgetSlider(SetupState state, string label, bool blue)
        {
            float current = blue ? state.BlueBudget : state.RedBudget;
            bool disabled = state.EnforceSymmetricBudget && !blue;

            var row = new VisualElement();
            row.AddToClassList("control-row");

            var labelElement = new Label(label);
            labelElement.AddToClassList("control-label");
            row.Add(labelElement);

            var slider = new Slider(2000, 25000) { value = current };
            slider.AddToClassList("slider");
            slider.style.flexGrow = 1f;
            slider.SetEnabled(!disabled);

            var valueLabel = new Label($"{current:N0}");
            valueLabel.AddToClassList("control-value");
            valueLabel.style.width = 90;

            slider.RegisterValueChangedCallback(evt =>
            {
                int value = UnityEngine.Mathf.RoundToInt(evt.newValue / 500f) * 500;

                if (state.EnforceSymmetricBudget)
                    state.SetBudget(value, value);
                else if (blue)
                    state.SetBudget(value, state.RedBudget);
                else
                    state.SetBudget(state.BlueBudget, value);

                valueLabel.text = $"{(blue ? state.BlueBudget : state.RedBudget):N0}";
            });

            row.Add(slider);
            row.Add(valueLabel);
            _context.Container.Add(row);
        }

        private void TryGenerate()
        {
            var state = _context.Session.State;

            if (Structure == null)
            {
                _context.Message("ArmyStructureConfig غير مربوط — نفّذ MaN → Phase 2 → Create Domain Assets.",
                    SetupWizardController.MessageKind.Error);
                return;
            }

            if (!_context.Controller.TryGenerate())
            {
                // فشل التوليد = ميزانية غير كافية؛ نُظهر الأرقام
                _context.Message(_context.Session.LastError, SetupWizardController.MessageKind.Error);
                return;
            }

            _context.Changed();
            RefreshPreview();

            var validator = new BudgetValidator(Structure);
            var report = validator.ValidateBalance(state.BlueArmy, state.RedArmy);

            if (report.HasErrors)
                _context.Message("الميزانية غير متوازنة — راجع الإحصاءات.", SetupWizardController.MessageKind.Warning);
            else
                _context.Message("تم توليد الجيشين بنجاح.", SetupWizardController.MessageKind.Ok);
        }

        private void RefreshPreview()
        {
            if (_previewContainer == null) return;

            _previewContainer.Clear();

            var state = _context.Session.State;
            if (!state.ArmiesGenerated) return;

            _previewContainer.Add(SetupUiFactory.SubsectionTitle("معاينة حيّة"));

            var blue = state.BlueArmy;
            var red = state.RedArmy;

            _previewContainer.Add(SetupUiFactory.StatGrid(
                ("أفراد الزرقاء", $"{blue.TotalPersonnel:N0}", Tone(blue.ComputedCost, blue.BudgetPoints)),
                ("تكلفة الزرقاء", $"{blue.ComputedCost:N0}", Tone(blue.ComputedCost, blue.BudgetPoints)),
                ("فصائل الزرقاء", $"{blue.NodesAt(MaN.Domain.Definitions.EchelonType.Platoon).Count():N0}", null),
                ("أفراد الحمراء", $"{red.TotalPersonnel:N0}", Tone(red.ComputedCost, red.BudgetPoints)),
                ("تكلفة الحمراء", $"{red.ComputedCost:N0}", Tone(red.ComputedCost, red.BudgetPoints)),
                ("فصائل الحمراء", $"{red.NodesAt(MaN.Domain.Definitions.EchelonType.Platoon).Count():N0}", null)));

            _previewContainer.Add(SetupUiFactory.SectionHint("استهلاك ميزانية الزرقاء:"));
            _previewContainer.Add(SetupUiFactory.BudgetBar(
                blue.BudgetPoints > 0 ? (float)blue.ComputedCost / blue.BudgetPoints : 0f));

            _previewContainer.Add(SetupUiFactory.SectionHint("استهلاك ميزانية الحمراء:"));
            _previewContainer.Add(SetupUiFactory.BudgetBar(
                red.BudgetPoints > 0 ? (float)red.ComputedCost / red.BudgetPoints : 0f));

            float utilization = blue.BudgetPoints > 0 ? (float)blue.ComputedCost / blue.BudgetPoints : 0f;
            if (utilization < 0.5f)
            {
                _previewContainer.Add(SetupUiFactory.CheckRow("⚠",
                    $"الميزانية غير مستغلة ({utilization:P0}) — قد يكون الجيش ضعيفًا.", "warn"));
            }
        }

        private static string Tone(long cost, int budget) =>
            cost > budget ? "value-bad" : cost > budget * 0.95 ? "value-warn" : "value-ok";

        public void Detach() => _previewContainer = null;

        public bool CanAdvance(out string reason)
        {
            var state = _context.Session.State;

            if (!state.ArmiesGenerated)
            {
                reason = "اضغط «توليد/تحديث الجيشين» أولًا.";
                return false;
            }

            if (state.BlueArmy.ComputedCost > state.BlueBudget)
            {
                reason = $"تكلفة الزرقاء ({state.BlueArmy.ComputedCost:N0}) تتجاوز ميزانيتها.";
                return false;
            }

            if (state.RedArmy.ComputedCost > state.RedBudget)
            {
                reason = $"تكلفة الحمراء ({state.RedArmy.ComputedCost:N0}) تتجاوز ميزانيتها.";
                return false;
            }

            reason = null;
            return true;
        }

        public void OnLeaving(SetupWizardController.StepContext context) { }
    }
}

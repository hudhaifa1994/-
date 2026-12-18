using System;
using System.Collections.Generic;
using System.Linq;
using MaN.Domain.Definitions;
using MaN.Domain.Services;
using MaN.Setup.Model;
using UnityEngine.UIElements;

namespace MaN.Setup.UI
{
    /// <summary>
    /// الخطوة 2 — الجيشان: القوالب الأساسية والداعمة لكل جيش، واسم كل جيش.
    ///
    /// تُظهر تكلفة كل قالب (بشر + أسلحة) ليعرف اللاعب أثر اختياره قبل توزيع الميزانية.
    /// </summary>
    public sealed class ArmiesStepPage : SetupWizardController.ISetupStepPage
    {
        private SetupWizardController.StepContext _context;

        // كل القوالب المتاحة (تُحمَّل مرة واحدة)
        private readonly List<UnitTemplate> _templates = new();

        public void Attach(SetupWizardController.StepContext context)
        {
            _context = context;
            var state = context.Session.State;

            context.Container.Add(SetupUiFactory.SectionTitle("٢ · تشكيل الجيشان"));
            context.Container.Add(SetupUiFactory.SectionHint(
                "كل جيش يُبنى من قالب فصيل أساسي + قوالب داعمة. " +
                "التكلفة تُحسب من الأشخاص + الأسلحة + الذخيرة. القيم تقديرية للتوازن (ADR-017)."));

            LoadTemplates();

            if (_templates.Count == 0)
            {
                context.Container.Add(SetupUiFactory.SectionHint(
                    "⚠️ لا توجد قوالب وحدات. نفّذ MaN → Phase 2 → Create Unit Templates أولًا."));
                return;
            }

            BuildArmySection(context, state, Affiliation.Friendly);
            BuildArmySection(context, state, Affiliation.Hostile);

            BuildTemplateReference();
        }

        private void LoadTemplates()
        {
            _templates.Clear();
#if UNITY_EDITOR
            foreach (string guid in UnityEditor.AssetDatabase.FindAssets("t:UnitTemplate"))
            {
                string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
                var template = UnityEditor.AssetDatabase.LoadAssetAtPath<UnitTemplate>(path);
                if (template != null) _templates.Add(template);
            }
#endif
            _templates.Sort((a, b) => string.Compare(a.Id, b.Id, StringComparison.Ordinal));
        }

        private void BuildArmySection(
            SetupWizardController.StepContext context, SetupState state, Affiliation side)
        {
            bool isBlue = side == Affiliation.Friendly;
            string color = isBlue ? "الزرقاء" : "الحمراء";
            string currentPrimary = isBlue ? state.BluePrimaryTemplateId : state.RedPrimaryTemplateId;
            var supportList = isBlue ? state.BlueSupportTemplateIds : state.RedSupportTemplateIds;

            context.Container.Add(SetupUiFactory.SubsectionTitle($"القوة {color}"));

            // اسم الجيش
            var nameField = new TextField("الاسم")
            {
                value = isBlue ? state.BlueArmyName : state.RedArmyName
            };
            nameField.AddToClassList("control-field");
            nameField.RegisterValueChangedCallback(evt =>
            {
                if (isBlue) state.BlueArmyName = evt.newValue;
                else state.RedArmyName = evt.newValue;
                context.Changed();
            });

            var nameRow = new VisualElement();
            nameRow.AddToClassList("control-row");
            var nameLabel = new Label("اسم الجيش");
            nameLabel.AddToClassList("control-label");
            nameRow.Add(nameLabel);
            nameRow.Add(nameField);
            context.Container.Add(nameRow);

            // قائمة القوالب الأساسية
            var row = SetupUiFactory.CardRow();

            foreach (var template in _templates)
            {
                if (!template.IsValid(out _)) continue;

                bool selected = template.Id == currentPrimary;
                int cost = (int)template.TotalBudgetCost;

                var card = SetupUiFactory.Card(
                    template.DisplayName,
                    $"{EchelonLabel(template.Echelon)} · {template.NominalStrength} فرد · {template.Weapons.Count} سلاح",
                    $"{RoleLabel(template.Role)} · تكلفة القالب ≈ {cost:N0} نقطة",
                    $"{cost:N0} نقطة");

                if (selected)
                {
                    card.AddToClassList("is-selected");
                }
                else
                {
                    card.RegisterCallback<ClickEvent>(_ =>
                    {
                        if (isBlue) state.BluePrimaryTemplateId = template.Id;
                        else state.RedPrimaryTemplateId = template.Id;

                        context.Message($"قالب {color}: {template.DisplayName} ({cost:N0} نقطة)",
                            SetupWizardController.MessageKind.Ok);
                        context.Changed();
                        Refresh();
                    });
                }

                row.Add(card);
            }

            context.Container.Add(row);

            // القوالب الداعمة (متعدد الاختيار)
            context.Container.Add(SetupUiFactory.SectionHint("قوالب داعمة (تُمنح لبعض الفصائل عشوائيًا):"));

            var supportRow = new VisualElement();
            supportRow.style.flexDirection = FlexDirection.Row;
            supportRow.style.flexWrap = Wrap.Wrap;

            foreach (var template in _templates)
            {
                bool active = supportList.Contains(template.Id);
                string id = template.Id;

                var button = SetupUiFactory.InlineButton(
                    template.DisplayName,
                    () =>
                    {
                        if (supportList.Contains(id)) supportList.Remove(id);
                        else supportList.Add(id);

                        context.Changed();
                        Refresh();
                    },
                    active);

                supportRow.Add(button);
            }

            context.Container.Add(supportRow);

            // معاينة سريعة
            context.Container.Add(BuildPreview(context, state, side));
        }

        private VisualElement BuildPreview(
            SetupWizardController.StepContext context, SetupState state, Affiliation side)
        {
            var container = new VisualElement();
            bool isBlue = side == Affiliation.Friendly;

            if (!state.ArmiesGenerated) return container;

            var army = isBlue ? state.BlueArmy : state.RedArmy;
            if (army == null) return container;

            container.Add(SetupUiFactory.SectionHint(
                $"المعاينة: {army.TotalNodes:N0} عقدة · {army.TotalPersonnel:N0} فرد · " +
                $"تكلفة {army.ComputedCost:N0} / {army.BudgetPoints:N0}"));

            return container;
        }

        private void BuildTemplateReference()
        {
            _context.Container.Add(SetupUiFactory.SubsectionTitle("مرجع سريع"));

            var container = new VisualElement();
            foreach (var template in _templates.Take(12))
            {
                container.Add(SetupUiFactory.CheckRow(
                    "•",
                    $"{template.DisplayName} — {template.NominalStrength} فرد، " +
                    $"{template.Weapons.Count} سلاح، ≈{template.TotalBudgetCost:N0} نقطة",
                    null));
            }

            _context.Container.Add(container);
        }

        private void Refresh()
        {
            var container = _context.Container;
            container.Clear();

            var state = _context.Session.State;

            container.Add(SetupUiFactory.SectionTitle("٢ · تشكيل الجيشان"));
            container.Add(SetupUiFactory.SectionHint(
                "كل جيش يُبنى من قالب فصيل أساسي + قوالب داعمة. " +
                "التكلفة تُحسب من الأشخاص + الأسلحة + الذخيرة. القيم تقديرية للتوازن (ADR-017)."));

            BuildArmySection(_context, state, Affiliation.Friendly);
            BuildArmySection(_context, state, Affiliation.Hostile);
            BuildTemplateReference();
        }

        public void Detach()
        {
            _templates.Clear();
        }

        public bool CanAdvance(out string reason)
        {
            var state = _context.Session.State;

            if (!_templates.Any(t => t.Id == state.BluePrimaryTemplateId))
            {
                reason = "اختر قالبًا أساسيًا للقوة الزرقاء.";
                return false;
            }

            if (!_templates.Any(t => t.Id == state.RedPrimaryTemplateId))
            {
                reason = "اختر قالبًا أساسيًا للقوة الحمراء.";
                return false;
            }

            reason = null;
            return true;
        }

        public void OnLeaving(SetupWizardController.StepContext context) { }

        private static string EchelonLabel(EchelonType echelon) => echelon switch
        {
            EchelonType.FireTeam => "جماعة",
            EchelonType.Squad => "قسم",
            EchelonType.Platoon => "فصيل",
            EchelonType.Company => "سرية",
            EchelonType.Battalion => "كتيبة",
            _ => echelon.ToString()
        };

        private static string RoleLabel(UnitRole role) => role switch
        {
            UnitRole.Infantry => "مشاة",
            UnitRole.Mechanized => "ميكا",
            UnitRole.Armor => "مدرعات",
            UnitRole.Artillery => "مدفعية",
            UnitRole.Recon => "استطلاع",
            UnitRole.AirDefense => "دفاع جوي",
            UnitRole.Engineer => "هندسة",
            UnitRole.Signals => "إشارة",
            UnitRole.Supply => "إمداد",
            UnitRole.Medical => "طبي",
            UnitRole.SpecialForces => "قوات خاصة",
            _ => role.ToString()
        };
    }
}

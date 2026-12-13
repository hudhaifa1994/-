using System;
using MaN.Domain.Definitions;
using MaN.Setup.Model;
using MaN.Setup.Services;
using UnityEngine.UIElements;

namespace MaN.Setup.UI
{
    /// <summary>
    /// الخطوة 4 — الاستراتيجية: اختيار واحدة من الثماني لكل جيش، مع شرح العقيدة
    /// (نقاط القوة/الضعف، نسبة الاحتياطي، التضاريس الملائمة) والاستراتيجية البديلة.
    ///
    /// أهمية هذه الخطوة: الاستراتيجية تُهيّئ خطة الانتشار (الخطوة 5) وتوجّه قائد المرحلة 6.
    /// </summary>
    public sealed class StrategyStepPage : SetupWizardController.ISetupStepPage
    {
        private SetupWizardController.StepContext _context;

        public void Attach(SetupWizardController.StepContext context)
        {
            _context = context;
            var state = context.Session.State;

            context.Container.Add(SetupUiFactory.SectionTitle("٤ · الاستراتيجية"));
            context.Container.Add(SetupUiFactory.SectionHint(
                "اختر استراتيجية كل جيش. تُهيّئ خطة الانتشار تلقائيًا وتوجّه قائد المعركة " +
                "في المرحلة 6، ويستخدمها مستشار LLM في المرحلة 7."));

            BuildStrategySection(context, state, Affiliation.Friendly);
            BuildStrategySection(context, state, Affiliation.Hostile);

            // بدائل
            context.Container.Add(SetupUiFactory.SubsectionTitle("الاستراتيجية البديلة (عند فشل الأولى)"));
            BuildFallbackRow(context, state, Affiliation.Friendly);
            BuildFallbackRow(context, state, Affiliation.Hostile);
        }

        private void BuildStrategySection(
            SetupWizardController.StepContext context, SetupState state, Affiliation side)
        {
            bool isBlue = side == Affiliation.Friendly;
            string color = isBlue ? "الزرقاء" : "الحمراء";
            var selected = isBlue ? state.BlueStrategy : state.RedStrategy;

            context.Container.Add(SetupUiFactory.SubsectionTitle($"استراتيجية القوة {color}"));

            var row = SetupUiFactory.CardRow();

            foreach (StrategyType strategy in Enum.GetValues(typeof(StrategyType)))
            {
                var doctrine = StrategyDoctrine.Get(strategy);
                bool isSelected = strategy == selected;

                string badge = isSelected ? "✓ مختارة" : null;
                var card = SetupUiFactory.Card(
                    doctrine.DisplayName,
                    $"هجوم {doctrine.OffensiveRatio:P0} · احتياط {doctrine.ReserveRatio:P0} · عمق {doctrine.RequiredDepthMeters:N0} م",
                    doctrine.Summary,
                    badge);

                if (isSelected) card.AddToClassList("is-selected");

                var captured = strategy;
                card.RegisterCallback<ClickEvent>(_ =>
                {
                    ApplyStrategy(context, state, side, captured);
                    Refresh();
                });

                row.Add(card);
            }

            context.Container.Add(row);

            // تفاصيل الاستراتيجية المختارة
            context.Container.Add(BuildDoctrineDetails(selected));
        }

        private static void ApplyStrategy(
            SetupWizardController.StepContext context, SetupState state,
            Affiliation side, StrategyType strategy)
        {
            if (side == Affiliation.Friendly)
            {
                state.SetStrategies(strategy, state.RedStrategy, state.BlueFallback, state.RedFallback);
            }
            else
            {
                state.SetStrategies(state.BlueStrategy, strategy, state.BlueFallback, state.RedFallback);
            }

            context.Message(
                $"{StrategyDoctrine.DisplayName(strategy)}: {StrategyDoctrine.Get(strategy).Summary}",
                SetupWizardController.MessageKind.Info);

            context.Changed();
        }

        private static VisualElement BuildDoctrineDetails(StrategyType strategy)
        {
            var doctrine = StrategyDoctrine.Get(strategy);
            var container = new VisualElement();

            container.Add(SetupUiFactory.SubsectionTitle($"تفاصيل: {doctrine.DisplayName}"));

            foreach (string point in doctrine.KeyPoints)
                container.Add(SetupUiFactory.CheckRow("▪", point, null));

            container.Add(SetupUiFactory.StatGrid(
                ("الهجوم", $"{doctrine.OffensiveRatio:P0}", null),
                ("الاحتياطي", $"{doctrine.ReserveRatio:P0}", null),
                ("العمق المطلوب", $"{doctrine.RequiredDepthMeters:N0} م", null),
                ("البديل الموصى به", StrategyDoctrine.DisplayName(doctrine.RecommendedFallback), null)));

            return container;
        }

        private static void BuildFallbackRow(
            SetupWizardController.StepContext context, SetupState state, Affiliation side)
        {
            bool isBlue = side == Affiliation.Friendly;
            var current = isBlue ? state.BlueFallback : state.RedFallback;

            var row = new VisualElement();
            row.AddToClassList("control-row");

            var label = new Label(isBlue ? "بديل الزرقاء" : "بديل الحمراء");
            label.AddToClassList("control-label");
            row.Add(label);

            var choices = new VisualElement();
            choices.style.flexDirection = FlexDirection.Row;
            choices.style.flexWrap = Wrap.Wrap;

            foreach (StrategyType strategy in Enum.GetValues(typeof(StrategyType)))
            {
                var captured = strategy;
                var button = SetupUiFactory.InlineButton(
                    StrategyDoctrine.DisplayName(strategy),
                    () =>
                    {
                        if (isBlue)
                            state.SetStrategies(state.BlueStrategy, state.RedStrategy, captured, state.RedFallback);
                        else
                            state.SetStrategies(state.BlueStrategy, state.RedStrategy, state.BlueFallback, captured);

                        context.Changed();
                    },
                    strategy == current);

                choices.Add(button);
            }

            row.Add(choices);
            context.Container.Add(row);
        }

        private void Refresh()
        {
            var container = _context.Container;
            container.Clear();

            var state = _context.Session.State;

            container.Add(SetupUiFactory.SectionTitle("٤ · الاستراتيجية"));
            container.Add(SetupUiFactory.SectionHint(
                "اختر استراتيجية كل جيش. تُهيّئ خطة الانتشار تلقائيًا وتوجّه قائد المعركة."));

            BuildStrategySection(_context, state, Affiliation.Friendly);
            BuildStrategySection(_context, state, Affiliation.Hostile);

            container.Add(SetupUiFactory.SubsectionTitle("الاستراتيجية البديلة (عند فشل الأولى)"));
            BuildFallbackRow(_context, state, Affiliation.Friendly);
            BuildFallbackRow(_context, state, Affiliation.Hostile);
        }

        public void Detach() { }

        public bool CanAdvance(out string reason)
        {
            var state = _context.Session.State;

            if (state.BlueStrategy == state.RedStrategy)
            {
                reason = "الجيشان بنفس الاستراتيجية — اختر استراتيجيتين مختلفتين لمعركة ذات معنى " +
                         "(يمكنك تجاهل هذا بالضغط على «التالي» مرة أخرى).";
                // ليس مانعًا حقيقيًا: نسمح بالمرور مع تحذير فقط
            }

            reason = null;
            return true;
        }

        public void OnLeaving(SetupWizardController.StepContext context) { }
    }
}

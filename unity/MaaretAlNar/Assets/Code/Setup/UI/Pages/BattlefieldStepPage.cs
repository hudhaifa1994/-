using System.Collections.Generic;
using MaN.Setup.Model;
using MaN.Setup.Services;
using UnityEngine.UIElements;

namespace MaN.Setup.UI
{
    /// <summary>
    /// الخطوة 1 — اختيار الساحة + نمط الإعداد.
    ///
    /// تبني بطاقة لكل ساحة من <see cref="BattlefieldCatalog"/>، وتُظهر التضاريس والحجم
    /// والاستراتيجية الموصى بها والطقس الافتراضي.
    /// </summary>
    public sealed class BattlefieldStepPage : SetupWizardController.ISetupStepPage
    {
        private SetupWizardController.StepContext _context;
        private readonly List<VisualElement> _cards = new List<VisualElement>();
        private readonly List<string> _cardIds = new List<string>();

        public void Attach(SetupWizardController.StepContext context)
        {
            _context = context;
            var state = context.Session.State;

            context.Container.Add(SetupUiFactory.SectionTitle("١ · اختيار الساحة"));
            context.Container.Add(SetupUiFactory.SectionHint(
                "الساحة تحدد أبعاد الميدان وتضاريسه والطقس الافتراضي. " +
                "كل الساحات الحقيقية ومولّدة من DEM حقيقي (المرحلة 1)."));

            BuildModeRow(state);

            context.Container.Add(SetupUiFactory.SubsectionTitle("الساحات المتاحة"));

            var catalog = context.Session.Catalog;
            if (catalog == null || catalog.Count == 0)
            {
                context.Container.Add(SetupUiFactory.SectionHint(
                    "⚠️ لا توجد ساحات مسجّلة. نفّذ MaN → Phase 1 → Create Yemen Map Assets أولًا."));
                return;
            }

            var row = SetupUiFactory.CardRow();

            foreach (var entry in catalog.Entries)
            {
                var card = BuildBattlefieldCard(entry, context, state.MapDefinitionId == entry.Id);
                row.Add(card);
                _cards.Add(card);
                _cardIds.Add(entry.Id);
            }

            context.Container.Add(row);

            // تفاصيل الساحة المختارة
            var selected = catalog.Find(state.MapDefinitionId);
            if (selected != null)
                context.Container.Add(BuildSelectedDetails(selected));
        }

        private void BuildModeRow(SetupState state)
        {
            var row = new VisualElement();
            row.AddToClassList("control-row");

            var label = new Label("نمط الإعداد");
            label.AddToClassList("control-label");
            row.Add(label);

            var buttons = new VisualElement();
            buttons.style.flexDirection = FlexDirection.Row;

            buttons.Add(SetupUiFactory.InlineButton(
                "بناء مخصص", () => SetMode(SetupState.SetupMode.Custom, state),
                state.Mode == SetupState.SetupMode.Custom));

            buttons.Add(SetupUiFactory.InlineButton(
                "معركة سريعة", () => SetMode(SetupState.SetupMode.QuickBattle, state),
                state.Mode == SetupState.SetupMode.QuickBattle));

            buttons.Add(SetupUiFactory.InlineButton(
                "تعديل سيناريو جاهز", () => SetMode(SetupState.SetupMode.Preset, state),
                state.Mode == SetupState.SetupMode.Preset));

            row.Add(buttons);
            _context.Container.Add(row);
        }

        private void SetMode(SetupState.SetupMode mode, SetupState state)
        {
            state.SetMode(mode);

            if (mode == SetupState.SetupMode.QuickBattle)
            {
                state.SetStrategies(
                    MaN.Domain.Definitions.StrategyType.FullAssault,
                    MaN.Domain.Definitions.StrategyType.DefenseInDepth);
            }

            _context.Message($"النمط: {ModeLabel(mode)}", SetupWizardController.MessageKind.Info);
            _context.Changed();
            Refresh();
        }

        private static string ModeLabel(SetupState.SetupMode mode) => mode switch
        {
            SetupState.SetupMode.QuickBattle => "معركة سريعة (توليد تلقائي)",
            SetupState.SetupMode.Preset => "تعديل سيناريو جاهز",
            _ => "بناء مخصص"
        };

        private VisualElement BuildBattlefieldCard(
            BattlefieldCatalog.Entry entry, SetupWizardController.StepContext context, bool selected)
        {
            var card = SetupUiFactory.Card(
                entry.DisplayName,
                $"{TerrainLabel(entry.TerrainKind)} · {entry.WidthKm:F0}×{entry.DepthKm:F0} كم",
                entry.Description,
                $"موصى به: {StrategyDoctrine.DisplayName(ParseStrategy(entry.RecommendedStrategy))}");

            if (selected) card.AddToClassList("is-selected");

            card.RegisterCallback<ClickEvent>(_ =>
            {
                context.Session.SelectBattlefield(entry.Id);
                context.Message($"تم اختيار: {entry.DisplayName}", SetupWizardController.MessageKind.Ok);
                context.Changed();
                Refresh();
            });

            return card;
        }

        private VisualElement BuildSelectedDetails(BattlefieldCatalog.Entry entry)
        {
            var container = new VisualElement();
            container.Add(SetupUiFactory.SubsectionTitle("تفاصيل الساحة المختارة"));

            container.Add(SetupUiFactory.StatGrid(
                ("العرض", $"{entry.WidthKm:F1} كم", null),
                ("العمق", $"{entry.DepthKm:F1} كم", null),
                ("التضاريس", TerrainLabel(entry.TerrainKind), null),
                ("الطقس الافتراضي", StateWeatherLabel(entry.DefaultWeather), null),
                ("الحرارة", $"{entry.DefaultTemperatureC:F0}°م", null),
                ("المساحة", $"{entry.WidthKm * entry.DepthKm:F0} كم²", null)));

            var hint = SetupUiFactory.SectionHint(
                "💡 الساحة الحقيقية تعني أن كل ارتفاع/ميل/مانع يستخدم بيانات DEM فعلية — " +
                "المدى والرؤية والحماية تُحسب على التضاريس الحقيقية في المرحلة 5.");
            container.Add(hint);

            return container;
        }

        private void Refresh()
        {
            var state = _context.Session.State;

            for (int i = 0; i < _cards.Count; i++)
            {
                _cards[i].RemoveFromClassList("is-selected");
                if (_cardIds[i] == state.MapDefinitionId)
                    _cards[i].AddToClassList("is-selected");
            }
        }

        public void Detach() => _cards.Clear();

        public bool CanAdvance(out string reason)
        {
            var state = _context.Session.State;
            if (string.IsNullOrWhiteSpace(state.MapDefinitionId))
            {
                reason = "اختر ساحة قبل المتابعة.";
                return false;
            }

            if (_context.Session.Catalog?.Find(state.MapDefinitionId) == null)
            {
                reason = "الساحة المختارة غير موجودة في السجل.";
                return false;
            }

            reason = null;
            return true;
        }

        public void OnLeaving(SetupWizardController.StepContext context) { }

        private static MaN.Domain.Definitions.StrategyType ParseStrategy(string name) =>
            System.Enum.TryParse(name, out MaN.Domain.Definitions.StrategyType value)
                ? value
                : MaN.Domain.Definitions.StrategyType.DefenseInDepth;

        private static string TerrainLabel(string kind) => kind switch
        {
            "coastal" => "ساحلي/حضري",
            "mountainous" => "جبلي",
            "desert" => "صحراوي",
            _ => "مخصص"
        };

        private static string StateWeatherLabel(string weather) => weather switch
        {
            MaN.Domain.Definitions.WeatherPresets.Clear => "صافٍ",
            MaN.Domain.Definitions.WeatherPresets.Rain => "مطر",
            MaN.Domain.Definitions.WeatherPresets.Fog => "ضباب",
            MaN.Domain.Definitions.WeatherPresets.Sandstorm => "عاصفة رملية",
            MaN.Domain.Definitions.WeatherPresets.Dust => "غبار",
            _ => weather
        };
    }
}

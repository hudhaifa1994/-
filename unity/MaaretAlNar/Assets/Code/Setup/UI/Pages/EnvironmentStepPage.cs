using System;
using MaN.Domain.Definitions;
using MaN.Setup.Model;
using UnityEngine.UIElements;

namespace MaN.Setup.UI
{
    /// <summary>
    /// الخطوة 6 — البيئة: الطقس، الوقت، الحرارة، الريح، دورة الليل/النهار.
    ///
    /// تُظهر **التأثيرات الفعلية** على المحاكاة (رؤية، دقة، حركة، تبدد مدفعي) لحظيًا —
    /// فلا يختار اللاعب طقسًا بلا فهم عواقبه.
    /// </summary>
    public sealed class EnvironmentStepPage : SetupWizardController.ISetupStepPage
    {
        private SetupWizardController.StepContext _context;
        private VisualElement _effectsContainer;

        public void Attach(SetupWizardController.StepContext context)
        {
            _context = context;
            Build();
        }

        private void Build()
        {
            var container = _context.Container;
            container.Clear();

            var env = _context.Session.State.Environment;

            container.Add(SetupUiFactory.SectionTitle("٦ · البيئة والظروف"));
            container.Add(SetupUiFactory.SectionHint(
                "الطقس والوقت يؤثران مباشرة على الرؤية والدقة والحركة والمدفعية. " +
                "القيم من مبادئ تعبوية منشورة (FM 3-21.8 / FM 6-30) — تقديرية للتوازن."));

            // الطقس
            container.Add(SetupUiFactory.SubsectionTitle("الطقس"));
            var weatherRow = new VisualElement();
            weatherRow.style.flexDirection = FlexDirection.Row;
            weatherRow.style.flexWrap = Wrap.Wrap;

            foreach (string weather in new[]
                     { WeatherPresets.Clear, WeatherPresets.Dust, WeatherPresets.Fog,
                       WeatherPresets.Rain, WeatherPresets.Sandstorm })
            {
                string captured = weather;
                weatherRow.Add(SetupUiFactory.InlineButton(
                    WeatherLabel(weather),
                    () => { env.SetWeather(captured); Refresh(); },
                    env.Weather == weather));
            }

            container.Add(weatherRow);

            // الوقت
            container.Add(SetupUiFactory.SubsectionTitle("وقت اليوم"));
            var timeRow = new VisualElement();
            timeRow.style.flexDirection = FlexDirection.Row;
            timeRow.style.flexWrap = Wrap.Wrap;

            foreach (string time in new[]
                     { TimePresets.Dawn, TimePresets.Morning, TimePresets.Noon,
                       TimePresets.Afternoon, TimePresets.Dusk, TimePresets.Night })
            {
                string captured = time;
                timeRow.Add(SetupUiFactory.InlineButton(
                    TimeLabel(time),
                    () => { env.SetTimeOfDay(captured); Refresh(); },
                    env.TimeOfDay == time));
            }

            container.Add(timeRow);

            // الحرارة
            container.Add(SetupUiFactory.SubsectionTitle("الحرارة والريح"));
            var temperatureRow = SetupUiFactory.SliderRow(
                "الحرارة (°م)", -5f, 50f, env.TemperatureC, out var temperatureSlider, "°");
            temperatureSlider.RegisterValueChangedCallback(evt =>
            {
                env.SetTemperature(evt.newValue);
                Refresh(true);
            });
            container.Add(temperatureRow);

            var windSpeedRow = SetupUiFactory.SliderRow(
                "سرعة الريح (م/ث)", 0f, 30f, env.WindSpeedMps, out var windSlider, " م/ث");
            windSlider.RegisterValueChangedCallback(evt =>
            {
                env.SetWind(evt.newValue, env.WindDirectionDeg);
                Refresh(true);
            });
            container.Add(windSpeedRow);

            var windDirectionRow = SetupUiFactory.SliderRow(
                "اتجاه الريح (°)", 0f, 360f, env.WindDirectionDeg, out var windDirectionSlider, "°");
            windDirectionSlider.RegisterValueChangedCallback(evt =>
            {
                env.SetWind(env.WindSpeedMps, evt.newValue);
                Refresh(true);
            });
            container.Add(windDirectionRow);

            // دورة الليل/النهار
            container.Add(SetupUiFactory.SubsectionTitle("دورة الليل/النهار"));
            var cycleRow = new VisualElement();
            cycleRow.AddToClassList("control-row");

            var cycleToggle = new Toggle("تفعيل الدورة") { value = env.DayNightCycle };
            cycleToggle.RegisterValueChangedCallback(evt =>
            {
                env.SetDayNight(evt.newValue, env.RealMinutesPerGameDay, env.StartHour);
            });

            cycleRow.Add(cycleToggle);
            container.Add(cycleRow);

            var minutesRow = SetupUiFactory.SliderRow(
                "دقائق اللعب لليوم", 1f, 240f, env.RealMinutesPerGameDay, out var minutesSlider, " د");
            minutesSlider.RegisterValueChangedCallback(evt =>
            {
                env.SetDayNight(env.DayNightCycle, evt.newValue, env.StartHour);
            });
            container.Add(minutesRow);

            // التأثيرات
            _effectsContainer = new VisualElement();
            container.Add(_effectsContainer);
            BuildEffects(env);
        }

        private void BuildEffects(BattleEnvironment env)
        {
            _effectsContainer.Clear();
            _effectsContainer.Add(SetupUiFactory.SubsectionTitle("التأثيرات على المحاكاة"));

            _effectsContainer.Add(SetupUiFactory.StatGrid(
                ("الرؤية", $"×{env.VisibilityMultiplier:F2}", ToneHigh(env.VisibilityMultiplier, 0.5f)),
                ("الدقة", $"×{env.AccuracyMultiplier:F2}", ToneHigh(env.AccuracyMultiplier, 0.75f)),
                ("الحركة", $"×{env.MovementMultiplier:F2}", ToneHigh(env.MovementMultiplier, 0.7f)),
                ("تبدد المدفعية", $"×{env.ArtilleryDispersionMultiplier:F2}",
                    env.ArtilleryDispersionMultiplier > 1.5f ? "value-warn" : "value-ok"),
                ("دعم جوي", env.AirSupportAvailable ? "متاح" : "غير متاح",
                    env.AirSupportAvailable ? "value-ok" : "value-bad"),
                ("انحراف معنوي/ساعة", $"{env.MoraleDriftPerHour:F1}", null)));

            _effectsContainer.Add(SetupUiFactory.SectionHint(env.Describe()));

            if (!env.AirSupportAvailable)
            {
                _effectsContainer.Add(SetupUiFactory.CheckRow("⚠",
                    "الدعم الجوي غير متاح في هذه الظروف (ليل/عاصفة/ضباب).", "warn"));
            }

            if (env.VisibilityMultiplier < 0.4f)
            {
                _effectsContainer.Add(SetupUiFactory.CheckRow("⚠",
                    "الرؤية منخفضة جدًا — الكمائن والقتال القريب أكثر فاعلية، والمدى بعيد المدى أقل.", "warn"));
            }
        }

        private static string ToneHigh(float value, float minAcceptable) =>
            value >= 1f ? "value-ok" : value >= minAcceptable ? "value-warn" : "value-bad";

        private void Refresh(bool keepSliderValues = false)
        {
            var env = _context.Session.State.Environment;
            _context.Changed();

            if (!keepSliderValues)
            {
                Build();
                return;
            }

            if (_effectsContainer != null) BuildEffects(env);
        }

        private static string WeatherLabel(string weather) => weather switch
        {
            WeatherPresets.Clear => "☀ صافٍ",
            WeatherPresets.Rain => "🌧 مطر",
            WeatherPresets.Fog => "🌫 ضباب",
            WeatherPresets.Sandstorm => "🌪 عاصفة رملية",
            WeatherPresets.Dust => "💨 غبار",
            _ => weather
        };

        private static string TimeLabel(string time) => time switch
        {
            TimePresets.Dawn => "🌅 فجر",
            TimePresets.Morning => "🌤 صباح",
            TimePresets.Noon => "☀ ظهر",
            TimePresets.Afternoon => "🌥 عصر",
            TimePresets.Dusk => "🌇 غروب",
            TimePresets.Night => "🌙 ليل",
            _ => time
        };

        public void Detach() => _effectsContainer = null;

        public bool CanAdvance(out string reason)
        {
            var env = _context.Session.State.Environment;

            if (!env.IsValid(out string envError))
            {
                reason = $"البيئة غير صالحة: {envError}";
                return false;
            }

            reason = null;
            return true;
        }

        public void OnLeaving(SetupWizardController.StepContext context) { }
    }
}

using System;
using MaN.Domain.Definitions;
using UnityEngine;

namespace MaN.Setup.Model
{
    /// <summary>
    /// الظروف البيئية للمعركة مع **تأثيرات مُحسوبة** على المحاكاة.
    ///
    /// كل التأثيرات قيم مضروبة (modifiers) تُقرأ من أنظمة القتال في المرحلة 5:
    ///   - الرؤية → مدى الكشف وضباب الحرب.
    ///   - الدقة → احتمال الإصابة.
    ///   - الحركة → سرعة الوحدات.
    ///   - المدفعية → انحراف القذائف.
    ///   - الطيران → توفر الدعم الجوي (المرحلة 6+).
    ///
    /// القيم اشتُقّت من مبادئ تعبوية منشورة (FM 3-21.8 للطقس، FM 6-30 للمدفعية)
    /// — تقديرية للتوازن، لا جدول رسمي (ADR-017).
    /// </summary>
    [Serializable]
    public sealed class BattleEnvironment
    {
        // ── الطقس ──

        [SerializeField, Tooltip("معرّف الطقس (WeatherPresets).")]
        private string _weather = WeatherPresets.Clear;

        [SerializeField, Tooltip("وقت اليوم (TimePresets).")]
        private string _timeOfDay = TimePresets.Morning;

        [SerializeField, Range(-10f, 55f), Tooltip("درجة الحرارة (°م).")]
        private float _temperatureC = 34f;

        [SerializeField, Range(0f, 40f), Tooltip("سرعة الريح (م/ث).")]
        private float _windSpeedMps = 4f;

        [SerializeField, Range(0f, 360f), Tooltip("اتجاه الريح (درجة، 0=شمال، 90=شرق).")]
        private float _windDirectionDeg = 315f;

        [SerializeField, Range(0f, 1f), Tooltip("رطوبة/غبار جوي (0 صافٍ، 1 عاصفة).")]
        private float _haze = 0.1f;

        // ── دورة اليوم ──

        [SerializeField, Tooltip("تفعيل دورة ليل/نهار أثناء المعركة.")]
        private bool _dayNightCycle = true;

        [SerializeField, Range(1f, 240f), Tooltip("دقائق لعب حقيقية ليوم لعب واحد.")]
        private float _realMinutesPerGameDay = 24f;

        [SerializeField, Range(0f, 24f), Tooltip("ساعة بدء المعركة (0-24).")]
        private float _startHour = 7f;

        // ── خصائص القراءة ──

        public string Weather => _weather;
        public string TimeOfDay => _timeOfDay;
        public float TemperatureC => _temperatureC;
        public float WindSpeedMps => _windSpeedMps;
        public float WindDirectionDeg => _windDirectionDeg;
        public float Haze => _haze;
        public bool DayNightCycle => _dayNightCycle;
        public float RealMinutesPerGameDay => _realMinutesPerGameDay;
        public float StartHour => _startHour;

        // ── التأثيرات (قيم مضروبة: 1 = بلا تأثير) ──

        /// <summary>مضاعف مدى الرؤية (0.15 ليلٍ مظلم … 1.0 نهار صافٍ … 1.15 رؤية جبلية صافية).</summary>
        public float VisibilityMultiplier
        {
            get
            {
                float timeFactor = _timeOfDay switch
                {
                    TimePresets.Dawn => 0.6f,
                    TimePresets.Morning => 1f,
                    TimePresets.Noon => 1.1f,
                    TimePresets.Afternoon => 1f,
                    TimePresets.Dusk => 0.55f,
                    TimePresets.Night => 0.2f,
                    _ => 1f
                };

                float weatherFactor = _weather switch
                {
                    WeatherPresets.Clear => 1f,
                    WeatherPresets.Rain => 0.65f,
                    WeatherPresets.Fog => 0.35f,
                    WeatherPresets.Sandstorm => 0.2f,
                    WeatherPresets.Dust => 0.6f,
                    _ => 1f
                };

                return Clamp(timeFactor * weatherFactor * (1f - _haze * 0.35f), 0.1f, 1.25f);
            }
        }

        /// <summary>مضاعف احتمال الإصابة (الريح والغبار والأمطار تُشتّت).</summary>
        public float AccuracyMultiplier
        {
            get
            {
                float weatherPenalty = _weather switch
                {
                    WeatherPresets.Clear => 1f,
                    WeatherPresets.Rain => 0.92f,
                    WeatherPresets.Fog => 0.85f,
                    WeatherPresets.Sandstorm => 0.7f,
                    WeatherPresets.Dust => 0.88f,
                    _ => 1f
                };

                float windPenalty = 1f - Clamp(_windSpeedMps / 40f, 0f, 0.25f);
                return Clamp(weatherPenalty * windPenalty, 0.5f, 1f);
            }
        }

        /// <summary>مضاعف سرعة الحركة (الرمال/الطين/الثلوج).</summary>
        public float MovementMultiplier
        {
            get
            {
                float weatherFactor = _weather switch
                {
                    WeatherPresets.Clear => 1f,
                    WeatherPresets.Rain => 0.8f,
                    WeatherPresets.Fog => 0.95f,
                    WeatherPresets.Sandstorm => 0.55f,
                    WeatherPresets.Dust => 0.9f,
                    _ => 1f
                };

                // حرارة > 40 تُجهد المشاة
                float heatPenalty = _temperatureC > 38f
                    ? 1f - Clamp((_temperatureC - 38f) / 40f, 0f, 0.2f)
                    : 1f;

                return Clamp(weatherFactor * heatPenalty, 0.4f, 1f);
            }
        }

        /// <summary>مضاعف دقة المدفعية (تبديد/dispersal — أكبر = أسوأ).</summary>
        public float ArtilleryDispersionMultiplier
        {
            get
            {
                float baseDispersion = 1f + _windSpeedMps / 25f;
                float weatherDispersion = _weather switch
                {
                    WeatherPresets.Sandstorm => 1.8f,
                    WeatherPresets.Rain => 1.15f,
                    WeatherPresets.Dust => 1.3f,
                    WeatherPresets.Fog => 1.1f,
                    _ => 1f
                };
                return Clamp(baseDispersion * weatherDispersion, 0.9f, 3f);
            }
        }

        /// <summary>هل الدعم الجوي ممكن؟ (عاصفة رملية/فوج تُلغيه).</summary>
        public bool AirSupportAvailable =>
            _weather != WeatherPresets.Sandstorm &&
            _weather != WeatherPresets.Fog &&
            _timeOfDay != TimePresets.Night;

        /// <summary>تأثير الطقس على المعنويات (يُطبَّق تدريجيًا في المرحلة 5).</summary>
        public float MoraleDriftPerHour
        {
            get
            {
                float drift = 0f;
                if (_temperatureC > 42f) drift -= 1.5f;
                if (_temperatureC < 5f) drift -= 1f;
                if (_weather == WeatherPresets.Sandstorm) drift -= 2f;
                if (_weather == WeatherPresets.Rain) drift -= 0.5f;
                if (_timeOfDay == TimePresets.Night) drift -= 0.4f;
                return drift;
            }
        }

        // ── تعديل ──

        public void SetWeather(string weather) => _weather = weather ?? WeatherPresets.Clear;
        public void SetTimeOfDay(string timeOfDay) => _timeOfDay = timeOfDay ?? TimePresets.Morning;
        public void SetTemperature(float celsius) => _temperatureC = Mathf.Clamp(celsius, -10f, 55f);
        public void SetWind(float speedMps, float directionDeg)
        {
            _windSpeedMps = Mathf.Clamp(speedMps, 0f, 40f);
            _windDirectionDeg = Mathf.Repeat(directionDeg, 360f);
        }
        public void SetHaze(float haze) => _haze = Mathf.Clamp01(haze);
        public void SetDayNight(bool enabled, float realMinutesPerDay, float startHour)
        {
            _dayNightCycle = enabled;
            _realMinutesPerGameDay = Mathf.Clamp(realMinutesPerDay, 1f, 240f);
            _startHour = Mathf.Repeat(startHour, 24f);
        }

        public bool IsValid(out string error)
        {
            if (string.IsNullOrWhiteSpace(_weather))
            {
                error = "الطقس فارغ.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(_timeOfDay))
            {
                error = "وقت اليوم فارغ.";
                return false;
            }

            if (_realMinutesPerGameDay <= 0f)
            {
                error = "دقائق اليوم يجب أن تكون > 0.";
                return false;
            }

            error = null;
            return true;
        }

        /// <summary>ملخص للعرض في شاشة الإعداد.</summary>
        public string Describe() =>
            $"{WeatherLabel(_weather)} · {TimeLabel(_timeOfDay)} · {_temperatureC:F0}°م · ريح {_windSpeedMps:F0} م/ث · رؤية ×{VisibilityMultiplier:F2}";

        private static string WeatherLabel(string w) => w switch
        {
            WeatherPresets.Clear => "صافٍ",
            WeatherPresets.Rain => "مطر",
            WeatherPresets.Fog => "ضباب",
            WeatherPresets.Sandstorm => "عاصفة رملية",
            WeatherPresets.Dust => "غبار",
            _ => w
        };

        private static string TimeLabel(string t) => t switch
        {
            TimePresets.Dawn => "فجر",
            TimePresets.Morning => "صباح",
            TimePresets.Noon => "ظهر",
            TimePresets.Afternoon => "عصر",
            TimePresets.Dusk => "غروب",
            TimePresets.Night => "ليل",
            _ => t
        };

        /// <summary>وصفة يمنية شائعة: عاصفة رملية في مأرب صيفًا.</summary>
        public static BattleEnvironment MaribSandstorm()
        {
            var env = new BattleEnvironment();
            env.SetWeather(WeatherPresets.Sandstorm);
            env.SetTimeOfDay(TimePresets.Afternoon);
            env.SetTemperature(44f);
            env.SetWind(18f, 300f);
            env.SetHaze(0.7f);
            return env;
        }

        private static float Clamp(float v, float min, float max) => v < min ? min : v > max ? max : v;
    }
}

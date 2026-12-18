using MaN.Domain.Definitions;
using MaN.Setup.Model;
using NUnit.Framework;

namespace MaN.Tests.EditMode
{
    /// <summary>
    /// اختبارات BattleEnvironment: منطقية التأثيرات وترتيبها (ليل أقل رؤية من نهار،
    /// عاصفة أقل رؤية من ضباب، إلخ). هذه الاختبارات تحمي من تعديل يقلب المنطق.
    /// </summary>
    public sealed class BattleEnvironmentTests
    {
        private static BattleEnvironment Env(
            string weather = WeatherPresets.Clear, string time = TimePresets.Noon,
            float temperature = 30f, float wind = 3f)
        {
            var env = new BattleEnvironment();
            env.SetWeather(weather);
            env.SetTimeOfDay(time);
            env.SetTemperature(temperature);
            env.SetWind(wind, 270f);
            return env;
        }

        [Test]
        public void ClearNoon_ShowsEverything()
        {
            var env = Env();
            Assert.That(env.VisibilityMultiplier, Is.GreaterThanOrEqualTo(1f));
            Assert.That(env.AccuracyMultiplier, Is.EqualTo(1f).Within(0.02f));
            Assert.IsTrue(env.AirSupportAvailable);
        }

        [Test]
        public void Night_ReducesVisibilityBelowDawn()
        {
            var night = Env(time: TimePresets.Night);
            var dawn = Env(time: TimePresets.Dawn);

            Assert.That(night.VisibilityMultiplier, Is.LessThan(dawn.VisibilityMultiplier));
            Assert.That(night.VisibilityMultiplier, Is.LessThan(0.3f));
        }

        [Test]
        public void Sandstorm_WorstVisibility_ThenFog_ThenDust()
        {
            // ترتيب التدهور المعتمد: عاصفة رملية (0.20) ← ضباب (0.35) ← غبار (0.60) ← صافٍ (1.0)
            float sandstorm = Env(weather: WeatherPresets.Sandstorm).VisibilityMultiplier;
            float fog = Env(weather: WeatherPresets.Fog).VisibilityMultiplier;
            float dust = Env(weather: WeatherPresets.Dust).VisibilityMultiplier;
            float clear = Env(weather: WeatherPresets.Clear).VisibilityMultiplier;

            Assert.That(sandstorm, Is.LessThan(fog), "عاصفة رملية أسوأ من ضباب");
            Assert.That(fog, Is.LessThan(dust), "ضباب أسوأ من غبار");
            Assert.That(dust, Is.LessThan(clear), "غبار أسوأ من صافٍ");
        }

        [Test]
        public void Night_HasNoAirSupport()
        {
            Assert.IsFalse(Env(time: TimePresets.Night).AirSupportAvailable);
        }

        [Test]
        public void Sandstorm_HasNoAirSupport()
        {
            Assert.IsFalse(Env(weather: WeatherPresets.Sandstorm).AirSupportAvailable);
        }

        [Test]
        public void Sandstorm_ReducesAccuracy()
        {
            var sandstorm = Env(weather: WeatherPresets.Sandstorm);
            Assert.That(sandstorm.AccuracyMultiplier, Is.LessThan(0.85f));
        }

        [Test]
        public void StrongWind_ReducesAccuracy()
        {
            var calm = Env(wind: 0f);
            var windy = Env(wind: 25f);
            Assert.That(windy.AccuracyMultiplier, Is.LessThan(calm.AccuracyMultiplier));
        }

        [Test]
        public void StrongWind_IncreasesArtilleryDispersion()
        {
            var calm = Env(wind: 0f);
            var windy = Env(wind: 25f);
            Assert.That(windy.ArtilleryDispersionMultiplier, Is.GreaterThan(calm.ArtilleryDispersionMultiplier));
        }

        [Test]
        public void ExtremeHeat_ReducesMovement()
        {
            var cool = Env(temperature: 25f);
            var hot = Env(temperature: 48f);
            Assert.That(hot.MovementMultiplier, Is.LessThan(cool.MovementMultiplier));
        }

        [Test]
        public void Sandstorm_ReducesMovementMost()
        {
            var sandstorm = Env(weather: WeatherPresets.Sandstorm);
            Assert.That(sandstorm.MovementMultiplier, Is.LessThan(0.7f));
        }

        [Test]
        public void Sandstorm_HasNegativeMoraleDrift()
        {
            Assert.That(Env(weather: WeatherPresets.Sandstorm).MoraleDriftPerHour, Is.LessThan(0f));
        }

        [Test]
        public void ComfortableWeather_HasNoMoraleDrift()
        {
            var env = Env(weather: WeatherPresets.Clear, time: TimePresets.Noon, temperature: 26f);
            Assert.That(env.MoraleDriftPerHour, Is.EqualTo(0f));
        }

        [Test]
        public void Multipliers_AreClampedToSaneRange()
        {
            var worst = Env(weather: WeatherPresets.Sandstorm, time: TimePresets.Night, wind: 40f, temperature: 55f);

            Assert.That(worst.VisibilityMultiplier, Is.InRange(0.1f, 1.25f));
            Assert.That(worst.AccuracyMultiplier, Is.InRange(0.5f, 1f));
            Assert.That(worst.MovementMultiplier, Is.InRange(0.4f, 1f));
            Assert.That(worst.ArtilleryDispersionMultiplier, Is.InRange(0.9f, 3f));
        }

        [Test]
        public void SetTemperature_Clamps()
        {
            var env = new BattleEnvironment();
            env.SetTemperature(100f);
            Assert.That(env.TemperatureC, Is.LessThanOrEqualTo(55f));

            env.SetTemperature(-100f);
            Assert.That(env.TemperatureC, Is.GreaterThanOrEqualTo(-10f));
        }

        [Test]
        public void SetWind_NormalizesDirection()
        {
            var env = new BattleEnvironment();
            env.SetWind(5f, 400f);
            Assert.That(env.WindDirectionDeg, Is.EqualTo(40f).Within(0.01f));
        }

        [Test]
        public void SetDayNight_ClampsMinutes()
        {
            var env = new BattleEnvironment();
            env.SetDayNight(true, 0f, 7f);
            Assert.That(env.RealMinutesPerGameDay, Is.GreaterThanOrEqualTo(1f));
        }

        [Test]
        public void IsValid_RejectsEmptyWeather()
        {
            var env = new BattleEnvironment();
            env.SetWeather("");
            Assert.IsFalse(env.IsValid(out _));
        }

        [Test]
        public void IsValid_DefaultIsValid()
        {
            Assert.IsTrue(new BattleEnvironment().IsValid(out string error), error);
        }

        [Test]
        public void MaribSandstorm_HasExpectedCharacter()
        {
            var env = BattleEnvironment.MaribSandstorm();

            Assert.That(env.Weather, Is.EqualTo(WeatherPresets.Sandstorm));
            Assert.That(env.VisibilityMultiplier, Is.LessThan(0.3f));
            Assert.IsFalse(env.AirSupportAvailable);
            Assert.That(env.MoraleDriftPerHour, Is.LessThan(0f));
        }

        [Test]
        public void Describe_IsNonEmpty()
        {
            Assert.That(new BattleEnvironment().Describe(), Is.Not.Empty);
        }
    }
}

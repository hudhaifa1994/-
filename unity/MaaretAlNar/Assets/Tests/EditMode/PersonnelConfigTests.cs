using MaN.Domain.Definitions;
using NUnit.Framework;

namespace MaN.Tests.EditMode
{
    /// <summary>
    /// اختبارات PersonnelConfig: الاتساق، النسب، والخسائر.
    /// </summary>
    public sealed class PersonnelConfigTests
    {
        [Test]
        public void Default_IsValid()
        {
            var p = new PersonnelConfig(100, 100);
            Assert.IsTrue(p.IsValid(out string error), error);
            Assert.That(p.PresentForDuty, Is.EqualTo(100));
            Assert.That(p.Total, Is.EqualTo(100));
        }

        [Test]
        public void SumMismatch_WithEnforcement_Fails()
        {
            var p = new PersonnelConfig();
            SetField(p, "_total", 100);
            SetField(p, "_ready", 80);
            SetField(p, "_wounded", 30);
            SetField(p, "_enforceConsistency", true);

            Assert.IsFalse(p.IsValid(out string error));
            Assert.That(error, Does.Contain("مجموع"));
        }

        [Test]
        public void SumMismatch_WithoutEnforcement_IsValid()
        {
            var p = new PersonnelConfig();
            SetField(p, "_total", 100);
            SetField(p, "_ready", 80);
            SetField(p, "_wounded", 30);
            SetField(p, "_enforceConsistency", false);
            Assert.IsTrue(p.IsValid(out _));
        }

        [Test]
        public void NegativeValues_Fail()
        {
            var p = new PersonnelConfig();
            SetField(p, "_ready", -5);
            Assert.IsFalse(p.IsValid(out _));
        }

        [Test]
        public void ReadyGreaterThanTotal_Fails()
        {
            var p = new PersonnelConfig();
            SetField(p, "_total", 50);
            SetField(p, "_ready", 100);
            SetField(p, "_enforceConsistency", false);
            Assert.IsFalse(p.IsValid(out _));
        }

        [Test]
        public void LossRatio_IsCorrect()
        {
            var p = new PersonnelConfig(total: 100, ready: 60, wounded: 10, kia: 20, mia: 5, deserted: 5);
            Assert.That(p.LossRatio, Is.EqualTo(0.30f).Within(1e-4));
        }

        [Test]
        public void WithCasualties_AddsCorrectly()
        {
            var p = new PersonnelConfig(100, 100);
            var after = p.WithCasualties(woundedDelta: 5, kiaDelta: 3);

            Assert.That(after.Wounded, Is.EqualTo(5));
            Assert.That(after.Kia, Is.EqualTo(3));
            Assert.That(after.Ready, Is.EqualTo(92));
            Assert.That(after.Total, Is.EqualTo(100));
            Assert.IsTrue(after.IsValid(out _));
        }

        [Test]
        public void WithCasualties_ExceedingReady_ClampsToZero()
        {
            var p = new PersonnelConfig(10, 10);
            var after = p.WithCasualties(20, 5);
            Assert.That(after.Ready, Is.EqualTo(0));
            Assert.That(after.ComputedTotal, Is.GreaterThanOrEqualTo(after.Total));
        }

        private static void SetField(object obj, string field, object value)
        {
            var f = obj.GetType().GetField(field,
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.IsNotNull(f, $"الحقل {field} غير موجود.");
            f.SetValue(obj, value);
        }
    }
}

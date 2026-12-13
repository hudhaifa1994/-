using MaN.Domain.Definitions;
using NUnit.Framework;
using UnityEngine;

namespace MaN.Tests.EditMode
{
    /// <summary>اختبارات WeaponLoad: الصلاحية، النسب، والفعالية.</summary>
    public sealed class WeaponLoadTests
    {
        private WeaponDefinition _rifle;

        [SetUp]
        public void SetUp() => _rifle = DomainTestFactory.Rifle(magazine: 30);

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_rifle);

        [Test]
        public void ValidLoad_Passes()
        {
            var load = new WeaponLoad(_rifle, 30, 900);
            Assert.IsTrue(load.IsValid(out string error), error);
        }

        [Test]
        public void NullWeapon_Fails()
        {
            var load = new WeaponLoad(null, 1, 10);
            Assert.IsFalse(load.IsValid(out string error));
            Assert.That(error, Does.Contain("weapon"));
        }

        [Test]
        public void NegativeCount_Fails()
        {
            var load = new WeaponLoad(_rifle, -1, 10);
            Assert.IsFalse(load.IsValid(out _));
        }

        [Test]
        public void NegativeRounds_Fails()
        {
            var load = new WeaponLoad(_rifle, 1, -10);
            Assert.IsFalse(load.IsValid(out _));
        }

        [Test]
        public void ServiceabilityOutOfRange_Fails()
        {
            var load = new WeaponLoad(_rifle, 1, 10, 0f, 1.5f);
            Assert.IsFalse(load.IsValid(out _));
        }

        [Test]
        public void AmmoRatio_FullMagazines_IsOne()
        {
            // المرجع: 10 مخازن × 30 طلقة × 2 نسخة = 600
            var load = new WeaponLoad(_rifle, 2, 600);
            Assert.That(load.AmmoRatio, Is.EqualTo(1f).Within(1e-4));
        }

        [Test]
        public void AmmoRatio_HalfAmmo_IsHalf()
        {
            var load = new WeaponLoad(_rifle, 2, 300);
            Assert.That(load.AmmoRatio, Is.EqualTo(0.5f).Within(1e-4));
        }

        [Test]
        public void AmmoRatio_ClampsAboveReference()
        {
            var load = new WeaponLoad(_rifle, 1, 100000);
            Assert.That(load.AmmoRatio, Is.EqualTo(1f));
        }

        [Test]
        public void EffectiveCount_ScalesWithServiceability()
        {
            var load = new WeaponLoad(_rifle, 10, 100, 0f, 0.5f);
            Assert.That(load.EffectiveCount, Is.EqualTo(5f).Within(1e-4));
        }

        [Test]
        public void RoundsPerUnit_IsRoundsDividedByCount()
        {
            var load = new WeaponLoad(_rifle, 4, 400);
            Assert.That(load.RoundsPerUnit, Is.EqualTo(100f).Within(1e-4));
        }

        [Test]
        public void RoundsPerUnit_ZeroCount_IsZero()
        {
            var load = new WeaponLoad(_rifle, 0, 0);
            Assert.That(load.RoundsPerUnit, Is.EqualTo(0f));
        }
    }
}

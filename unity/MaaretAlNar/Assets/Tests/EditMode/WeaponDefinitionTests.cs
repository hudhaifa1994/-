using MaN.Domain.Definitions;
using NUnit.Framework;
using UnityEngine;

namespace MaN.Tests.EditMode
{
    /// <summary>
    /// اختبارات WeaponDefinition: الصلاحية، القيم المشتقة، وحسابات الميزانية.
    /// </summary>
    public sealed class WeaponDefinitionTests
    {
        private WeaponDefinition CreateWeapon(
            string id = "test-rifle",
            float effRange = 300f,
            float maxRange = 800f,
            float damage = 30f,
            float rpm = 600f,
            int magazine = 30,
            int cost = 0)
        {
            var w = ScriptableObject.CreateInstance<WeaponDefinition>();
            var so = new UnityEditor.SerializedObject(w);
            so.FindProperty("_id").stringValue = id;
            so.FindProperty("_effectiveRangeMeters").floatValue = effRange;
            so.FindProperty("_maximumRangeMeters").floatValue = maxRange;
            so.FindProperty("_baseDamage").floatValue = damage;
            so.FindProperty("_roundsPerMinute").floatValue = rpm;
            so.FindProperty("_magazineSize").intValue = magazine;
            so.FindProperty("_budgetCost").intValue = cost;
            so.ApplyModifiedPropertiesWithoutUndo();
            return w;
        }

        [Test]
        public void ValidWeapon_PassesValidation()
        {
            var weapon = CreateWeapon();
            Assert.IsTrue(weapon.IsValid(out string error), error);
            Object.DestroyImmediate(weapon);
        }

        [Test]
        public void EmptyId_FailsValidation()
        {
            var weapon = CreateWeapon(id: "");
            Assert.IsFalse(weapon.IsValid(out string error));
            Assert.That(error, Does.Contain("id"));
            Object.DestroyImmediate(weapon);
        }

        [Test]
        public void MaxRangeLessThanEffective_Fails()
        {
            var weapon = CreateWeapon(effRange: 800f, maxRange: 300f);
            Assert.IsFalse(weapon.IsValid(out _));
            Object.DestroyImmediate(weapon);
        }

        [Test]
        public void ZeroDamage_Fails()
        {
            var weapon = CreateWeapon(damage: 0f);
            Assert.IsFalse(weapon.IsValid(out _));
            Object.DestroyImmediate(weapon);
        }

        [Test]
        public void NegativeBudgetCost_Fails()
        {
            var weapon = CreateWeapon(cost: -5);
            Assert.IsFalse(weapon.IsValid(out _));
            Object.DestroyImmediate(weapon);
        }

        [Test]
        public void SecondsPerRound_IsInverseOfRpm()
        {
            var weapon = CreateWeapon(rpm: 600f);
            Assert.That(weapon.SecondsPerRound, Is.EqualTo(0.1f).Within(1e-4));
            Object.DestroyImmediate(weapon);
        }

        [Test]
        public void TheoreticalDamage_IsProductOfDamageRpmHit()
        {
            var weapon = CreateWeapon(damage: 30f, rpm: 600f);
            float expected = 30f * 600f * weapon.BaseHitProbability;
            Assert.That(weapon.TheoreticalDamagePerMinute, Is.EqualTo(expected).Within(1f));
            Object.DestroyImmediate(weapon);
        }

        [Test]
        public void MinimumRange_IsTenPercentOfMax()
        {
            var weapon = CreateWeapon(maxRange: 1000f);
            Assert.That(weapon.MinimumRangeMeters, Is.EqualTo(100f).Within(0.01f));
            Object.DestroyImmediate(weapon);
        }

        [Test]
        public void ExplosiveAmmo_IsDetected()
        {
            var weapon = CreateWeapon();
            var so = new UnityEditor.SerializedObject(weapon);
            so.FindProperty("_ammoType").intValue = (int)AmmoType.HighExplosive;
            so.ApplyModifiedPropertiesWithoutUndo();
            Assert.IsTrue(weapon.IsExplosive);
            Object.DestroyImmediate(weapon);
        }
    }
}

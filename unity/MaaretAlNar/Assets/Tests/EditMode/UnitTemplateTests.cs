using System.Collections.Generic;
using MaN.Domain.Definitions;
using NUnit.Framework;
using UnityEngine;

namespace MaN.Tests.EditMode
{
    /// <summary>
    /// اختبارات UnitTemplate: الصلاحية وحساب تكلفة الميزانية (بشري + أسلحة + ذخيرة).
    /// </summary>
    public sealed class UnitTemplateTests
    {
        private readonly List<Object> _created = new();

        [TearDown]
        public void TearDown()
        {
            foreach (var obj in _created)
                if (obj != null) Object.DestroyImmediate(obj);
            _created.Clear();
        }

        [Test]
        public void ValidTemplate_Passes()
        {
            var template = Track(DomainTestFactory.Platoon("inf", 36, 36));
            Assert.IsTrue(template.IsValid(out string error), error);
            Assert.That(template.NominalStrength, Is.EqualTo(36));
        }

        [Test]
        public void EmptyId_Fails()
        {
            var template = Track(DomainTestFactory.Platoon("", 10, 10));
            Assert.IsFalse(template.IsValid(out _));
        }

        [Test]
        public void MoraleOutOfRange_Fails()
        {
            var template = Track(DomainTestFactory.Platoon("x", 10, 10, morale: 140f));
            Assert.IsFalse(template.IsValid(out _));
        }

        [Test]
        public void InvalidWeapon_Fails()
        {
            var badWeapon = Track(DomainTestFactory.Rifle("", 0)); // id فارغ
            var template = Track(DomainTestFactory.Platoon(
                "x", 10, 10, new List<WeaponLoad> { new(badWeapon, 1, 30) }));
            Assert.IsFalse(template.IsValid(out string error));
            Assert.That(error, Does.Contain("غير صالح"));
        }

        [Test]
        public void TotalCost_IsBasePlusWeapons()
        {
            var rifle = Track(DomainTestFactory.Rifle("rifle", cost: 2, magazine: 1));
            var template = Track(DomainTestFactory.Platoon(
                "x", 30, baseCost: 30, weapons: new List<WeaponLoad>
                {
                    new(rifle, 30, 300) // 30 × 2 = 60 نقطة أسلحة
                }));

            Assert.That(template.WeaponsBudgetCost, Is.EqualTo(60));
            Assert.That(template.TotalBudgetCost, Is.EqualTo(90));
        }

        [Test]
        public void AmmunitionCost_IsCountedWhenRoundsPerBudgetPointSet()
        {
            var rifle = Track(DomainTestFactory.Rifle("rifle", cost: 0, magazine: 10));
            var so = new UnityEditor.SerializedObject(rifle);
            so.FindProperty("_roundsPerBudgetPoint").intValue = 100; // 100 طلقة = نقطة
            so.ApplyModifiedPropertiesWithoutUndo();

            var template = Track(DomainTestFactory.Platoon(
                "x", 10, baseCost: 10, weapons: new List<WeaponLoad>
                {
                    new(rifle, 1, 500) // 500 / 100 = 5 نقاط
                }));

            Assert.That(template.WeaponsBudgetCost, Is.EqualTo(5));
            Assert.That(template.TotalBudgetCost, Is.EqualTo(15));
        }

        [Test]
        public void NoWeapons_TotalEqualsBase()
        {
            var template = Track(DomainTestFactory.Platoon("x", 12, baseCost: 12));
            Assert.That(template.WeaponsBudgetCost, Is.EqualTo(0));
            Assert.That(template.TotalBudgetCost, Is.EqualTo(12));
        }

        [Test]
        public void EditorSetWeapons_ReplacesList()
        {
            var rifle = Track(DomainTestFactory.Rifle("rifle", cost: 1));
            var template = Track(DomainTestFactory.Platoon(
                "x", 10, 10, new List<WeaponLoad> { new(rifle, 5, 50) }));

            Assert.That(template.Weapons.Count, Is.EqualTo(1));

            template.EditorSetWeapons(new List<WeaponLoad>());
            Assert.That(template.Weapons.Count, Is.EqualTo(0));
        }

        private T Track<T>(T obj) where T : Object
        {
            _created.Add(obj);
            return obj;
        }
    }
}

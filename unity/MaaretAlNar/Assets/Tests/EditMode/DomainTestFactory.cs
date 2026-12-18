using System.Collections.Generic;
using MaN.Domain.Definitions;
using MaN.Domain.Model;
using MaN.Domain.Services;
using UnityEditor;
using UnityEngine;

namespace MaN.Tests.EditMode
{
    /// <summary>
    /// مصنع أصول اختبارية (EditMode فقط — يستخدم UnityEditor).
    ///
    /// كل الأصول تُنشأ بـ ScriptableObject.CreateInstance ولا تُحفظ على القرص،
    /// والاختبارات مسؤولة عن DestroyImmediate(w) في TearDown.
    /// </summary>
    internal static class DomainTestFactory
    {
        // ─────────────────────────────────────────────────────────────
        //  أسلحة
        // ─────────────────────────────────────────────────────────────

        public static WeaponDefinition Rifle(
            string id = "test-rifle",
            int cost = 0,
            float damage = 30f,
            float effRange = 300f,
            float maxRange = 800f,
            int magazine = 30,
            float rpm = 600f,
            AmmoType ammo = AmmoType.Ball,
            bool light = true,
            float penetration = 0f)
        {
            var weapon = ScriptableObject.CreateInstance<WeaponDefinition>();
            weapon.EditorConfigure(
                id: id,
                name: "Test Rifle",
                nameEn: "Test Rifle",
                category: light ? WeaponCategory.SmallArm: WeaponCategory.MachineGun,
                ammo: ammo,
                effectiveRange: effRange,
                maxRange: maxRange,
                muzzleVelocity: 800f,
                damage: damage,
                hitProb: 0.8f,
                rpm: rpm,
                magazine: magazine,
                reload: 2.5f,
                penetration: penetration,
                weight: 4f,
                budgetCost: cost,
                isLight: light,
                serviceYear: 1960,
                origin: "Test");
            return weapon;
        }

        /// <summary>هاون: مدى بعيد، ضرر مرتفع، انفجاري.</summary>
        public static WeaponDefinition Mortar(string id = "test-mortar", int cost = 40) =>
            Rifle(id, cost, damage: 90f, effRange: 3000f, maxRange: 6000f,
                magazine: 1, rpm: 8f, ammo: AmmoType.HighExplosive, light: false);

        // ─────────────────────────────────────────────────────────────
        //  قوالب
        // ─────────────────────────────────────────────────────────────

        public static UnitTemplate Platoon(
            string id,
            int strength,
            int baseCost,
            IReadOnlyList<WeaponLoad> weapons = null,
            UnitRole role = UnitRole.Infantry,
            float morale = 70f,
            int variance = 0)
        {
            var template = ScriptableObject.CreateInstance<UnitTemplate>();
            template.EditorConfigure(
                id: id,
                displayName: "فصيل " + id,
                displayNameEn: "Platoon " + id,
                echelon: EchelonType.Platoon,
                role: role,
                nominalStrength: strength,
                strengthVariance: variance,
                training: TrainingLevel.Regular,
                baseMorale: morale,
                baseCohesion: 0.85f,
                movementSpeedMps: 1.4f,
                movementType: MovementType.Foot,
                visualRangeMeters: 1000f,
                baseBudgetCost: baseCost,
                canFortify: true,
                canCallFireSupport: false,
                fireSupportRangeMeters: 0f);

            template.EditorSetWeapons(new List<WeaponLoad>(weapons ?? new List<WeaponLoad>()));
            return template;
        }

        // ─────────────────────────────────────────────────────────────
        //  هيكل
        // ─────────────────────────────────────────────────────────────

        public static ArmyStructureConfig Structure(
            int minBrigades = 1,
            int maxBrigades = 2,
            int minBattalions = 1,
            int maxBattalions = 2,
            int minCompanies = 1,
            int maxCompanies = 2,
            int minPlatoons = 1,
            int maxPlatoons = 2,
            int budget = 10000)
        {
            var structure = ScriptableObject.CreateInstance<ArmyStructureConfig>();
            var so = new SerializedObject(structure);
            so.FindProperty("_minBrigades").intValue = minBrigades;
            so.FindProperty("_maxBrigades").intValue = maxBrigades;
            so.FindProperty("_minBattalionsPerBrigade").intValue = minBattalions;
            so.FindProperty("_maxBattalionsPerBrigade").intValue = maxBattalions;
            so.FindProperty("_minCompaniesPerBattalion").intValue = minCompanies;
            so.FindProperty("_maxCompaniesPerBattalion").intValue = maxCompanies;
            so.FindProperty("_minPlatoonsPerCompany").intValue = minPlatoons;
            so.FindProperty("_maxPlatoonsPerCompany").intValue = maxPlatoons;
            so.FindProperty("_defaultBudgetPoints").intValue = budget;
            so.ApplyModifiedPropertiesWithoutUndo();
            return structure;
        }

        // ─────────────────────────────────────────────────────────────
        //  عقد/جيوش
        // ─────────────────────────────────────────────────────────────

        public static ArmyModel Army(
            string id = "test-army",
            int budget = 10000,
            Affiliation affiliation = Affiliation.Friendly,
            StrategyType strategy = StrategyType.DefenseInDepth)
        {
            return new ArmyModel(id, "جيش اختبار", affiliation, strategy, budget);
        }

        /// <summary>يبني هيكلًا صغيرًا صحيحًا: 1 لواء → 1 كتيبة → 1 سرية → 1 فصيل.</summary>
        public static ArmyModel MinimalArmy(
            int budget = 10000, UnitTemplate platoonTemplate = null)
        {
            var army = Army("min-army", budget);

            var brigade = new ArmyNode("min-bde", "لواء", EchelonType.Brigade, UnitRole.Headquarters,
                army.Affiliation);
            var battalion = new ArmyNode("min-bn", "كتيبة", EchelonType.Battalion, UnitRole.Infantry,
                army.Affiliation);
            var company = new ArmyNode("min-co", "سرية", EchelonType.Company, UnitRole.Infantry,
                army.Affiliation);
            var platoon = new ArmyNode("min-plt", "فصيل", EchelonType.Platoon, UnitRole.Infantry,
                army.Affiliation, platoonTemplate);

            if (platoonTemplate != null)
            {
                platoon.SetPersonnel(new PersonnelConfig(platoonTemplate.NominalStrength,
                    platoonTemplate.NominalStrength));
            }

            army.Root.AddChild(brigade);
            brigade.AddChild(battalion);
            battalion.AddChild(company);
            company.AddChild(platoon);

            army.RecomputeCost();
            return army;
        }
    }
}

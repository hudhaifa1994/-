using System.Collections.Generic;
using System.IO;
using MaN.Domain.Definitions;
using UnityEditor;
using UnityEngine;

namespace MaN.Editor.Domain
{
    /// <summary>
    /// أداة محرر: تُنشئ قوالب وحدات (فصائل/جماعات/بطاريات) للساحات اليمنية الحديثة
    /// وتربطها بأسلحة قاعدة <see cref="WeaponDatabase"/>.
    ///
    /// المسار: MaN → Phase 2 → Create Unit Templates
    ///
    /// ملاحظة تصميمية: التكلفة البشرية (`baseBudgetCost`) = عدد الأفراد × 1 نقطة.
    /// تكلفة الأسلحة تُضاف تلقائيًا من WeaponDefinition.BudgetCost.
    /// لذا لا نُكرّر كتابة تكلفة الأسلحة داخل `baseBudgetCost` (كان خطأً في المسودة الأولى).
    /// </summary>
    public static class UnitTemplateLibrary
    {
        private const string WeaponsFolder = "Assets/_Project/Data/Definitions/Weapons";
        private const string TemplatesFolder = "Assets/_Project/Data/Definitions/UnitTemplates";

        private readonly struct WeaponEntry
        {
            public readonly string WeaponId;
            public readonly int Count;

            public WeaponEntry(string weaponId, int count)
            {
                WeaponId = weaponId;
                Count = count;
            }
        }

        [MenuItem("MaN/Phase 2/Create Unit Templates", priority = 11)]
        public static void CreateAll()
        {
            EnsureFolder(TemplatesFolder);

            int ok = 0;
            ok += CreateInfantryPlatoon() ? 1 : 0;
            ok += CreateMechanizedPlatoon() ? 1 : 0;
            ok += CreateArmorPlatoon() ? 1 : 0;
            ok += CreateReconSection() ? 1 : 0;
            ok += CreateArtilleryBattery() ? 1 : 0;
            ok += CreateMortarSection() ? 1 : 0;
            ok += CreateAirDefenseSection() ? 1 : 0;
            ok += CreateSupplyConvoy() ? 1 : 0;
            ok += CreateMedicalTeam() ? 1 : 0;
            ok += CreateSpecialForcesTeam() ? 1 : 0;

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[MaN] قوالب الوحدات: {ok}/10 في {TemplatesFolder}");
            if (ok < 10)
                Debug.LogWarning("[MaN] بعض القوالب لم تُنشأ — نفّذ MaN → Phase 2 → Create Weapon Database أولًا.");
        }

        // ─────────────────────────────────────────────────────────────
        //  القوالب
        // ─────────────────────────────────────────────────────────────

        private static bool CreateInfantryPlatoon() => CreateTemplate(
            id: "inf-platoon",
            name: "فصيل مشاة",
            nameEn: "Infantry Platoon",
            echelon: EchelonType.Platoon,
            role: UnitRole.Infantry,
            strength: 36, variance: 4,
            training: TrainingLevel.Regular,
            morale: 72f, cohesion: 0.85f,
            speed: 1.4f, movement: MovementType.Foot,
            visualRange: 1000f,
            canFortify: true, canCallFire: true, fireRange: 3000f,
            weapons: new[]
            {
                new WeaponEntry("ak-47", 30),
                new WeaponEntry("rpk", 3),
                new WeaponEntry("rpg-7", 3),
                new WeaponEntry("svd", 1)
            });

        private static bool CreateMechanizedPlatoon() => CreateTemplate(
            id: "mec-platoon",
            name: "فصيل ميكا",
            nameEn: "Mechanized Platoon",
            echelon: EchelonType.Platoon,
            role: UnitRole.Mechanized,
            strength: 30, variance: 2,
            training: TrainingLevel.Regular,
            morale: 75f, cohesion: 0.8f,
            speed: 3.0f, movement: MovementType.Tracked,
            visualRange: 1200f,
            canFortify: true, canCallFire: true, fireRange: 3000f,
            weapons: new[]
            {
                new WeaponEntry("ak-47", 24),
                new WeaponEntry("pkm", 4),
                new WeaponEntry("rpg-7", 4),
                new WeaponEntry("m2hb", 2)
            });

        private static bool CreateArmorPlatoon() => CreateTemplate(
            id: "armor-platoon",
            name: "فصيل مدرع",
            nameEn: "Armor Platoon",
            echelon: EchelonType.Platoon,
            role: UnitRole.Armor,
            strength: 16, variance: 0,
            training: TrainingLevel.Veteran,
            morale: 78f, cohesion: 0.9f,
            speed: 5.0f, movement: MovementType.Tracked,
            visualRange: 1500f,
            canFortify: false, canCallFire: false, fireRange: 0f,
            weapons: new[]
            {
                new WeaponEntry("tank-125mm", 4),
                new WeaponEntry("dshk", 4)
            });

        private static bool CreateReconSection() => CreateTemplate(
            id: "recon-section",
            name: "جماعة استطلاع",
            nameEn: "Reconnaissance Section",
            echelon: EchelonType.Squad,
            role: UnitRole.Recon,
            strength: 10, variance: 2,
            training: TrainingLevel.Veteran,
            morale: 80f, cohesion: 0.9f,
            speed: 1.8f, movement: MovementType.Foot,
            visualRange: 2000f,
            canFortify: false, canCallFire: true, fireRange: 5000f,
            weapons: new[]
            {
                new WeaponEntry("ak-74", 8),
                new WeaponEntry("svd", 2)
            });

        private static bool CreateArtilleryBattery() => CreateTemplate(
            id: "artillery-battery",
            name: "بطارية مدفعية",
            nameEn: "Artillery Battery",
            echelon: EchelonType.Company,
            role: UnitRole.Artillery,
            strength: 60, variance: 0,
            training: TrainingLevel.Regular,
            morale: 65f, cohesion: 0.75f,
            speed: 1.2f, movement: MovementType.Wheeled,
            visualRange: 800f,
            canFortify: true, canCallFire: false, fireRange: 0f,
            weapons: new[]
            {
                new WeaponEntry("d-30", 4),
                new WeaponEntry("ak-47", 40)
            });

        private static bool CreateMortarSection() => CreateTemplate(
            id: "mortar-section",
            name: "قسم هاونات",
            nameEn: "Mortar Section",
            echelon: EchelonType.Squad,
            role: UnitRole.Artillery,
            strength: 12, variance: 2,
            training: TrainingLevel.Regular,
            morale: 70f, cohesion: 0.8f,
            speed: 1.4f, movement: MovementType.Foot,
            visualRange: 800f,
            canFortify: true, canCallFire: false, fireRange: 0f,
            weapons: new[]
            {
                new WeaponEntry("mortar-82", 2),
                new WeaponEntry("ak-47", 8)
            });

        private static bool CreateAirDefenseSection() => CreateTemplate(
            id: "airdef-section",
            name: "قسم دفاع جوي",
            nameEn: "Air Defense Section",
            echelon: EchelonType.Squad,
            role: UnitRole.AirDefense,
            strength: 14, variance: 0,
            training: TrainingLevel.Veteran,
            morale: 72f, cohesion: 0.85f,
            speed: 2.5f, movement: MovementType.Wheeled,
            visualRange: 2500f,
            canFortify: true, canCallFire: false, fireRange: 0f,
            weapons: new[]
            {
                new WeaponEntry("zu-23", 2),
                new WeaponEntry("ak-47", 10)
            });

        private static bool CreateSupplyConvoy() => CreateTemplate(
            id: "supply-convoy",
            name: "قافلة إمداد",
            nameEn: "Supply Convoy",
            echelon: EchelonType.Squad,
            role: UnitRole.Supply,
            strength: 12, variance: 2,
            training: TrainingLevel.Regular,
            morale: 60f, cohesion: 0.7f,
            speed: 4.0f, movement: MovementType.Wheeled,
            visualRange: 600f,
            canFortify: false, canCallFire: false, fireRange: 0f,
            weapons: new[]
            {
                new WeaponEntry("ak-47", 12)
            });

        private static bool CreateMedicalTeam() => CreateTemplate(
            id: "medical-team",
            name: "فريق طبي",
            nameEn: "Medical Team",
            echelon: EchelonType.Squad,
            role: UnitRole.Medical,
            strength: 8, variance: 0,
            training: TrainingLevel.Veteran,
            morale: 70f, cohesion: 0.8f,
            speed: 2.0f, movement: MovementType.Wheeled,
            visualRange: 600f,
            canFortify: false, canCallFire: false, fireRange: 0f,
            weapons: new[]
            {
                new WeaponEntry("ak-47", 4)
            });

        private static bool CreateSpecialForcesTeam() => CreateTemplate(
            id: "sof-team",
            name: "فريق قوات خاصة",
            nameEn: "Special Forces Team",
            echelon: EchelonType.Squad,
            role: UnitRole.SpecialForces,
            strength: 8, variance: 0,
            training: TrainingLevel.Elite,
            morale: 88f, cohesion: 0.95f,
            speed: 2.2f, movement: MovementType.Foot,
            visualRange: 1800f,
            canFortify: false, canCallFire: true, fireRange: 4000f,
            weapons: new[]
            {
                new WeaponEntry("m4a1", 8),
                new WeaponEntry("atgm-tow", 1),
                new WeaponEntry("svd", 2)
            });

        // ─────────────────────────────────────────────────────────────
        //  الإنشاء
        // ─────────────────────────────────────────────────────────────

        private static bool CreateTemplate(
            string id, string name, string nameEn,
            EchelonType echelon, UnitRole role,
            int strength, int variance, TrainingLevel training,
            float morale, float cohesion, float speed, MovementType movement,
            float visualRange, bool canFortify, bool canCallFire, float fireRange,
            WeaponEntry[] weapons)
        {
            var loads = new List<WeaponLoad>();
            bool missingWeapon = false;

            foreach (var entry in weapons)
            {
                string weaponPath = $"{WeaponsFolder}/{entry.WeaponId}.asset";
                var weapon = AssetDatabase.LoadAssetAtPath<WeaponDefinition>(weaponPath);

                if (weapon == null)
                {
                    Debug.LogError($"[MaN] سلاح مفقود: {weaponPath} — نفّذ Create Weapon Database أولًا.");
                    missingWeapon = true;
                    continue;
                }

                if (!weapon.IsValid(out string weaponError))
                {
                    Debug.LogError($"[MaN] سلاح غير صالح {entry.WeaponId}: {weaponError}");
                    missingWeapon = true;
                    continue;
                }

                // ذخيرة كاملة: 10 مخازن لكل نسخة
                int rounds = weapon.MagazineSize * 10 * entry.Count;
                loads.Add(new WeaponLoad(weapon, entry.Count, rounds));
            }

            if (missingWeapon) return false;

            string path = $"{TemplatesFolder}/{id}.asset";
            var template = AssetDatabase.LoadAssetAtPath<UnitTemplate>(path);
            bool isNew = template == null;
            if (isNew)
            {
                template = ScriptableObject.CreateInstance<UnitTemplate>();
                AssetDatabase.CreateAsset(template, path);
            }

            template.EditorConfigure(
                id: id,
                displayName: name,
                displayNameEn: nameEn,
                echelon: echelon,
                role: role,
                nominalStrength: strength,
                strengthVariance: variance,
                training: training,
                baseMorale: morale,
                baseCohesion: cohesion,
                movementSpeedMps: speed,
                movementType: movement,
                visualRangeMeters: visualRange,
                baseBudgetCost: strength, // 1 نقطة/فرد؛ الأسلحة تُحسب من WeaponDefinition
                canFortify: canFortify,
                canCallFireSupport: canCallFire,
                fireSupportRangeMeters: fireRange);

            template.EditorSetWeapons(loads);

            if (!template.IsValid(out string error))
            {
                Debug.LogError($"[MaN] قالب غير صالح {id}: {error}");
                return false;
            }

            EditorUtility.SetDirty(template);
            return true;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            string leaf = Path.GetFileName(path);
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent ?? "Assets", leaf);
        }
    }
}

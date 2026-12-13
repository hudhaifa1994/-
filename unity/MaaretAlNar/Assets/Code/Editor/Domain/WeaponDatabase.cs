using System.IO;
using MaN.Domain.Definitions;
using UnityEditor;
using UnityEngine;

namespace MaN.Editor.Domain
{
    /// <summary>
    /// أداة محرر: تُنشئ قاعدة أسلحة أولية (18 سلاحًا) للساحات اليمنية الحديثة
    /// (المرحلة 2). القيم تقديرية للتوازن — قابلة للتعديل في الـ Inspector.
    ///
    /// المسار: MaN → Phase 2 → Create Weapon Database
    /// </summary>
    public static class WeaponDatabase
    {
        private const string WeaponsFolder = "Assets/_Project/Data/Definitions/Weapons";

        private sealed class WeaponSpec
        {
            public string Id, Name, NameEn, Origin;
            public WeaponCategory Category;
            public AmmoType Ammo;
            public float EffectiveRange, MaxRange, MuzzleVelocity;
            public float Damage, HitProb, Rpm;
            public int Magazine;
            public float Reload;
            public float Penetration;

            /// <summary>نصف قطر الشظايا (م) — صفر = سلاح غير انفجاري.</summary>
            public float FragmentationRadius;

            public float Weight;
            public int BudgetCost;
            public bool IsLight;
            public int ServiceYear;
        }

        // قيم تقديرية — راجع التعليق في WeaponDefinition.
        private static readonly WeaponSpec[] Specs =
        {
            // ── بنادق هجومية ──
            new WeaponSpec { Id = "ak-47", Name = "AK-47", NameEn = "AK-47", Origin = "USSR",
                Category = WeaponCategory.SmallArm, Ammo = AmmoType.Ball,
                EffectiveRange = 300f, MaxRange = 800f, MuzzleVelocity = 715f,
                Damage = 32f, HitProb = 0.78f, Rpm = 600f, Magazine = 30, Reload = 2.5f,
                Penetration = 0f, Weight = 4.3f, BudgetCost = 0, IsLight = true, ServiceYear = 1949 },
            new WeaponSpec { Id = "ak-74", Name = "AK-74", NameEn = "AK-74", Origin = "USSR",
                Category = WeaponCategory.SmallArm, Ammo = AmmoType.Ball,
                EffectiveRange = 400f, MaxRange = 900f, MuzzleVelocity = 880f,
                Damage = 28f, HitProb = 0.82f, Rpm = 650f, Magazine = 30, Reload = 2.2f,
                Penetration = 0f, Weight = 3.4f, BudgetCost = 1, IsLight = true, ServiceYear = 1974 },
            new WeaponSpec { Id = "m4a1", Name = "M4A1", NameEn = "M4A1", Origin = "USA",
                Category = WeaponCategory.SmallArm, Ammo = AmmoType.Ball,
                EffectiveRange = 450f, MaxRange = 900f, MuzzleVelocity = 880f,
                Damage = 26f, HitProb = 0.85f, Rpm = 800f, Magazine = 30, Reload = 2.0f,
                Penetration = 0f, Weight = 3.4f, BudgetCost = 2, IsLight = true, ServiceYear = 1994 },
            new WeaponSpec { Id = "g3", Name = "G3A3", NameEn = "G3A3", Origin = "Germany",
                Category = WeaponCategory.SmallArm, Ammo = AmmoType.Ball,
                EffectiveRange = 500f, MaxRange = 1000f, MuzzleVelocity = 800f,
                Damage = 34f, HitProb = 0.8f, Rpm = 600f, Magazine = 20, Reload = 2.6f,
                Penetration = 0f, Weight = 4.4f, BudgetCost = 2, IsLight = true, ServiceYear = 1964 },

            // ── رشاشات ──
            new WeaponSpec { Id = "rpk", Name = "RPK", NameEn = "RPK", Origin = "USSR",
                Category = WeaponCategory.MachineGun, Ammo = AmmoType.Ball,
                EffectiveRange = 600f, MaxRange = 1000f, MuzzleVelocity = 745f,
                Damage = 30f, HitProb = 0.55f, Rpm = 660f, Magazine = 75, Reload = 4f,
                Penetration = 0f, Weight = 5.0f, BudgetCost = 5, IsLight = true, ServiceYear = 1961 },
            new WeaponSpec { Id = "pkm", Name = "PKM", NameEn = "PKM", Origin = "USSR",
                Category = WeaponCategory.MachineGun, Ammo = AmmoType.Ball,
                EffectiveRange = 1000f, MaxRange = 1500f, MuzzleVelocity = 825f,
                Damage = 36f, HitProb = 0.5f, Rpm = 650f, Magazine = 100, Reload = 6f,
                Penetration = 0f, Weight = 9.0f, BudgetCost = 12, IsLight = false, ServiceYear = 1969 },
            new WeaponSpec { Id = "m2hb", Name = "M2HB", NameEn = "M2HB", Origin = "USA",
                Category = WeaponCategory.MachineGun, Ammo = AmmoType.ArmorPiercing,
                EffectiveRange = 1500f, MaxRange = 1800f, MuzzleVelocity = 890f,
                Damage = 60f, HitProb = 0.45f, Rpm = 500f, Magazine = 100, Reload = 8f,
                Penetration = 22f, Weight = 38f, BudgetCost = 18, IsLight = false, ServiceYear = 1933 },
            new WeaponSpec { Id = "dshk", Name = "DShK", NameEn = "DShK", Origin = "USSR",
                Category = WeaponCategory.MachineGun, Ammo = AmmoType.ArmorPiercing,
                EffectiveRange = 1200f, MaxRange = 2000f, MuzzleVelocity = 850f,
                Damage = 55f, HitProb = 0.4f, Rpm = 600f, Magazine = 50, Reload = 7f,
                Penetration = 20f, Weight = 34f, BudgetCost = 15, IsLight = false, ServiceYear = 1938 },

            // ── قناصة ──
            new WeaponSpec { Id = "svd", Name = "SVD", NameEn = "SVD", Origin = "USSR",
                Category = WeaponCategory.SniperRifle, Ammo = AmmoType.Ball,
                EffectiveRange = 800f, MaxRange = 1300f, MuzzleVelocity = 830f,
                Damage = 65f, HitProb = 0.75f, Rpm = 30f, Magazine = 10, Reload = 3.5f,
                Penetration = 0f, Weight = 4.3f, BudgetCost = 10, IsLight = true, ServiceYear = 1963 },
            new WeaponSpec { Id = "m24", Name = "M24", NameEn = "M24 SWS", Origin = "USA",
                Category = WeaponCategory.SniperRifle, Ammo = AmmoType.Ball,
                EffectiveRange = 800f, MaxRange = 1300f, MuzzleVelocity = 790f,
                Damage = 75f, HitProb = 0.8f, Rpm = 12f, Magazine = 5, Reload = 4f,
                Penetration = 0f, Weight = 5.3f, BudgetCost = 12, IsLight = true, ServiceYear = 1988 },

            // ── RPG / ATGM ──
            new WeaponSpec { Id = "rpg-7", Name = "RPG-7", NameEn = "RPG-7", Origin = "USSR",
                Category = WeaponCategory.AntiTankRocket, Ammo = AmmoType.Heat,
                EffectiveRange = 300f, MaxRange = 900f, MuzzleVelocity = 120f,
                Damage = 90f, HitProb = 0.55f, Rpm = 4f, Magazine = 1, Reload = 8f,
                Penetration = 500f, Weight = 7.0f, BudgetCost = 8, IsLight = true, ServiceYear = 1961 },
            new WeaponSpec { Id = "atgm-kornet", Name = "Kornet", NameEn = "9M133 Kornet", Origin = "Russia",
                Category = WeaponCategory.AntiTankMissile, Ammo = AmmoType.Heat,
                EffectiveRange = 5000f, MaxRange = 5500f, MuzzleVelocity = 300f,
                Damage = 130f, HitProb = 0.85f, Rpm = 2f, Magazine = 1, Reload = 25f,
                Penetration = 1200f, Weight = 25f, BudgetCost = 60, IsLight = false, ServiceYear = 1998 },
            new WeaponSpec { Id = "atgm-tow", Name = "TOW", NameEn = "BGM-71 TOW", Origin = "USA",
                Category = WeaponCategory.AntiTankMissile, Ammo = AmmoType.Heat,
                EffectiveRange = 3750f, MaxRange = 4200f, MuzzleVelocity = 320f,
                Damage = 120f, HitProb = 0.8f, Rpm = 2f, Magazine = 1, Reload = 30f,
                Penetration = 900f, Weight = 22f, BudgetCost = 55, IsLight = false, ServiceYear = 1970 },

            // ── هاونات ──
            new WeaponSpec { Id = "mortar-60", Name = "هاون 60مم", NameEn = "60mm Mortar", Origin = "Various",
                Category = WeaponCategory.Mortar, Ammo = AmmoType.HighExplosive,
                EffectiveRange = 1500f, MaxRange = 3500f, MuzzleVelocity = 200f,
                Damage = 70f, HitProb = 0.6f, Rpm = 10f, Magazine = 1, Reload = 6f,
                Penetration = 0f, Weight = 20f, BudgetCost = 20, IsLight = false, ServiceYear = 1960, FragmentationRadius = 20f },
            new WeaponSpec { Id = "mortar-82", Name = "هاون 82مم", NameEn = "82mm Mortar", Origin = "Various",
                Category = WeaponCategory.Mortar, Ammo = AmmoType.HighExplosive,
                EffectiveRange = 3000f, MaxRange = 6000f, MuzzleVelocity = 250f,
                Damage = 90f, HitProb = 0.6f, Rpm = 8f, Magazine = 1, Reload = 8f,
                Penetration = 0f, Weight = 40f, BudgetCost = 40, IsLight = false, ServiceYear = 1960, FragmentationRadius = 30f },
            new WeaponSpec { Id = "mortar-120", Name = "هاون 120مم", NameEn = "120mm Mortar", Origin = "Various",
                Category = WeaponCategory.Mortar, Ammo = AmmoType.HighExplosive,
                EffectiveRange = 5000f, MaxRange = 8000f, MuzzleVelocity = 300f,
                Damage = 140f, HitProb = 0.55f, Rpm = 6f, Magazine = 1, Reload = 12f,
                Penetration = 0f, Weight = 60f, BudgetCost = 80, IsLight = false, ServiceYear = 1960, FragmentationRadius = 50f },

            // ── مدفعية ──
            new WeaponSpec { Id = "d-30", Name = "D-30 122مم", NameEn = "D-30 Howitzer", Origin = "USSR",
                Category = WeaponCategory.Artillery, Ammo = AmmoType.HighExplosive,
                EffectiveRange = 15000f, MaxRange = 20000f, MuzzleVelocity = 690f,
                Damage = 200f, HitProb = 0.45f, Rpm = 5f, Magazine = 1, Reload = 12f,
                Penetration = 0f, Weight = 3200f, BudgetCost = 120, IsLight = false, ServiceYear = 1963, FragmentationRadius = 40f },
            new WeaponSpec { Id = "m777", Name = "M777 155مم", NameEn = "M777 Howitzer", Origin = "UK/USA",
                Category = WeaponCategory.Artillery, Ammo = AmmoType.HighExplosive,
                EffectiveRange = 30000f, MaxRange = 40000f, MuzzleVelocity = 827f,
                Damage = 250f, HitProb = 0.5f, Rpm = 4f, Magazine = 1, Reload = 15f,
                Penetration = 0f, Weight = 4200f, BudgetCost = 180, IsLight = false, ServiceYear = 2005, FragmentationRadius = 50f },

            // ── دفاع جوي ──
            new WeaponSpec { Id = "zu-23", Name = "ZU-23", NameEn = "ZU-23-2", Origin = "USSR",
                Category = WeaponCategory.AirDefense, Ammo = AmmoType.ArmorPiercing,
                EffectiveRange = 2000f, MaxRange = 2500f, MuzzleVelocity = 970f,
                Damage = 45f, HitProb = 0.5f, Rpm = 800f, Magazine = 50, Reload = 5f,
                Penetration = 30f, Weight = 950f, BudgetCost = 70, IsLight = false, ServiceYear = 1960 },
            new WeaponSpec { Id = "stinger", Name = "Stinger", NameEn = "FIM-92 Stinger", Origin = "USA",
                Category = WeaponCategory.AirDefense, Ammo = AmmoType.HighExplosive,
                EffectiveRange = 4800f, MaxRange = 5000f, MuzzleVelocity = 750f,
                Damage = 150f, HitProb = 0.7f, Rpm = 1f, Magazine = 1, Reload = 30f,
                Penetration = 0f, Weight = 15f, BudgetCost = 90, IsLight = false, ServiceYear = 1981 },

            // ── أسلحة مركبات ──
            new WeaponSpec { Id = "tank-100mm", Name = "مدفع 100مم", NameEn = "100mm Tank Gun", Origin = "USSR",
                Category = WeaponCategory.TankGun, Ammo = AmmoType.Apfsds,
                EffectiveRange = 2000f, MaxRange = 4000f, MuzzleVelocity = 1000f,
                Damage = 220f, HitProb = 0.75f, Rpm = 8f, Magazine = 1, Reload = 8f,
                Penetration = 400f, Weight = 12000f, BudgetCost = 200, IsLight = false, ServiceYear = 1960 },
            new WeaponSpec { Id = "tank-125mm", Name = "مدفع 125مم", NameEn = "125mm Tank Gun", Origin = "USSR",
                Category = WeaponCategory.TankGun, Ammo = AmmoType.Apfsds,
                EffectiveRange = 2500f, MaxRange = 5000f, MuzzleVelocity = 1700f,
                Damage = 260f, HitProb = 0.8f, Rpm = 6f, Magazine = 1, Reload = 9f,
                Penetration = 600f, Weight = 16000f, BudgetCost = 400, IsLight = false, ServiceYear = 1973 }
        };

        [MenuItem("MaN/Phase 2/Create Weapon Database", priority = 10)]
        public static void CreateAll()
        {
            EnsureFolder("Assets/_Project/Data");
            EnsureFolder("Assets/_Project/Data/Definitions");
            EnsureFolder(WeaponsFolder);

            int created = 0;
            foreach (var spec in Specs)
            {
                string path = $"{WeaponsFolder}/{spec.Id}.asset";
                var weapon = AssetDatabase.LoadAssetAtPath<WeaponDefinition>(path);
                if (weapon == null)
                {
                    weapon = ScriptableObject.CreateInstance<WeaponDefinition>();
                    AssetDatabase.CreateAsset(weapon, path);
                }

                weapon.EditorConfigure(
                    spec.Id, spec.Name, spec.NameEn, spec.Category, spec.Ammo,
                    spec.EffectiveRange, spec.MaxRange, spec.MuzzleVelocity,
                    spec.Damage, spec.HitProb, spec.Rpm, spec.Magazine, spec.Reload,
                    spec.Penetration, spec.Weight, spec.BudgetCost, spec.IsLight,
                    spec.ServiceYear, spec.Origin,
                    spec.FragmentationRadius);

                EditorUtility.SetDirty(weapon);
                created++;
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[MaN] أنشئت/حدّثت {created} تعريف سلاح في {WeaponsFolder}.");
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

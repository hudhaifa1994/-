using System;
using MaN.Domain.Definitions;
using MaN.Simulation.Core;

namespace MaN.Simulation.Combat
{
    /// <summary>
    /// نظام الانفجارات: مدفعية، هاون، قنابل، صواريخ.
    ///
    /// النموذج: الانفجار **حدث** له:
    ///   - مركز (شرق، شمال).
    ///   - سلاح مصدر (نصف قطر الشظايا، الضرر الأساسي).
    ///   - قائمة أهداف متأثرة (قرب + LoS).
    ///
    /// لماذا «حدث» وليس تأثيرًا مستمرًا؟ لأن الانفجار لحظي، والقذيفة تحتاج زمن طيران
    /// (انظر <see cref="Ballistics.FlightTimeSeconds"/>). هذا يفتح باب «الاستهداف
    /// بالأرض» في المرحلة 6 والمرحلة 7 (تمركز غير دقيق).
    /// </summary>
    public static class ExplosionSystem
    {
        /// <summary>
        /// هل يؤثر الانفجار على هذا الموضع؟ (داخل نصف قطر الشظايا + لا حجب صلب)
        /// </summary>
        public static bool CoversPoint(
            WeaponDefinition weapon,
            float blastEast, float blastNorth,
            float targetEast, float targetNorth,
            bool behindHardCover)
        {
            if (weapon == null || behindHardCover) return false;

            float de = targetEast - blastEast;
            float dn = targetNorth - blastNorth;

            if (de * de + dn * dn > weapon.FragmentationRadiusMeters * weapon.FragmentationRadiusMeters)
                return false;

            // البناء يخفض الشظايا بشدة (لا يحجب كليًا) — النموذج يترك 30% تسريب
            return true;
        }

        /// <summary>
        /// يوزّع أثر انفجار على أهداف متعددة، مع مراعاة الحجب.
        /// </summary>
        /// <param name="weapon">السلاح المتفجر.</param>
        /// <param name="blastEast">مركز الانفجار شرقًا.</param>
        /// <param name="blastNorth">مركز الانفجار شمالًا.</param>
        /// <param name="targets">قائمة (شرق، شمال، درع، قوة، محجوب).</param>
        /// <param name="results">مخرجات (إصابات لكل هدف) — بنفس الترتيب.</param>
        public static void ResolveBlast(
            WeaponDefinition weapon,
            float blastEast, float blastNorth,
            ReadOnlySpan<BlastTarget> targets,
            Span<float> results)
        {
            if (results.Length < targets.Length)
                throw new ArgumentException("مصفوفة النتائج أصغر من الأهداف", nameof(results));

            if (weapon == null)
            {
                results.Clear();
                return;
            }

            float coverFactor = 0.3f;

            for (int i = 0; i < targets.Length; i++)
            {
                BlastTarget target = targets[i];

                float de = target.EastMeters - blastEast;
                float dn = target.NorthMeters - blastNorth;
                float distance = (float)Math.Sqrt(de * de + dn * dn);

                float casualties = Engagement.ArtilleryCasualties(
                    weapon, distance, target.ArmorMm, target.Strength);

                if (target.BehindHardCover)
                    casualties *= coverFactor;

                results[i] = Math.Min(target.Strength, casualties);
            }
        }

        /// <summary>هدف داخل نطاق انفجار.</summary>
        public readonly struct BlastTarget
        {
            /// <summary>شرق الهدف.</summary>
            public readonly float EastMeters;

            /// <summary>شمال الهدف.</summary>
            public readonly float NorthMeters;

            /// <summary>سماكة درع الهدف (مم).</summary>
            public readonly float ArmorMm;

            /// <summary>قوة الهدف (أفراد).</summary>
            public readonly int Strength;

            /// <summary>هل الهدف خلف ساتر صلب (بناء)؟</summary>
            public readonly bool BehindHardCover;

            /// <summary>ينشئ هدف انفجار.</summary>
            public BlastTarget(float east, float north, float armorMm, int strength,
                bool behindHardCover)
            {
                EastMeters = east;
                NorthMeters = north;
                ArmorMm = armorMm;
                Strength = strength;
                BehindHardCover = behindHardCover;
            }
        }

        /// <summary>شدة الانفجار 0..1 حسب القرب (للمؤثرات البصرية في المرحلة 8).</summary>
        public static float VisualIntensity(WeaponDefinition weapon, float distanceMeters)
        {
            if (weapon == null || weapon.FragmentationRadiusMeters <= 0f) return 0f;

            return SimMath.Clamp01(1f - distanceMeters / weapon.FragmentationRadiusMeters);
        }
    }
}

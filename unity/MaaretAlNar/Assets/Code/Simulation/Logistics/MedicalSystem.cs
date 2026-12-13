using System;
using MaN.Simulation.Combat;
using MaN.Simulation.Core;

namespace MaN.Simulation.Logistics
{
    /// <summary>
    /// نظام الإخلاء الطبي (Casualty Evacuation).
    ///
    /// الفكرة: إصابة القتال ليست وفاة فورية:
    ///   - ~20% قتلى فوريون (KIA).
    ///   - ~80% جرحى يمكن إنقاذهم إذا وصلوا لطبيب خلال «الساعة الذهبية».
    ///   - بلا إخلاء، الجرحى يموتون ويُحسبون خسائر نهائية.
    ///
    /// لماذا هذا في محاكاة عسكرية؟ لأن «إجمالي الخسائر» يحدد هل الانسحاب ضرورة
    /// أم تكتيك. جيش ينزف 30% جرحى قابلين للإنقاذ يختلف عن جيش فقدهم نهائيًا.
    /// </summary>
    public static class MedicalSystem
    {
        /// <summary>نسبة القتلى الفوريين من كل إصابة.</summary>
        public const float KilledInActionRatio = 0.20f;

        /// <summary>الساعة الذهبية (ثوانٍ) — بعدها تموت الجروح الحرجة.</summary>
        public const float GoldenHourSeconds = 3600f;

        /// <summary>سرعة الإخلاء الأساسية (جرحى/دقيقة) لفصيل طبي.</summary>
        public const float BaseEvacuationPerMinute = 6f;

        /// <summary>نتيجة معالجة إصابة.</summary>
        public readonly struct CasualtyOutcome
        {
            /// <summary>قتلى فوريون (يُخصمون من القوة).</summary>
            public readonly int Killed;

            /// <summary>جرحى قابلون للإنقاذ (يُخصمون مؤقتًا، قد يعودون).</summary>
            public readonly int Wounded;

            /// <summary>جرحى سيُفقدون بلا إخلاء (المجموع).</summary>
            public int TotalLost => Killed + Wounded;

            public CasualtyOutcome(int killed, int wounded)
            {
                Killed = killed;
                Wounded = wounded;
            }
        }

        /// <summary>يحوّل إصابات كسرية إلى قتلى/جرحى.</summary>
        public static CasualtyOutcome Resolve(float expectedCasualties)
        {
            if (expectedCasualties <= 0f) return new CasualtyOutcome(0, 0);

            int total = (int)Math.Round(expectedCasualties);
            if (total <= 0) return new CasualtyOutcome(0, 0);

            int killed = (int)Math.Round(total * KilledInActionRatio);
            return new CasualtyOutcome(killed, total - killed);
        }

        /// <summary>
        /// عدد الجرحى الذين يموتون بسبب تأخر الإخلاء.
        /// </summary>
        /// <param name="wounded">عدد الجرحى.</param>
        /// <param name="secondsSinceWounded">الزمن منذ الإصابة.</param>
        /// <param name="hasMedicalSupport">هل يوجد دعم طبي؟</param>
        /// <param name="evacuationCapacity">عدد الجرحى الذين يمكن إخلاؤهم.</param>
        public static int DiedWhileWaiting(
            int wounded, float secondsSinceWounded,
            bool hasMedicalSupport, int evacuationCapacity)
        {
            if (wounded <= 0) return 0;

            if (hasMedicalSupport && secondsSinceWounded < GoldenHourSeconds)
                return 0;

            // بلا دعم: نمو خطي حتى الساعة الذهبية، ثم يموت معظم الحرجة
            float fatalityRate = hasMedicalSupport
                ? SimMath.Clamp01((secondsSinceWounded - GoldenHourSeconds) / GoldenHourSeconds) * 0.5f
                : SimMath.Clamp01(secondsSinceWounded / GoldenHourSeconds) * 0.75f;

            // القدرة على الإخلاء تخفض الوفيات
            int evacuated = Math.Max(0, Math.Min(evacuationCapacity, wounded));
            int exposed = Math.Max(0, wounded - evacuated);

            return (int)Math.Round(exposed * fatalityRate);
        }

        /// <summary>
        /// القدرة الإخلائية لفصيل طبي (جرحى/ساعة) — تعتمد على عدد الطواقم والحالة.
        /// </summary>
        public static float EvacuationPerHour(int medicalTeams, float moraleFactor)
        {
            if (medicalTeams <= 0) return 0f;

            return medicalTeams * BaseEvacuationPerMinute * 60f * SimMath.Clamp(moraleFactor, 0.2f, 1f);
        }

        /// <summary>وصف عربي لمستوى الخسائر (للتقارير).</summary>
        public static string DescribeCasualties(int killed, int wounded, int strength, int initialStrength)
        {
            if (initialStrength <= 0) return "بلا بيانات";

            float kiaRatio = (float)killed / initialStrength;
            float woundedRatio = (float)wounded / initialStrength;

            return $"قتلى {killed} ({kiaRatio:P0}) · جرحى {wounded} ({woundedRatio:P0}) · متبقٍ {strength}";
        }
    }
}

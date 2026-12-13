using System;
using MaN.Domain.Definitions;
using MaN.Simulation.Core;

namespace MaN.Simulation.Combat
{
    /// <summary>
    /// حساب احتمال الإصابة لسلاح على مسافة، مع تعديلات (حركة، تدريب، حجم الهدف، طقس).
    ///
    /// المبدأ: `BaseHitProbability` في <see cref="WeaponDefinition"/> تُقاس على **100م
    /// ضد هدف ثابت**. هنا نحسب الانحراف عن ذلك المرجع:
    ///
    ///     P(d) = P₀ · f_مسافة(d) · f_حركة · f_تدريب · f_حجم · f_طقس
    ///
    /// f_مسافة نستخدم **انتشار غاوسي**: احتمال الإصابة يتناسب مع مساحة الهدف مقسومة
    /// على مساحة دائرة التشتت، والتشتت يتناسب مع المسافة (ثابت زاوي).
    /// عمليًا: P(d) ≈ P₀ · (100/d)² مقصوصة — وهذا يطابق التدهور الفعلي التقريبي
    /// بلا معادلات خارجية.
    ///
    /// ⚠️ كل الأرقام **تقديرية للتوازن** (ADR-017)، والهدف هو سلوك منطقي لا دقة عسكرية.
    /// </summary>
    public static class Ballistics
    {
        /// <summary>مرجع القياس في WeaponDefinition.baseHitProbability.</summary>
        public const float ReferenceRangeMeters = 100f;

        /// <summary>أقل احتمال ممكن (الأمل يبقى — لا صفر مطلق).</summary>
        public const float MinHitProbability = 0.01f;

        /// <summary>أعلى احتمال ممكن (لا 100% — الحرب ليست حتمية).</summary>
        public const float MaxHitProbability = 0.95f;

        /// <summary>
        /// احتمال إصابة على مسافة، مع تعديلات.
        /// </summary>
        /// <param name="weapon">السلاح. إن كان null → 0.</param>
        /// <param name="distanceMeters">المسافة للهدف.</param>
        /// <param name="targetMoving">هل الهدف متحرك؟</param>
        /// <param name="targetSizeFactor">مقياس حجم الهدف (1 = مشاة، 3 = مركبة كبيرة).</param>
        /// <param name="accuracyMultiplier">معامل الدقة من البيئة (1 = صافٍ).</param>
        /// <param name="trainingFactor">تدريب وحدة الإطلاق (1 = منظم).</param>
        public static float HitProbability(
            WeaponDefinition weapon,
            float distanceMeters,
            bool targetMoving,
            float targetSizeFactor = 1f,
            float accuracyMultiplier = 1f,
            float trainingFactor = 1f)
        {
            if (weapon == null) return 0f;
            if (distanceMeters <= 0f) return MaxHitProbability;

            // خارج المدى الأقصى: لا إصابة (لا «نيران عشوائية» بلا رصاص)
            if (distanceMeters > weapon.MaximumRangeMeters)
                return 0f;

            float baseP = weapon.BaseHitProbability;

            // تدهور المسافة: يبدأ المربع، لكن **جذره** لأن التشكيلات الواقعية تعوض جزئيًا
            // (نيران جماعية من الفصيل لا طلقة فرد).
            float distanceRatio = ReferenceRangeMeters / Math.Max(1f, distanceMeters);
            float distanceFactor = (float)Math.Pow(SimMath.Clamp(distanceRatio, 0.02f, 1f), 1.4f);

            // المدى الفعّال: بعدها تبدأ الدقة بالانهيار
            if (distanceMeters > weapon.EffectiveRangeMeters)
            {
                float over = (distanceMeters - weapon.EffectiveRangeMeters) /
                             Math.Max(1f, weapon.MaximumRangeMeters - weapon.EffectiveRangeMeters);
                distanceFactor *= 1f - SimMath.Clamp01(over) * 0.7f;
            }

            float movingFactor = targetMoving ? 0.55f : 1f;
            float sizeFactor = SimMath.Clamp(targetSizeFactor, 0.5f, 5f);

            float probability = baseP * distanceFactor * movingFactor * sizeFactor
                                * SimMath.Clamp(accuracyMultiplier, 0.05f, 1.5f)
                                * SimMath.Clamp(trainingFactor, 0.25f, 1.3f);

            return SimMath.Clamp(probability, MinHitProbability, MaxHitProbability);
        }

        /// <summary>
        /// عدد الإصابات من <paramref name="rounds"/> طلقة، مع توقع رياضي حتمي
        /// (لا استخدام للعشوائية — التوقع مطلوب للحتمية).
        ///
        /// في المحاكاة الفعلية نستخدم العشوائية عند تنفيذ النيران؛ لكن حساب التخطيط
        /// (المرحلة 6 AI) يحتاج التوقع الرياضي، وهو هذا.
        /// </summary>
        public static float ExpectedHits(
            WeaponDefinition weapon, float rounds, float distanceMeters,
            bool targetMoving, float targetSizeFactor = 1f,
            float accuracyMultiplier = 1f, float trainingFactor = 1f)
        {
            if (rounds <= 0f) return 0f;
            return rounds * HitProbability(
                weapon, distanceMeters, targetMoving, targetSizeFactor,
                accuracyMultiplier, trainingFactor);
        }

        /// <summary>
        /// هل تثقب الدبابة؟ مقارنة الاختراق بسماكة الدرع مع كفاءة المادة.
        /// يعيد نسبة الضرر المنقولة (0..1) — لا «نعم/لا» فقط، لأن الاختراق الجزئي وارد.
        /// </summary>
        /// <param name="armorThicknessMm">سماكة الدرع المكافئة (مم RHAe) عند زاوية الإصابة.</param>
        public static float PenetrationRatio(WeaponDefinition weapon, float armorThicknessMm)
        {
            if (weapon == null) return 0f;
            if (armorThicknessMm <= 0f) return 1f; // هدف بلا درع → ضرر كامل

            float effectivePenetration = weapon.ArmorPenetrationMm *
                                         SimMath.Clamp(weapon.PenetrationEfficiency, 0.05f, 1f);

            if (effectivePenetration <= 0f) return 0f; // سلاح غير مضاد للدروع

            float ratio = effectivePenetration / armorThicknessMm;

            // فوق 1 = اختراق كامل. بين 0.6 و1 = اختراق جزئي.
            if (ratio >= 1f) return 1f;
            if (ratio <= 0.6f) return 0f;
            return SimMath.SmoothStep01((ratio - 0.6f) / 0.4f);
        }

        /// <summary>المساحة المتأثرة بالشظايا عند انفجار (لتوزيع الضرر).</summary>
        public static float FragmentationAreaM2(WeaponDefinition weapon)
        {
            if (weapon == null || weapon.FragmentationRadiusMeters <= 0f) return 0f;
            return (float)(Math.PI * weapon.FragmentationRadiusMeters * weapon.FragmentationRadiusMeters);
        }

        /// <summary>
        /// تدهور الضرر مع المسافة من مركز الانفجار (تربيعي عكسي، مقصوص).
        /// </summary>
        public static float FragmentationDamageFactor(
            WeaponDefinition weapon, float distanceFromBlastMeters)
        {
            if (weapon == null || weapon.FragmentationRadiusMeters <= 0f) return 0f;

            float radius = weapon.FragmentationRadiusMeters;

            if (distanceFromBlastMeters <= 0f) return 1f;
            if (distanceFromBlastMeters >= radius) return 0f;

            float normalized = distanceFromBlastMeters / radius;

            // الضرر لا يذهب إلى الصفر عند الحافة (شظايا متطايرة) — يبقى 10%
            return SimMath.Lerp(0.1f, 1f, SimMath.SmoothStep01(1f - normalized));
        }

        /// <summary>
        /// زمن تحليق المقذوف (لأغراض تصور المسار في المرحلة 8).
        /// تقريب: مسافة أفقية / سرعة فوهة (يتجاهل السحب والتسارع — كافٍ للعرض).
        /// </summary>
        public static float FlightTimeSeconds(WeaponDefinition weapon, float distanceMeters)
        {
            if (weapon == null) return 0f;
            float velocity = Math.Max(30f, weapon.MuzzleVelocityMps);
            return distanceMeters / velocity;
        }

        /// <summary>
        /// معامل التدريب (CNT): untrained → 0.4، elite → 1.2.
        /// </summary>
        public static float TrainingFactor(TrainingLevel level) => level switch
        {
            TrainingLevel.Conscript => 0.55f,
            TrainingLevel.Regular => 0.80f,
            TrainingLevel.Veteran => 1.00f,
            TrainingLevel.Elite => 1.15f,
            _ => 0.80f
        };
    }
}

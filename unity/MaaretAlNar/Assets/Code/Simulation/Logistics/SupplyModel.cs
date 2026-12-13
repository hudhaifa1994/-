using MaN.Domain.Definitions;
using MaN.Simulation.Combat;
using MaN.Simulation.Core;

namespace MaN.Simulation.Logistics
{
    /// <summary>
    /// نموذج الإمداد: استهلاك الذخيرة/الوقود، والانقطاع عند قطع خط الإمداد.
    ///
    /// السلسلة اليومية (GDD §6.6):
    ///   - فصيل مشاة يستهلك ~0.3 صندوق ذخيرة/دقيقة قتال.
    ///   - عند انقطاع الإمداد: الذخيرة تنخفض، والدقة تنخفض، ثم تتجمد الوحدة.
    ///   - إعادة الإمداد تستغرق وقتًا (لا «تعبئة فورية»).
    /// </summary>
    public static class SupplyModel
    {
        /// <summary>حدّ الذخيرة الذي عنده تتجمد الوحدة (لا قتال بعدها).</summary>
        public const float FreezeAmmoThreshold = 0.05f;

        /// <summary>حدّ الذخيرة الذي عنده تُعتبر «منخفضة» (تحذير في الواجهة).</summary>
        public const float LowAmmoThreshold = 0.25f;

        /// <summary>
        /// استهلاك الذخيرة خلال tick مع نيران.
        /// </summary>
        /// <param name="currentAmmo">نسبة الذخيرة الحالية (0..1).</param>
        /// <param name="roundsFired">عدد الطلقات المُستهلكة في الـ tick.</param>
        /// <param name="magazineCapacity">سعة المرجع (مخزن × عدد × 10).</param>
        public static float ConsumeAmmo(float currentAmmo, float roundsFired, float magazineCapacity)
        {
            if (roundsFired <= 0f || magazineCapacity <= 0f) return currentAmmo;

            float consumedFraction = roundsFired / magazineCapacity;
            return SimMath.Clamp01(currentAmmo - consumedFraction);
        }

        /// <summary>
        /// إعادة التزويد عبر خط إمداد (تستغرق وقتًا — نقلة واحدة كل عدة ثوانٍ).
        /// </summary>
        /// <param name="currentAmmo">الحالية.</param>
        /// <param name="isResupplied">هل الخط يعمل؟</param>
        /// <param name="deltaTime">الزمن المنقضي.</param>
        /// <param name="transferRatePerSecond">سرعة التزويد (نسبة/ثانية). ~0.05 = 20 ثانية للتعبئة.</param>
        public static float RefillAmmo(
            float currentAmmo, bool isResupplied, float deltaTime,
            float transferRatePerSecond = 0.05f)
        {
            if (!isResupplied || deltaTime <= 0f) return currentAmmo;

            return SimMath.Clamp01(currentAmmo + transferRatePerSecond * deltaTime);
        }

        /// <summary>
        /// هل يجب تجميد الوحدة (لا ذخيرة)؟
        /// </summary>
        public static bool ShouldFreeze(float ammoRatio) => ammoRatio <= FreezeAmmoThreshold;

        /// <summary>
        /// معامل فعالية النيران بناءً على الذخيرة — لا نيران بلا رصاص.
        /// </summary>
        public static float AmmoEffectiveness(float ammoRatio)
        {
            if (ammoRatio <= FreezeAmmoThreshold) return 0f;
            if (ammoRatio >= 0.75f) return 1f;

            // خطي بين 0.05 و0.75 (نيران مقتصدة عند النقص)
            return SimMath.InverseLerp(FreezeAmmoThreshold, 0.75f, ammoRatio);
        }

        /// <summary>
        /// وصف عربي لمستوى الإمداد.
        /// </summary>
        public static string Describe(float ammoRatio, bool isResupplied)
        {
            if (!isResupplied) return "منقطع الإمداد";
            if (ammoRatio <= FreezeAmmoThreshold) return "بلا ذخيرة";
            if (ammoRatio <= LowAmmoThreshold) return "ذخيرة منخفضة";
            return "مُمدَّد";
        }

        /// <summary>
        /// استهلاك الوقود للمركبات (تخفيض نسبة الوقود).
        /// </summary>
        public static float ConsumeFuel(float currentFuelRatio, float distanceMeters, float consumptionPerKm)
        {
            if (distanceMeters <= 0f || consumptionPerKm <= 0f) return currentFuelRatio;

            float consumed = distanceMeters / 1000f * consumptionPerKm;
            return SimMath.Clamp01(currentFuelRatio - consumed);
        }
    }
}

using System;

namespace MaN.Simulation.Core
{
    /// <summary>أداة تحقق مدخلات لأرقام عائمة ولائحة انتظار.</summary>
    public static class SimMath
    {
        /// <summary>
        /// يقيّد قيمة بين حدّين، ويستبدل NaN بحد أدنى (خطأ بيانات لا يوقف المحاكاة).
        /// </summary>
        public static float Clamp(float value, float min, float max)
        {
            if (float.IsNaN(value)) return min;
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        /// <summary>يقصّ القيمة إلى [0,1].</summary>
        public static float Clamp01(float value) => Clamp(value, 0f, 1f);

        /// <summary>يزيح من <paramref name="min"/> لا 0 (مهم للـ Random بين حدّين).</summary>
        public static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t);

        /// <summary>
        /// اشتقاق خطي تصاعدي: 0 تحت min، 1 فوق max.
        /// </summary>
        public static float InverseLerp(float a, float b, float value)
        {
            if (Math.Abs(b - a) < 1e-6f) return value >= b ? 1f : 0f;
            return Clamp01((value - a) / (b - a));
        }

        /// <summary>منحنى S للسعة/الكفاءة: عند الحد الأدنى 0، ثم تصاعد ناعم.</summary>
        public static float SmoothStep01(float t)
        {
            t = Clamp01(t);
            return t * t * (3f - 2f * t);
        }
    }
}

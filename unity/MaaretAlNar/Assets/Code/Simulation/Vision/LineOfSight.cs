using System;
using MaN.Simulation.Core;

namespace MaN.Simulation.Vision
{
    /// <summary>
    /// فحص خط البصر (LoS) عبر حقل ارتفاعات — DDA مع اختبار ارتفاع.
    ///
    /// الخوارزمية (Amanatides &amp; Woo للخلايا + انحدار الارتفاع):
    ///   نمشي من المراقب إلى الهدف بخطوات نصف خلية، وفي كل خطوة نتحقق:
    ///   «هل ارتفاع الأرض عند هذه النقطة أعلى من خط الرؤية بين عيني المراقب والهدف؟»
    ///   إن نعم → محجوب (جبل/تل بينهما).
    ///
    /// لماذا نصف خلية وليس كل خلية؟
    ///   لأن تخطي الخلايا (كما في DDA الكلاسيكي) يخترق «حدودًا» رقيقة (تل ضيق) فيفوتها.
    ///   خطوات نصف خلية تضمن ألا نفوّت أي خلية على الخط، والتكلفة لا تزال خطية.
    ///
    /// الأداء: مسار 2 كم على خلايا 15م = ~270 خطوة. هذا **مكلف** لو دُعي 100 ألف مرة/ثانية،
    /// لذا DetectionSystem يستخدم «كشف تقريبي بمسافة أولًا» ثم LoS فقط للمرشحين.
    /// </summary>
    public static class LineOfSight
    {
        /// <summary>عدد محاولات التقليل بالبصيرة (حد أقصى 40% من المدى).</summary>
        private const float MaxStealthRangeFactor = 0.4f;

        /// <summary>
        /// هل يرى المراقب الهدف؟
        /// </summary>
        /// <param name="heightField">حقل الارتفاعات (قد يكون فارغًا = أرض مسطحة).</param>
        /// <param name="observerEast">شرق المراقب (م).</param>
        /// <param name="observerNorth">شمال المراقب (م).</param>
        /// <param name="observerEyeHeight">ارتفاع عين المراقب فوق الأرض (م).</param>
        /// <param name="targetEast">شرق الهدف.</param>
        /// <param name="targetNorth">شمال الهدف.</param>
        /// <param name="targetHeight">ارتفاع جسم الهدف فوق الأرض (م، عادة 1.2 للمشاة).</param>
        public static bool IsVisible(
            TerrainHeightField heightField,
            float observerEast, float observerNorth, float observerEyeHeight,
            float targetEast, float targetNorth, float targetHeight)
        {
            if (heightField == null || heightField.IsEmpty)
                return true; // أرض مسطحة: لا حجب

            float dx = targetEast - observerEast;
            float dz = targetNorth - observerNorth;
            float distance = (float)Math.Sqrt(dx * dx + dz * dz);

            if (distance < 0.5f) return true; // نفس النقطة

            float observerY = heightField.HeightAt(observerEast, observerNorth) + observerEyeHeight;
            float targetY = heightField.HeightAt(targetEast, targetNorth) + targetHeight;

            // خطوة نصف خلية: تضمن ألا نمر فوق تل بين خليتين
            float step = Math.Max(0.5f, heightField.MetersPerCell * 0.5f);
            int steps = (int)Math.Ceiling(distance / step);

            if (steps <= 1) return true;

            float invSteps = 1f / steps;

            for (int i = 1; i < steps; i++)
            {
                float t = i * invSteps;
                float east = observerEast + dx * t;
                float north = observerNorth + dz * t;

                float terrain = heightField.HeightAt(east, north);
                float sightLine = observerY + (targetY - observerY) * t;

                // نستخدم هامشًا موجة صغيرة (0.3م) لتفادي حجب «وهمي» على أرض مستوية
                // (الاستيفاء الثنائي يعطي انحناء طفيفًا، والهامش يمتصه).
                if (terrain > sightLine + 0.3f)
                    return false;
            }

            return true;
        }

        /// <summary>
        /// نسخة بالكائنات: من موضع إلى موضع (شائع في المحاكاة).
        /// </summary>
        public static bool IsVisible(
            TerrainHeightField field,
            in Position3 from, float fromEyeHeight,
            in Position3 to, float toBodyHeight)
            => IsVisible(field, from.East, from.North, fromEyeHeight, to.East, to.North, toBodyHeight);

        /// <summary>
        /// المدى الفعّال بعد احتساب الحجب: يعيد 0 إن كان محجوبًا، وإلا المسافة.
        /// يستخدمه نظام الكشف كـ «بوابة» قبل الكشف الكامل.
        /// </summary>
        public static float VisibleDistanceOrZero(
            TerrainHeightField field,
            float fromEast, float fromNorth, float fromEyeHeight,
            float toEast, float toNorth, float toBodyHeight)
        {
            float dx = toEast - fromEast;
            float dz = toNorth - fromNorth;
            float distance = (float)Math.Sqrt(dx * dx + dz * dz);

            return IsVisible(field, fromEast, fromNorth, fromEyeHeight, toEast, toNorth, toBodyHeight)
                ? distance
                : 0f;
        }

        /// <summary>
        /// معامل التخفّي مقابل الرؤية: 0 = لا رؤية، 1 = رؤية كاملة.
        /// يُستخدم للمؤثرات (ضباب/غبار/ليل) والانقضاض.
        /// </summary>
        public static float VisibilityFactor(
            bool lineOfSight, float distance, float maxViewRange,
            float environmentFactor, float stealthFactor)
        {
            if (!lineOfSight) return 0f;

            float distanceFactor = maxViewRange <= 0f
                ? 1f
                : SimMath.Clamp01(1f - distance / maxViewRange);

            // منحنى ناعم: الرؤية لا تنهار فجأة عند الحد الأقصى
            distanceFactor = SimMath.SmoothStep01(distanceFactor);

            return SimMath.Clamp01(distanceFactor * environmentFactor * stealthFactor);
        }
    }

    /// <summary>
    /// موضع ثلاثي الأبعاد في فضاء الميدان المحلي (متر): East, Up, North.
    /// لماذا struct خاص وليس Vector3؟ ليبقى هذا الملف بلا اعتماد على UnityEngine
    /// (قابل للاختبار والنقل إلى Jobs).
    /// </summary>
    public readonly struct Position3 : IEquatable<Position3>
    {
        /// <summary>الإحداثي الشرقي (م).</summary>
        public readonly float East;

        /// <summary>الارتفاع (م).</summary>
        public readonly float Up;

        /// <summary>الإحداثي الشمالي (م).</summary>
        public readonly float North;

        /// <summary>ينشئ موضعًا ثلاثي الأبعاد.</summary>
        public Position3(float east, float up, float north)
        {
            East = east;
            Up = up;
            North = north;
        }

        /// <summary>النقطة الأصلية (0,0,0) في فضاء الميدان.</summary>
        public static Position3 Zero => new Position3(0f, 0f, 0f);

        /// <summary>المسافة الأفقية (متجاهلة الارتفاع) إلى موضع آخر.</summary>
        public float HorizontalDistanceTo(in Position3 other)
        {
            float dx = other.East - East;
            float dz = other.North - North;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>مقارنة موضعين بتفاوت 1e-4.</summary>
        public bool Equals(Position3 other) =>
            Math.Abs(East - other.East) < 1e-4f &&
            Math.Abs(Up - other.Up) < 1e-4f &&
            Math.Abs(North - other.North) < 1e-4f;

        public override bool Equals(object obj) => obj is Position3 other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(East, Up, North);

        public override string ToString() => $"({East:F0}E, {Up:F0}U, {North:F0}N)";
    }
}

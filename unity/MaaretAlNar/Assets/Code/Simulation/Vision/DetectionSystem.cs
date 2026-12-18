using System;
using MaN.Domain.Definitions;
using MaN.Simulation.Core;

namespace MaN.Simulation.Vision
{
    /// <summary>خلية كشف واحدة: وحدة معادية مجموعة أم لا.</summary>
    public readonly struct DetectionContact
    {
        /// <summary>معرّف الوحدة المكتشفة.</summary>
        public readonly int UnitId;
        public readonly Affiliation Side;
        /// <summary>موقع الكشف شرقًا.</summary>
        public readonly float EastMeters;

        /// <summary>موقع الكشف شمالًا.</summary>
        public readonly float NorthMeters;

        /// <summary>المسافة للمراقب بالمتر.</summary>
        public readonly float DistanceMeters;

        /// <summary>معامل الثقة (0..1): 1 = رؤية بصرية مؤكدة، 0.4 = أثر صوتي.</summary>
        public readonly float Confidence;

        public DetectionContact(int unitId, Affiliation side, float east, float north,
            float distance, float confidence)
        {
            UnitId = unitId;
            Side = side;
            EastMeters = east;
            NorthMeters = north;
            DistanceMeters = distance;
            Confidence = confidence;
        }
    }

    /// <summary>
    /// نظام الكشف: يحدد أي وحدات معادية يراها الجانب في tick.
    ///
    /// شروط الكشف:
    ///   1. المسافة ≤ نطاق الرؤية الفعلي (مع تعديل الطقس/الإضاءة).
    ///   2. خط الرؤية (LoS) غير محجوب بتضاريس.
    ///   3. الكشف **ليس ثنائيًا**: ثقة متدرجة حسب المسافة (عتبة 1.0 عند 60% من النطاق).
    ///   4. الأثر الصوتي يسمح بكشف جزئي (ثقة 0.35) حتى لو LoS محجوب (ضجيج المعركة).
    ///
    /// لماذا الثقة المتدرجة؟ لأن «رأيت 500 رجل» ليست نفسها «سمعت إطلاق نار».
    /// المرحلة 6 (AI) تستخدم الثقة لتقرير حجم التهديد، والمرحلة 8 تعرضها على الـ HUD.
    /// </summary>
    public static class DetectionSystem
    {
        /// <summary>أقصى مسافة أثر صوتي (م) — إطلاق كثيف يُسمع بعيدًا.</summary>
        public const float MaxAudibleRangeMeters = 4000f;

        /// <summary>
        /// نطاق الرؤية الفعلي بعد تعديل الطقس والوقت.
        /// </summary>
        /// <param name="visualRangeMeters">النطاق الأساسي للوحدة.</param>
        /// <param name="visibilityFactor">0..1 من الطقس (1 = صافٍ).</param>
        public static float EffectiveRange(float visualRangeMeters, float visibilityFactor) =>
            Math.Max(50f, visualRangeMeters * SimMath.Clamp(visibilityFactor, 0.1f, 1f));

        /// <summary>
        /// هل يمكن كشف وحدة على هذه المسافة؟ (بالثقة المتدرجة)
        /// </summary>
        /// <param name="distanceMeters">المسافة.</param>
        /// <param name="observerRangeMeters">النطاق الفعلي للمراقب.</param>
        /// <param name="hasLineOfSight">هل LoS سالك؟</param>
        /// <param name="targetIsFiring">هل الهدف يطلق نارًا (أثر صوتي)؟</param>
        /// <param name="targetCamouflaged">هل الهدف مموّه/متخفٍ؟</param>
        /// <returns>الثقة (0 = لا كشف).</returns>
        public static float EvaluateDetection(
            float distanceMeters,
            float observerRangeMeters,
            bool hasLineOfSight,
            bool targetIsFiring,
            bool targetCamouflaged)
        {
            if (distanceMeters < 0f || observerRangeMeters <= 0f) return 0f;

            float confidence = 0f;

            // ── 1. الرؤية البصرية ──
            if (hasLineOfSight && distanceMeters <= observerRangeMeters)
            {
                // كشف مؤكد داخل 60% من النطاق، يتدرج للصفر عند 100%
                float fraction = distanceMeters / observerRangeMeters;

                confidence = fraction <= 0.6f
                    ? 1f
                    : SimMath.Lerp(1f, 0.25f, SimMath.InverseLerp(0.6f, 1f, fraction));

                if (targetCamouflaged)
                    confidence *= 0.45f;
            }

            // ── 2. الأثر الصوتي (حتى مع LoS محجوب) ──
            if (targetIsFiring && confidence < 0.35f && distanceMeters <= MaxAudibleRangeMeters)
            {
                float audible = SimMath.Lerp(0.35f, 0.1f,
                    SimMath.Clamp01(distanceMeters / MaxAudibleRangeMeters));

                confidence = Math.Max(confidence, audible);
            }

            return SimMath.Clamp01(confidence);
        }

        /// <summary>
        /// يستعلم شبكة الضباب ويُحدّث خلايا «مرئية الآن» لنطاق الرؤية.
        /// </summary>
        /// <param name="fog">شبكة الضباب للجانب.</param>
        /// <param name="terrain">حقل الارتفاعات (قد يكون null).</param>
        /// <param name="east">موقع المراقب شرقًا.</param>
        /// <param name="north">موقع المراقب شمالًا.</param>
        /// <param name="eyeHeight">ارتفاع العين.</param>
        /// <param name="rangeMeters">النطاق الفعلي.</param>
        /// <param name="blockers">هل نحتسب LoS لكل خلية؟ (مكلف — يُستخدم كل 1 ثانية لا كل tick)</param>
        public static void SweepFog(
            FogOfWarGrid fog,
            TerrainHeightField terrain,
            float east,
            float north,
            float eyeHeight,
            float rangeMeters,
            bool blockers)
        {
            if (fog == null || rangeMeters <= 0f) return;

            // بلا تضاريس: دائرة كاملة
            if (!blockers || terrain == null || terrain.IsEmpty)
            {
                fog.MarkCircleVisible(east, north, rangeMeters);
                return;
            }

            // مع تضاريس: LoS لكل خلية في المربع المحيط
            int cellsRadius = (int)Math.Ceiling(rangeMeters / fog.CellSizeMeters);
            int centerIndex = fog.IndexOf(east, north);
            int cx = centerIndex % fog.Width;
            int cz = centerIndex / fog.Width;

            for (int dz = -cellsRadius; dz <= cellsRadius; dz++)
            {
                int z = cz + dz;
                if (z < 0 || z >= fog.Depth) continue;

                for (int dx = -cellsRadius; dx <= cellsRadius; dx++)
                {
                    int x = cx + dx;
                    if (x < 0 || x >= fog.Width) continue;

                    fog.CellCenter(z * fog.Width + x, out float cellEast, out float cellNorth);

                    float de = cellEast - east;
                    float dn = cellNorth - north;

                    if (de * de + dn * dn > rangeMeters * rangeMeters) continue;

                    if (LineOfSight.IsVisible(terrain, east, north, eyeHeight,
                            cellEast, cellNorth, 1.5f))
                    {
                        fog.MarkVisible(z * fog.Width + x);
                    }
                }
            }
        }

        /// <summary>وصف عربي لمستوى الثقة (للواجهة).</summary>
        public static string DescribeConfidence(float confidence) => confidence switch
        {
            >= 0.9f => "مؤكد بصريًا",
            >= 0.6f => "مرئي",
            >= 0.35f => "أثر صوتي",
            > 0f => "شائبة",
            _ => "غير مكشوف"
        };
    }
}

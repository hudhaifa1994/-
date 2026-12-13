using System;
using MaN.Simulation.Combat;
using MaN.Simulation.Core;
using MaN.Simulation.Vision;
using NUnit.Framework;

namespace MaN.Tests.EditMode
{
    /// <summary>
    /// اختبارات الرؤية والكشف (P5-AC-2: «LoS يمنع الرؤية عبر الجبال/المباني»).
    ///
    /// المنهج: نصنع تضاريس صناعية بخصائص معلومة (جدار، تل، وادٍ) ونتحقق من
    /// النتيجة العددية المتوقعة. هذا أفضل من اختبار عشوائي لأنه يشرح **لماذا**
    /// تمر الحالة أو تفشل.
    /// </summary>
    public sealed class VisionTests
    {
        /// <summary>حقل مستوٍ مساحته 2000×2000م بخطوة 10م لكل خلية.</summary>
        private static TerrainHeightField Flat(int size = 201, float metersPerCell = 10f)
        {
            float[] heights = new float[size * size];
            return TerrainHeightField.FromArray(heights, size, size,
                (size - 1) * metersPerCell, (size - 1) * metersPerCell);
        }

        /// <summary>حقل فيه جدار ارتفاع <paramref name="height"/> يمتد شرق-غرب بعرض <paramref name="width"/> خلية
        /// عند الشمال <paramref name="atNorth"/>.</summary>
        private static TerrainHeightField WithWall(float height, float atNorth,
            int size = 201, float metersPerCell = 10f, int wallCells = 4)
        {
            float[] heights = new float[size * size];
            float sizeMeters = (size - 1) * metersPerCell;
            float half = sizeMeters * 0.5f;

            for (int z = 0; z < size; z++)
            {
                float north = -half + z * metersPerCell;

                if (Math.Abs(north - atNorth) > wallCells * metersPerCell * 0.5f) continue;

                for (int x = 0; x < size; x++)
                    heights[z * size + x] = height;
            }

            return TerrainHeightField.FromArray(heights, size, size, sizeMeters, sizeMeters);
        }

        // ═══════════════════════ TerrainHeightField ═══════════════════════

        [Test]
        public void TerrainHeightField_InvalidInput_IsEmptyAndDoesNotThrow()
        {
            Assert.DoesNotThrow(() => TerrainHeightField.FromArray(null, 10, 10, 100f, 100f));
            Assert.DoesNotThrow(() => TerrainHeightField.FromArray(new float[0], 0, 0, 10f, 10f));
            // 4 قيم لشبكة 3×3 = عدم تطابق بين الطول والأبعاد
            Assert.DoesNotThrow(() => TerrainHeightField.FromArray(new float[4], 3, 3, 10f, 10f));
            // عرض 1 غير صالح (يلزم 2 على الأقل للاستيفاء)
            Assert.DoesNotThrow(() => TerrainHeightField.FromArray(new float[2], 1, 2, 10f, 10f));

            Assert.IsTrue(TerrainHeightField.FromArray(null, 10, 10, 100f, 100f).IsEmpty,
                "مدخلات فاسدة يجب أن تُنتج حقلًا فارغًا لا استثناءً");
            Assert.IsTrue(TerrainHeightField.FromArray(new float[4], 3, 3, 10f, 10f).IsEmpty);
            Assert.IsTrue(TerrainHeightField.FromArray(new float[2], 1, 2, 10f, 10f).IsEmpty);
        }

        [Test]
        public void TerrainHeightField_Flat_SamplesZeroEverywhere()
        {
            TerrainHeightField field = TerrainHeightField.Flat(1000f);

            Assert.IsFalse(field.IsEmpty);
            Assert.AreEqual(0f, field.HeightAt(0f, 0f), 1e-4f);
            Assert.AreEqual(0f, field.HeightAt(400f, -400f), 1e-4f);
        }

        [Test]
        public void TerrainHeightField_FromArray_HeightAtMatchesInput()
        {
            // حقل 3×3: قيمة = فهرس الخلية × 10
            float[] heights = new float[9];
            for (int i = 0; i < 9; i++) heights[i] = i * 10f;

            TerrainHeightField field = TerrainHeightField.FromArray(heights, 3, 3, 200f, 200f);

            // مركز الخلية (0,0) عند (-100,-100)
            Assert.AreEqual(0f, field.HeightAt(-100f, -100f), 1e-3f);
            // مركز الخلية (2,2) عند (100,100) → الفهرس 2*3+2=8 → 80
            Assert.AreEqual(80f, field.HeightAt(100f, 100f), 1e-3f);
        }

        [Test]
        public void TerrainHeightField_Bilinear_InterpolatesMidpoint()
        {
            // خليتان أفقيتان: 0 و 100، منتصفهما = 50
            float[] heights = { 0f, 100f, 0f, 100f };
            TerrainHeightField field = TerrainHeightField.FromArray(heights, 2, 2, 100f, 100f);

            Assert.AreEqual(50f, field.HeightAt(0f, 0f), 1f, "منتصف الخليتين يجب أن يكون المتوسط");
        }

        [Test]
        public void TerrainHeightField_OutOfBounds_ClampsToEdge()
        {
            float[] heights = { 5f, 5f, 5f, 5f };
            TerrainHeightField field = TerrainHeightField.FromArray(heights, 2, 2, 100f, 100f);

            Assert.AreEqual(5f, field.HeightAt(9999f, 9999f), 1e-3f,
                "الاستيفاء خارج الحدود يجب أن يقصّ إلى الحافة، لا أن يرمي");
        }

        [Test]
        public void TerrainHeightField_TracksMinAndMax()
        {
            float[] heights = { 0f, 12f, -7f, 30f };
            TerrainHeightField field = TerrainHeightField.FromArray(heights, 2, 2, 100f, 100f);

            Assert.AreEqual(-7f, field.MinHeight, 1e-3f);
            Assert.AreEqual(30f, field.MaxHeight, 1e-3f);
        }

        // ═══════════════════════ LineOfSight ═══════════════════════

        [Test]
        public void LineOfSight_EmptyField_IsAlwaysVisible()
        {
            Assert.IsTrue(LineOfSight.IsVisible(null, 0f, 0f, 1.7f, 500f, 500f, 1.2f),
                "بلا تضاريس لا يوجد حجب");
            Assert.IsTrue(LineOfSight.IsVisible(TerrainHeightField.Flat(500f),
                0f, 0f, 1.7f, 400f, 400f, 1.2f));
        }

        [Test]
        public void LineOfSight_FlatTerrain_IsAlwaysVisible()
        {
            TerrainHeightField field = Flat();
            Assert.IsTrue(LineOfSight.IsVisible(field, -500f, 0f, 1.7f, 500f, 0f, 1.2f));
            Assert.IsTrue(LineOfSight.IsVisible(field, 0f, -500f, 1.7f, 0f, 500f, 1.2f));
        }

        [Test]
        public void LineOfSight_TallWall_BlocksVision()
        {
            // جدار 60م عند الشمال 0 يمتد عبر عرض الميدان كاملًا
            TerrainHeightField field = WithWall(60f, 0f);

            bool visible = LineOfSight.IsVisible(field, -500f, 0f, 1.7f, 500f, 0f, 1.2f);

            Assert.IsFalse(visible, "جبل/جدار 60م بين مراقب وهدف يجب أن يحجب الرؤية (P5-AC-2)");
        }

        [Test]
        public void LineOfSight_WallEndsBeforeField_AllowsSidePassage()
        {
            // جدار يمتد فقط شرقًا حتى 300م — من الجنوب الغربي يمكن الرؤية حوله
            int size = 201;
            float metersPerCell = 10f;
            float[] heights = new float[size * size];

            for (int z = 0; z < size; z++)
            {
                float north = -1000f + z * metersPerCell;
                if (Math.Abs(north) > 20f) continue;

                for (int x = 0; x < size; x++)
                {
                    float east = -1000f + x * metersPerCell;
                    if (east > 300f) continue;
                    heights[z * size + x] = 80f;
                }
            }

            TerrainHeightField field = TerrainHeightField.FromArray(heights, size, size, 2000f, 2000f);

            Assert.IsFalse(LineOfSight.IsVisible(field, -500f, 0f, 1.7f, 500f, 0f, 1.2f),
                "الخط المستقيم يتقاطع مع الجدار");
            Assert.IsTrue(LineOfSight.IsVisible(field, -500f, -400f, 1.7f, 500f, -400f, 1.2f),
                "خارج نطاق الجدار يجب أن تكون الرؤية سالكة");
        }

        [Test]
        public void LineOfSight_HighObserver_SeesOverWall()
        {
            TerrainHeightField field = WithWall(60f, 0f);

            // عين على ارتفاع 200م ترى فوق جدار 60م
            bool visible = LineOfSight.IsVisible(field, -500f, 0f, 200f, 500f, 0f, 1.2f);

            Assert.IsTrue(visible, "المراقب المرتفع يجب أن يرى فوق الحاجز — وهو منطق الدفاع الجوي");
        }

        [Test]
        public void LineOfSight_ZeroDistance_IsVisible()
        {
            TerrainHeightField field = WithWall(80f, 0f);
            Assert.IsTrue(LineOfSight.IsVisible(field, 100f, 100f, 1.7f, 100f, 100f, 1.2f),
                "نفس النقطة = مرئي (لا يوجد ما يحجب)");
        }

        [Test]
        public void LineOfSight_VisibleDistanceOrZero_ReturnsZeroWhenBlocked()
        {
            TerrainHeightField field = WithWall(60f, 0f);

            float distance = LineOfSight.VisibleDistanceOrZero(field, -500f, 0f, 1.7f, 500f, 0f, 1.2f);

            Assert.AreEqual(0f, distance, 1e-3f);
        }

        [Test]
        public void LineOfSight_VisibleDistanceOrZero_ReturnsDistanceWhenClear()
        {
            TerrainHeightField field = Flat();

            float distance = LineOfSight.VisibleDistanceOrZero(field, -300f, 0f, 1.7f, 300f, 0f, 1.2f);

            Assert.AreEqual(600f, distance, 1f);
        }

        [Test]
        public void LineOfSight_VisibilityFactor_IsZeroWhenBlocked()
        {
            Assert.AreEqual(0f, LineOfSight.VisibilityFactor(false, 100f, 1000f, 1f, 1f), 1e-6f);
        }

        [Test]
        public void LineOfSight_VisibilityFactor_DecreasesWithDistance()
        {
            float near = LineOfSight.VisibilityFactor(true, 100f, 1000f, 1f, 1f);
            float far = LineOfSight.VisibilityFactor(true, 900f, 1000f, 1f, 1f);

            Assert.Greater(near, far);
            Assert.That(near, Is.InRange(0f, 1f));
        }

        [Test]
        public void LineOfSight_VisibilityFactor_IsMultiplicative()
        {
            float baseValue = LineOfSight.VisibilityFactor(true, 0f, 1000f, 1f, 1f);
            float half = LineOfSight.VisibilityFactor(true, 0f, 1000f, 0.5f, 1f);

            Assert.AreEqual(baseValue * 0.5f, half, 1e-4f, "المعاملات تُضرب لا تُجمع");
        }

        // ═══════════════════════ DetectionSystem ═══════════════════════

        [Test]
        public void Detection_EffectiveRange_ScalesWithVisibility()
        {
            Assert.AreEqual(1000f, DetectionSystem.EffectiveRange(1000f, 1f), 1f);
            Assert.AreEqual(500f, DetectionSystem.EffectiveRange(1000f, 0.5f), 1f);
        }

        [Test]
        public void Detection_EffectiveRange_HasFloor()
        {
            Assert.AreEqual(50f, DetectionSystem.EffectiveRange(1000f, 0f), 1f,
                "حتى في أسوأ طقس يبقى حد أدنى للرؤية القريبة");
        }

        [Test]
        public void Detection_InsideSixtyPercent_IsCertain()
        {
            float confidence = DetectionSystem.EvaluateDetection(
                distanceMeters: 300f, observerRangeMeters: 1000f,
                hasLineOfSight: true, targetIsFiring: false, targetCamouflaged: false);

            Assert.AreEqual(1f, confidence, 1e-3f);
        }

        [Test]
        public void Detection_GradientBeyondSixtyPercent_Decreases()
        {
            float at70 = DetectionSystem.EvaluateDetection(700f, 1000f, true, false, false);
            float at90 = DetectionSystem.EvaluateDetection(900f, 1000f, true, false, false);

            Assert.That(at70, Is.InRange(0.25f, 1f));
            Assert.Less(at90, at70, "الثقة تتراجع مع المسافة بعد 60% من النطاق");
        }

        [Test]
        public void Detection_BeyondRange_IsZeroWhenNotFiring()
        {
            Assert.AreEqual(0f, DetectionSystem.EvaluateDetection(1500f, 1000f, true, false, false), 1e-4f);
        }

        [Test]
        public void Detection_BlockedLineOfSight_IsZeroUnlessFiring()
        {
            Assert.AreEqual(0f, DetectionSystem.EvaluateDetection(200f, 1000f, false, false, false), 1e-4f);
            Assert.Greater(DetectionSystem.EvaluateDetection(200f, 1000f, false, true, false), 0f,
                "إطلاق النار يُسمع حتى مع حجب الرؤية");
        }

        [Test]
        public void Detection_AudibleCue_IsWeakerThanVisual()
        {
            float audible = DetectionSystem.EvaluateDetection(2000f, 1000f, false, true, false);
            float visual = DetectionSystem.EvaluateDetection(200f, 1000f, true, false, false);

            Assert.Less(audible, visual, "الأثر الصوتي ثقة أقل من الرؤية البصرية");
        }

        [Test]
        public void Detection_Camouflage_ReducesConfidence()
        {
            float normal = DetectionSystem.EvaluateDetection(300f, 1000f, true, false, false);
            float camo = DetectionSystem.EvaluateDetection(300f, 1000f, true, false, true);

            Assert.Less(camo, normal);
            Assert.AreEqual(normal * 0.45f, camo, 1e-3f);
        }

        [Test]
        public void Detection_BeyondAudibleRange_FiringDoesNotReveal()
        {
            Assert.AreEqual(0f, DetectionSystem.EvaluateDetection(
                DetectionSystem.MaxAudibleRangeMeters + 500f, 1000f, false, true, false), 1e-4f);
        }

        [Test]
        public void Detection_DescribeConfidence_ProducesArabicLabels()
        {
            Assert.IsNotEmpty(DetectionSystem.DescribeConfidence(1f));
            Assert.AreNotEqual(DetectionSystem.DescribeConfidence(1f),
                DetectionSystem.DescribeConfidence(0.4f));
        }

        // ═══════════════════════ FogOfWarGrid ═══════════════════════

        [Test]
        public void Fog_StartsFullyHidden()
        {
            var fog = new FogOfWarGrid(2000f, 2000f, 50f);

            Assert.AreEqual(0f, fog.SeenRatio, 1e-4f);
            Assert.AreEqual(0f, fog.VisibleRatio, 1e-4f);
            Assert.IsFalse(fog.IsVisibleAt(0f, 0f));
        }

        [Test]
        public void Fog_MarkCircleVisible_RevealsCenterOnly()
        {
            var fog = new FogOfWarGrid(2000f, 2000f, 50f);
            fog.MarkCircleVisible(0f, 0f, 100f);

            Assert.IsTrue(fog.IsVisibleAt(0f, 0f));
            Assert.IsFalse(fog.IsVisibleAt(800f, 800f), "خارج الدائرة لا تكون مرئية");
        }

        [Test]
        public void Fog_SeenPersistsAfterClearVisible()
        {
            var fog = new FogOfWarGrid(2000f, 2000f, 50f);
            fog.MarkCircleVisible(0f, 0f, 200f);

            Assert.Greater(fog.SeenRatio, 0f);

            fog.ClearVisible();

            Assert.AreEqual(0f, fog.VisibleRatio, 1e-4f, "«مرئية الآن» تُمسح كل دورة");
            Assert.Greater(fog.SeenRatio, 0f, "«مُستكشَفة» تبقى للأبد");
            Assert.IsTrue(fog.HasBeenSeenAt(0f, 0f), "التضاريس المعروفة لا تُنسى");
        }

        [Test]
        public void Fog_MarkVisible_IsIdempotent()
        {
            var fog = new FogOfWarGrid(1000f, 1000f, 50f);

            fog.MarkCircleVisible(0f, 0f, 300f);
            float first = fog.SeenRatio;

            fog.MarkCircleVisible(0f, 0f, 300f);

            Assert.AreEqual(first, fog.SeenRatio, 1e-6f, "التعليم المتكرر لا يغيّر النسبة");
        }

        [Test]
        public void Fog_OutOfBounds_DoesNotThrow()
        {
            var fog = new FogOfWarGrid(500f, 500f, 50f);

            Assert.DoesNotThrow(() => fog.IsVisibleAt(99999f, -99999f));
            Assert.DoesNotThrow(() => fog.MarkCircleVisible(99999f, 99999f, 100f));
            Assert.DoesNotThrow(() => fog.MarkVisible(-1));
            Assert.DoesNotThrow(() => fog.MarkVisible(999999));
        }

        [Test]
        public void Fog_Reset_ClearsBothLayers()
        {
            var fog = new FogOfWarGrid(1000f, 1000f, 50f);
            fog.MarkCircleVisible(0f, 0f, 300f);
            fog.Reset();

            Assert.AreEqual(0f, fog.SeenRatio, 1e-6f);
            Assert.AreEqual(0f, fog.VisibleRatio, 1e-6f);
        }

        [Test]
        public void Fog_CellCenter_RoundTripsThroughIndex()
        {
            var fog = new FogOfWarGrid(1000f, 1000f, 50f);
            int index = fog.IndexOf(120f, -80f);

            fog.CellCenter(index, out float east, out float north);

            Assert.AreEqual(index, fog.IndexOf(east, north), "تحويل الفهرس → مركز → فهرس يجب أن يعود لنفس الخلية");
        }

        [Test]
        public void Fog_SweepWithBlockers_RespectsTerrain()
        {
            // جدار 80م يمنع رؤية القسم الشمالي من موقع في الجنوب
            var fog = new FogOfWarGrid(2000f, 2000f, 50f);
            TerrainHeightField wall = WithWall(80f, 0f);

            DetectionSystem.SweepFog(fog, wall, 0f, -600f, 1.7f, 700f, blockers: true);

            Assert.IsTrue(fog.IsVisibleAt(0f, -600f), "الموقع نفسه مرئي");
            Assert.IsFalse(fog.IsVisibleAt(0f, 400f), "الشمال خلف الجدار محجوب");
        }

        [Test]
        public void Fog_SweepWithoutBlockers_RevealsFullCircle()
        {
            var fog = new FogOfWarGrid(2000f, 2000f, 50f);
            TerrainHeightField wall = WithWall(80f, 0f);

            DetectionSystem.SweepFog(fog, wall, 0f, -600f, 1.7f, 700f, blockers: false);

            Assert.IsTrue(fog.IsVisibleAt(0f, 400f),
                "بلا احتساب الحجب تُكشف الدائرة كاملة (المسار السريع)");
        }
    }
}

using MaN.Simulation.Combat;
using MaN.Simulation.Core;
using NUnit.Framework;

namespace MaN.Tests.EditMode
{
    /// <summary>
    /// اختبارات الأدوات الرياضية الأساسية للمحاكاة: التثبيت الحتمي والأدوات العددية.
    ///
    /// هذه الاختبارات تحمي **الأساس** الذي تعتمد عليه كل الاختبارات الأخرى:
    /// لو انكسرت الحتمية هنا، فكل اختبار معركة يصبح غير موثوق (يمر اليوم ويفشل غدًا).
    /// </summary>
    public sealed class SimCoreTests
    {
        // ═══════════════════════ SimMath ═══════════════════════

        [Test]
        public void SimMath_Clamp_KeepsBounds()
        {
            Assert.AreEqual(5f, SimMath.Clamp(5f, 0f, 10f), 1e-6f);
            Assert.AreEqual(0f, SimMath.Clamp(-3f, 0f, 10f), 1e-6f);
            Assert.AreEqual(10f, SimMath.Clamp(42f, 0f, 10f), 1e-6f);
        }

        [Test]
        public void SimMath_Lerp_EndpointsExact()
        {
            Assert.AreEqual(3f, SimMath.Lerp(3f, 9f, 0f), 1e-6f);
            Assert.AreEqual(9f, SimMath.Lerp(3f, 9f, 1f), 1e-6f);
            Assert.AreEqual(6f, SimMath.Lerp(3f, 9f, 0.5f), 1e-6f);
        }

        [Test]
        public void SimMath_Lerp_ClampsOvershoot([Values(-1f, 2f)] float t)
        {
            float result = SimMath.Lerp(0f, 10f, t);
            Assert.That(result, Is.EqualTo(0f).Or.EqualTo(10f), "Lerp يجب أن يقصّ t خارج [0,1]");
        }

        [Test]
        public void SimMath_InverseLerp_RoundTrips()
        {
            for (int i = 0; i <= 10; i++)
            {
                float t = i / 10f;
                float value = SimMath.Lerp(20f, 80f, t);
                Assert.AreEqual(t, SimMath.InverseLerp(20f, 80f, value), 1e-4f);
            }
        }

        [Test]
        public void SimMath_InverseLerp_DegenerateRange_DoesNotDivideByZero()
        {
            float result = SimMath.InverseLerp(5f, 5f, 7f);
            Assert.That(float.IsNaN(result), Is.False, "مدى صفري يجب ألا ينتج NaN");
            Assert.That(float.IsInfinity(result), Is.False);
        }

        [Test]
        public void SimMath_SmoothStep_IsMonotonicAndBounded()
        {
            float previous = -1f;

            for (int i = 0; i <= 100; i++)
            {
                float value = SimMath.SmoothStep01(i / 100f);
                Assert.That(value, Is.InRange(0f, 1f));
                Assert.That(value, Is.GreaterThanOrEqualTo(previous - 1e-6f), "SmoothStep يجب أن يكون رتيبًا");
                previous = value;
            }
        }

        [Test]
        public void SimMath_SmoothStep_IsFlatAtEnds()
        {
            // مشتقة تقريبية صغيرة عند الطرفين: «نعومة» بلا انكسار
            Assert.Less(SimMath.SmoothStep01(0.01f) - SimMath.SmoothStep01(0f), 0.01f);
            Assert.Less(SimMath.SmoothStep01(1f) - SimMath.SmoothStep01(0.99f), 0.01f);
        }

        // ═══════════════════════ DeterministicRandom ═══════════════════════

        [Test]
        public void DeterministicRandom_SameSeed_SameSequence()
        {
            var a = new DeterministicRandom(42);
            var b = new DeterministicRandom(42);

            for (int i = 0; i < 1000; i++)
                Assert.AreEqual(a.NextUInt(), b.NextUInt(), "بذرة متطابقة يجب أن تنتج تسلسلًا متطابقًا");
        }

        [Test]
        public void DeterministicRandom_DifferentSeeds_Diverge()
        {
            var a = new DeterministicRandom(1);
            var b = new DeterministicRandom(2);

            int identical = 0;
            for (int i = 0; i < 100; i++)
                if (a.NextUInt() == b.NextUInt()) identical++;

            Assert.Less(identical, 50, "بذرتان مختلفتان يجب ألا تنتجا نفس التسلسل");
        }

        [Test]
        public void DeterministicRandom_SeedZero_IsNotDegenerate()
        {
            // xorshift ينهار إذا كانت البذرة صفرًا — الحماية في المُنشئ
            var random = new DeterministicRandom(0);
            ulong first = random.NextUInt();
            ulong second = random.NextUInt();

            Assert.AreNotEqual(0UL, first);
            Assert.AreNotEqual(first, second);
        }

        [Test]
        public void DeterministicRandom_NextFloat_InUnitInterval()
        {
            var random = new DeterministicRandom(7);

            for (int i = 0; i < 10000; i++)
            {
                float value = random.NextFloat();
                Assert.That(value, Is.GreaterThanOrEqualTo(0f).And.LessThan(1f));
            }
        }

        [Test]
        public void DeterministicRandom_NextFloat_IsRoughlyUniform()
        {
            var random = new DeterministicRandom(123);
            int[] buckets = new int[10];

            for (int i = 0; i < 100000; i++)
                buckets[(int)(random.NextFloat() * 10f)]++;

            // كل عشر يجب أن يستقبل ~10%؛ نسمح بانحراف 15%
            for (int i = 0; i < 10; i++)
                Assert.That(buckets[i], Is.InRange(8500, 11500), $"دلو {i} خارج النطاق المتوقع");
        }

        [Test]
        public void DeterministicRandom_RangeInt_RespectsBounds()
        {
            var random = new DeterministicRandom(99);

            for (int i = 0; i < 5000; i++)
            {
                int value = random.RangeInt(3, 9);
                Assert.That(value, Is.GreaterThanOrEqualTo(3).And.LessThan(9), "RangeInt [min,max)");
            }
        }

        [Test]
        public void DeterministicRandom_RangeInt_EmptyRange_ReturnsMin()
        {
            var random = new DeterministicRandom(5);
            Assert.AreEqual(4, random.RangeInt(4, 4));
            Assert.AreEqual(4, random.RangeInt(4, 2), "مدى معكوس يجب ألا يرمي — يُرجع min");
        }

        [Test]
        public void DeterministicRandom_State_RestoreReproducesSequence()
        {
            var random = new DeterministicRandom(2024);

            for (int i = 0; i < 50; i++) random.NextUInt();

            ulong saved = random.State;
            ulong[] expected = new ulong[20];

            for (int i = 0; i < expected.Length; i++) expected[i] = random.NextUInt();

            random.Restore(saved, random.Seed);

            for (int i = 0; i < expected.Length; i++)
                Assert.AreEqual(expected[i], random.NextUInt(), "Restore يجب أن يستأنف من نفس النقطة");
        }

        [Test]
        public void DeterministicRandom_NextGaussianApprox_IsBoundedAndCentered()
        {
            var random = new DeterministicRandom(77);

            double sum = 0;
            const int samples = 50000;

            for (int i = 0; i < samples; i++)
            {
                float value = random.NextGaussianApprox();
                Assert.That(value, Is.GreaterThanOrEqualTo(-3f).And.LessThanOrEqualTo(3f),
                    "تقريب التوزيع مقصوص عند ±3 انحرافات");
                sum += value;
            }

            double mean = sum / samples;
            Assert.AreEqual(0.0, mean, 0.02, "المتوسط يجب أن يكون قريبًا من الصفر");
        }

        // ═══════════════════════ CombatState ═══════════════════════

        [Test]
        public void CombatState_New_ComputesDerivedValues()
        {
            CombatState state = CombatState.New(100, 80f, 0.9f);

            Assert.AreEqual(100, state.Strength);
            Assert.AreEqual(100, state.InitialStrength);
            Assert.AreEqual(1f, state.AmmoRatio, 1e-6f);
            Assert.AreEqual(0f, state.CasualtyRatio, 1e-6f);
            Assert.IsTrue(state.IsCombatEffective);
            Assert.IsFalse(state.IsOutOfFight);
        }

        [Test]
        public void CombatState_ApplyCasualties_ClampsAtZero()
        {
            CombatState state = CombatState.New(10, 80f, 0.9f);

            int lost = state.ApplyCasualties(999f);

            Assert.AreEqual(10, lost, "لا يمكن خسارة أكثر من الموجود");
            Assert.AreEqual(0, state.Strength);
            Assert.AreEqual(CombatState.UnitState.Destroyed, state.State);
        }

        [Test]
        public void CombatState_ApplyCasualties_IgnoresNonPositive()
        {
            CombatState state = CombatState.New(10, 80f, 0.9f);
            Assert.AreEqual(0, state.ApplyCasualties(-5f));
            Assert.AreEqual(0, state.ApplyCasualties(0f));
            Assert.AreEqual(10, state.Strength);
        }

        [Test]
        public void CombatState_CasualtyRatio_MatchesLosses()
        {
            CombatState state = CombatState.New(200, 80f, 0.9f);
            state.ApplyCasualties(50f);

            Assert.AreEqual(0.25f, state.CasualtyRatio, 1e-4f);
        }

        [Test]
        public void CombatState_AddSuppression_CapsAtHundred()
        {
            CombatState state = CombatState.New(10, 80f, 0.9f);

            state.AddSuppression(500f);

            Assert.AreEqual(100f, state.Suppression, 1e-4f);
        }

        [Test]
        public void CombatState_Suppression_ReducesAccuracyAndMovement()
        {
            CombatState clean = CombatState.New(10, 80f, 0.9f);
            CombatState pinned = CombatState.New(10, 80f, 0.9f);
            pinned.AddSuppression(100f);

            Assert.AreEqual(1f, clean.SuppressionAccuracyFactor, 1e-4f);
            Assert.Less(pinned.SuppressionAccuracyFactor, 0.5f,
                "وحدة مثبتة تمامًا يجب أن تفقد معظم دقتها");
            Assert.Less(pinned.SuppressionMovementFactor, clean.SuppressionMovementFactor);
        }

        [Test]
        public void CombatState_Decay_ReducesSuppressionOverTime()
        {
            CombatState state = CombatState.New(10, 80f, 0.9f);
            state.AddSuppression(100f);

            for (int i = 0; i < 100; i++)
                state.Decay(0.05f, underFire: false);

            Assert.Less(state.Suppression, 10f, "بعد 5 ثوانٍ بلا نيران يجب أن ينخفض التثبيت بشدة");
        }

        [Test]
        public void CombatState_DecayWhileUnderFire_IsSlowerThanAfterFire()
        {
            CombatState underFire = CombatState.New(10, 80f, 0.9f);
            CombatState free = CombatState.New(10, 80f, 0.9f);
            underFire.AddSuppression(80f);
            free.AddSuppression(80f);

            underFire.Decay(1f, underFire: true);
            free.Decay(1f, underFire: false);

            Assert.Greater(underFire.Suppression, free.Suppression,
                "النيران المستمرة تُبقي الوحدة منبطحة أطول");
        }

        [Test]
        public void CombatState_EvaluateState_BreaksAtFortyPercentCasualties()
        {
            CombatState state = CombatState.New(100, 90f, 0.9f);
            state.ApplyCasualties(39f);
            state.Morale = 90f;

            Assert.AreEqual(CombatState.UnitState.Fighting, state.EvaluateState(),
                "39% خسائر مع معنويات عالية = ما زالت تقاتل");

            state.ApplyCasualties(1f); // 40% بالضبط

            Assert.AreEqual(CombatState.UnitState.Routed, state.EvaluateState(),
                "عند 40% خسائر بالضبط يجب الانسحاب (P5-AC-3)");
        }

        [Test]
        public void CombatState_EvaluateState_BreaksAtLowMorale()
        {
            CombatState state = CombatState.New(100, 10f, 0.9f);

            Assert.AreEqual(CombatState.UnitState.Routed, state.EvaluateState(),
                "معنويات 10 أقل من عتبة 20 → انسحاب");
        }

        [Test]
        public void CombatState_NewWithZeroStrength_IsDestroyed()
        {
            CombatState state = CombatState.New(0, 50f, 0.5f);
            Assert.AreEqual(CombatState.UnitState.Destroyed, state.State);
        }

        [Test]
        public void CombatState_Equals_ComparesAllCombatFields()
        {
            CombatState a = CombatState.New(50, 70f, 0.8f);
            CombatState b = CombatState.New(50, 70f, 0.8f);

            Assert.IsTrue(a.Equals(b));

            b.Morale = 40f;
            Assert.IsFalse(a.Equals(b), "اختلاف المعنويات يجب أن يظهر في المقارنة");
        }

        [Test]
        public void CombatState_ToString_IsArabicAndReadable()
        {
            CombatState state = CombatState.New(64, 55f, 0.7f);
            string text = state.ToString();

            Assert.IsNotEmpty(text);
            Assert.That(text, Does.Contain("64"), "الوصف يجب أن يُظهر القوة");
        }
    }
}

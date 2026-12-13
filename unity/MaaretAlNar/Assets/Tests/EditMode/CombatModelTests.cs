using MaN.Domain.Definitions;
using MaN.Simulation.Combat;
using MaN.Simulation.Command;
using MaN.Simulation.Logistics;
using NUnit.Framework;
using UnityEngine;

namespace MaN.Tests.EditMode
{
    /// <summary>
    /// اختبارات نموذج القتال: البالستيات، الانفجارات، والاشتباك.
    ///
    /// الأرقام هنا **مشتقة من رياضيات معلنة** لا من «سلوك مرصود»، لأننا لا نستطيع
    /// تشغيل المحرك في هذه البيئة. كل تأكيد يشرح القاعدة العددية التي يفحصها.
    /// </summary>
    public sealed class CombatModelTests
    {
        private static WeaponDefinition Rifle(
            float effective = 300f, float max = 800f, float baseHit = 0.78f,
            float damage = 32f, float rpm = 600f, int magazine = 30,
            float suppression = 20f)
        {
            var weapon = ScriptableObject.CreateInstance<WeaponDefinition>();
            weapon.EditorConfigure(
                id: "test-rifle", name: "بندقية اختبار", nameEn: "Test Rifle",
                category: WeaponCategory.SmallArm, ammo: AmmoType.Ball,
                effectiveRange: effective, maxRange: max, muzzleVelocity: 715f,
                damage: damage, hitProb: baseHit, rpm: rpm, magazine: magazine,
                reload: 2.5f, penetration: 0f, weight: 4f, budgetCost: 0,
                isLight: true, serviceYear: 1990, origin: "TEST");

            // SuppressionPower لا تُضبط عبر EditorConfigure → نضبطها بالانعكاس
            var field = typeof(WeaponDefinition).GetField("_suppressionPower",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

            field?.SetValue(weapon, suppression);
            return weapon;
        }

        private static WeaponDefinition Artillery(
            float damage = 800f, float fragmentation = 40f,
            float penetration = 60f, float max = 12000f)
        {
            var weapon = ScriptableObject.CreateInstance<WeaponDefinition>();
            weapon.EditorConfigure(
                id: "test-art", name: "مدفعية اختبار", nameEn: "Test Artillery",
                category: WeaponCategory.Artillery, ammo: AmmoType.HighExplosive,
                effectiveRange: 8000f, maxRange: max, muzzleVelocity: 500f,
                damage: damage, hitProb: 0.6f, rpm: 6f, magazine: 1,
                reload: 10f, penetration: penetration, weight: 2000f, budgetCost: 40,
                isLight: false, serviceYear: 1980, origin: "TEST");

            var frag = typeof(WeaponDefinition).GetField("_fragmentationRadiusMeters",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

            frag?.SetValue(weapon, fragmentation);
            return weapon;
        }

        // ═══════════════════════ Ballistics ═══════════════════════

        [Test]
        public void Ballistics_NullWeapon_ReturnsZero()
        {
            Assert.AreEqual(0f, Ballistics.HitProbability(null, 100f, false), 1e-6f);
            Assert.AreEqual(0f, Ballistics.ExpectedHits(null, 10f, 100f, false), 1e-6f);
        }

        [Test]
        public void Ballistics_BeyondMaximumRange_IsZero()
        {
            WeaponDefinition rifle = Rifle(max: 800f);

            Assert.AreEqual(0f, Ballistics.HitProbability(rifle, 801f, false), 1e-6f,
                "خارج المدى الأقصى لا تُصيب الرصاصة شيئًا");
        }

        [Test]
        public void Ballistics_ProbabilityDecreasesWithDistance()
        {
            WeaponDefinition rifle = Rifle();
            float previous = 1f;

            foreach (float distance in new[] { 100f, 200f, 300f, 500f, 700f })
            {
                float probability = Ballistics.HitProbability(rifle, distance, false);
                Assert.LessOrEqual(probability, previous + 1e-4f,
                    $"الاحتمال يجب ألا يزيد مع المسافة (عند {distance}م)");
                previous = probability;
            }
        }

        [Test]
        public void Ballistics_StaysWithinDocumentedBounds()
        {
            WeaponDefinition rifle = Rifle();

            foreach (float distance in new[] { 1f, 50f, 100f, 400f, 799f })
            {
                float probability = Ballistics.HitProbability(rifle, distance, false);
                Assert.That(probability, Is.InRange(Ballistics.MinHitProbability, Ballistics.MaxHitProbability));
            }
        }

        [Test]
        public void Ballistics_MovingTarget_IsHarderToHit()
        {
            WeaponDefinition rifle = Rifle();

            float still = Ballistics.HitProbability(rifle, 300f, false);
            float moving = Ballistics.HitProbability(rifle, 300f, true);

            Assert.Less(moving, still);
            Assert.AreEqual(still * 0.55f, moving, 1e-4f, "الهدف المتحرك يقلل الإصابة بمعامل 0.55");
        }

        [Test]
        public void Ballistics_LargerTarget_IsEasierToHit()
        {
            WeaponDefinition rifle = Rifle();

            float infantry = Ballistics.HitProbability(rifle, 300f, false, targetSizeFactor: 1f);
            float vehicle = Ballistics.HitProbability(rifle, 300f, false, targetSizeFactor: 3f);

            Assert.Greater(vehicle, infantry);
        }

        [Test]
        public void Ballistics_TrainingImprovesAccuracy()
        {
            WeaponDefinition rifle = Rifle();

            float conscript = Ballistics.HitProbability(rifle, 300f, false,
                trainingFactor: Ballistics.TrainingFactor(TrainingLevel.Conscript));
            float veteran = Ballistics.HitProbability(rifle, 300f, false,
                trainingFactor: Ballistics.TrainingFactor(TrainingLevel.Veteran));

            Assert.Less(conscript, veteran);
        }

        [Test]
        public void Ballistics_TrainingFactor_IsOrdered()
        {
            float conscript = Ballistics.TrainingFactor(TrainingLevel.Conscript);
            float regular = Ballistics.TrainingFactor(TrainingLevel.Regular);
            float veteran = Ballistics.TrainingFactor(TrainingLevel.Veteran);
            float elite = Ballistics.TrainingFactor(TrainingLevel.Elite);

            Assert.Less(conscript, regular);
            Assert.Less(regular, veteran);
            Assert.Less(veteran, elite);
        }

        [Test]
        public void Ballistics_ZeroDistance_IsCappedAtMax()
        {
            WeaponDefinition rifle = Rifle();
            Assert.AreEqual(Ballistics.MaxHitProbability, Ballistics.HitProbability(rifle, 0f, false), 1e-4f);
        }

        [Test]
        public void Ballistics_ExpectedHits_ScalesLinearlyWithRounds()
        {
            WeaponDefinition rifle = Rifle();

            float ten = Ballistics.ExpectedHits(rifle, 10f, 300f, false);
            float twenty = Ballistics.ExpectedHits(rifle, 20f, 300f, false);

            Assert.AreEqual(ten * 2f, twenty, 1e-4f);
        }

        [Test]
        public void Ballistics_ExpectedHits_ZeroRounds_IsZero()
        {
            Assert.AreEqual(0f, Ballistics.ExpectedHits(Rifle(), 0f, 300f, false), 1e-6f);
            Assert.AreEqual(0f, Ballistics.ExpectedHits(Rifle(), -5f, 300f, false), 1e-6f);
        }

        [Test]
        public void Ballistics_Penetration_FullAgainstThinArmor()
        {
            WeaponDefinition rifle = Rifle(); // penetration 0 → لكن الدالة تفحص القيم

            // سلاح مضاد للدروع: اختراق 400مم مقابل درع 20مم
            WeaponDefinition at = Artillery(damage: 500f, penetration: 400f, fragmentation: 0f);
            float ratio = Ballistics.PenetrationRatio(at, 20f);

            Assert.AreEqual(1f, ratio, 1e-3f, "اختراق يفوق الدرع = اختراق كامل");
        }

        [Test]
        public void Ballistics_Penetration_ZeroAgainstOverwhelmingArmor()
        {
            WeaponDefinition at = Artillery(damage: 500f, penetration: 50f, fragmentation: 0f);
            float ratio = Ballistics.PenetrationRatio(at, 500f);

            Assert.AreEqual(0f, ratio, 1e-3f, "درع أسمن من الاختراق بكثير = لا اختراق");
        }

        [Test]
        public void Ballistics_Penetration_IsMonotonicInArmor()
        {
            WeaponDefinition at = Artillery(damage: 500f, penetration: 300f, fragmentation: 0f);
            float previous = 2f;

            foreach (float armor in new[] { 10f, 100f, 200f, 280f, 400f })
            {
                float ratio = Ballistics.PenetrationRatio(at, armor);
                Assert.LessOrEqual(ratio, previous + 1e-4f, $"اختراق أقل مع درع {armor}مم");
                previous = ratio;
            }
        }

        [Test]
        public void Ballistics_Penetration_NoArmor_IsFull()
        {
            Assert.AreEqual(1f, Ballistics.PenetrationRatio(Rifle(), 0f), 1e-4f);
            Assert.AreEqual(1f, Ballistics.PenetrationRatio(Rifle(), -10f), 1e-4f);
        }

        [Test]
        public void Ballistics_Fragmentation_FullAtCenterAndZeroOutside()
        {
            WeaponDefinition art = Artillery(fragmentation: 40f);

            Assert.AreEqual(1f, Ballistics.FragmentationDamageFactor(art, 0f), 1e-3f,
                "مركز الانفجار = شدة كاملة");
            Assert.AreEqual(0f, Ballistics.FragmentationDamageFactor(art, 41f), 1e-3f,
                "خارج نصف القطر = لا شظايا");
        }

        [Test]
        public void Ballistics_Fragmentation_DecreasesWithDistance()
        {
            WeaponDefinition art = Artillery(fragmentation: 40f);
            float previous = 2f;

            foreach (float distance in new[] { 0f, 5f, 15f, 25f, 35f })
            {
                float factor = Ballistics.FragmentationDamageFactor(art, distance);
                Assert.Less(factor, previous + 1e-4f);
                previous = factor;
            }
        }

        [Test]
        public void Ballistics_NonExplosiveWeapon_HasNoFragmentation()
        {
            WeaponDefinition rifle = Rifle();
            Assert.AreEqual(0f, Ballistics.FragmentationDamageFactor(rifle, 0f), 1e-6f);
        }

        [Test]
        public void Ballistics_FlightTime_IncreasesWithDistance()
        {
            WeaponDefinition rifle = Rifle();

            float near = Ballistics.FlightTimeSeconds(rifle, 200f);
            float far = Ballistics.FlightTimeSeconds(rifle, 700f);

            Assert.Greater(far, near);
            Assert.AreEqual(700f / 715f, far, 1e-3f, "زمن الطيران = المسافة ÷ سرعة الفوهة");
        }

        [Test]
        public void Ballistics_FlightTime_ZeroMuzzleVelocity_IsHandled()
        {
            // لا انقسام على صفر: الدالة تحمي نفسها بحد أدنى للسرعة
            WeaponDefinition weird = Rifle();
            var field = typeof(WeaponDefinition).GetField("_muzzleVelocityMps",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            field?.SetValue(weird, 0f);

            float time = Ballistics.FlightTimeSeconds(weird, 500f);

            Assert.That(float.IsInfinity(time), Is.False, "سرعة صفرية يجب ألا تنتج ما لا نهاية");
        }

        // ═══════════════════════ Engagement ═══════════════════════

        [Test]
        public void Engagement_NullWeapon_IsNoOp()
        {
            CombatState a = CombatState.New(100, 80f, 0.9f);
            CombatState d = CombatState.New(100, 80f, 0.9f);

            Engagement.ResolveResult result = Engagement.ResolveTick(
                null, 100, 300f, a, d, TrainingLevel.Regular, 1f, false, 0f, 0.05f);

            Assert.AreEqual(0f, result.ExpectedCasualties, 1e-6f);
            Assert.IsFalse(result.InRange);
        }

        [Test]
        public void Engagement_OutOfRange_IsNoOp()
        {
            WeaponDefinition rifle = Rifle(max: 800f);
            CombatState a = CombatState.New(100, 80f, 0.9f);
            CombatState d = CombatState.New(100, 80f, 0.9f);

            Engagement.ResolveResult result = Engagement.ResolveTick(
                rifle, 100, 900f, a, d, TrainingLevel.Regular, 1f, false, 0f, 0.05f);

            Assert.IsFalse(result.InRange);
            Assert.AreEqual(0f, result.ExpectedCasualties, 1e-6f);
        }

        [Test]
        public void Engagement_NoAmmo_IsNoOp()
        {
            WeaponDefinition rifle = Rifle();
            CombatState a = CombatState.New(100, 80f, 0.9f);
            a.AmmoRatio = 0f;
            CombatState d = CombatState.New(100, 80f, 0.9f);

            Engagement.ResolveResult result = Engagement.ResolveTick(
                rifle, 100, 300f, a, d, TrainingLevel.Regular, 1f, false, 0f, 0.05f);

            Assert.AreEqual(0f, result.ExpectedCasualties, 1e-6f);
            Assert.AreEqual(0f, result.RoundsUsed, 1e-6f);
        }

        [Test]
        public void Engagement_RoutedAttacker_FiresNothing()
        {
            WeaponDefinition rifle = Rifle();
            CombatState a = CombatState.New(100, 5f, 0.2f);
            a.EvaluateState();
            CombatState d = CombatState.New(100, 80f, 0.9f);

            Engagement.ResolveResult result = Engagement.ResolveTick(
                rifle, 100, 300f, a, d, TrainingLevel.Regular, 1f, false, 0f, 0.05f);

            Assert.AreEqual(0f, result.ExpectedCasualties, 1e-6f, "وحدة منسحبة لا تطلق");
        }

        [Test]
        public void Engagement_DeadTarget_TakesNoMoreFire()
        {
            WeaponDefinition rifle = Rifle();
            CombatState a = CombatState.New(100, 80f, 0.9f);
            CombatState d = CombatState.New(0, 80f, 0.9f);

            Engagement.ResolveResult result = Engagement.ResolveTick(
                rifle, 100, 300f, a, d, TrainingLevel.Regular, 1f, false, 0f, 0.05f);

            Assert.AreEqual(0f, result.ExpectedCasualties, 1e-6f);
        }

        [Test]
        public void Engagement_FortyTicksAtThreeHundredMeters_ProducesPlausibleLosses()
        {
            // تقدير تصميمي: فصيل 120 رجل على مسافة 300م يجب أن يُخرج بضع إصابات في ثانيتين،
            // لا مئات (كان هذا خللًا حقيقيًا: نموذج أولي قتل 522 رجلًا في 1.3 ثانية).
            WeaponDefinition rifle = Rifle();
            CombatState attacker = CombatState.New(120, 80f, 0.9f);
            CombatState defender = CombatState.New(120, 80f, 0.9f);

            double total = 0;
            for (int i = 0; i < 40; i++)
            {
                Engagement.ResolveResult result = Engagement.ResolveTick(
                    rifle, 120, 300f, attacker, defender,
                    TrainingLevel.Regular, 1f, false, 0f, 0.05f);

                total += result.ExpectedCasualties;
            }

            Assert.That(total, Is.InRange(0.3, 4.0),
                $"إصابات ثانيتين عند 300م يجب أن تكون كسرية واقعية، لكن كانت {total:F2}");
        }

        [Test]
        public void Engagement_CloserRange_InflictsMoreLosses()
        {
            WeaponDefinition rifle = Rifle();
            CombatState a = CombatState.New(120, 80f, 0.9f);
            CombatState d = CombatState.New(120, 80f, 0.9f);

            float near = Engagement.ResolveTick(rifle, 120, 100f, a, d,
                TrainingLevel.Regular, 1f, false, 0f, 0.05f).ExpectedCasualties;

            float far = Engagement.ResolveTick(rifle, 120, 700f, a, d,
                TrainingLevel.Regular, 1f, false, 0f, 0.05f).ExpectedCasualties;

            Assert.Greater(near, far, "المسافة القريبة أكثر فتكًا");
        }

        [Test]
        public void Engagement_SuppressedAttacker_DealsLessDamage()
        {
            WeaponDefinition rifle = Rifle();
            CombatState calm = CombatState.New(120, 80f, 0.9f);
            CombatState pinned = CombatState.New(120, 80f, 0.9f);
            pinned.AddSuppression(100f);
            CombatState d = CombatState.New(120, 80f, 0.9f);

            float calmCasualties = Engagement.ResolveTick(rifle, 120, 300f, calm, d,
                TrainingLevel.Regular, 1f, false, 0f, 0.05f).ExpectedCasualties;

            float pinnedCasualties = Engagement.ResolveTick(rifle, 120, 300f, pinned, d,
                TrainingLevel.Regular, 1f, false, 0f, 0.05f).ExpectedCasualties;

            Assert.Less(pinnedCasualties, calmCasualties, "وحدة مثبتة تُطلق أقل");
        }

        [Test]
        public void Engagement_AppliesSuppression()
        {
            WeaponDefinition rifle = Rifle(suppression: 20f);
            CombatState a = CombatState.New(120, 80f, 0.9f);
            CombatState d = CombatState.New(120, 80f, 0.9f);

            Engagement.ResolveResult result = Engagement.ResolveTick(
                rifle, 120, 300f, a, d, TrainingLevel.Regular, 1f, false, 0f, 0.05f);

            Assert.Greater(result.SuppressionApplied, 0f, "النيران تُثبّت حتى لو لم تُصب");
        }

        [Test]
        public void Engagement_MoreSuppressionPower_AppliesMoreSuppression()
        {
            CombatState a = CombatState.New(120, 80f, 0.9f);
            CombatState d = CombatState.New(120, 80f, 0.9f);

            float light = Engagement.ResolveTick(Rifle(suppression: 5f), 120, 300f, a, d,
                TrainingLevel.Regular, 1f, false, 0f, 0.05f).SuppressionApplied;

            float heavy = Engagement.ResolveTick(Rifle(suppression: 50f), 120, 300f, a, d,
                TrainingLevel.Regular, 1f, false, 0f, 0.05f).SuppressionApplied;

            Assert.AreEqual(light * 10f, heavy, 0.01f, "التثبيت يتناسب مع SuppressionPower");
        }

        [Test]
        public void Engagement_ArmorReducesInfantryEffectiveness()
        {
            WeaponDefinition rifle = Rifle();
            CombatState a = CombatState.New(120, 80f, 0.9f);
            CombatState soft = CombatState.New(120, 80f, 0.9f);
            CombatState armored = CombatState.New(120, 80f, 0.9f);

            float softCas = Engagement.ResolveTick(rifle, 120, 300f, a, soft,
                TrainingLevel.Regular, 1f, false, 0f, 0.05f).ExpectedCasualties;

            float armoredCas = Engagement.ResolveTick(rifle, 120, 300f, a, armored,
                TrainingLevel.Regular, 1f, false, 200f, 0.05f).ExpectedCasualties;

            Assert.Less(armoredCas, softCas, "بندقية ضد مركبة مصفحة أقل فتكًا");
        }

        [Test]
        public void Engagement_ArtilleryCasualties_PeakAtCenter()
        {
            WeaponDefinition art = Artillery();

            float center = Engagement.ArtilleryCasualties(art, 0f, 0f, 150);
            float edge = Engagement.ArtilleryCasualties(art, 35f, 0f, 150);

            Assert.Greater(center, edge);
            Assert.That(center, Is.LessThanOrEqualTo(150f), "لا يمكن إصابة أكثر من القوة");
        }

        [Test]
        public void Engagement_ArtilleryCasualties_ZeroOutsideRadius()
        {
            WeaponDefinition art = Artillery(fragmentation: 40f);

            Assert.AreEqual(0f, Engagement.ArtilleryCasualties(art, 100f, 0f, 150), 1e-4f);
        }

        [Test]
        public void Engagement_DescribeWeapon_ReturnsArabic()
        {
            string text = Engagement.DescribeWeapon(Rifle());
            Assert.IsNotEmpty(text);
            Assert.AreNotEqual("بلا سلاح", text);
            Assert.AreEqual("بلا سلاح", Engagement.DescribeWeapon(null));
        }
    }
}

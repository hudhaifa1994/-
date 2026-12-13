using System;
using MaN.Domain.Definitions;
using MaN.Simulation.Core;

namespace MaN.Simulation.Combat
{
    /// <summary>
    /// حساب نيران فصيل على هدف خلال tick واحد — **بلا عشوائية داخلية**.
    ///
    /// لماذا بلا عشوائية؟
    ///   المعادلة تُرجع **التوقع الرياضي** (عدد إصابات متوقع)، والقرار العشوائي
    ///   (هل هذه الطلقة تصيب؟) يحدث في طبقة المحاكاة عبر <see cref="DeterministicRandom"/>.
    ///   هذا يفصل «الفيزياء» عن «الرمي»، فيصبح اختبار التوازن ممكنًا في EditMode.
    ///
    /// المدخلات: السلاح، المسافة، الحالة القتالية، الطقس.
    /// المخرجات: إصابات متوقعة + تثبيت + استهلاك ذخيرة.
    /// </summary>
    public static class Engagement
    {
        // ══════════════════════════════════════════════════════════════════
        //  معاملات المعايرة — كل رقم هنا مشتق من هدف عددي معلن
        // ══════════════════════════════════════════════════════════════════

        /// <summary>
        /// نسبة معدل النيران **القتالي** إلى المعدل **الدوري** للسلاح.
        ///
        /// لماذا هذا الثابت ضروري؟ لأن <see cref="WeaponDefinition.RoundsPerMinute"/>
        /// هو معدل الرشقة النظرية (600 طلقة/دقيقة لـ AK). الجندي في المعركة
        /// **لا يطلق 600 طلقة كل دقيقة**: يطلق رشقات متقطعة، يختبئ، يعيد التصويب،
        /// ويمرّر المخازن. معاملات القتال الفعلية تتفاوت بين 2% و6% من المعدل الدوري؛
        /// نأخذ 3% كقيمة وسطية متحفظة.
        ///
        /// بلا هذا المعامل كانت الوحدة تُفرّغ 36 طلقة في الثانية (×120 رجل = 1200 ط/ث)
        /// وتقتل فصيلًا كاملًا في 1.3 ثانية — وهو رقم غير واقعي تمامًا.
        /// </summary>
        public const float FireFraction = 0.03f;

        /// <summary>
        /// نقاط ضرر السلاح اللازمة لإخراج مقاتل واحد من القتال.
        ///
        /// لماذا 400؟ لأن AK-47 ضرره 32 نقطة → 0.08 إصابة/قتيل، أي ~12.5 إصابة
        /// لكل إخراج. في نيران الفصيل الكثيفة عند 300م، هذا يُنتج ~0.5 خسارة/ثانية
        /// لفصيل من 120 رجل، أي 40% خسائر في ~96 ثانية — رقم متسق مع تقارير
        /// الاشتباكات الحضرية المستمرة.
        /// </summary>
        public const float CasualtyDamageScale = 400f;

        /// <summary>
        /// معامل تحويل الطلقات إلى تثبيت: التثبيت = SuppressionPower × طلقات × هذا.
        ///
        /// لماذا 0.01؟ مع SuppressionPower=20 (القيمة الافتراضية) وفصيل يطلق 36 ط/ث،
        /// نصل إلى ~7 تثبيت/ثانية لكل مُطلق. مُطلقان يصلان بالفصيل إلى 60 تثبيت
        /// في ~10 ثوانٍ — وهي «نافذة التثبيت» التي تحتاجها مناورة الإحاطة.
        /// </summary>
        public const float SuppressionPerRound = 0.01f;

        /// <summary>
        /// عدد المخازن الحاملة لكل فرد (على الشخص والمركبة).
        ///
        /// **لماذا 6 وليس 10؟** لأن المخزون يجب أن ينفد خلال المعركة ليكون للإمداد معنى.
        /// الحساب: فصيل 120 رجل × 30 طلقة/مخزن × 6 = 21,600 طلقة. بمعدل قتالي
        /// 36 ط/ث (≈6% من المخزون/دقيقة) ينفد المخزون في **10 دقائق** من الاشتباك
        /// المتواصل — وهي نافذة تُجبر اللاعب على إدارة الخط اللوجستي بدل إهماله.
        /// مع 10 مخازن كان النفاد يستغرق 17 دقيقة، أي أطول من معظم معارك اللعبة،
        /// فكان الإمداد بلا أثر فعلي.
        /// </summary>
        public const int MagazinesCarriedPerRifle = 6;

        /// <summary>نصف قطر الشظايا الاحتياطي للسلاح المتفجر الذي لم يُضبط في المحرر.</summary>
        public const float FallbackFragmentationRadiusMeters = 12f;

        /// <summary>نتيجة اشتباك tick واحد.</summary>
        public readonly struct ResolveResult
        {
            /// <summary>إصابات متوقعة (قد تكون كسرية).</summary>
            public readonly float ExpectedCasualties;

            /// <summary>تثبيت يُضاف للهدف (0..100).</summary>
            public readonly float SuppressionApplied;

            /// <summary>طلقات مُستهلكة.</summary>
            public readonly float RoundsUsed;

            /// <summary>هل كان الهدف في المدى الأقصى؟</summary>
            public readonly bool InRange;

            public ResolveResult(float casualties, float suppression, float rounds, bool inRange)
            {
                ExpectedCasualties = casualties;
                SuppressionApplied = suppression;
                RoundsUsed = rounds;
                InRange = inRange;
            }

            /// <summary>نتيجة صفرية (لا اشتباك).</summary>
            public static ResolveResult None => new ResolveResult(0f, 0f, 0f, false);
        }

        /// <summary>
        /// يُحسب اشتباك واحد: فصيل يطلق على هدف خلال <paramref name="deltaTime"/>.
        /// </summary>
        /// <param name="weapon">السلاح الأساسي للفصيل.</param>
        /// <param name="weaponCount">عدد النسخ الفعّالة (أفراد مسلحون بالسلاح).</param>
        /// <param name="distanceMeters">المسافة للهدف.</param>
        /// <param name="attacker">حالة الفصيل المُطلق.</param>
        /// <param name="defender">حالة الهدف.</param>
        /// <param name="training">تدريب المُطلق.</param>
        /// <param name="accuracyMultiplier">معامل البيئة (رؤية/ضباب).</param>
        /// <param name="targetMoving">هل الهدف متحرك؟</param>
        /// <param name="targetArmorMm">سماكة درع الهدف (0 = لا درع).</param>
        /// <param name="deltaTime">زمن tick.</param>
        public static ResolveResult ResolveTick(
            WeaponDefinition weapon,
            int weaponCount,
            float distanceMeters,
            in CombatState attacker,
            in CombatState defender,
            TrainingLevel training,
            float accuracyMultiplier,
            bool targetMoving,
            float targetArmorMm,
            float deltaTime)
        {
            if (weapon == null || weaponCount <= 0 || deltaTime <= 0f)
                return ResolveResult.None;

            if (!attacker.IsCombatEffective || defender.State == CombatState.UnitState.Destroyed)
                return ResolveResult.None;

            if (distanceMeters > weapon.MaximumRangeMeters)
                return ResolveResult.None;

            // ── 1. الطلقات المتاحة هذا الـ tick ──
            float secondsPerRound = weapon.SecondsPerRound;

            if (float.IsInfinity(secondsPerRound) || secondsPerRound <= 0f)
                return ResolveResult.None;

            // الطلقات النظرية = المعدل الدوري × الزمن × الأفراد × معامل القتال
            float theoreticalRounds = (deltaTime / secondsPerRound) * weaponCount * FireFraction;

            // ── 2. حدود واقعية: الذخيرة، إعادة التلقيم، التثبيت ──
            float ammoRatio = SimMath.Clamp01(attacker.AmmoRatio);

            // الذخيرة المتاحة: المخازن المحمولة لكل نسخة عند امتلاء كامل.
            float roundsAvailable = weapon.MagazineSize * weaponCount * ammoRatio
                                    * MagazinesCarriedPerRifle;

            float rounds = Math.Min(theoreticalRounds, roundsAvailable);

            if (rounds <= 0f)
                return ResolveResult.None;

            // التثبيت يقلل الإطلاق الفعلي (لا الرشقات)
            rounds *= attacker.SuppressionAccuracyFactor;

            // ── 3. احتمال الإصابة المجمّع ──
            float trainingFactor = Ballistics.TrainingFactor(training);
            float moraleAccuracy = MoraleModel.AccuracyFactor(attacker);

            float hitProbability = Ballistics.HitProbability(
                weapon,
                distanceMeters,
                targetMoving,
                targetSizeFactor: 1f,
                accuracyMultiplier: accuracyMultiplier,
                trainingFactor: trainingFactor * moraleAccuracy);

            float expectedHits = rounds * hitProbability;

            // ── 4. تحويل الإصابة إلى خسائر ──
            //    معامل الإخراج = ضرر السلاح ÷ 400 (انظر CasualtyDamageScale).
            float lethalFactor = weapon.BaseDamage / CasualtyDamageScale;

            // الدروع تمتص إذا كان السلاح غير مضاد للدروع
            if (targetArmorMm > 0f)
                lethalFactor *= Ballistics.PenetrationRatio(weapon, targetArmorMm);

            float expectedCasualties = expectedHits * SimMath.Clamp(lethalFactor, 0.01f, 2f);

            // ── 5. التثبيت (نيران مستمرة تُثبّت بلا إصابات) ──
            float suppression = weapon.SuppressionPower * rounds * SuppressionPerRound;

            return new ResolveResult(expectedCasualties, suppression, rounds, true);
        }

        /// <summary>
        /// الأثر المتوقع لضربة مدفعية واحدة على هدف في دائرة الانفجار.
        /// </summary>
        public static float ArtilleryCasualties(
            WeaponDefinition weapon,
            float distanceFromBlastMeters,
            float targetArmorMm,
            int targetStrength)
        {
            if (weapon == null || targetStrength <= 0) return 0f;

            float radius = weapon.FragmentationRadiusMeters > 0f
                ? weapon.FragmentationRadiusMeters
                : FallbackFragmentationRadiusMeters;

            if (distanceFromBlastMeters > radius) return 0f;

            float damageFactor = Ballistics.FragmentationDamageFactor(weapon, distanceFromBlastMeters);

            if (damageFactor <= 0f) return 0f;

            // الشظايا تخترق الدروع جزئيًا
            float armorFactor = targetArmorMm <= 0f
                ? 1f
                : 1f - 0.7f * (1f - Ballistics.PenetrationRatio(weapon, targetArmorMm));

            // سلاح انفجاري بقوة 400 يُخرج ~1 فرد في مركز الانفجار
            float baseCasualties = weapon.BaseDamage / CasualtyDamageScale * damageFactor * armorFactor;

            return Math.Min(targetStrength, baseCasualties);
        }

        /// <summary>
        /// وصف عربي لنوع السلاح (للتقارير والـ AAR).
        /// </summary>
        public static string DescribeWeapon(WeaponDefinition weapon)
        {
            if (weapon == null) return "بلا سلاح";

            string category = weapon.Category switch
            {
                WeaponCategory.SmallArm => "بندقية",
                WeaponCategory.MachineGun => "رشاش",
                WeaponCategory.SniperRifle => "قناصة",
                WeaponCategory.AntiTankRocket => "قاذف مضاد للدروع",
                WeaponCategory.Grenade => "قنبلة يدوية",
                WeaponCategory.Mortar => "هاون",
                WeaponCategory.Artillery => "مدفعية",
                WeaponCategory.TankGun => "مدفع دبابة",
                WeaponCategory.AntiTankMissile => "صاروخ مضاد للدروع",
                WeaponCategory.AirDefense => "دفاع جوي",
                WeaponCategory.VehicleMounted => "سلاح مركبة",
                WeaponCategory.Aircraft => "سلاح جوي",
                _ => weapon.Category.ToString()
            };

            return $"{weapon.DisplayName} ({category})";
        }
    }
}

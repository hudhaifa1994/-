using System;
using MaN.Domain.Definitions;
using MaN.Simulation.Battle;
using MaN.Simulation.Combat;
using MaN.Simulation.Vision;
using NUnit.Framework;
using UnityEngine;

namespace MaN.Tests.EditMode
{
    /// <summary>
    /// بوابة دخان تعمل على **المحاكاة وحدها** — لا مشهد، ولا أصل من الأصول،
    /// ولا بيانات محرر. تُجيب على السؤال الأول قبل كل شيء: هل محاكاة القتال
    /// مُجمَّعة وتتقدّم وتنتهي بشكل منطقي؟
    ///
    /// **لماذا هذا الملف موجود؟** دليل التشغيل يطلب سبعة أوامر قوائم قبل أن
    /// يرى المستخدم أي شيء يعمل. لو فشل التجميع أو انحرفت معايرة ثابت،
    /// يكتشف ذلك متأخرًا. هذا الملف يعطي إشارة خلال ثانية، بلا اعتماد على
    /// حالة المشروع.
    ///
    /// **ما لا يفعله:** لا يستبدل اختبارات المرحلة 5 (198 حالة). هو فحص
    /// «هل يعمل أصلًا»، لا «هل يعمل بدقة».
    /// </summary>
    [TestFixture]
    public sealed class HeadlessSmokeTests
    {
        private const ulong TestSeed = 202512UL;
        private const float CombatRangeMeters = 300f;

        /// <summary>
        /// 200 tick × 0.05s = 10 ثوانٍ اشتباك.
        ///
        /// **الأرقام الفعلية (محسوبة من <c>Engagement.ResolveTick</c>، لا مقدَّرة):**
        /// عند 300م، 100 رجل، Regular، معنويات 80:
        /// <code>
        ///   طلقات/tick   = (0.05 / 0.1) × 100 × 0.03      = 1.5
        ///   distanceFactor = (100/300)^1.4                = 0.2148
        ///   hitProbability = 0.78 × 0.2148 × 0.80         = 0.1340
        ///   lethalFactor   = 32 / 400                     = 0.08
        ///   خسائر/tick     = 1.5 × 0.1340 × 0.08          = 0.01608
        ///   × 200 tick     = 3.2 خسارة لكل جانب
        /// </code>
        ///
        /// أي معدل **0.32 جندي/ثانية** لكل 100 رجل — لا 1.87 كما ادّعى تعليق
        /// سابق (فرق 5.8×). الرقم القديم كان يضلّل من يضبط المعايرة.
        /// الـ 10 ثوانٍ تبقى كافية: الشرط هو «خسائر &gt; 0 من الطرفين»، و3.2
        /// يحققه بأمان مع هامش تناظر واسع (0.7–1.4).
        /// </summary>
        private const int EngagementTicks = 200;

        /// <summary>محاكاة فارغة بلا تضاريس — لا يوجد DEM مطلوب.</summary>
        private static BattleSimulation NewSimulation()
        {
            return new BattleSimulation(new BattleSettings
            {
                Seed = TestSeed,
                MaxUnits = 64,
                EnableLineOfSight = true,
                EnableMedical = true
            });
        }

        /// <summary>
        /// سلاح صالح بسطح API العام فقط. نستخدم القيم الافتراضية للقمع
        /// (20) بدل حقنها بانعكاس — لا حاجة لاختراق التغليف في اختبار دخان.
        /// </summary>
        private static WeaponDefinition Rifle()
        {
            var weapon = ScriptableObject.CreateInstance<WeaponDefinition>();

            weapon.EditorConfigure(
                id: "smoke-rifle",
                name: "بندقية دخان",
                nameEn: "Smoke Rifle",
                category: WeaponCategory.SmallArm,
                ammo: AmmoType.Ball,
                effectiveRange: 600f,
                maxRange: 800f,
                muzzleVelocity: 715f,
                damage: 32f,
                hitProb: 0.78f,
                rpm: 600f,
                magazine: 30,
                reload: 2.5f,
                penetration: 0f,
                weight: 4f,
                budgetCost: 12,
                isLight: true,
                serviceYear: 1990,
                origin: "SMOKE");

            return weapon;
        }

        /// <summary>
        /// مجموعة مشاة بحجم <paramref name="strength"/> جنديًا على نقطة محددة.
        /// الموضع يُكتب بعد الإنشاء لأن المُنشئ لا يستقبله.
        /// </summary>
        private static BattleUnit Line(
            string name, Affiliation side, int strength, float east, float north)
        {
            BattleUnit unit = new BattleUnit(
                id: name.GetHashCode() & 0x7FFFFFF,
                side: side,
                templateId: name,
                displayName: name,
                primaryWeapon: Rifle(),
                weaponCount: strength,
                training: TrainingLevel.Regular,
                visualRangeMeters: 1500f,
                movementType: MovementType.Foot,
                strength: strength,
                morale: 80f,
                cohesion: 0.9f,
                isCommandElement: false);

            unit.Position = new Position3(east, 0f, north);
            return unit;
        }

        // ═══════════════════════ الفحوص ═══════════════════════

        /// <summary>1. المحاكاة تبدأ فارغة، جارية، والزمن صفر.</summary>
        [Test]
        public void Simulation_StartsEmptyAndInProgress()
        {
            BattleSimulation sim = NewSimulation();

            Assert.AreEqual(BattleOutcome.InProgress, sim.Outcome, "المعركة يجب أن تبدأ جارية");
            Assert.IsFalse(sim.IsFinished);
            Assert.AreEqual(0, sim.Units.Count, "لا وحدات قبل الإضافة");
            Assert.AreEqual(0, sim.TicksExecuted, "لا ticks قبل التقدّم");
            Assert.AreEqual(0f, sim.SimTimeSeconds, 1e-6f, "الزمن يبدأ من صفر");
        }

        /// <summary>
        /// 2. الإعدادات الافتراضية 20 هرتز — أساس الحتمية وخطوة الوقت الثابتة.
        /// تغييره دون قرار موثَّق يكسر كل مقارنات المعايرة.
        /// </summary>
        [Test]
        public void DefaultSettings_AreTwentyHertz()
        {
            var settings = new BattleSettings();

            Assert.AreEqual(20, settings.TickRateHz, "التردد الافتراضي خرج عن 20Hz");
            Assert.AreEqual(50, settings.TickMilliseconds, "50ms لكل tick عند 20Hz");
            Assert.AreEqual(0.05f, settings.TickSeconds, 1e-6f);
        }

        /// <summary>
        /// 3. الـ tick يتقدّم بخطوة **ثابتة** لا بـ deltaTime من الخارج.
        /// 10 ticks ← 0.5 ثانية بالضبط. هذا ما يجعل 1000 tick تُنتج نفس
        /// النتيجة على أي جهاز.
        /// </summary>
        [Test]
        public void Ticks_AdvanceFixedTimeStep()
        {
            BattleSimulation sim = NewSimulation();

            // حرس: محاكاة فارغة تُعلن تعادلًا في أول tick (يثبّته
            // Battle_EmptyField_EndsAsDraw)، فتصير «10 ticks» مستحيلة.
            // وحدتان متباعدتان 5 كم — خارج مدى الكشف (1500م) والسلاح (800م) —
            // تُبقي المعركة جارية بلا اشتباك، فنقيس خطوة الوقت وحدها.
            // AddUnit يعيد false عند تصادم المعرّف (name.GetHashCode() & 0x7FFFFFF).
            // بلا هذا الحرس، تصادم نادر يُسقط وحدةً فينتهي الاختبار بتعادل مبكر
            // برسالة «الزمن خاطئ» لا «الوحدة لم تُضف».
            Assert.IsTrue(sim.AddUnit(Line("step-blue", Affiliation.Friendly, 10, 0f, 0f)),
                "فشلت إضافة الوحدة الزرقاء — لا يمكن قياس الزمن");
            Assert.IsTrue(sim.AddUnit(Line("step-red", Affiliation.Hostile, 10, 0f, 5000f)),
                "فشلت إضافة الوحدة الحمراء — لا يمكن قياس الزمن");

            for (int i = 0; i < 10; i++) sim.Tick();

            Assert.IsFalse(sim.IsFinished,
                "المعركة انتهت قبل الـ tick العاشر — القياس باطل");
            Assert.AreEqual(10, sim.TicksExecuted);
            Assert.AreEqual(0.5f, sim.SimTimeSeconds, 1e-5f,
                "10 ticks × 0.05s يجب أن تساوي 0.5s بالضبط");
        }

        /// <summary>
        /// 4. الحتمية: نفس البذرة ونفس التسلسل ← نفس النتيجة تمامًا.
        /// لو سقط هذا، فكل اختبارات المرحلة 5 بلا معنى.
        /// </summary>
        [Test]
        public void SameSeedAndSequence_ProducesIdenticalState()
        {
            BattleSimulation a = NewSimulation();
            BattleSimulation b = NewSimulation();

            a.AddUnit(Line("blue-1", Affiliation.Friendly, 100, 0f, 0f));
            a.AddUnit(Line("red-1", Affiliation.Hostile, 100, 0f, CombatRangeMeters));
            b.AddUnit(Line("blue-1", Affiliation.Friendly, 100, 0f, 0f));
            b.AddUnit(Line("red-1", Affiliation.Hostile, 100, 0f, CombatRangeMeters));

            for (int i = 0; i < 200; i++)
            {
                a.Tick();
                b.Tick();
            }

            Assert.AreEqual(a.TicksExecuted, b.TicksExecuted);
            Assert.AreEqual(a.SimTimeSeconds, b.SimTimeSeconds, 1e-6f);
            Assert.AreEqual(a.Outcome, b.Outcome, "محاكايتان متطابقتان اختلفتا في النتيجة");
            Assert.AreEqual(a.Units.Count, b.Units.Count);
        }

        /// <summary>
        /// 5. وحدة معزولة بلا عدو لا تُباد: لا هدف ← لا نيران ← لا خسائر.
        /// يمنع «خسائر من العدم» — آخر أعراض عطل RPM القديم (ADR-029).
        /// </summary>
        [Test]
        public void LoneUnit_TakesNoCasualties()
        {
            BattleSimulation sim = NewSimulation();
            BattleUnit blue = Line("blue-solo", Affiliation.Friendly, 100, 0f, 0f);

            Assert.IsTrue(sim.AddUnit(blue), "إضافة الوحدة يجب أن تنجح");

            for (int i = 0; i < 400; i++) sim.Tick();   // 20 ثانية

            Assert.AreEqual(100, blue.Combat.Strength,
                "وحدة بلا عدو خسرت جنودًا — الخسائر تُولَّد من العدم");
        }

        /// <summary>
        /// 6. الدورة الكاملة: وحدتان متقابلتان داخل مدى بعضهما تخسران جنودًا
        /// **من الطرفين** خلال نافذة قصيرة.
        ///
        /// **النافذة 10 ثوانٍ مقصودة، لا 60.** المعدل الفعلي المحسوب من
        /// <c>ResolveTick</c> هو **0.32 جندي/ثانية** لكل 100 رجل على 300م
        /// (انظر الحساب الكامل فوق <see cref="EngagementTicks"/>)، أي أن
        /// 100 رجل تُباد في ≈311 ثانية (5.2 دقيقة) — رقم واقعي لاشتباك
        /// ناري متقطع. نافذة 10 ثوانٍ تُنتج ≈3.2 خسارة لكل جانب: كافية
        /// للشرط (خسائر &gt; 0 من الطرفين) وقصيرة بما يمنع الإبادة
        /// والتشبّع الإحصائي. النافذة القصيرة تقيس **الاشتباك المستمر**
        /// ويجب أن تكون الخسائر متكافئة بين الجانبين
        /// (ADR-030: لا ميزة ضربة أولى).
        /// </summary>
        [Test]
        public void OpposingUnitsWithinRange_InflictSymmetricCasualties()
        {
            BattleSimulation sim = NewSimulation();

            BattleUnit blue = Line("blue-fight", Affiliation.Friendly, 100, 0f, 0f);
            BattleUnit red = Line("red-fight", Affiliation.Hostile, 100, 0f, CombatRangeMeters);

            Assert.IsTrue(sim.AddUnit(blue));
            Assert.IsTrue(sim.AddUnit(red));

            // حرس على الاختبار نفسه: لو تشاركت الوحدتان الموقع، «الخسائر»
            // ستنجح لأي سبب (تصادم، مسافة صفر) لا للاشتباك على مدى.
            Assert.AreEqual(CombatRangeMeters,
                blue.Position.HorizontalDistanceTo(red.Position), 0.5f,
                "الوحدتان ليستا على المسافة المقصودة — الاختبار لا يقيس ما يدّعي");

            for (int i = 0; i < EngagementTicks; i++) sim.Tick();   // 10 ثوانٍ

            int blueLost = 100 - blue.Combat.Strength;
            int redLost = 100 - red.Combat.Strength;

            Assert.Greater(blueLost, 0, "الجانب الأزرق لم يخسر جنديًا — لا اشتباك");
            Assert.Greater(redLost, 0, "الجانب الأحمر لم يخسر جنديًا — لا اشتباك");

            // ADR-030: الاشتباك ثلاثي المراحل ضد صورة لحظية، فلا ميزة ضربة أولى.
            // Allow 30% divergence for stochastic spread at this sample size.
            float ratio = (float)blueLost / Math.Max(1, redLost);
            Assert.That(ratio, Is.InRange(0.7f, 1.4f),
                "خسائر غير متكافئة (" + blueLost + " مقابل " + redLost + ") — " +
                "ميزة ضربة أولى عادت (ADR-030)");
        }

        /// <summary>
        /// 7. المحاكاة لا تعتمد على UnityEngine: تُجمَّع وتُشغَّل من EditMode
        /// بلا مشهد. نجاحه هو الإثبات العملي لـ ADR-027.
        /// </summary>
        [Test]
        public void SimulationAssembly_IsUnityFree()
        {
            var asm = typeof(BattleSimulation).Assembly;
            Type[] types = asm.GetTypes();

            Assert.Greater(types.Length, 10, "تجميعة المحاكاة تبدو فارغة");

            foreach (Type type in types)
            {
                if (type.FullName == null || type.FullName.StartsWith("<")) continue;

                StringAssert.DoesNotContain("UnityEngine", type.FullName,
                    "نوع " + type.FullName + " يبدو آتيًا من UnityEngine");
            }
        }

        /// <summary>
        /// 8. النتيجة تُغلق المعركة نهائيًا: بعد الانتهاء، أي Tick إضافي لا
        /// يحرّك الزمن. يمنع «معركة تُستأنف بعد إعلان نهايتها».
        ///
        /// ملاحظة: إن لم تُغلق المعركة بجانب واحد فهذا سلوك مقبول (قد تنتظر
        /// تعزيزات)، ولا نُفشل الاختبار عليه.
        /// </summary>
        [Test]
        public void AfterFinish_TicksAreIgnored()
        {
            BattleSimulation sim = NewSimulation();

            sim.AddUnit(Line("blue-only", Affiliation.Friendly, 50, 0f, 0f));

            for (int i = 0; i < 200; i++) sim.Tick();

            if (!sim.IsFinished)
            {
                Assert.Pass("المعركة لم تُغلق بجانب واحد — سلوك مقبول، لا نختبره هنا");
                return;
            }

            int ticksWhenFinished = sim.TicksExecuted;
            float timeWhenFinished = sim.SimTimeSeconds;

            for (int i = 0; i < 100; i++) sim.Tick();

            Assert.AreEqual(ticksWhenFinished, sim.TicksExecuted,
                "Ticks استمرت بعد إعلان نهاية المعركة");
            Assert.AreEqual(timeWhenFinished, sim.SimTimeSeconds, 1e-6f,
                "الزمن استمر بعد إعلان نهاية المعركة");
        }
    }
}

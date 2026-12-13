using MaN.Domain.Definitions;
using MaN.Simulation.Battle;
using MaN.Simulation.Combat;
using MaN.Simulation.Command;
using MaN.Simulation.Core;
using MaN.Simulation.Vision;
using NUnit.Framework;

namespace MaN.Tests.EditMode
{
    /// <summary>
    /// اختبارات الأنظمة التي كانت **مكتوبة وغير موصولة**:
    ///   1. ضباب الحرب (<see cref="FogOfWarGrid"/>) — كان 200 سطرًا بلا مُستدعٍ.
    ///   2. الدعم الناري (<see cref="SupportSystem"/>) — كان <c>CallSupport</c>
    ///      يُسجَّل ولا يُنفَّذ، و<see cref="ExplosionSystem"/> بلا مستخدم.
    ///   3. الطقس في المحاكاة — كانت 5 معاملات تُحسب ولا تُقرأ.
    ///
    /// **المنهج:** كل اختبار يتحقق أن السلوك **يتغيّر** عند تفعيل الميزة
    /// وعند تعطيلها — لا مجرد أن الكود يعمل. هذا ما يمنع «ربطًا شكليًا»
    /// يمرّ بلا أثر.
    /// </summary>
    public sealed class WiredSystemsTests
    {
        private const ulong Seed = 202512UL;

        // ═══════════════════ أدوات ═══════════════════

        private static WeaponDefinition Rifle()
        {
            var w = UnityEngine.ScriptableObject.CreateInstance<WeaponDefinition>();
            w.EditorConfigure(
                id: "wtest-rifle", name: "بندقية", nameEn: "Rifle",
                category: WeaponCategory.SmallArm, ammo: AmmoType.Ball,
                effectiveRange: 600f, maxRange: 800f, muzzleVelocity: 715f,
                damage: 32f, hitProb: 0.78f, rpm: 600f, magazine: 30,
                reload: 2.5f, penetration: 0f, weight: 4f, budgetCost: 12,
                isLight: true, serviceYear: 1990, origin: "TEST");
            return w;
        }

        private static WeaponDefinition Artillery(float fragmentationRadius = 100f)
        {
            var w = UnityEngine.ScriptableObject.CreateInstance<WeaponDefinition>();
            w.EditorConfigure(
                id: "wtest-arty", name: "مدفع", nameEn: "Howitzer",
                category: WeaponCategory.Artillery, ammo: AmmoType.HighExplosive,
                effectiveRange: 8000f, maxRange: 12000f, muzzleVelocity: 500f,
                damage: 400f, hitProb: 0.5f, rpm: 6f, magazine: 1,
                reload: 8f, penetration: 30f, weight: 2500f, budgetCost: 400,
                isLight: false, serviceYear: 1980, origin: "TEST",
                fragmentationRadiusMeters: fragmentationRadius);
            return w;
        }

        private static BattleUnit Unit(string name, Affiliation side, int strength,
            float east, float north, WeaponDefinition weapon = null)
        {
            var u = new BattleUnit(
                id: name.GetHashCode() & 0x7FFFFFF,
                side: side, templateId: name, displayName: name,
                primaryWeapon: weapon ?? Rifle(),
                weaponCount: strength,
                training: TrainingLevel.Regular,
                visualRangeMeters: 1500f,
                movementType: MovementType.Foot,
                strength: strength, morale: 80f, cohesion: 0.9f,
                isCommandElement: false);

            u.Position = new Position3(east, 0f, north);
            return u;
        }


        /// <summary>وحدة قيادة (isCommandElement = true) بموقع محدد.</summary>
        private static BattleUnit Commander(string name, Affiliation side,
            float east, float north)
        {
            var u = new BattleUnit(
                id: name.GetHashCode() & 0x7FFFFFF,
                side: side, templateId: name, displayName: name,
                primaryWeapon: Rifle(),
                weaponCount: 20,
                training: TrainingLevel.Regular,
                visualRangeMeters: 1500f,
                movementType: MovementType.Foot,
                strength: 20, morale: 80f, cohesion: 0.9f,
                isCommandElement: true);

            u.Position = new Position3(east, 0f, north);
            return u;
        }

        private static BattleSimulation Sim(bool fog, bool support = false)
        {
            var sim = new BattleSimulation(new BattleSettings
            {
                Seed = Seed,
                MaxUnits = 64,
                EnableLineOfSight = true,
                FieldWidthMeters = fog ? 6000f : 0f,
                FieldDepthMeters = fog ? 6000f : 0f,
                FogCellSizeMeters = 50f
            });

            if (support) sim.RegisterSupport(Artillery(), responseDelaySeconds: 0f);
            return sim;
        }

        // ═══════════════════ 1. ضباب الحرب ═══════════════════

        [Test]
        public void Fog_IsDisabledByDefault()
        {
            var sim = new BattleSimulation(new BattleSettings { Seed = Seed });

            Assert.IsNull(sim.FogFor(Affiliation.Friendly),
                "الضباب مُفعَّل افتراضيًا — هذا يكسر كل اختبار قائم");
            Assert.IsTrue(sim.IsVisibleTo(Affiliation.Friendly, 0f, 0f),
                "مع ضباب معطّل يجب أن يرى كل شيء");
        }

        [Test]
        public void Fog_IsCreatedWhenFieldDimensionsProvided()
        {
            BattleSimulation sim = Sim(fog: true);

            Assert.IsNotNull(sim.FogFor(Affiliation.Friendly));
            Assert.IsNotNull(sim.FogFor(Affiliation.Hostile));

            // 6000م / 50م = 120 خلية لكل بُعد
            Assert.AreEqual(120, sim.FogFor(Affiliation.Friendly).Width);
            Assert.AreEqual(120, sim.FogFor(Affiliation.Friendly).Depth);
        }

        [Test]
        public void Fog_SeparateGridsPerSide_DoNotShareKnowledge()
        {
            BattleSimulation sim = Sim(fog: true);

            // وحدة صديقة عند الأصل ترى محيطها
            sim.AddUnit(Unit("blue", Affiliation.Friendly, 10, 0f, 0f));

            for (int i = 0; i < 20; i++) sim.Tick();   // 1 ثانية — دورتان كشف

            const float farEast = 2500f;   // خارج نطاق 1500م
            const float farNorth = 2500f;

            Assert.IsTrue(sim.IsVisibleTo(Affiliation.Friendly, 0f, 0f),
                "الصديق لا يرى موقعه — المسح لا يعمل");

            Assert.IsFalse(sim.IsVisibleTo(Affiliation.Friendly, farEast, farNorth),
                "الصديق يرى ما هو خارج نطاقه — الضباب لا يعمل");

            Assert.IsFalse(sim.IsVisibleTo(Affiliation.Hostile, 0f, 0f),
                "العدو يرى موقع الصديق بلا وحدة له — الشبكتان مشتركتان!");
        }

        [Test]
        public void Fog_EnemyUnitRevealsOnlyItsOwnArea()
        {
            BattleSimulation sim = Sim(fog: true);

            sim.AddUnit(Unit("blue", Affiliation.Friendly, 10, 0f, 0f));
            sim.AddUnit(Unit("red", Affiliation.Hostile, 10, 3000f, 3000f));

            for (int i = 0; i < 20; i++) sim.Tick();

            Assert.IsTrue(sim.IsVisibleTo(Affiliation.Hostile, 3000f, 3000f),
                "العدو لا يرى موقعه — مسحه لا يعمل");
            Assert.IsFalse(sim.IsVisibleTo(Affiliation.Friendly, 3000f, 3000f),
                "الصديق يرى موقع العدو البعيد — الضباب مثقوب");
        }

        [Test]
        public void Fog_SeenAreaPersistsAfterUnitLeaves()
        {
            BattleSimulation sim = Sim(fog: true);

            BattleUnit scout = Unit("scout", Affiliation.Friendly, 10, 0f, 0f);
            sim.AddUnit(scout);

            for (int i = 0; i < 20; i++) sim.Tick();

            const float probeEast = 500f;
            Assert.IsTrue(sim.IsVisibleTo(Affiliation.Friendly, probeEast, 0f));

            // نُزيح الكاشف إلى **زاوية الميدان المقابلة** (2900م، 2900م).
            // ⚠️ لا نستخدم 9000م: FogOfWarGrid.IndexOf يُقصّ الإحداثيات
            //    الخارجة إلى الحافة (ClampIndex)، فوحدة «خارج الميدان» تقع
            //    عمليًا على الحافة وتمسح 1500م حولها — بما يشمل نقطة القياس.
            //    داخل الميدان على بُعد > 1500م من النقطة هو الفحص الصحيح.
            scout.Position = new Position3(2900f, 0f, 2900f);
            for (int i = 0; i < 20; i++) sim.Tick();

            Assert.IsFalse(sim.IsVisibleTo(Affiliation.Friendly, probeEast, 0f),
                "خلايا بقيت «مرئية الآن» بعد مغادرة الوحدة — ClearVisible لا يعمل");

            Assert.IsTrue(sim.HasBeenSeenBy(Affiliation.Friendly, probeEast, 0f),
                "المكان الذي استُكشف سابقًا يجب أن يبقى «مُستكشَفًا» (طبقة Seen)");
        }

        [Test]
        public void Fog_DoesNotChangeCombatOutcome()
        {
            // الضباب عرض فقط — لا يغيّر الاشتباك (الذكاء يستخدم DetectionSystem
            // مباشرة، لا الشبكة). هذا يضمن أن الربط لا كسر التوازن.
            BattleSimulation a = Sim(fog: false);
            BattleSimulation b = Sim(fog: true);

            foreach (BattleSimulation sim in new[] { a, b })
            {
                sim.AddUnit(Unit("blue", Affiliation.Friendly, 100, 0f, 0f));
                sim.AddUnit(Unit("red", Affiliation.Hostile, 100, 0f, 300f));

                for (int i = 0; i < 200; i++) sim.Tick();
            }

            Assert.AreEqual(a.TotalFriendlyCasualties, b.TotalFriendlyCasualties,
                "الضباب غيّر خسائر الصديق — يجب أن يكون عرضًا لا منطقًا");
            Assert.AreEqual(a.TotalHostileCasualties, b.TotalHostileCasualties,
                "الضباب غيّر خسائر العدو");
        }

        // ═══════════════════ 2. الدعم الناري ═══════════════════

        [Test]
        public void Support_UnavailableWithoutWeapon()
        {
            BattleSimulation sim = Sim(fog: false);

            Assert.IsFalse(sim.HasSupport);
            Assert.IsFalse(sim.RequestSupport(-1, Affiliation.Friendly, 0f, 0f),
                "قُبل طلب دعم بلا سلاح مدفعية");
        }

        [Test]
        public void Support_RequestAcceptedWhenRegistered()
        {
            BattleSimulation sim = Sim(fog: false, support: true);

            Assert.IsTrue(sim.HasSupport);
            Assert.IsTrue(sim.RequestSupport(-1, Affiliation.Friendly, 0f, 0f));
            Assert.AreEqual(1, sim.Support.PendingCount);
        }

        [Test]
        public void Support_StrikeAppliesCasualtiesAfterDelay()
        {
            // تأخير 0 = فوري (لاختبار المنطق لا الواقعية)
            BattleSimulation sim = Sim(fog: false, support: true);

            sim.AddUnit(Unit("red", Affiliation.Hostile, 200, 0f, 0f));
            sim.AddUnit(Unit("blue", Affiliation.Friendly, 200, 0f, 3000f));

            int before = sim.Units[0].Combat.Strength;

            Assert.IsTrue(sim.RequestSupport(-1, Affiliation.Friendly, 0f, 0f));
            sim.Tick();   // الضربة تستحق فورًا (تأخير 0)

            int after = sim.Units[0].Combat.Strength;

            Assert.Less(after, before,
                "الضربة لم تُصب أحدًا — نظام الدعم لا يطبّق إصابات");
            Assert.AreEqual(0, sim.Support.PendingCount, "الطلب لم يُستهلك");
            Assert.AreEqual(1, sim.Support.RecentStrikes.Count);
        }

        [Test]
        public void Support_LongDelayDoesNotStrikeImmediately()
        {
            var sim = new BattleSimulation(new BattleSettings { Seed = Seed });
            sim.RegisterSupport(Artillery(), responseDelaySeconds: 45f);

            sim.AddUnit(Unit("red", Affiliation.Hostile, 200, 0f, 0f));
            sim.RequestSupport(-1, Affiliation.Friendly, 0f, 0f);

            for (int i = 0; i < 200; i++) sim.Tick();   // 10 ثوانٍ فقط

            Assert.AreEqual(200, sim.Units[0].Combat.Strength,
                "ضربة وقعت قبل انقضاء تأخير الرد (45 ث) — التأخير لا يعمل");
            Assert.AreEqual(1, sim.Support.PendingCount);
        }

        [Test]
        public void Support_StrikeRespectsFragmentationRadius()
        {
            // نصف قطر 100م، تشتت 40م ← أسوأ حالة مسافة 40م تُعطي 1.37 إصابة
            // (تقريب → 1). تحققتُ عدديًا: 0 بذرة من 49 تفشل في إصابة الهدف
            // القريب. بنصف قطر 50م كانت 5 من 49 تفشل (الضرر عند الحافة 0.2
            // يُقرَّب إلى صفر) — لذا الرقم 100 مقصود.
            BattleSimulation sim = Sim(fog: false, support: true);

            // الهدفان بعيدان جدًا عن مركز الضربة (الانحراف 40م فقط)
            sim.AddUnit(Unit("near", Affiliation.Hostile, 200, 0f, 0f));
            sim.AddUnit(Unit("far", Affiliation.Hostile, 200, 4000f, 4000f));

            sim.RequestSupport(-1, Affiliation.Friendly, 0f, 0f);
            sim.Tick();

            Assert.Less(sim.Units[0].Combat.Strength, 200,
                "الهدف القريب لم يُصب");
            Assert.AreEqual(200, sim.Units[1].Combat.Strength,
                "الهدف البعيد (5.6 كم) أُصيب — نصف قطر الشظايا لا يعمل");
        }

        [Test]
        public void Support_IsDeterministicWithSameSeed()
        {
            int[] Run()
            {
                BattleSimulation sim = Sim(fog: false, support: true);
                sim.AddUnit(Unit("red", Affiliation.Hostile, 500, 0f, 0f));

                for (int i = 0; i < 5; i++)
                {
                    sim.RequestSupport(-1, Affiliation.Friendly, 0f, 0f);
                    for (int t = 0; t < 4; t++) sim.Tick();
                }

                return new[] { sim.Units[0].Combat.Strength };
            }

            int[] first = Run();
            int[] second = Run();

            Assert.AreEqual(first[0], second[0],
                "ضربتان بنفس البذرة أعطتا نتائج مختلفة — الانحراف ليس حتميًا");
        }

        [Test]
        public void Support_ResourceCapPreventsFlooding()
        {
            BattleSimulation sim = Sim(fog: false, support: true);

            sim.AddUnit(Unit("red", Affiliation.Hostile, 500, 0f, 0f));

            // السقف الافتراضي 8 طلبات معلّقة
            for (int i = 0; i < 20; i++) sim.RequestSupport(-1, Affiliation.Friendly, 0f, 0f);

            Assert.LessOrEqual(sim.Support.PendingCount, 8,
                "سقف الطلبات المعلّقة لا يعمل — إغراق ممكن");
        }

        // ═══════════════════ 3. الطقس في المحاكاة ═══════════════════

        [Test]
        public void Weather_AccuracyFactorReducesCasualties()
        {
            int Run(float accuracy)
            {
                var sim = new BattleSimulation(new BattleSettings
                {
                    Seed = Seed, MaxUnits = 64, AccuracyFactor = accuracy
                });

                sim.AddUnit(Unit("blue", Affiliation.Friendly, 200, 0f, 0f));
                sim.AddUnit(Unit("red", Affiliation.Hostile, 200, 0f, 300f));

                for (int i = 0; i < 400; i++) sim.Tick();
                return sim.TotalHostileCasualties;
            }

            int clear = Run(1.0f);      // صافٍ
            int storm = Run(0.5f);      // عاصفة: نصف الدقة

            Assert.Greater(clear, 0, "لا خسائر في الجو الصافي — المعايرة مكسورة");
            Assert.Less(storm, clear,
                "AccuracyFactor لم يقلل الخسائر — الحقل لا يصل إلى المحاكاة");
        }

        [Test]
        public void Weather_MoraleDriftAffectsMorale()
        {
            float Run(float driftPerHour)
            {
                var sim = new BattleSimulation(new BattleSettings
                {
                    Seed = Seed, MaxUnits = 64,
                    MoraleDriftPerHour = driftPerHour
                });

                BattleUnit u = Unit("blue", Affiliation.Friendly, 100, 0f, 0f);

                // وحدة ثانية متباعدة 5 كم: بلا خصم تُعلن المعركة FriendlyVictory
                // في أول tick (EvaluateOutcome)، فتتوقف المعنويات عن التحدّث.
                // (نفس درس اختبار Ticks_AdvanceFixedTimeStep.)
                sim.AddUnit(u);
                sim.AddUnit(Unit("red-far", Affiliation.Hostile, 10, 0f, 5000f));

                for (int i = 0; i < 4000; i++) sim.Tick();   // 200 ثانية

                return u.Combat.Morale;
            }

            float neutral = Run(0f);
            float harsh = Run(-360f);    // -0.1 نقطة/ثانية ← -20 في 200ث

            // ⚠️ لا نستخدم -3600/ساعة: عند -1/ث تُصفَّر المعنويات وتُقصّ،
            // فيصير الاختبار «0 < 80» بلا قياس للمعدل. -360 يترك مجالًا
            // للمقارنة الكمية: 80 ← 60 بعد 200 ثانية (تحققتُ عدديًا).
            Assert.Less(harsh, neutral,
                "MoraleDriftPerHour لم يؤثر على المعنويات — الحقل لا يصل");

            Assert.IsTrue(harsh > 0f && neutral > 0f,
                "المعنويات صُفّرت — المعدل متطرف، لا يقيس الفرق");
        }

        [Test]
        public void Weather_ArtilleryDispersionWidensScatter()
        {
            // نقيس أثر الانحراف عدديًا: هدف على 50م من **مركز الطلب**،
            // ونصف قطر شظايا 200م.
            //
            // منطق التشتت: القذيفة تسقط على مسافة r ∈ [0, dispersion] من
            // المركز، والمسافة إلى الهدف ≈ |50 − r⃗|.
            //   • تشتت 10م ← القذيفة قريبة من المركز ← المسافة ≤ 60م ← ضرر
            //     عالٍ ← إصابة في **كل** بذرة من الأربعين.
            //   • تشتت 400م ← قد تسقط على الطرف المعاكس ← المسافة تصل 450م
            //     ← خارج 200م ← إصابات **أقل** بوضوح.
            //
            // (تحققتُ عدديًا: 40/40 مقابل ~12/40 — لا افتراضًا.)
            int HitsWith(float dispersionFactor)
            {
                int hits = 0;

                // 40 بذرة مختلفة لتفادي اعتماد النتيجة على انحراف واحد حظًّا.
                for (ulong s = 1; s <= 40; s++)
                {
                    var sim = new BattleSimulation(new BattleSettings
                    {
                        Seed = s, MaxUnits = 64,
                        ArtilleryDispersionFactor = dispersionFactor
                    });

                    sim.RegisterSupport(Artillery(fragmentationRadius: 200f),
                        responseDelaySeconds: 0f, dispersionMeters: 10f);

                    // هدف على 50م من مركز الضربة
                    sim.AddUnit(Unit("blue", Affiliation.Friendly, 50, 0f, 3000f));
                    sim.AddUnit(Unit("red", Affiliation.Hostile, 100, 0f, 50f));

                    sim.RequestSupport(-1, Affiliation.Friendly, 0f, 0f);
                    sim.Tick();

                    if (sim.Units[1].Combat.Strength < 100) hits++;
                }

                return hits;
            }

            int tight = HitsWith(1f);    // تشتت 10م ← إصابة في كل بذرة
            int wide = HitsWith(40f);    // تشتت 400م ← إصابات أقل بكثير

            Assert.AreEqual(40, tight,
                "تشتت 10م ونصف قطر 200م على هدف 50م يجب أن يصيب كل البذور");
            Assert.Less(wide, tight,
                "التشتت الأوسع لم يُقلّل الإصابات — ArtilleryDispersionFactor لا يصل");
        }

        [Test]
        public void WiredSystems_DoNotChangeLegacyDeterminism()
        {
            // انحدار: كل الميزات الجديدة مُعطَّلة افتراضيًا، فيجب أن تُنتج نفس
            // نتائج مسار ما قبل التوصيل بالضبط. هذا يحمي 864 اختبارًا قائمًا.
            ulong Run()
            {
                var sim = new BattleSimulation(new BattleSettings
                {
                    Seed = Seed, MaxUnits = 64
                    // لا FieldWidthMeters، لا AccuracyFactor، لا RegisterSupport
                });

                sim.AddUnit(Unit("blue", Affiliation.Friendly, 100, 0f, 0f));
                sim.AddUnit(Unit("red", Affiliation.Hostile, 100, 0f, 300f));

                for (int i = 0; i < 300; i++) sim.Tick();

                return ((ulong)sim.TotalFriendlyCasualties << 32)
                       ^ ((ulong)sim.TotalHostileCasualties << 16)
                       ^ (ulong)sim.TicksExecuted
                       ^ sim.RandomState;
            }

            Assert.AreEqual(Run(), Run(),
                "مسار قديم غير حتمي — توصيل الأنظمة كسر الحتمية");

            // ولا استهلاك للمولّد بلا دعم مسجّل: الحالة تبقى عند البذرة + 4 خلطات
            var plain = new BattleSimulation(new BattleSettings { Seed = Seed });
            ulong atStart = plain.RandomState;

            plain.AddUnit(Unit("b", Affiliation.Friendly, 10, 0f, 0f));
            plain.AddUnit(Unit("r", Affiliation.Hostile, 10, 0f, 5000f));
            for (int i = 0; i < 50; i++) plain.Tick();

            Assert.AreEqual(atStart, plain.RandomState,
                "المولّد استُهلك بلا دعم مسجّل — هذا يغيّر RandomState لكل اختبار قائم");
        }

        [Test]
        public void Weather_DefaultsLeaveCombatUnchanged()
        {
            // كل الحقول الافتراضية محايدة — يجب ألا تغيّر شيئًا عن السابق
            var settings = new BattleSettings();

            Assert.AreEqual(1f, settings.AccuracyFactor);
            Assert.AreEqual(1f, settings.MovementFactor);
            Assert.AreEqual(1f, settings.ArtilleryDispersionFactor);
            Assert.AreEqual(0f, settings.MoraleDriftPerHour);
            Assert.AreEqual(0f, settings.WindSpeedMps);
            Assert.AreEqual(0f, settings.FieldWidthMeters);
        }

        // ═══════════════════ نظام القيادة (كان ميتًا كليًا) ═══════════════════

        /// <summary>
        /// CommsSystem كله (Evaluate / AccuracyFactor / MoraleDriftPerSecond /
        /// ResponseDelayFactor) كان دوالّ مُختبَرة وحدويًا **بلا مستدعٍ واحد**
        /// في المحاكاة. القيادة كانت تختزل إلى <c>bool HasNearbyCommander</c>
        /// داخل RunMorale فقط. هذه المجموعة تُثبّت التوصيل.
        /// </summary>
        [Test]
        public void Command_LevelIsComputedForEachUnit()
        {
            var sim = new BattleSimulation(new BattleSettings { Seed = Seed });

            BattleUnit line = Unit("line", Affiliation.Friendly, 100, 0f, 0f);
            BattleUnit enemy = Unit("enemy", Affiliation.Hostile, 100, 3000f, 3000f);
            BattleUnit ownCmd = Commander("ownCmd", Affiliation.Friendly, 2000f, 2000f);
            BattleUnit enemyCmd = Commander("enemyCmd", Affiliation.Hostile, 3500f, 3500f);

            sim.AddUnit(line);
            sim.AddUnit(enemy);
            sim.AddUnit(ownCmd);
            sim.AddUnit(enemyCmd);

            // 2.8كم من القائد = داخل الراديو (5000م) وخارج الصوت (300م).
            for (int i = 0; i < 60; i++) sim.Tick();   // 3ث > CommandInterval (2ث)

            Assert.AreEqual(CommsSystem.CommandLevel.Radio, sim.CommandLevelOf(line.Id),
                "وحدة على 2.8كم من قائدها يجب أن تكون Radio");
        }

        [Test]
        public void Command_NoCommanderYieldsLeaderless()
        {
            var sim = new BattleSimulation(new BattleSettings { Seed = Seed });

            sim.AddUnit(Unit("line", Affiliation.Friendly, 100, 0f, 0f));
            sim.AddUnit(Unit("enemy", Affiliation.Hostile, 100, 3000f, 3000f));

            for (int i = 0; i < 60; i++) sim.Tick();

            BattleUnit line = sim.Units[0];

            Assert.AreEqual(CommsSystem.CommandLevel.Leaderless, sim.CommandLevelOf(line.Id),
                "بلا أي قائد: Leaderless");
        }

        [Test]
        public void Command_DirectVisionAtVoiceRange()
        {
            var sim = new BattleSimulation(new BattleSettings { Seed = Seed });

            BattleUnit line = Unit("line", Affiliation.Friendly, 100, 0f, 0f);

            sim.AddUnit(line);
            sim.AddUnit(Unit("enemy", Affiliation.Hostile, 100, 3000f, 3000f));
            sim.AddUnit(Commander("ownCmd", Affiliation.Friendly, 0f, 150f));
            sim.AddUnit(Commander("enemyCmd", Affiliation.Hostile, 3500f, 3500f));

            for (int i = 0; i < 60; i++) sim.Tick();

            Assert.AreEqual(CommsSystem.CommandLevel.Direct, sim.CommandLevelOf(line.Id),
                "قائد على 150م (≤300م صوت) = Direct");
        }

        [Test]
        public void Command_JammingForcesAutonomous()
        {
            var sim = new BattleSimulation(new BattleSettings { Seed = Seed });

            BattleUnit line = Unit("line", Affiliation.Friendly, 100, 0f, 0f);

            sim.AddUnit(line);
            sim.AddUnit(Unit("enemy", Affiliation.Hostile, 100, -5000f, 3000f));
            sim.AddUnit(Commander("ownCmd", Affiliation.Friendly, 2000f, 0f));

            // قائد معادٍ على 900م — داخل JammedRange (1200م)
            sim.AddUnit(Commander("enemyCmd", Affiliation.Hostile, 900f, 0f));

            for (int i = 0; i < 60; i++) sim.Tick();

            Assert.AreEqual(CommsSystem.CommandLevel.Autonomous, sim.CommandLevelOf(line.Id),
                "قائد معادٍ على 900م يعطّل الراديو → Autonomous");
        }

        [Test]
        public void Command_AccuracyFactorDegradesWithLevel()
        {
            Assert.AreEqual(1f, CommsSystem.AccuracyFactor(CommsSystem.CommandLevel.Direct));
            Assert.Less(CommsSystem.AccuracyFactor(CommsSystem.CommandLevel.Radio), 1f);
            Assert.Less(CommsSystem.AccuracyFactor(CommsSystem.CommandLevel.Autonomous),
                CommsSystem.AccuracyFactor(CommsSystem.CommandLevel.Radio));
            Assert.Less(CommsSystem.AccuracyFactor(CommsSystem.CommandLevel.Leaderless),
                CommsSystem.AccuracyFactor(CommsSystem.CommandLevel.Autonomous));
        }

        [Test]
        public void Command_MoraleDriftDegradesWithLevel()
        {
            Assert.Greater(CommsSystem.MoraleDriftPerSecond(CommsSystem.CommandLevel.Direct),
                CommsSystem.MoraleDriftPerSecond(CommsSystem.CommandLevel.Radio));
            Assert.Greater(CommsSystem.MoraleDriftPerSecond(CommsSystem.CommandLevel.Radio),
                CommsSystem.MoraleDriftPerSecond(CommsSystem.CommandLevel.Autonomous));
            Assert.Greater(CommsSystem.MoraleDriftPerSecond(CommsSystem.CommandLevel.Autonomous),
                CommsSystem.MoraleDriftPerSecond(CommsSystem.CommandLevel.Leaderless));
        }

        /// <summary>
        /// إصلاح «سقوط القيادة»: جيش **بلا** وحدات قيادة أصلًا لا تنتهي
        /// معركته بـ«سقوط القيادة». قبل الإصلاح كانت أي معركة بلا قادة
        /// تُحسم فورًا لصالح من لا قائد له أيضًا.
        /// </summary>
        [Test]
        public void Command_BattleWithoutCommmanders_DoesNotEndByC2()
        {
            var sim = new BattleSimulation(new BattleSettings { Seed = Seed });

            sim.AddUnit(Unit("f", Affiliation.Friendly, 100, 0f, 0f));
            sim.AddUnit(Unit("h", Affiliation.Hostile, 100, 3000f, 3000f));

            for (int i = 0; i < 60; i++) sim.Tick();

            Assert.AreNotEqual(BattleOutcome.FriendlyVictory, sim.Outcome,
                "معركة بلا قادة لا تُحسم بـ«سقوط قيادة»");
            Assert.AreNotEqual(BattleOutcome.HostileVictory, sim.Outcome);
        }

        /// <summary>
        /// الجانب الآخر من الإصلاح: قيادة **سقطت فعلًا** تُنهي المعركة.
        /// </summary>
        [Test]
        public void Command_BattleWithSlainCommander_EndsByC2()
        {
            var sim = new BattleSimulation(new BattleSettings { Seed = Seed });

            sim.AddUnit(Unit("f", Affiliation.Friendly, 100, 0f, 0f));

            BattleUnit enemy = Unit("h", Affiliation.Hostile, 100, 3000f, 3000f);
            BattleUnit enemyCmd = Commander("hCmd", Affiliation.Hostile, 3000f, 3000f);
            BattleUnit ownCmd = Commander("fCmd", Affiliation.Friendly, 0f, 0f);

            sim.AddUnit(enemy);
            sim.AddUnit(enemyCmd);
            sim.AddUnit(ownCmd);

            // نقتل قائد العدو مباشرة
            enemyCmd.Combat.ApplyCasualties(100f);

            for (int i = 0; i < 60; i++) sim.Tick();

            Assert.AreEqual(BattleOutcome.FriendlyVictory, sim.Outcome,
                "سقوط قائد العدو = انتصار الميدان");
        }

    }
}

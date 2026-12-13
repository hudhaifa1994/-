using System.Collections.Generic;
using MaN.Domain.Definitions;
using MaN.Simulation.Battle;
using MaN.Simulation.Combat;
using MaN.Simulation.Vision;
using NUnit.Framework;
using UnityEngine;

namespace MaN.Tests.EditMode
{
    /// <summary>
    /// اختبارات محرك المعركة المتكامل — بوابة معايير المرحلة 5.
    ///
    /// هذه الاختبارات لا تفحص نظامًا واحدًا، بل **تفاعل الأنظمة**:
    /// كشف ← اشتباك ← خسائر ← معنويات ← انسحاب ← نتيجة.
    ///
    /// العتبات الزمنية مُعايرة على محاكاة عددية مستقلة (انظر Phase-5-Report).
    /// </summary>
    public sealed class BattleSimulationTests
    {
        private static WeaponDefinition Rifle(
            float max = 800f, float suppression = 20f, float damage = 32f)
        {
            var weapon = ScriptableObject.CreateInstance<WeaponDefinition>();

            weapon.EditorConfigure(
                "sim-rifle", "بندقية", "Rifle", WeaponCategory.SmallArm, AmmoType.Ball,
                300f, max, 715f, damage, 0.78f, 600f, 30, 2.5f, 0f, 4f, 0, true, 1990, "TEST");

            var field = typeof(WeaponDefinition).GetField("_suppressionPower",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

            field?.SetValue(weapon, suppression);
            return weapon;
        }

        private static BattleUnit Line(string name, Affiliation side, int strength,
            float east, float north, WeaponDefinition weapon, float morale = 80f,
            TrainingLevel training = TrainingLevel.Regular, bool command = false)
        {
            return new BattleUnit(
                id: name.GetHashCode() & 0x7FFFFFF,
                side: side,
                templateId: name,
                displayName: name,
                primaryWeapon: weapon,
                weaponCount: strength,
                training: training,
                visualRangeMeters: 1500f,
                movementType: MovementType.Foot,
                strength: strength,
                morale: morale,
                cohesion: 0.9f,
                isCommandElement: command);
        }

        private static BattleSimulation BuildSimulation(TerrainHeightField terrain = null,
            ulong seed = 4242UL)
        {
            return new BattleSimulation(new BattleSettings
            {
                Seed = seed,
                MaxUnits = 64,
                EnableLineOfSight = true
            }, terrain);
        }

        // ═══════════════════════ البنية الأساسية ═══════════════════════

        [Test]
        public void Battle_NewSimulation_IsInProgressWithNoUnits()
        {
            BattleSimulation sim = BuildSimulation();

            Assert.AreEqual(BattleOutcome.InProgress, sim.Outcome);
            Assert.IsFalse(sim.IsFinished);
            Assert.AreEqual(0, sim.Units.Count);
            Assert.AreEqual(0, sim.TicksExecuted);
        }

        [Test]
        public void Battle_Settings_TickRateIsTwentyHertz()
        {
            var settings = new BattleSettings();

            Assert.AreEqual(20, settings.TickRateHz);
            Assert.AreEqual(50, settings.TickMilliseconds);
            Assert.AreEqual(0.05f, settings.TickSeconds, 1e-6f);
        }

        [Test]
        public void Battle_AddUnit_RejectsDuplicates()
        {
            BattleSimulation sim = BuildSimulation();
            BattleUnit unit = Line("alpha", Affiliation.Friendly, 100, 0f, 0f, Rifle());

            Assert.IsTrue(sim.AddUnit(unit));
            Assert.IsFalse(sim.AddUnit(unit), "نفس المعرّف مرتين يجب أن يُرفض");
            Assert.AreEqual(1, sim.Units.Count);
        }

        [Test]
        public void Battle_AddUnit_RejectsNull()
        {
            BattleSimulation sim = BuildSimulation();
            Assert.Throws<System.ArgumentNullException>(() => sim.AddUnit(null));
        }

        [Test]
        public void Battle_MaxUnits_IsEnforced()
        {
            BattleSimulation sim = new BattleSimulation(new BattleSettings { MaxUnits = 3 });

            for (int i = 0; i < 5; i++)
                sim.AddUnit(Line($"u{i}", Affiliation.Friendly, 10, i * 10f, 0f, Rifle()));

            Assert.AreEqual(3, sim.Units.Count, "سقف الوحدات يحمي الأداء ولا يُتجاوز");
        }

        [Test]
        public void Battle_Tick_AdvancesClockByExactInterval()
        {
            BattleSimulation sim = BuildSimulation();

            for (int i = 0; i < 100; i++) sim.Tick();

            Assert.AreEqual(100, sim.TicksExecuted);
            Assert.AreEqual(5f, sim.SimTimeSeconds, 1e-4f, "100 tick عند 20Hz = 5 ثوانٍ بالضبط");
        }

        [Test]
        public void Battle_TickMany_StopsAtConclusion()
        {
            BattleSimulation sim = BuildSimulation();
            sim.AddUnit(Line("only", Affiliation.Friendly, 50, 0f, 0f, Rifle()));

            sim.TickMany(100);

            Assert.IsTrue(sim.IsFinished, "معركة بطرف واحد تنتهي");
            Assert.LessOrEqual(sim.TicksExecuted, 100);
        }

        [Test]
        public void Battle_FinishedSimulation_IgnoresFurtherTicks()
        {
            BattleSimulation sim = BuildSimulation();
            sim.AddUnit(Line("only", Affiliation.Friendly, 50, 0f, 0f, Rifle()));
            sim.TickMany(100);

            int ticksAtEnd = sim.TicksExecuted;
            sim.TickMany(100);

            Assert.AreEqual(ticksAtEnd, sim.TicksExecuted, "بعد النتيجة لا تُنفَّذ ticks");
        }

        // ═══════════════════════ الحتمية ═══════════════════════

        [Test]
        public void Battle_SameSeedAndSetup_IsFullyDeterministic()
        {
            BattleSummary Run()
            {
                BattleSimulation sim = BuildSimulation(seed: 777UL);

                sim.AddUnit(Line("f1", Affiliation.Friendly, 120, -400f, 0f, Rifle()));
                sim.AddUnit(Line("f2", Affiliation.Friendly, 120, -400f, 100f, Rifle()));
                sim.AddUnit(Line("h1", Affiliation.Hostile, 120, 400f, 0f, Rifle()));
                sim.AddUnit(Line("h2", Affiliation.Hostile, 120, 400f, 100f, Rifle()));

                sim.TickMany(400);
                return sim.Summarize();
            }

            BattleSummary first = Run();
            BattleSummary second = Run();

            Assert.AreEqual(first.FriendlyStrength, second.FriendlyStrength);
            Assert.AreEqual(first.HostileStrength, second.HostileStrength);
            Assert.AreEqual(first.FriendlyCasualties, second.FriendlyCasualties);
            Assert.AreEqual(first.HostileCasualties, second.HostileCasualties);
            Assert.AreEqual(first.FriendlyMorale, second.FriendlyMorale, 1e-3f);
        }

        [Test]
        public void Battle_SetupOrder_DoesNotChangeOutcome()
        {
            BattleSummary Run(bool hostileFirst)
            {
                BattleSimulation sim = BuildSimulation(seed: 55UL);

                void AddFriendly()
                {
                    sim.AddUnit(Line("f1", Affiliation.Friendly, 120, -400f, 0f, Rifle()));
                    sim.AddUnit(Line("f2", Affiliation.Friendly, 120, -400f, 100f, Rifle()));
                }

                void AddHostile()
                {
                    sim.AddUnit(Line("h1", Affiliation.Hostile, 120, 400f, 0f, Rifle()));
                    sim.AddUnit(Line("h2", Affiliation.Hostile, 120, 400f, 100f, Rifle()));
                }

                if (hostileFirst) { AddHostile(); AddFriendly(); }
                else { AddFriendly(); AddHostile(); }

                sim.TickMany(300);
                return sim.Summarize();
            }

            BattleSummary a = Run(false);
            BattleSummary b = Run(true);

            Assert.AreEqual(a.FriendlyCasualties, b.FriendlyCasualties,
                "ترتيب الإضافة في المعركة يجب ألا يغيّر النتيجة");
            Assert.AreEqual(a.HostileCasualties, b.HostileCasualties);
        }

        [Test]
        public void Battle_DifferentSeeds_CanDiverge()
        {
            // البذرة تؤثر فقط عبر مسار العشوائية (حاليًا لا نستخدمها في القتل)،
            // لذا نتحقق فقط أن الحالة معرّضة وقابلة للاستخراج.
            BattleSimulation a = BuildSimulation(seed: 1UL);
            BattleSimulation b = BuildSimulation(seed: 2UL);

            Assert.AreNotEqual(a.RandomState, b.RandomState, "بذرتان مختلفتان = حالتان مختلفتان");
        }

        [Test]
        public void Battle_RandomState_IsStableAcrossTicks()
        {
            BattleSimulation sim = BuildSimulation(seed: 9UL);
            sim.AddUnit(Line("f", Affiliation.Friendly, 100, -400f, 0f, Rifle()));
            sim.AddUnit(Line("h", Affiliation.Hostile, 100, 400f, 0f, Rifle()));

            ulong before = sim.RandomState;
            sim.TickMany(200);
            ulong after = sim.RandomState;

            Assert.AreEqual(before, after,
                "القتل حتمي بلا رمي نرد — حالة العشوائية لا تُستهلك في هذه المرحلة");
        }

        // ═══════════════════════ الكشف والرؤية ═══════════════════════

        [Test]
        public void Battle_LoSBlocked_UnitsDoNotEngage()
        {
            // جدار 100م بين الجانبين في مجال 2000م
            int size = 201;
            float[] heights = new float[size * size];
            for (int z = 0; z < size; z++)
            {
                float north = -1000f + z * 10f;
                if (System.Math.Abs(north) > 25f) continue;

                for (int x = 0; x < size; x++)
                    heights[z * size + x] = 100f;
            }

            TerrainHeightField ridge = TerrainHeightField.FromArray(heights, size, size, 2000f, 2000f);

            BattleSimulation sim = BuildSimulation(ridge, seed: 11UL);

            sim.AddUnit(Line("f", Affiliation.Friendly, 120, -400f, 0f, Rifle()));
            sim.AddUnit(Line("h", Affiliation.Hostile, 120, 400f, 0f, Rifle()));

            sim.TickMany(400);

            BattleSummary summary = sim.Summarize();

            Assert.AreEqual(0, summary.FriendlyCasualties, "خلف الجبل: لا نيران");
            Assert.AreEqual(0, summary.HostileCasualties);
        }

        [Test]
        public void Battle_WhileFiring_IsDetectedDespiteTerrain()
        {
            // الأثر الصوتي: إطلاق النار يُسمع عبر الجبل (ثقة ضعيفة لكن كافية للاشتباك)
            int size = 201;
            float[] heights = new float[size * size];
            for (int z = 0; z < size; z++)
            {
                float north = -1000f + z * 10f;
                if (System.Math.Abs(north) > 25f) continue;

                for (int x = 0; x < size; x++)
                    heights[z * size + x] = 100f;
            }

            TerrainHeightField ridge = TerrainHeightField.FromArray(heights, size, size, 2000f, 2000f);

            BattleSimulation sim = BuildSimulation(ridge, seed: 12UL);

            BattleUnit friendly = Line("f", Affiliation.Friendly, 120, -400f, 0f, Rifle());
            BattleUnit hostile = Line("h", Affiliation.Hostile, 120, 400f, 0f, Rifle());

            // نافذة «أطلق نارًا حديثًا» — هي ما يقرأه نظام الكشف (لا IsFiring اللحظي)
            hostile.FiredRecentlySeconds = 60f;
            sim.AddUnit(friendly);
            sim.AddUnit(hostile);

            sim.TickMany(20);

            Assert.Greater(friendly.TargetConfidence, 0f,
                "إطلاق النار يُكشف صوتيًا حتى مع حجب الرؤية");
        }

        [Test]
        public void Battle_NoEnemies_UnitsSeeNothing()
        {
            BattleSimulation sim = BuildSimulation();
            BattleUnit alone = Line("alone", Affiliation.Friendly, 100, 0f, 0f, Rifle());
            sim.AddUnit(alone);

            sim.TickMany(20);

            Assert.AreEqual(-1, alone.TargetUnitId);
            Assert.AreEqual(0f, alone.TargetConfidence, 1e-4f);
        }

        [Test]
        public void Battle_EnemiesInRange_AcquireTarget()
        {
            BattleSimulation sim = BuildSimulation();
            BattleUnit friendly = Line("f", Affiliation.Friendly, 100, -200f, 0f, Rifle());
            BattleUnit hostile = Line("h", Affiliation.Hostile, 100, 200f, 0f, Rifle());

            sim.AddUnit(friendly);
            sim.AddUnit(hostile);

            sim.TickMany(20);

            Assert.AreEqual(hostile.Id, friendly.TargetUnitId, "العدو في المدى يُستهدف");
            Assert.Greater(friendly.TargetConfidence, 0f);
        }

        [Test]
        public void Battle_SameSide_NeverTargetsFriendly()
        {
            BattleSimulation sim = BuildSimulation();
            BattleUnit a = Line("a", Affiliation.Friendly, 100, 0f, 0f, Rifle());
            BattleUnit b = Line("b", Affiliation.Friendly, 100, 50f, 0f, Rifle());

            sim.AddUnit(a);
            sim.AddUnit(b);

            sim.TickMany(100);

            Assert.AreEqual(-1, a.TargetUnitId, "لا استهداف للأصدقاء");
            Assert.AreEqual(0, sim.Summarize().FriendlyCasualties, "لا نيران صديقة");
        }

        // ═══════════════════════ الاشتباك والخسائر ═══════════════════════

        [Test]
        public void Battle_EngagedUnits_InflictCasualtiesAndCostAmmo()
        {
            BattleSimulation sim = BuildSimulation();
            BattleUnit friendly = Line("f", Affiliation.Friendly, 120, -250f, 0f, Rifle());
            BattleUnit hostile = Line("h", Affiliation.Hostile, 120, 250f, 0f, Rifle());

            sim.AddUnit(friendly);
            sim.AddUnit(hostile);

            float ammoBefore = friendly.Combat.AmmoRatio;

            sim.TickMany(200); // 10 ثوانٍ

            Assert.Greater(sim.TotalHostileCasualties + sim.TotalFriendlyCasualties, 0,
                "اشتباك 10 ثوانٍ يجب أن يُنتج إصابات");
            Assert.Less(friendly.Combat.AmmoRatio, ammoBefore, "إطلاق النار يستهلك الذخيرة");
        }

        [Test]
        public void Battle_CasualtiesAreRealisticOverTime()
        {
            // حماية من «القتل الجماعي»: 20 ثانية من اشتباك فصيلين متقابلين
            // يجب ألا تتجاوز خسائر كل جانب ثلث قوته.
            BattleSimulation sim = BuildSimulation();
            BattleUnit friendly = Line("f", Affiliation.Friendly, 120, -250f, 0f, Rifle());
            BattleUnit hostile = Line("h", Affiliation.Hostile, 120, 250f, 0f, Rifle());

            sim.AddUnit(friendly);
            sim.AddUnit(hostile);

            sim.TickMany(400); // 20 ثانية

            BattleSummary summary = sim.Summarize();

            Assert.Less(summary.FriendlyCasualties, 40,
                $"20 ثانية اشتباك يجب ألا تكلف أكثر من ثلث القوة، لكن كلفت {summary.FriendlyCasualties}");
            Assert.Less(summary.HostileCasualties, 40);
        }

        [Test]
        public void Battle_OutOfRangeUnits_DoNotFight()
        {
            BattleSimulation sim = BuildSimulation();
            BattleUnit friendly = Line("f", Affiliation.Friendly, 100, -5000f, 0f, Rifle(max: 800f));
            BattleUnit hostile = Line("h", Affiliation.Hostile, 100, 5000f, 0f, Rifle(max: 800f));

            sim.AddUnit(friendly);
            sim.AddUnit(hostile);

            sim.TickMany(400);

            Assert.AreEqual(0, sim.Summarize().FriendlyCasualties);
            Assert.AreEqual(0, sim.Summarize().HostileCasualties);
        }

        [Test]
        public void Battle_CasualtyEvents_AreRaised()
        {
            BattleSimulation sim = BuildSimulation();
            sim.AddUnit(Line("f", Affiliation.Friendly, 120, -200f, 0f, Rifle()));
            sim.AddUnit(Line("h", Affiliation.Hostile, 120, 200f, 0f, Rifle()));

            var events = new List<BattleEvent>();
            sim.EventRaised += events.Add;

            sim.TickMany(600);

            bool sawCasualties = false;
            foreach (BattleEvent e in events)
                if (e.Kind == BattleEventKind.Casualties) { sawCasualties = true; break; }

            Assert.IsTrue(sawCasualties, "أحداث الخسائر تُبث للواجهة");
        }

        [Test]
        public void BattleEvent_DescribeArabic_IsReadable()
        {
            var e = new BattleEvent(BattleEventKind.Casualties, 7, Affiliation.Hostile, 3f, 12f);
            string text = e.DescribeArabic();

            Assert.IsNotEmpty(text);
            Assert.That(text, Does.Contain("7"));
        }

        // ═══════════════════════ الإمداد ═══════════════════════

        [Test]
        public void Battle_SetOutOfSupply_CutsResupply()
        {
            BattleSimulation sim = BuildSimulation();
            BattleUnit friendly = Line("f", Affiliation.Friendly, 120, -250f, 0f, Rifle());
            BattleUnit hostile = Line("h", Affiliation.Hostile, 120, 250f, 0f, Rifle());

            sim.AddUnit(friendly);
            sim.AddUnit(hostile);

            sim.SetOutOfSupply(friendly.Id, true);
            Assert.IsTrue(sim.IsOutOfSupply(friendly.Id));

            friendly.Combat.AmmoRatio = 0.2f;

            for (int i = 0; i < 400; i++)
            {
                friendly.Combat.AmmoRatio = 0.2f; // نُبقيها منخفضة لعزل أثر الإمداد
                sim.Tick();
            }

            Assert.AreEqual(0.2f, friendly.Combat.AmmoRatio, 0.05f,
                "إمداد مقطوع = الذخيرة لا تُعبَّأ");
        }

        [Test]
        public void Battle_WithSupply_AmmoIsReplenished()
        {
            BattleSimulation sim = BuildSimulation();
            BattleUnit friendly = Line("f", Affiliation.Friendly, 120, 0f, 0f, Rifle());
            sim.AddUnit(friendly);

            friendly.Combat.AmmoRatio = 0.3f;
            friendly.IsFiring = false;

            // الإمداد يعمل كل SupplyIntervalSeconds (10 ثوانٍ) = 200 tick
            sim.TickMany(400); // 20 ثانية → دورتا إمداد

            Assert.Greater(friendly.Combat.AmmoRatio, 0.3f, "إمداد يعمل = تعبئة");
        }

        [Test]
        public void Battle_SetOutOfSupply_RaisesEvent()
        {
            BattleSimulation sim = BuildSimulation();
            BattleUnit friendly = Line("f", Affiliation.Friendly, 100, 0f, 0f, Rifle());
            sim.AddUnit(friendly);

            var events = new List<BattleEvent>();
            sim.EventRaised += events.Add;

            sim.SetOutOfSupply(friendly.Id, true);

            Assert.IsTrue(events.Exists(e => e.Kind == BattleEventKind.SupplyCut),
                "قطع الإمداد حدث يجب أن يُبث للواجهة");
        }

        // ═══════════════════════ الانسحاب ═══════════════════════

        [Test]
        public void Battle_HeavyCasualties_CauseRout()
        {
            BattleSimulation sim = BuildSimulation();
            BattleUnit friendly = Line("f", Affiliation.Friendly, 120, -250f, 0f, Rifle());
            BattleUnit hostile = Line("h", Affiliation.Hostile, 120, 250f, 0f, Rifle());

            sim.AddUnit(friendly);
            sim.AddUnit(hostile);

            // نفرض خسائر > 40% مباشرة، ثم نتحقق من الانسحاب خلال الـ ticks التالية
            hostile.Combat.ApplyCasualties(55f);

            sim.TickMany(60);

            Assert.AreEqual(CombatState.UnitState.Routed, hostile.Combat.State,
                "P5-AC-3: خسائر > 40% = انسحاب");
            Assert.GreaterOrEqual(sim.HostileRouted, 1);
        }

        [Test]
        public void Battle_RoutedUnit_DoesNotAcquireOrEngage()
        {
            BattleSimulation sim = BuildSimulation();
            BattleUnit friendly = Line("f", Affiliation.Friendly, 120, -250f, 0f, Rifle());
            BattleUnit hostile = Line("h", Affiliation.Hostile, 120, 250f, 0f, Rifle());

            sim.AddUnit(friendly);
            sim.AddUnit(hostile);

            hostile.Combat.ApplyCasualties(80f);
            hostile.Combat.EvaluateState();

            Assert.IsFalse(hostile.IsActive, "وحدة منسحبة غير فعّالة");

            int hostileTargetBefore = hostile.TargetUnitId;
            sim.TickMany(40);

            Assert.AreEqual(hostileTargetBefore, hostile.TargetUnitId,
                "الوحدة المنسحبة لا تستهدف أحدًا");
        }

        [Test]
        public void Battle_RoutEvent_IsRaised()
        {
            BattleSimulation sim = BuildSimulation();
            BattleUnit friendly = Line("f", Affiliation.Friendly, 120, -250f, 0f, Rifle());
            BattleUnit hostile = Line("h", Affiliation.Hostile, 120, 250f, 0f, Rifle());

            sim.AddUnit(friendly);
            sim.AddUnit(hostile);

            var events = new List<BattleEvent>();
            sim.EventRaised += events.Add;

            hostile.Combat.ApplyCasualties(60f);
            sim.TickMany(5);

            Assert.IsTrue(events.Exists(e => e.Kind == BattleEventKind.Routed),
                "حدث الانسحاب مطلوب للواجهة");
        }

        // ═══════════════════════ النتيجة ═══════════════════════

        [Test]
        public void Battle_OneSideWiped_ProducesVictory()
        {
            BattleSimulation sim = BuildSimulation();
            BattleUnit friendly = Line("f", Affiliation.Friendly, 120, -100f, 0f, Rifle());
            BattleUnit hostile = Line("h", Affiliation.Hostile, 120, 100f, 0f, Rifle());

            sim.AddUnit(friendly);
            sim.AddUnit(hostile);

            sim.TickMany(4000);

            Assert.IsTrue(sim.IsFinished, "معركة بين طرفين يجب أن تنتهي");
            Assert.AreNotEqual(BattleOutcome.InProgress, sim.Outcome);
            Assert.IsNotEmpty(sim.OutcomeReason);
        }

        [Test]
        public void Battle_EmptyField_EndsAsDraw()
        {
            BattleSimulation sim = BuildSimulation();
            sim.TickMany(10);

            Assert.AreEqual(BattleOutcome.Draw, sim.Outcome, "لا وحدات = تعادل فوري");
        }

        [Test]
        public void Battle_OnlyFriendlyUnits_ResultsInVictory()
        {
            BattleSimulation sim = BuildSimulation();
            sim.AddUnit(Line("f", Affiliation.Friendly, 100, 0f, 0f, Rifle()));

            sim.TickMany(10);

            Assert.AreEqual(BattleOutcome.FriendlyVictory, sim.Outcome);
        }

        [Test]
        public void Battle_OutcomeArabic_IsTranslated()
        {
            Assert.IsNotEmpty(BattleSimulation.OutcomeArabic(BattleOutcome.FriendlyVictory));
            Assert.IsNotEmpty(BattleSimulation.OutcomeArabic(BattleOutcome.HostileVictory));
            Assert.IsNotEmpty(BattleSimulation.OutcomeArabic(BattleOutcome.Draw));
            Assert.AreNotEqual(
                BattleSimulation.OutcomeArabic(BattleOutcome.FriendlyVictory),
                BattleSimulation.OutcomeArabic(BattleOutcome.HostileVictory));
        }

        [Test]
        public void Battle_SummarizeArabic_IsReadable()
        {
            BattleSimulation sim = BuildSimulation();
            sim.AddUnit(Line("f", Affiliation.Friendly, 100, 0f, 0f, Rifle()));

            string text = sim.SummarizeArabic();

            Assert.IsNotEmpty(text);
        }

        // ═══════════════════════ P5-AC-1: 500 جندي ═══════════════════════

        [Test]
        public void Battle_FiveHundredSoldiers_EndsLogically()
        {
            // معيار القبول: «معركة 500 جندي تنتهي منطقيًا (خسائر/انسحاب)»
            BattleSimulation sim = new BattleSimulation(new BattleSettings
            {
                Seed = 2025UL,
                MaxUnits = 64
            });

            const int perSide = 250;

            sim.AddUnit(Line("fa", Affiliation.Friendly, 125, -300f, 0f, Rifle()));
            sim.AddUnit(Line("fb", Affiliation.Friendly, 125, -300f, 150f, Rifle()));
            sim.AddUnit(Line("ha", Affiliation.Hostile, 125, 300f, 0f, Rifle()));
            sim.AddUnit(Line("hb", Affiliation.Hostile, 125, 300f, 150f, Rifle()));

            Assert.AreEqual(perSide * 2, sim.Summarize().FriendlyStrength + sim.Summarize().HostileStrength);

            // سقف 30 دقيقة محاكاة — يمنع «معركة أبدية»
            int maxTicks = 20 * 60 * 30;

            for (int i = 0; i < maxTicks && !sim.IsFinished; i++) sim.Tick();

            BattleSummary summary = sim.Summarize();

            Assert.IsTrue(sim.IsFinished,
                $"معركة 500 جندي يجب أن تنتهي، لكنها لم تنتهِ بعد {sim.SimTimeSeconds:F0} ثانية");

            Assert.AreNotEqual(BattleOutcome.InProgress, sim.Outcome);
            Assert.IsNotEmpty(sim.OutcomeReason);

            // النهاية منطقية: خسائر فعلية + انسحاب، لا «تعادل صفري» بلا سبب
            int totalCasualties = summary.FriendlyCasualties + summary.HostileCasualties;

            Assert.Greater(totalCasualties, 0,
                "المعركة انتهت بلا أي خسارة — غير منطقي");
            Assert.Greater(sim.FriendlyRouted + sim.HostileRouted, 0,
                "انتهاء معركة 500 جندي يجب أن يتضمن انسحابًا (سلوك معنوي)");

            Assert.Greater(sim.SimTimeSeconds, 30f,
                "معركة 500 جندي لا تنتهي في نصف دقيقة");
        }

        // ═══════════════════════ P5-AC-5: تكافؤ L0/L2 ═══════════════════════

        [Test]
        public void Battle_L2StepDetailed_StaysWithinFifteenPercentOf_L0()
        {
            // معيار القبول: «Statistical parity: L2 ≈ L0 ± 15%»
            //
            // هنا نُشغّل نفس المعركة بتردّد مختلف:
            //   L0 = 20Hz (كل tick)   → التفصيل الكامل لكل وحدة
            //   L2 = 2Hz  (كل 10 ticks) → خطوة زمنية أكبر لمجموعة الوحدات
            //
            // المعادلات تعتمد على deltaTime، لذا يجب أن تبقى النتائج متقاربة.
            // الفرق المتوقع: التقريب العددي في التراكم والقصّ.

            (int friendly, int hostile) Run(int tickRate)
            {
                BattleSimulation sim = new BattleSimulation(new BattleSettings
                {
                    Seed = 314UL,
                    TickRateHz = tickRate,
                    MaxUnits = 16
                });

                sim.AddUnit(Line("fa", Affiliation.Friendly, 120, -250f, 0f, Rifle()));
                sim.AddUnit(Line("fb", Affiliation.Friendly, 120, -250f, 100f, Rifle()));
                sim.AddUnit(Line("ha", Affiliation.Hostile, 120, 250f, 0f, Rifle()));
                sim.AddUnit(Line("hb", Affiliation.Hostile, 120, 250f, 100f, Rifle()));

                // نُقارن عند زمن محاكاة متساوٍ (120 ثانية)
                int ticks = 120 * tickRate;
                sim.TickMany(ticks);

                BattleSummary s = sim.Summarize();
                return (s.FriendlyCasualties, s.HostileCasualties);
            }

            (int f0, int h0) l0 = Run(20);
            (int f2, int h2) l2 = Run(2);

            // مقارنة مع حماية من القسمة على صفر
            int referenceFriendly = System.Math.Max(1, l0.f0);
            int referenceHostile = System.Math.Max(1, l0.h0);

            float friendlyDelta = System.Math.Abs(l2.f2 - l0.f0) / (float)referenceFriendly;
            float hostileDelta = System.Math.Abs(l2.h2 - l0.h0) / (float)referenceHostile;

            Assert.LessOrEqual(friendlyDelta, 0.15f,
                $"انحراف L2 في خسائر الميدان {friendlyDelta:P1} يتجاوز 15%");
            Assert.LessOrEqual(hostileDelta, 0.15f,
                $"انحراف L2 في خسائر العدو {hostileDelta:P1} يتجاوز 15%");
        }

        [Test]
        public void Battle_TickRate_AffectsOnlyGranularityNotMechanism()
        {
            // تغيير التردد لا يجعل المعركة تنتهي بنتيجة معاكسة
            BattleSummary Run(int rate)
            {
                BattleSimulation sim = new BattleSimulation(new BattleSettings
                {
                    Seed = 8UL,
                    TickRateHz = rate,
                    MaxUnits = 8
                });

                sim.AddUnit(Line("f", Affiliation.Friendly, 120, -250f, 0f, Rifle()));
                sim.AddUnit(Line("h", Affiliation.Hostile, 120, 250f, 0f, Rifle()));

                sim.TickMany(rate * 300);
                return sim.Summarize();
            }

            BattleSummary fast = Run(20);
            BattleSummary slow = Run(5);

            // كلا التشغيلين يجب أن يُنتج خسائر في نفس الاتجاه
            Assert.Greater(fast.FriendlyCasualties, 0);
            Assert.Greater(slow.FriendlyCasualties, 0);
            Assert.Less(
                System.Math.Abs(fast.FriendlyCasualties - slow.FriendlyCasualties),
                0.5f * fast.FriendlyCasualties + 1f,
                "فارق الخسائر بين الترددين يجب أن يبقى في حدود المعقول");
        }
    }
}

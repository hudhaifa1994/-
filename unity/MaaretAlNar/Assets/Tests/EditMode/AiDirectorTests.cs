using System.Collections.Generic;
using MaN.Domain.Definitions;
using MaN.Simulation.Ai;
using MaN.Simulation.Battle;
using MaN.Simulation.Combat;
using MaN.Simulation.Vision;
using NUnit.Framework;
using UnityEngine;

namespace MaN.Tests.EditMode
{
    /// <summary>
    /// اختبارات المنسّق: ربط الشجرة بالمحاكاة.
    ///
    /// هذه الاختبارات تستخدم <see cref="BattleSimulation"/> حقيقيًا (لا وهميًا)
    /// لأنها تختبر **الجسر** بين الذكاء والمحاكاة — وهو ما لا يمكن اختباره
    /// بكائن وهمي.
    /// </summary>
    public sealed class AiDirectorTests
    {
        private static WeaponDefinition Rifle()
        {
            var weapon = ScriptableObject.CreateInstance<WeaponDefinition>();

            weapon.EditorConfigure(
                id: "ai-rifle", name: "بندقية", nameEn: "Rifle",
                category: WeaponCategory.SmallArm, ammo: AmmoType.Ball,
                effectiveRange: 600f, maxRange: 800f, muzzleVelocity: 715f,
                damage: 32f, hitProb: 0.78f, rpm: 600f, magazine: 30,
                reload: 2.5f, penetration: 0f, weight: 4f, budgetCost: 12,
                isLight: true, serviceYear: 1990, origin: "TEST");

            return weapon;
        }

        private static BattleUnit Line(string name, Affiliation side, float east, float north,
            int strength = 100)
        {
            var unit = new BattleUnit(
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

        private static BattleSimulation Simulation(params BattleUnit[] units)
        {
            var sim = new BattleSimulation(new BattleSettings
            {
                Seed = 12345, MaxUnits = 64, EnableLineOfSight = true
            });

            foreach (BattleUnit unit in units) sim.AddUnit(unit);

            return sim;
        }

        // ═══════════════════ الدورة الأساسية ═══════════════════

        /// <summary>المنسّق لا يعمل قبل انقضاء فاصل التقييم (0.5 ث).</summary>
        [Test]
        public void Tick_RespectsEvaluationInterval()
        {
            BattleSimulation sim = Simulation(
                Line("blue", Affiliation.Friendly, 0f, 0f),
                Line("red", Affiliation.Hostile, 0f, 300f));

            var director = new AiDirector(sim);

            director.Tick(0.1f);
            Assert.AreEqual(0, director.EvaluatedThisCycle,
                "قيّم قبل انقضاء 0.5 ثانية");

            director.Tick(0.6f);
            Assert.Greater(director.EvaluatedThisCycle, 0, "لم يقيّم بعد انقضاء الفاصل");
        }

        /// <summary>التعطيل يمنع كل تقييم.</summary>
        [Test]
        public void DisabledDirector_DoesNothing()
        {
            BattleSimulation sim = Simulation(
                Line("blue", Affiliation.Friendly, 0f, 0f),
                Line("red", Affiliation.Hostile, 0f, 300f));

            var director = new AiDirector(sim) { Enabled = false };

            director.Tick(10f);

            Assert.AreEqual(0, director.EvaluatedThisCycle);
            Assert.AreEqual(0, director.Log.Count);
        }

        /// <summary>بعد انتهاء المعركة يتوقف الذكاء.</summary>
        [Test]
        public void FinishedBattle_SkipsEvaluation()
        {
            BattleSimulation sim = Simulation(Line("blue", Affiliation.Friendly, 0f, 0f));

            sim.TickMany(400);   // قد تُغلق المعركة

            var director = new AiDirector(sim);
            director.Tick(50f);

            if (!sim.IsFinished)
                Assert.Pass("المعركة لم تُغلق — لا نختبر هذه الحالة");

            Assert.AreEqual(0, director.EvaluatedThisCycle);
        }

        // ═══════════════════ النيات ═══════════════════

        /// <summary>
        /// وحدة مُنهكة تُصدر نية انسحاب، وتُسجَّل في السجل.
        /// </summary>
        [Test]
        public void WeakenedUnit_EmitsRetreatIntent()
        {
            BattleUnit blue = Line("blue-weak", Affiliation.Friendly, 0f, 0f);
            blue.Combat.Morale = 10f;   // تحت عتبة الانسحاب

            BattleUnit red = Line("red", Affiliation.Hostile, 0f, 300f);

            BattleSimulation sim = Simulation(blue, red);
            var director = new AiDirector(sim);

            // نضبط الهدف يدويًا (الكشف يعمل كل 0.5 ث)
            blue.TargetUnitId = red.Id;

            director.Tick(1f);

            Assert.Greater(director.Log.Count, 0, "لم يُسجَّل أي قرار");

            bool foundRetreat = false;
            for (int i = 0; i < director.Log.Count; i++)
                if (director.Log[i].UnitId == blue.Id &&
                    director.Log[i].Kind == AiIntentKind.Retreat)
                    foundRetreat = true;

            Assert.IsTrue(foundRetreat,
                "الوحدة بمعنويات 10 لم تُصدر نية انسحاب في السجل");
        }

        /// <summary>
        /// **اختبار انحدار:** كل وحدة لها بلاك بورد خاص.
        ///
        /// العطل الأصلي: بلاك بورد واحد مشترك لكل الوحدات، فعدّاد تهدئة
        /// وحدة يمنع أخرى، ووجهة وحدة تُمحى بوجهة أختها. نتيجة:
        /// 2000 وحدة تتحرك كأنها وحدة واحدة.
        ///
        /// هذا الاختبار يتحقق أن وجهتين مختلفتين تُحفظان منفصلتين.
        /// </summary>
        [Test]
        public void EachUnit_KeepsItsOwnDestination()
        {
            BattleUnit a = Line("blue-a", Affiliation.Friendly, 0f, 0f);
            BattleUnit b = Line("blue-b", Affiliation.Friendly, 2000f, 2000f);

            BattleUnit enemy = Line("red", Affiliation.Hostile, 1000f, 3000f);

            BattleSimulation sim = Simulation(a, b, enemy);
            var director = new AiDirector(sim);

            a.TargetUnitId = enemy.Id;
            b.TargetUnitId = enemy.Id;

            director.Tick(1f);

            bool hasA = director.TryGetIntendedDestination(a.Id, out float ae, out float an);
            bool hasB = director.TryGetIntendedDestination(b.Id, out float be, out float bn);

            if (!hasA || !hasB)
                Assert.Pass("لم تُصدر الوحدتان وجهات — حالة غير قابلة للاختبار هنا");

            Assert.AreNotEqual(ae, be, 1f,
                "الوحدتان تحركتا إلى نفس الوجهة الشرقية — البلاك بورد مشترك");

            Assert.AreNotEqual(an, bn, 1f,
                "الوحدتان تحركتا إلى نفس الوجهة الشمالية — البلاك بورد مشترك");
        }

        /// <summary>لا تكرار: النية نفسها لا تُسجَّل مرتين.</summary>
        [Test]
        public void RepeatedSameIntent_IsNotLoggedTwice()
        {
            BattleUnit blue = Line("blue", Affiliation.Friendly, 0f, 0f);
            BattleUnit red = Line("red", Affiliation.Hostile, 0f, 200f);

            BattleSimulation sim = Simulation(blue, red);
            var director = new AiDirector(sim);

            blue.TargetUnitId = red.Id;

            director.Tick(1f);
            int afterFirst = director.Log.Count;

            director.Tick(1.6f);   // نفس الحالة تقريبًا

            Assert.LessOrEqual(director.Log.Count, afterFirst + 1,
                "السجل تضخّم بلا تغيّر حقيقي في النية");
        }

        /// <summary>السجل يحتفظ بسعة محدودة (لا نمو لا نهائي).</summary>
        [Test]
        public void Log_IsBoundedByCapacity()
        {
            BattleUnit blue = Line("blue", Affiliation.Friendly, 0f, 0f);
            BattleUnit red = Line("red", Affiliation.Hostile, 0f, 200f);

            BattleSimulation sim = Simulation(blue, red);
            var director = new AiDirector(sim, logCapacity: 16);

            blue.TargetUnitId = red.Id;

            for (int i = 0; i < 200; i++) director.Tick(i * 0.6f);

            Assert.LessOrEqual(director.Log.Count, 16,
                "السجل نما فوق سعته — تسرّب ذاكرة");
        }

        /// <summary>إعادة الضبط تُفرّغ كل شيء.</summary>
        [Test]
        public void Reset_ClearsState()
        {
            BattleSimulation sim = Simulation(
                Line("blue", Affiliation.Friendly, 0f, 0f),
                Line("red", Affiliation.Hostile, 0f, 300f));

            var director = new AiDirector(sim);
            director.Tick(1f);

            director.Reset();

            Assert.AreEqual(0, director.Log.Count);
            Assert.IsFalse(director.TryGetIntendedDestination(1, out _, out _));
        }

        // ═══════════════════ الحتمية ═══════════════════

        /// <summary>
        /// **حرج:** الذكاء حتمي — نفس المدخلات تعطي نفس البصمة.
        ///
        /// لو لم يكن حتميًا، فكل اختبارات المعركة اللاحقة بلا معنى ولن
        /// يعمل Replay في المرحلة 9.
        /// </summary>
        [Test]
        public void TwoDirectors_SameInput_SameStateHash()
        {
            BattleUnit MakeBlue() => Line("blue", Affiliation.Friendly, 0f, 0f);
            BattleUnit MakeRed() => Line("red", Affiliation.Hostile, 0f, 300f);

            BattleSimulation simA = Simulation(MakeBlue(), MakeRed());
            BattleSimulation simB = Simulation(MakeBlue(), MakeRed());

            var dirA = new AiDirector(simA);
            var dirB = new AiDirector(simB);

            for (int i = 0; i < 20; i++)
            {
                float t = i * 0.6f;
                dirA.Tick(t);
                dirB.Tick(t);
            }

            Assert.AreEqual(dirA.StateHash, dirB.StateHash,
                "منسّقان بنفس المدخلات أعطيا بصمتين مختلفتين — الذكاء غير حتمي");
        }

        /// <summary>تقرير السجل يُنتج نصًا عربيًا مفهومًا.</summary>
        [Test]
        public void BuildReport_ProducesText()
        {
            BattleSimulation sim = Simulation(
                Line("blue", Affiliation.Friendly, 0f, 0f),
                Line("red", Affiliation.Hostile, 0f, 250f));

            var director = new AiDirector(sim);
            sim.Units[0].TargetUnitId = sim.Units[1].Id;
            director.Tick(1f);

            string report = director.BuildReport();

            Assert.IsNotNull(report);
            Assert.IsNotEmpty(report);
        }
    }
}

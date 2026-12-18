using System.Collections.Generic;
using MaN.Domain.Definitions;
using MaN.Domain.Model;
using MaN.Gameplay.Battle;
using MaN.Gameplay.Formations;
using MaN.Gameplay.Movement;
using NUnit.Framework;
using UnityEngine;

namespace MaN.Tests.EditMode
{
    /// <summary>
    /// اختبارات حلقة الحركة: herd of groups يتقدّمون، الحتمية، وأوامر الإيقاف.
    ///
    /// هذه أهم ضمان لمعيار P4-AC-1 (2000 وحدة): نتحقق أن النظام لا يتدهور
    /// ولا ينتج حركة عشوائية مع الأعداد الكبيرة.
    /// </summary>
    public sealed class MovementSimulationTests
    {
        private static ArmyNode Node(string id, Affiliation side, EchelonType echelon = EchelonType.Platoon) =>
            new ArmyNode(id, id, echelon, UnitRole.Infantry, side);

        private static CombatGroup Group(string id, Vector3 position, Affiliation side = Affiliation.Friendly,
            MovementType movement = MovementType.Foot)
        {
            return new CombatGroup(id, Node(id, side), position, movement, 1f);
        }

        private static MovementSimulation Sim(params CombatGroup[] groups) =>
            new MovementSimulation(groups);

        [Test]
        public void Tick_AdvancesTickCount()
        {
            var sim = Sim(Group("a", Vector3.zero));

            sim.Tick();
            sim.Tick();

            Assert.That(sim.TickCount, Is.EqualTo(2));
        }

        [Test]
        public void Advance_UsesFixedTimestep()
        {
            var sim = Sim(Group("a", Vector3.zero));

            // 0.5 ثانية بزمن 1 → 10 ticks (20 هرتز)
            sim.Advance(0.5f);

            Assert.That(sim.TickCount, Is.EqualTo(10));
        }

        [Test]
        public void Advance_CapsTicksPerFrame()
        {
            var sim = Sim(Group("a", Vector3.zero));

            // 10 ثوانٍ دفعة واحدة → لا أكثر من 5 ticks (منع دوامة)
            sim.Advance(10f);

            Assert.That(sim.TickCount, Is.EqualTo(5));
        }

        [Test]
        public void Advance_WhenStopped_DoesNothing()
        {
            var sim = Sim(Group("a", Vector3.zero));
            sim.IsRunning = false;

            sim.Advance(1f);

            Assert.That(sim.TickCount, Is.EqualTo(0));
        }

        [Test]
        public void Groups_MoveTowardTheirSlot()
        {
            var group = Group("a", Vector3.zero);
            group.FormationSlot = new Vector3(0f, 0f, 200f);

            var sim = Sim(group);
            for (int i = 0; i < 4000; i++) sim.Tick();

            Assert.That(group.Body.Position.z, Is.GreaterThan(150f),
                "المجموعة يجب أن تقترب من فتحتها.");
        }

        [Test]
        public void HaltAll_StopsMovement()
        {
            var group = Group("a", Vector3.zero);
            group.FormationSlot = new Vector3(0f, 0f, 500f);

            var sim = Sim(group);
            for (int i = 0; i < 20; i++) sim.Tick();

            sim.HaltAll();
            Vector3 stoppedAt = group.Body.Position;

            for (int i = 0; i < 20; i++) sim.Tick();

            Assert.That(Vector3.Distance(stoppedAt, group.Body.Position), Is.LessThan(0.001f));
        }

        [Test]
        public void GroundSampler_ClampsVerticalMotion()
        {
            var group = Group("a", new Vector3(0f, 0f, 0f));
            group.FormationSlot = new Vector3(0f, 0f, 100f);

            var sim = Sim(group);
            sim.GroundSampler = (x, z) => 500f; // جرف عالٍ

            for (int i = 0; i < 20; i++) sim.Tick();

            Assert.That(group.Body.Position.y, Is.LessThan(500f),
                "الارتفاع يجب أن يتغيّر بمعدل ClimbRate لا قفزة واحدة.");
            Assert.That(group.Body.Position.y, Is.GreaterThan(0f),
                "لكنه يجب أن يبدأ الصعود.");
        }

        [Test]
        public void Determinism_SameSetup_SameResult()
        {
            Vector3 RunOnce()
            {
                var group = Group("a", new Vector3(10f, 0f, 20f));
                group.FormationSlot = new Vector3(300f, 0f, 400f);

                var sim = Sim(group);
                for (int i = 0; i < 500; i++) sim.Tick();
                return group.Body.Position;
            }

            Vector3 first = RunOnce();
            Vector3 second = RunOnce();

            Assert.That(Vector3.Distance(first, second), Is.LessThan(0.0001f),
                "نفس المدخل يجب أن يعطي نفس المخرج (شرط Replay في المرحلة 9).");
        }

        [Test]
        public void Formation_MembersGetDistinctSlots()
        {
            var commander = Group("co", Vector3.zero, Affiliation.Friendly, MovementType.Foot);
            commander.OrderDestination = new Vector3(0f, 0f, 1000f);

            var members = new List<CombatGroup>();
            for (int i = 0; i < 4; i++)
            {
                var member = Group($"plt{i}", Vector3.zero);
                member.Parent = commander;
                commander.Children.Add(member);
                members.Add(member);
            }

            // المجموعات التابعة يجب أن تكون في القائمة أيضًا لتتحرك
            var all = new List<CombatGroup> { commander };
            all.AddRange(members);
            var sim = new MovementSimulation(all);

            for (int i = 0; i < 5; i++) sim.Tick(); // يتيح تحديث التشكيل

            for (int i = 0; i < members.Count; i++)
            {
                for (int j = i + 1; j < members.Count; j++)
                {
                    Assert.That(Vector3.Distance(members[i].FormationSlot, members[j].FormationSlot),
                        Is.GreaterThan(1f), "لكل مجموعة فتحة مختلفة.");
                }
            }
        }

        [Test]
        public void ManyGroups_PerformWithinBudget()
        {
            // 200 مجموعة (تمثيل 2000+ فرد) — يجب أن تُحسب 100 ticks بسرعة معقولة
            var groups = new List<CombatGroup>();
            for (int i = 0; i < 200; i++)
            {
                var group = Group($"g{i}", new Vector3(i * 5f, 0f, 0f));
                group.FormationSlot = new Vector3(i * 5f, 0f, 2000f);
                groups.Add(group);
            }

            var sim = new MovementSimulation(groups);

            var sw = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < 100; i++) sim.Tick();
            sw.Stop();

            Assert.That(sw.Elapsed.TotalMilliseconds, Is.LessThan(500),
                $"100 ticks × 200 مجموعة = {sw.Elapsed.TotalMilliseconds:F0}ms — يجب أن تكون أسرع بكثير.");
        }

        [Test]
        public void Describe_ReportsMovingCount()
        {
            var a = Group("a", Vector3.zero);
            a.FormationSlot = new Vector3(0f, 0f, 1000f);

            var b = Group("b", Vector3.zero);
            b.FormationSlot = Vector3.zero;

            var sim = Sim(a, b);
            for (int i = 0; i < 10; i++) sim.Tick();

            string text = sim.Describe();

            Assert.That(text, Does.Contain("مجموعات: 2"));
        }

        [Test]
        public void GroupArrived_FiresOnce()
        {
            var group = Group("a", new Vector3(0f, 0f, -5f));
            group.FormationSlot = Vector3.zero;

            var sim = Sim(group);

            int arrivals = 0;
            sim.GroupArrived += _ => arrivals++;

            for (int i = 0; i < 100; i++) sim.Tick();

            Assert.That(arrivals, Is.EqualTo(1), "حدث الوصول يجب أن يُطلق مرة واحدة عند الثبات.");
        }

        [Test]
        public void EmptySimulation_IsSafe()
        {
            var sim = new MovementSimulation(null);

            sim.Tick();
            sim.Advance(1f);
            sim.HaltAll();

            Assert.That(sim.TickCount, Is.GreaterThan(0));
        }

        [Test]
        public void TimeScale_SpeedsUpSimulation()
        {
            var normal = Sim(Group("a", Vector3.zero));
            normal.Advance(0.25f);

            var faster = Sim(Group("a", Vector3.zero));
            faster.TimeScale = 4f;
            faster.Advance(0.25f);

            Assert.That(faster.TickCount, Is.EqualTo(20));
            Assert.That(normal.TickCount, Is.EqualTo(5));
        }
    }
}

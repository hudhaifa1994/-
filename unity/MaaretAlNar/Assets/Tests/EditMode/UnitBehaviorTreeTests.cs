using System.Collections.Generic;
using MaN.Domain.Definitions;
using MaN.Simulation.Ai;
using NUnit.Framework;

namespace MaN.Tests.EditMode
{
    /// <summary>
    /// اختبارات **الشجرة الكاملة** — الأولويات والتكامل بين الأوراق.
    ///
    /// هذه هي الاختبارات التي تُجيب «هل يتصرف الذكاء بعقلانية؟» لا
    /// «هل تعمل العقدة؟». أهم حالة: وحدة مُنهكة يجب أن تنسحب **حتى لو**
    /// كان هناك هدف في المرمى — لأن الانسحاب في قمة الأولويات.
    /// </summary>
    public sealed class UnitBehaviorTreeTests
    {
        private static FakeUnit Enemy(float north, int id = 99) => new()
        {
            Id = id,
            Side = Affiliation.Hostile,
            DisplayName = "عدو",
            EastMeters = 0f,
            NorthMeters = north,
            IsCombatEffective = true
        };

        private static (BtContext Context, FakeUnit Self, FakeUnit Enemy) Setup(
            float enemyDistance, System.Action<FakeUnit> configure = null)
        {
            var self = new FakeUnit
            {
                Id = 1,
                Side = Affiliation.Friendly,
                EastMeters = 0f,
                NorthMeters = 0f,
                TargetUnitId = 99
            };

            configure?.Invoke(self);

            FakeUnit enemy = Enemy(enemyDistance);
            var units = new List<IAiUnitView> { self, enemy };

            return (self.BuildContext(units), self, enemy);
        }

        // ═══════════════════ الأولويات ═══════════════════

        /// <summary>
        /// **معيار قبول:** معنويات منخفضة ← انسحاب، حتى مع هدف في المرمى.
        ///
        /// هذه أهم حالة في الشجرة: القتال حتى الموت بدل الانسحاب هو أشهر
        /// عيب في ذكاء الألعاب. الانسحاب أولًا يضمن أنه لا يُحجب.
        /// </summary>
        [Test]
        public void LowMorale_RetreatsEvenWithTargetInRange()
        {
            var (context, self, _) = Setup(200f, s => s.Morale = 15f);

            UnitBehaviorTree.Build().Tick(context);

            Assert.AreEqual(AiIntentKind.Retreat, context.Intent.Kind,
                $"معنويات {self.Morale} + هدف على 200م — لكن النية كانت " +
                $"{context.Intent.Kind} بدل الانسحاب");
        }

        /// <summary>خسارة أكثر من 70% من الأفراد ← انسحاب بغض النظر عن المعنويات.</summary>
        [Test]
        public void HeavyCasualties_RetreatsDespiteHighMorale()
        {
            var (context, _, _) = Setup(200f, s =>
            {
                s.Morale = 90f;          // معنويات ممتازة
                s.Strength = 20;         // لكن 80% خسائر
                s.InitialStrength = 100;
            });

            UnitBehaviorTree.Build().Tick(context);

            Assert.AreEqual(AiIntentKind.Retreat, context.Intent.Kind);
        }

        /// <summary>وحدة منسحبة سابقًا تبقى في الانسحاب.</summary>
        [Test]
        public void AlreadyRouted_StaysInRetreat()
        {
            var (context, _, _) = Setup(200f, s => s.IsRouted = true);

            UnitBehaviorTree.Build().Tick(context);

            Assert.AreEqual(AiIntentKind.Retreat, context.Intent.Kind);
        }

        /// <summary>ذخيرة منخفضة ← تلقيم، حتى مع هدف في المرمى.</summary>
        [Test]
        public void LowAmmo_ReloadsInsteadOfFiring()
        {
            var (context, _, _) = Setup(200f, s => s.AmmoRatio = 0.1f);

            UnitBehaviorTree.Build().Tick(context);

            Assert.AreEqual(AiIntentKind.Hold, context.Intent.Kind);
            Assert.That(context.Intent.Reason, Does.Contain("تلقيم"),
                $"سبب الثبات '{context.Intent.Reason}' لا يذكر التلقيم");
        }

        /// <summary>معنويات جيدة + هدف في المرمى ← ثبات وإطلاق، لا تقدّم.</summary>
        [Test]
        public void HealthyUnit_InRange_HoldsAndEngages()
        {
            var (context, _, _) = Setup(200f);

            UnitBehaviorTree.Build().Tick(context);

            Assert.AreEqual(AiIntentKind.Hold, context.Intent.Kind);
        }

        /// <summary>هدف بعيد خارج المرمى ← تقدّم نحوه.</summary>
        [Test]
        public void HealthyUnit_OutOfRange_Advances()
        {
            // المرمى الفعّال 600 × 0.85 = 510؛ العدو على 1500م
            var (context, self, _) = Setup(1500f);

            UnitBehaviorTree.Build().Tick(context);

            Assert.AreEqual(AiIntentKind.Move, context.Intent.Kind,
                "وحدة سليمة على 1500م من عدو على 600م مدى لم تتقدّم");

            Assert.Greater(context.Intent.DestinationNorth, self.NorthMeters,
                "التقدّم في الاتجاه الخاطئ");
        }

        /// <summary>بلا هدف ← مراقبة (سلوك افتراضي لا جمود).</summary>
        [Test]
        public void NoTarget_Observes()
        {
            var self = new FakeUnit
            {
                Id = 1, TargetUnitId = -1, EastMeters = 0f, NorthMeters = 0f
            };

            BtContext context = self.BuildContext();
            UnitBehaviorTree.Build().Tick(context);

            // المراقبة بلا تهديد = ثبات
            Assert.AreEqual(AiIntentKind.Hold, context.Intent.Kind);
        }

        /// <summary>
        /// ضعف شديد مقابل عدو أقوى بكثير ← طلب دعم (لا قتال انتحاري).
        ///
        /// نفصلها عن الانسحاب: الوحدة هنا فوق عتبة الانسحاب لكنها أضعف
        /// من العدو بكثير، فالحل دعم لا فرار ولا هجوم.
        /// </summary>
        [Test]
        public void WeakUnitFacingStrongerEnemy_CallsSupport()
        {
            var self = new FakeUnit
            {
                Id = 1, TargetUnitId = 99, EastMeters = 0f, NorthMeters = 0f,
                Strength = 50, InitialStrength = 100   // 50% — فوق عتبة الانسحاب 30%
            };

            FakeUnit enemy = Enemy(1500f);
            enemy.InitialStrength = 200;
            enemy.Strength = 200;                      // أقوى بمرتين

            var units = new List<IAiUnitView> { self, enemy };
            BtContext context = self.BuildContext(units);

            // الدورة الأولى تضع عدّاد التهدئة في الزمن 0؛ الثانية بعده.
            BtNode tree = UnitBehaviorTree.Build();
            tree.Tick(context);

            context.TimeSeconds = 20f;
            tree.Tick(context);

            Assert.AreEqual(AiIntentKind.CallSupport, context.Intent.Kind,
                $"وحدة بنصف قوة عدو بضعف حجمها اختارت {context.Intent.Kind} بدل طلب الدعم");
        }

        /// <summary>
        /// **معيار قبول:** الوحدات لا تعلّق.
        ///
        /// 500 دورة على حالات متغيّرة: يجب أن تُنتج الشجرة نية كل دورة
        /// ولا تبقى صامتة. الصمت الدائم = deadlock.
        /// </summary>
        [Test]
        public void TreeNeverDeadlocks_AcrossVaryingStates()
        {
            BtNode tree = UnitBehaviorTree.Build();

            for (int i = 0; i < 500; i++)
            {
                var self = new FakeUnit
                {
                    Id = 1,
                    TargetUnitId = (i % 3 == 0) ? -1 : 99,
                    Morale = 10f + (i % 90),
                    Strength = 10 + (i % 91),
                    InitialStrength = 100,
                    AmmoRatio = (i % 10) / 10f,
                    EastMeters = i * 3f,
                    NorthMeters = i * 2f
                };

                FakeUnit enemy = Enemy(100f + (i % 2000));
                var units = new List<IAiUnitView> { self, enemy };

                BtContext context = self.BuildContext(units);
                context.TimeSeconds = i * 0.5f;

                tree.Tick(context);

                Assert.IsFalse(context.Intent.IsNone,
                    $"الدورة {i}: الشجرة لم تُنتج نية — تعليق محتمل");
            }
        }

        /// <summary>إعادة الضبط تُعيد الشجرة لحالة البداية.</summary>
        [Test]
        public void Reset_ClearsTreeState()
        {
            var (context, _, _) = Setup(200f);
            BtNode tree = UnitBehaviorTree.Build();

            tree.Tick(context);
            tree.Reset();
            tree.Tick(context);

            Assert.IsFalse(context.Intent.IsNone);
        }
    }
}

using System.Collections.Generic;
using MaN.Domain.Definitions;
using MaN.Simulation.Ai;
using NUnit.Framework;

namespace MaN.Tests.EditMode
{
    /// <summary>
    /// اختبارات الأوراق الاثنتي عشرة للسلوك التكتيكي.
    ///
    /// كل اختبار يضبط الحالة الدنيا اللازمة ثم يتحقق من **النية** الناتجة
    /// (لا من سلوك المحاكاة). هذا هو الفصل الذي يجعل الذكاء قابلًا للاختبار:
    /// «عند معنويات 15 يجب أن تكون النية انسحابًا» — بلا معركة ولا انتظار.
    /// </summary>
    public sealed class UnitBehaviorTests
    {
        /// <summary>ينشئ وحدة معادية على مسافة محددة.</summary>
        private static FakeUnit Enemy(float distance, int id = 99)
        {
            return new FakeUnit
            {
                Id = id,
                Side = Affiliation.Hostile,
                DisplayName = "عدو",
                EastMeters = 0f,
                NorthMeters = distance,
                IsCombatEffective = true
            };
        }

        /// <summary>يبني سياقًا لوحدة وهدفها.</summary>
        private static BtContext ContextFor(FakeUnit self, FakeUnit enemy)
        {
            var units = new List<IAiUnitView> { self, enemy };
            return self.BuildContext(units);
        }

        // ═══════════════════════ 1. MoveTo ═══════════════════════

        /// <summary>
        /// التقدّم: الوحدة خارج المرمى تتحرك **نحو** العدو لا نحو الصفر.
        ///
        /// هذا الاختبار يحمي من عطل حقيقي: الإصدار الأول قرأ الوجهة من
        /// البلاك بورد ولم يضبطها أحد، فكانت كل وحدة تتقدّم نحو (0,0).
        /// </summary>
        [Test]
        public void MoveTo_AdvancesTowardEnemy_NotTowardOrigin()
        {
            var self = new FakeUnit { Id = 1, EastMeters = 1000f, NorthMeters = 1000f, TargetUnitId = 99 };
            FakeUnit enemy = Enemy(0f);

            // نضع العدو إلى الشمال الشرقي بعيدًا عن الصفر
            enemy.EastMeters = 3000f;
            enemy.NorthMeters = 3000f;

            BtContext context = ContextFor(self, enemy);
            BtStatus status = UnitBehaviors.MoveTo().Tick(context);

            Assert.AreEqual(BtStatus.Running, status, "يجب أن تستمر الحركة");

            // الوجهة يجب أن تكون أقرب للعدو مما نحن الآن
            float destDistance = Distance(context.Intent.DestinationEast,
                context.Intent.DestinationNorth, 3000f, 3000f);
            float currentDistance = Distance(1000f, 1000f, 3000f, 3000f);

            Assert.Less(destDistance, currentDistance,
                "الوجهة أبعد عن العدو من الموقع الحالي — التقدّم في الاتجاه الخطأ");

            Assert.Greater(context.Intent.DestinationEast, 1000f,
                "الوجهة غربًا رغم أن العدو شرقًا");
        }

        /// <summary>الداخل في المرمى يثبت لا يتقدّم.</summary>
        [Test]
        public void MoveTo_InsideRange_Holds()
        {
            var self = new FakeUnit
            {
                Id = 1, TargetUnitId = 99,
                EffectiveRangeMeters = 600f,
                EastMeters = 0f, NorthMeters = 0f
            };

            FakeUnit enemy = Enemy(300f);   // داخل 600

            BtContext context = ContextFor(self, enemy);

            UnitBehaviors.MoveTo().Tick(context);

            Assert.AreEqual(AiIntentKind.Hold, context.Intent.Kind,
                "وحدة داخل المرمى تقدّمت بدل أن تثبت");
        }

        /// <summary>بلا هدف يفشل التقدّم (لا تحرّك أعمى).</summary>
        [Test]
        public void MoveTo_NoTarget_Fails()
        {
            var self = new FakeUnit { Id = 1, TargetUnitId = -1 };
            BtContext context = self.BuildContext();

            Assert.AreEqual(BtStatus.Failure,
                UnitBehaviors.MoveTo().Tick(context));
        }

        // ═══════════════════════ 2. FireAt ═══════════════════════

        /// <summary>الإطلاق مع هدف ينتج ثباتًا (نقف ونطلق).</summary>
        [Test]
        public void FireAt_WithTarget_HoldsAndFires()
        {
            var self = new FakeUnit { Id = 1, TargetUnitId = 99 };
            BtContext context = ContextFor(self, Enemy(200f));

            Assert.AreEqual(BtStatus.Running, UnitBehaviors.FireAt().Tick(context));
            Assert.AreEqual(AiIntentKind.Hold, context.Intent.Kind);
        }

        /// <summary>بلا هدف يفشل الإطلاق.</summary>
        [Test]
        public void FireAt_NoTarget_Fails()
        {
            var self = new FakeUnit { Id = 1, TargetUnitId = -1 };

            Assert.AreEqual(BtStatus.Failure,
                UnitBehaviors.FireAt().Tick(self.BuildContext()));
        }

        // ═══════════════════════ 3. Reload ═══════════════════════

        /// <summary>الذخيرة المنخفضة تبقى في التلقيم حتى ترتفع فوق 50%.</summary>
        [Test]
        public void Reload_StaysUntilAmmoAboveHalf()
        {
            var self = new FakeUnit { Id = 1, AmmoRatio = 0.1f };
            BtContext context = self.BuildContext();
            BtNode reload = UnitBehaviors.Reload();

            Assert.AreEqual(BtStatus.Running, reload.Tick(context));

            self.AmmoRatio = 0.4f;
            Assert.AreEqual(BtStatus.Running, reload.Tick(context),
                "توقف التلقيم عند 40% — المخزن لم يمتلئ");

            self.AmmoRatio = 0.6f;
            Assert.AreEqual(BtStatus.Success, reload.Tick(context));
        }

        // ═══════════════════════ 4. Retreat ═══════════════════════

        /// <summary>
        /// الانسحاب يتحرك **بعيدًا** عن العدو.
        ///
        /// اختبار اتجاه لا مجرد نوع النية: وحدة «تنسحب» نحو العدو أسوأ
        /// من ألا تنسحب إطلاقًا.
        /// </summary>
        [Test]
        public void Retreat_MovesAwayFromThreat()
        {
            var self = new FakeUnit { Id = 1, EastMeters = 0f, NorthMeters = 0f, TargetUnitId = 99 };
            FakeUnit enemy = Enemy(300f);   // العدو شمالًا

            BtContext context = ContextFor(self, enemy);

            UnitBehaviors.Retreat().Tick(context);

            Assert.AreEqual(AiIntentKind.Retreat, context.Intent.Kind);
            Assert.Less(context.Intent.DestinationNorth, 0f,
                "الانسحاب تحرّك شمالًا (نحو العدو) بدل الجنوب");
        }

        /// <summary>الانسحاب يتوقف عند الوصول لمسافة آمنة.</summary>
        [Test]
        public void Retreat_SucceedsOnceSafe()
        {
            var self = new FakeUnit
            {
                Id = 1, TargetUnitId = 99,
                EastMeters = 0f, NorthMeters = 1000f
            };

            FakeUnit enemy = Enemy(300f);   // 700م فقط — غير آمن

            BtContext context = ContextFor(self, enemy);
            BtNode retreat = UnitBehaviors.Retreat();

            Assert.AreEqual(BtStatus.Running, retreat.Tick(context),
                "انسحاب من 700م اعتُبر آمنًا (الحد 800م)");

            self.NorthMeters = 1200f;      // صار 900م
            Assert.AreEqual(BtStatus.Success, retreat.Tick(context));
        }

        // ═══════════════════════ 5. Flank ═══════════════════════

        /// <summary>
        /// الالتفاف يتحرك **عموديًا** على خط الاقتراب لا نحوه مباشرة.
        ///
        /// الالتفاف الذي يتحرك نحو العدو ليس التفافًا — هو هجوم جبهي بأسم
        /// آخر. نتحقق من أن الإزاحة الأفقية أكبر بكثير من مسافة الاقتراب.
        /// </summary>
        [Test]
        public void Flank_MovesPerpendicularToEnemy()
        {
            var self = new FakeUnit { Id = 1, EastMeters = 0f, NorthMeters = 0f, TargetUnitId = 99 };
            FakeUnit enemy = Enemy(2000f);   // شمالًا

            BtContext context = ContextFor(self, enemy);

            UnitBehaviors.Flank(1f).Tick(context);

            // العدو شمالًا → الالتفاف يمينًا = شرقًا
            Assert.Greater(context.Intent.DestinationEast, 100f,
                "لم يتحرك شرقًا (عموديًا على خط الاقتراب)");
            Assert.AreEqual(0f, context.Intent.DestinationNorth, 1f,
                "تحرّك شمالًا — هذا هجوم جبهي لا التفاف");
        }

        /// <summary>الاتجاه المعاكس يعطي التفافًا من الجناح الآخر.</summary>
        [Test]
        public void Flank_OppositeSign_MirrorsDirection()
        {
            var self = new FakeUnit { Id = 1, EastMeters = 0f, NorthMeters = 0f, TargetUnitId = 99 };
            FakeUnit enemy = Enemy(2000f);

            BtContext right = ContextFor(self, enemy);
            UnitBehaviors.Flank(1f).Tick(right);

            BtContext left = ContextFor(self, enemy);
            UnitBehaviors.Flank(-1f).Tick(left);

            Assert.Greater(right.Intent.DestinationEast, 0f);
            Assert.Less(left.Intent.DestinationEast, 0f,
                "الاتجاهان أعطيا نفس الجهة — الأجنحة ستتصادم");
        }

        // ═══════════════════════ 6. CallSupport ═══════════════════════

        /// <summary>طلب الدعم يذكر الهدف الصحيح.</summary>
        [Test]
        public void CallSupport_TargetsCurrentEnemy()
        {
            var self = new FakeUnit { Id = 1, TargetUnitId = 99 };
            BtContext context = ContextFor(self, Enemy(500f));

            Assert.AreEqual(BtStatus.Success, UnitBehaviors.CallSupport().Tick(context));
            Assert.AreEqual(AiIntentKind.CallSupport, context.Intent.Kind);
            Assert.AreEqual(99, context.Intent.TargetUnitId);
        }

        // ═══════════════════════ 7. FollowLeader ═══════════════════════

        /// <summary>الاتباع يتحرك نحو أقرب قائد على نفس الجانب.</summary>
        [Test]
        public void FollowLeader_MovesTowardCommander()
        {
            var leader = new FakeUnit
            {
                Id = 50, EastMeters = 0f, NorthMeters = 500f,
                IsCommandElement = true, Side = Affiliation.Friendly
            };

            var self = new FakeUnit { Id = 1, EastMeters = 0f, NorthMeters = 0f };
            var units = new List<IAiUnitView> { self, leader };
            BtContext context = self.BuildContext(units);

            UnitBehaviors.FollowLeader().Tick(context);

            Assert.Greater(context.Intent.DestinationNorth, 0f,
                "لم يتحرك نحو القائد");
        }

        /// <summary>قريب بما يكفي من القائد لا يتحرك.</summary>
        [Test]
        public void FollowLeader_CloseEnough_Succeeds()
        {
            var leader = new FakeUnit
            {
                Id = 50, EastMeters = 0f, NorthMeters = 100f,
                IsCommandElement = true
            };

            var self = new FakeUnit { Id = 1, EastMeters = 0f, NorthMeters = 0f };
            var units = new List<IAiUnitView> { self, leader };
            BtContext context = self.BuildContext(units);

            Assert.AreEqual(BtStatus.Success, UnitBehaviors.FollowLeader().Tick(context));
        }

        /// <summary>بلا قائد يفشل الاتباع (لا تحرّك نحو لا شيء).</summary>
        [Test]
        public void FollowLeader_NoCommander_Fails()
        {
            var self = new FakeUnit { Id = 1 };

            Assert.AreEqual(BtStatus.Failure,
                UnitBehaviors.FollowLeader().Tick(self.BuildContext()));
        }

        /// <summary>القائد على الجانب الآخر لا يُتبَع.</summary>
        [Test]
        public void FollowLeader_IgnoresEnemyCommander()
        {
            var enemyLeader = new FakeUnit
            {
                Id = 50, EastMeters = 0f, NorthMeters = 500f,
                IsCommandElement = true, Side = Affiliation.Hostile
            };

            var self = new FakeUnit { Id = 1, Side = Affiliation.Friendly };
            var units = new List<IAiUnitView> { self, enemyLeader };
            BtContext context = self.BuildContext(units);

            Assert.AreEqual(BtStatus.Failure,
                UnitBehaviors.FollowLeader().Tick(context),
                "اتبع قائدًا معاديًا");
        }

        // ═══════════════════════ 8. ReportContact ═══════════════════════

        /// <summary>البلاغ يخزّن معرّف العدو في البلاك بورد.</summary>
        [Test]
        public void ReportContact_StoresTargetInBlackboard()
        {
            var self = new FakeUnit { Id = 1, TargetUnitId = 99 };
            var bb = new BtBlackboard();
            var units = new List<IAiUnitView> { self, Enemy(500f) };
            BtContext context = self.BuildContext(units, bb);

            Assert.AreEqual(BtStatus.Success, UnitBehaviors.ReportContact().Tick(context));
            Assert.AreEqual(99, bb.GetUnitId("contact"));
        }

        // ═══════════════════════ 9. Hold ═══════════════════════

        /// <summary>الثبات يُنتج نية ثبات.</summary>
        [Test]
        public void HoldPosition_ProducesHold()
        {
            var self = new FakeUnit { Id = 1 };
            BtContext context = self.BuildContext();

            Assert.AreEqual(BtStatus.Running, UnitBehaviors.HoldPosition().Tick(context));
            Assert.AreEqual(AiIntentKind.Hold, context.Intent.Kind);
        }

        // ═══════════════════════ مساعدات ═══════════════════════

        private static float Distance(float x1, float y1, float x2, float y2)
        {
            float dx = x2 - x1;
            float dy = y2 - y1;

            return (float)System.Math.Sqrt(dx * dx + dy * dy);
        }
    }
}

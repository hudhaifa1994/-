using MaN.Domain.Definitions;
using MaN.Simulation.Ai;
using NUnit.Framework;

namespace MaN.Tests.EditMode
{
    /// <summary>
    /// اختبارات القائد العام والاستراتيجيات الثماني.
    ///
    /// أهم اختبارين هنا يغطيان معيارَي القبول:
    ///   - «القائد يكتشف ويستغل جناحًا مكشوفًا»
    ///   - «قرارات مفسّرة في DecisionLog»
    /// </summary>
    public sealed class CommanderAiTests
    {
        /// <summary>صورة عملياتية متكافئة (البداية الطبيعية).</summary>
        private static OperationalPicture Balanced() => new(
            friendlyStrength: 1000f, hostileStrength: 1000f,
            friendlyMorale: 80f, hostileMorale: 80f,
            friendlyEffective: 6, hostileEffective: 6,
            friendlyCenterEast: 0f, friendlyCenterNorth: 0f,
            hostileCenterEast: 0f, hostileCenterNorth: 3000f,
            northFlankExposed: false, southFlankExposed: false,
            friendlyRouted: 0);

        private static CommanderAi Commander(StrategyType strategy, DecisionLog log = null) =>
            new(strategy, log ?? new DecisionLog(64));

        // ═══════════════════ معيار القبول: الجناح المكشوف ═══════════════════

        /// <summary>
        /// **معيار قبول:** القائد يكتشف جناحًا مكشوفًا ويستغله.
        ///
        /// الصورة تُبلغ عن جناح شمالي مكشوف، والقوة كافية للاستغلال ←
        /// الأمر يجب أن يكون هجومًا على محور (AttackAxis) لا ثباتًا.
        /// </summary>
        [Test]
        public void ExposedNorthFlank_TriggersAttackAxis()
        {
            var picture = new OperationalPicture(
                1000f, 1000f, 80f, 80f, 6, 6,
                0f, 0f, 0f, 3000f,
                northFlankExposed: true, southFlankExposed: false,
                friendlyRouted: 0);

            OperationalOrder order = Commander(StrategyType.DefenseInDepth).Evaluate(picture, 0f);

            Assert.AreEqual(OrderKind.AttackAxis, order.Kind,
                $"جناح مكشوف لكن القائد أمر بـ {order.Kind} — لم يستغل الثغرة");
            Assert.That(order.Reasoning, Does.Contain("جناح"),
                "التفسير لا يذكر الجناح — قرار غير مفسَّر");
        }

        /// <summary>الجناح الجنوبي المكشوف يعطي محورًا معاكسًا (180°).</summary>
        [Test]
        public void ExposedSouthFlank_UsesOppositeAxis()
        {
            var picture = new OperationalPicture(
                1000f, 1000f, 80f, 80f, 6, 6,
                0f, 0f, 0f, 3000f,
                northFlankExposed: false, southFlankExposed: true, friendlyRouted: 0);

            OperationalOrder order = Commander(StrategyType.FullAssault).Evaluate(picture, 0f);

            Assert.AreEqual(OrderKind.AttackAxis, order.Kind);
            Assert.AreEqual(180f, order.AxisDegrees, 1f);
        }

        /// <summary>
        /// جناح مكشوف لكن القوة غير كافية ← لا يُستغل (الهجوم سيفشل).
        /// هذا مهم: «اكتشاف الثغرة» لا يعني «الاندفاع إليها بلا قوة».
        /// </summary>
        [Test]
        public void ExposedFlank_WithoutStrength_IsNotExploited()
        {
            var picture = new OperationalPicture(
                400f, 1000f, 60f, 80f, 2, 6,
                0f, 0f, 0f, 3000f,
                northFlankExposed: true, southFlankExposed: false, friendlyRouted: 0);

            OperationalOrder order = Commander(StrategyType.DefenseInDepth).Evaluate(picture, 0f);

            Assert.AreNotEqual(OrderKind.AttackAxis, order.Kind,
                "هاجم بجناح مكشوف رغم أن قوته 40% من العدو");
        }

        // ═══════════════════ الانهيار ═══════════════════

        /// <summary>قوة أقل من 35% ← انسحاب بغض النظر عن الاستراتيجية.</summary>
        [Test]
        public void Collapsing_OrdersWithdraw()
        {
            var picture = new OperationalPicture(
                300f, 1000f, 50f, 80f, 2, 6,
                0f, 0f, 0f, 3000f, false, false, 0);

            // نجرّب كل الاستراتيجيات — الانهيار يتجاوزها جميعًا
            foreach (StrategyType strategy in System.Enum.GetValues(typeof(StrategyType)))
            {
                OperationalOrder order = Commander(strategy).Evaluate(picture, 0f);

                Assert.AreEqual(OrderKind.Withdraw, order.Kind,
                    $"استراتيجية {strategy} لم تنسحب رغم الانهيار");
            }
        }

        /// <summary>معنويات أقل من 20 ← انهيار.</summary>
        [Test]
        public void LowMorale_CountsAsCollapse()
        {
            var picture = new OperationalPicture(
                1000f, 1000f, 15f, 80f, 6, 6,
                0f, 0f, 0f, 3000f, false, false, 0);

            Assert.IsTrue(picture.Collapsing);
            Assert.AreEqual(OrderKind.Withdraw,
                Commander(StrategyType.Attrition).Evaluate(picture, 0f).Kind);
        }

        /// <summary>وحدة واحدة متبقية ← انهيار (لا معنى للقتال).</summary>
        [Test]
        public void SingleRemainingUnit_CountsAsCollapse()
        {
            var picture = new OperationalPicture(
                100f, 1000f, 80f, 80f, 1, 6,
                0f, 0f, 0f, 3000f, false, false, 0);

            Assert.IsTrue(picture.Collapsing);
        }

        // ═══════════════════ الوصفات الثماني ═══════════════════

        /// <summary>الهجوم الشامل يتقدم عند التكافؤ.</summary>
        [Test]
        public void FullAssault_AtParity_Attacks()
        {
            Assert.AreEqual(OrderKind.AttackAxis,
                Commander(StrategyType.FullAssault).Evaluate(Balanced(), 0f).Kind);
        }

        /// <summary>الهجوم الشامل يرفض الهجوم عند ضعف القوة.</summary>
        [Test]
        public void FullAssault_WhenOutnumbered_Holds()
        {
            var picture = new OperationalPicture(
                600f, 1000f, 80f, 80f, 4, 6,
                0f, 0f, 0f, 3000f, false, false, 0);

            Assert.AreEqual(OrderKind.HoldLine,
                Commander(StrategyType.FullAssault).Evaluate(picture, 0f).Kind);
        }

        /// <summary>الدفاع المتعمق يثبت عند التكافؤ.</summary>
        [Test]
        public void DefenseInDepth_AtParity_Holds()
        {
            Assert.AreEqual(OrderKind.HoldLine,
                Commander(StrategyType.DefenseInDepth).Evaluate(Balanced(), 0f).Kind);
        }

        /// <summary>الدفاع المتعمق يتحول هجومًا عند تفوق واضح.</summary>
        [Test]
        public void DefenseInDepth_WhenOverwhelming_Attacks()
        {
            var picture = new OperationalPicture(
                1500f, 1000f, 80f, 80f, 8, 6,
                0f, 0f, 0f, 3000f, false, false, 0);

            Assert.AreEqual(OrderKind.MoveTo,
                Commander(StrategyType.DefenseInDepth).Evaluate(picture, 0f).Kind);
        }

        /// <summary>التطويق يحتاج تفوقًا — تحت التكافؤ يثبت.</summary>
        [Test]
        public void Envelopment_WithoutSuperiority_Holds()
        {
            var picture = new OperationalPicture(
                900f, 1000f, 80f, 80f, 5, 6,
                0f, 0f, 0f, 3000f, false, false, 0);

            Assert.AreEqual(OrderKind.HoldLine,
                Commander(StrategyType.Envelopment).Evaluate(picture, 0f).Kind);
        }

        /// <summary>الكماشة تحتاج تفوقًا واضحًا (> 1.25).</summary>
        [Test]
        public void Pincer_RequiresOverwhelmingForce()
        {
            var atParity = new OperationalPicture(
                1000f, 1000f, 80f, 80f, 6, 6,
                0f, 0f, 0f, 3000f, false, false, 0);

            OperationalOrder order = Commander(StrategyType.Pincer).Evaluate(atParity, 0f);

            Assert.AreEqual(OrderKind.AttackAxis, order.Kind);
            Assert.That(order.Reasoning, Does.Contain("مرفوضة"),
                "الكماشة لم تُرصد كمرفوضة عند التكافؤ (يجب التحول لهجوم محوري)");
        }

        /// <summary>الاستنزاف يثبت دائمًا (لا حركة).</summary>
        [Test]
        public void Attrition_AlwaysHolds()
        {
            Assert.AreEqual(OrderKind.HoldLine,
                Commander(StrategyType.Attrition).Evaluate(Balanced(), 0f).Kind);
        }

        /// <summary>الكمين يثبت (ينتظر دخول العدو).</summary>
        [Test]
        public void Ambush_Holds()
        {
            Assert.AreEqual(OrderKind.HoldLine,
                Commander(StrategyType.Ambush).Evaluate(Balanced(), 0f).Kind);
        }

        /// <summary>الدفاع المرن ينسحب 300م عند التكافؤ.</summary>
        [Test]
        public void ElasticDefense_WithdrawsAtParity()
        {
            OperationalOrder order =
                Commander(StrategyType.ElasticDefense).Evaluate(Balanced(), 0f);

            Assert.AreEqual(OrderKind.Withdraw, order.Kind);
            Assert.AreEqual(-300f, order.EastMeters, 1f);
        }

        /// <summary>كل استراتيجية تُنتج أمرًا (لا مسار صامت).</summary>
        [Test]
        public void AllStrategies_ProduceAnOrder()
        {
            foreach (StrategyType strategy in System.Enum.GetValues(typeof(StrategyType)))
            {
                OperationalOrder order = Commander(strategy).Evaluate(Balanced(), 0f);

                Assert.IsFalse(string.IsNullOrWhiteSpace(order.Reasoning),
                    $"استراتيجية {strategy} أصدرت أمرًا بلا تفسير");
            }
        }

        // ═══════════════════ المؤقّت والسجل ═══════════════════

        /// <summary>القرار لا يتكرر قبل انقضاء الفاصل (45 ث افتراضيًا).</summary>
        [Test]
        public void Decide_RespectsInterval()
        {
            var commander = new CommanderAi(StrategyType.FullAssault, new DecisionLog(32));

            Assert.IsNotNull(commander.Decide(Balanced(), 0f), "أول قرار يجب أن يُنفّذ");
            Assert.IsNull(commander.Decide(Balanced(), 10f), "قرار قبل 45 ثانية");
            Assert.IsNull(commander.Decide(Balanced(), 44f));
            Assert.IsNotNull(commander.Decide(Balanced(), 46f), "قرار بعد انقضاء الفاصل");
        }

        /// <summary>**معيار قبول:** كل قرار يُسجَّل مع تفسيره.</summary>
        [Test]
        public void Decide_WritesToDecisionLog()
        {
            var log = new DecisionLog(32);
            var commander = new CommanderAi(StrategyType.FullAssault, log);

            commander.Decide(Balanced(), 0f);

            Assert.AreEqual(1, log.Count, "القرار لم يُسجَّل");
            Assert.That(log[0].Reason, Is.Not.Empty, "السجل بلا تفسير");
        }

        /// <summary>الفاصل السالب يُرفض.</summary>
        [Test]
        public void Constructor_NegativeInterval_Throws()
        {
            Assert.Throws<System.ArgumentOutOfRangeException>(() =>
                new CommanderAi(StrategyType.FullAssault, new DecisionLog(8), -1f));
        }

        /// <summary>إعادة الضبط تُعيد المؤقّت.</summary>
        [Test]
        public void Reset_AllowsImmediateDecision()
        {
            var commander = new CommanderAi(StrategyType.FullAssault, new DecisionLog(8));

            commander.Decide(Balanced(), 0f);
            Assert.IsNull(commander.Decide(Balanced(), 5f));

            commander.Reset();

            Assert.IsNotNull(commander.Decide(Balanced(), 5f));
        }

        // ═══════════════════ محور الهجوم ═══════════════════

        /// <summary>
        /// محور الهجوم صحيح هندسيًا: العدو شمالًا ← 90°.
        ///
        /// حساب خاطئ هنا يعني أن كل الأوامر العملياتية تُوجَّه للجنب.
        /// </summary>
        [Test]
        public void AttackAxis_PointsAtEnemy()
        {
            // العدو شمالًا بطول 3000م من origine
            OperationalOrder order =
                Commander(StrategyType.FullAssault).Evaluate(Balanced(), 0f);

            Assert.AreEqual(90f, order.AxisDegrees, 1f,
                "العدو شمالًا لكن المحور ليس 90°");
        }

        /// <summary>العدو شرقًا ← محور 0°.</summary>
        [Test]
        public void AttackAxis_EastEnemy_IsZeroDegrees()
        {
            var picture = new OperationalPicture(
                1000f, 1000f, 80f, 80f, 6, 6,
                0f, 0f, 3000f, 0f, false, false, 0);

            OperationalOrder order =
                Commander(StrategyType.FullAssault).Evaluate(picture, 0f);

            Assert.AreEqual(0f, order.AxisDegrees, 1f);
        }
    }
}

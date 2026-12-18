using System;
using System.Collections.Generic;
using MaN.Domain.Definitions;
using MaN.Simulation.Ai;
using NUnit.Framework;

namespace MaN.Tests.EditMode
{
    /// <summary>
    /// اختبارات إطار شجرة السلوك.
    ///
    /// هذه **ليست** اختبارات سلوك تكتيكي (تلك في <see cref="UnitBehaviorTests"/>)
    /// بل اختبارات **الآلة نفسها**: هل المُحدِّد يجرّب البديل عند الفشل؟
    /// هل التسلسل يتوقف عند أول فشل؟ هل Running لا يُسقَط إلى Success؟
    ///
    /// **لماذا اختبار الآلة منفصلًا؟** لأن أي خلل فيها يُنتج «ذكاءً غبيًا»
    /// يبدو عشوائيًا ويصعب تشخيصه — وحدة تنسحب ثم تقاتل ثم تنسحب لأن
    /// الـ Selector لا يحتفظ بموضعه. عزل الآلة يجعل التشخيص مباشرًا.
    /// </summary>
    public sealed class BehaviorTreeTests
    {
        /// <summary>عقدة اختبار تُرجع نتائج محددة مسبقًا بالترتيب.</summary>
        private sealed class StubNode : BtNode
        {
            private readonly BtStatus[] _sequence;
            private int _index;
            private readonly string _name;

            internal StubNode(string name, params BtStatus[] sequence)
            {
                _name = name;
                _sequence = sequence;
            }

            internal int TickCount { get; private set; }

            public override string Name => _name;

            public override BtStatus Tick(BtContext context)
            {
                TickCount++;

                if (_sequence.Length == 0) return BtStatus.Success;

                BtStatus status = _sequence[Math.Min(_index, _sequence.Length - 1)];
                _index++;
                return status;
            }

            public override void Reset() => _index = 0;
        }

        private static BtContext Context()
        {
            var unit = new FakeUnit { Id = 1 };
            return new BtContext(unit, new List<IAiUnitView> { unit }, new BtBlackboard());
        }

        // ═══════════════════════ Selector ═══════════════════════

        /// <summary>المُحدِّد يُنجح عند نجاح أول ابن.</summary>
        [Test]
        public void Selector_ReturnsFirstSuccess()
        {
            var tree = new BtSelector(
                new StubNode("a", BtStatus.Failure),
                new StubNode("b", BtStatus.Success),
                new StubNode("c", BtStatus.Success));

            Assert.AreEqual(BtStatus.Success, tree.Tick(Context()));
        }

        /// <summary>المُحدِّد يفشل عند فشل كل أبنائه.</summary>
        [Test]
        public void Selector_AllFail_ReturnsFailure()
        {
            var tree = new BtSelector(
                new StubNode("a", BtStatus.Failure),
                new StubNode("b", BtStatus.Failure));

            Assert.AreEqual(BtStatus.Failure, tree.Tick(Context()));
        }

        /// <summary>
        /// **حرج:** Running لا يُبتلع. لو أعاد المُحدِّد Success عن Running،
        /// لبدأت الوحدة الفعل من جديد كل استدعاء (رفرفة).
        /// </summary>
        [Test]
        public void Selector_PropagatesRunning()
        {
            var tree = new BtSelector(
                new StubNode("a", BtStatus.Running),
                new StubNode("b", BtStatus.Success));

            Assert.AreEqual(BtStatus.Running, tree.Tick(Context()));
        }

        /// <summary>بعد نجاح الابن يعود الاختيار للأول في الدورة التالية.</summary>
        [Test]
        public void Selector_SuccessResetsToFirstChild()
        {
            var failing = new StubNode("f", BtStatus.Failure, BtStatus.Failure);
            var succeeding = new StubNode("s", BtStatus.Success, BtStatus.Success);

            var tree = new BtSelector(failing, succeeding);
            var context = Context();

            tree.Tick(context);   // f يفشل → s ينجح
            int afterFirst = failing.TickCount;

            tree.Tick(context);   // يجب أن يعود إلى f أولًا

            Assert.Greater(failing.TickCount, afterFirst,
                "المُحدِّد لم يعد إلى الابن الأول بعد النجاح — الشجرة ستتوقف نهائيًا");
        }

        /// <summary>مُحدِّد بلا أبناء يُرفض عند البناء لا عند التشغيل.</summary>
        [Test]
        public void Selector_EmptyChildren_ThrowsOnConstruction()
        {
            Assert.Throws<ArgumentException>(() => new BtSelector());
        }

        // ═══════════════════════ Sequence ═══════════════════════

        /// <summary>التسلسل يُنجح فقط عند نجاح كل أبنائه.</summary>
        [Test]
        public void Sequence_AllSuccess_ReturnsSuccess()
        {
            var tree = new BtSequence(
                new StubNode("a", BtStatus.Success),
                new StubNode("b", BtStatus.Success));

            Assert.AreEqual(BtStatus.Success, tree.Tick(Context()));
        }

        /// <summary>التسلسل يتوقف عند أول فشل.</summary>
        [Test]
        public void Sequence_StopsAtFirstFailure()
        {
            var second = new StubNode("b", BtStatus.Success);
            var tree = new BtSequence(new StubNode("a", BtStatus.Failure), second);

            Assert.AreEqual(BtStatus.Failure, tree.Tick(Context()));
            Assert.AreEqual(0, second.TickCount,
                "التسلسل نفّذ الابن الثاني رغم فشل الأول");
        }

        /// <summary>Running في الابن الأول يوقف التسلسل ويعود في المرة القادمة.</summary>
        [Test]
        public void Sequence_ResumesFromRunningChild()
        {
            var first = new StubNode("a", BtStatus.Running, BtStatus.Success);
            var second = new StubNode("b", BtStatus.Success);

            var tree = new BtSequence(first, second);
            var context = Context();

            Assert.AreEqual(BtStatus.Running, tree.Tick(context));
            Assert.AreEqual(BtStatus.Success, tree.Tick(context));

            // في الدورة الثانية: a يعيد Success ثم b ينفَّذ → التسلسل ينجح
            // دون إعادة a من جديد (لو أعاده لتوقفنا في Running ذرة أخرى).
            Assert.AreEqual(1, second.TickCount);
        }

        /// <summary>فشل أي ابن يُعيد التسلسل إلى البداية.</summary>
        [Test]
        public void Sequence_FailureResetsToStart()
        {
            var first = new StubNode("a", BtStatus.Success, BtStatus.Success);
            var second = new StubNode("b", BtStatus.Failure, BtStatus.Success);

            var tree = new BtSequence(first, second);
            var context = Context();

            tree.Tick(context);              // a ✓ ثم b ✗
            int afterFail = first.TickCount;

            tree.Tick(context);              // يجب أن يعيد a

            Assert.Greater(first.TickCount, afterFail);
        }

        // ═══════════════════════ Inverter ═══════════════════════

        /// <summary>المُزيِّن يقلب النتيجة.</summary>
        [Test]
        public void Inverter_FlipsSuccessAndFailure()
        {
            var context = Context();

            Assert.AreEqual(BtStatus.Failure,
                new BtInverter(new StubNode("s", BtStatus.Success)).Tick(context));

            Assert.AreEqual(BtStatus.Success,
                new BtInverter(new StubNode("f", BtStatus.Failure)).Tick(context));
        }

        /// <summary>المُزيِّن يمرّر Running بلا قلب.</summary>
        [Test]
        public void Inverter_PassesRunningThrough()
        {
            Assert.AreEqual(BtStatus.Running,
                new BtInverter(new StubNode("r", BtStatus.Running)).Tick(Context()));
        }

        // ═══════════════════════ Cooldown ═══════════════════════

        /// <summary>عدّاد التهدئة يمنع التنفيذ المتكرر قبل انقضاء المدة.</summary>
        [Test]
        public void Cooldown_BlocksUntilElapsed()
        {
            var child = new StubNode("child", BtStatus.Success);
            var cooldown = new BtCooldown("test", 10f, child);
            var context = Context();

            context.TimeSeconds = 0f;
            Assert.AreEqual(BtStatus.Success, cooldown.Tick(context));

            context.TimeSeconds = 5f;
            Assert.AreEqual(BtStatus.Failure, cooldown.Tick(context),
                "العدّاد سمح بالتنفيذ بعد 5 ثوانٍ رغم أن المدة 10");

            context.TimeSeconds = 11f;
            Assert.AreEqual(BtStatus.Success, cooldown.Tick(context));
        }

        /// <summary>عدّاد التهدئة بمدة صفر لا يحجب شيئًا.</summary>
        [Test]
        public void Cooldown_ZeroSeconds_AlwaysAllows()
        {
            var cooldown = new BtCooldown("zero", 0f, new StubNode("c", BtStatus.Success));
            var context = Context();

            for (int i = 0; i < 5; i++)
            {
                context.TimeSeconds = i * 0.1f;
                Assert.AreEqual(BtStatus.Success, cooldown.Tick(context));
            }
        }

        /// <summary>عدّاد التهدئة بمدة سالبة يُرفض عند البناء.</summary>
        [Test]
        public void Cooldown_NegativeDuration_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new BtCooldown("bad", -1f, new StubNode("c", BtStatus.Success)));
        }

        /// <summary>عدّاد التهدئة بمفتاح فارغ يُرفض.</summary>
        [Test]
        public void Cooldown_EmptyKey_Throws()
        {
            Assert.Throws<ArgumentException>(
                () => new BtCooldown("", 1f, new StubNode("c", BtStatus.Success)));
        }

        // ═══════════════════════ Blackboard ═══════════════════════

        /// <summary>البلاك بورد يُخزّن ويقرأ الأعداد والمعرّفات.</summary>
        [Test]
        public void Blackboard_StoresAndReads()
        {
            var bb = new BtBlackboard();

            bb.SetNumber("speed", 3.5f);
            bb.SetUnitId("target", 42);

            Assert.AreEqual(3.5f, bb.GetNumber("speed"), 1e-5f);
            Assert.AreEqual(42, bb.GetUnitId("target"));
        }

        /// <summary>المفتاح الغائب يُرجع القيمة البديلة لا صفرًا دائمًا.</summary>
        [Test]
        public void Blackboard_MissingKey_ReturnsFallback()
        {
            var bb = new BtBlackboard();

            Assert.AreEqual(7.5f, bb.GetNumber("missing", 7.5f), 1e-5f);
            Assert.AreEqual(-1, bb.GetUnitId("missing"));
        }

        /// <summary>المسح يُزيل كل المفاتيح.</summary>
        [Test]
        public void Blackboard_ClearRemovesAll()
        {
            var bb = new BtBlackboard();
            bb.SetNumber("a", 1f);
            bb.SetUnitId("b", 2);

            bb.Clear();

            Assert.AreEqual(0f, bb.GetNumber("a", 0f), 1e-5f);
            Assert.AreEqual(-1, bb.GetUnitId("b"));
        }

        // ═══════════════════════ Tree depth ═══════════════════════

        /// <summary>
        /// الشجرة المبنية للوحدة لا تتجاوز عمقًا معقولًا. شجرة عميقة جدًا
        /// تُشير إلى تداخل تسلسلات لم يُقصَد وتُبطئ كل تقييم.
        /// </summary>
        [Test]
        public void UnitTree_HasReasonableNodeCount()
        {
            BtNode tree = UnitBehaviorTree.Build();

            // 7 فروع، كل فرع شرط + ورقة = 14 ورقة + 7 مُحدِّد/تسلسل ≈ 22–30 عقدة.
            Assert.That(tree.NodeCount, Is.InRange(15, 40),
                $"عدد العقد {tree.NodeCount} خارج المدى المتوقع — راجع البنية");
        }

        /// <summary>إعادة الضبط تُعيد الشجرة إلى حالتها الابتدائية.</summary>
        [Test]
        public void Reset_RestartsTree()
        {
            var first = new StubNode("a", BtStatus.Running);
            var tree = new BtSequence(first, new StubNode("b", BtStatus.Success));
            var context = Context();

            tree.Tick(context);
            tree.Reset();
            tree.Tick(context);

            Assert.AreEqual(2, first.TickCount, "إعادة الضبط لم تُعِد المؤشر");
        }
    }
}

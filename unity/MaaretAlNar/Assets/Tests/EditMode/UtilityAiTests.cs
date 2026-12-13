using System.Collections.Generic;
using MaN.Domain.Definitions;
using MaN.Simulation.Ai;
using NUnit.Framework;

namespace MaN.Tests.EditMode
{
    /// <summary>
    /// اختبارات Utility AI: المعادلة والعتبة (Hysteresis).
    ///
    /// العتبة هي أهم ما يُختبر هنا: بلا عتبة، سلوكان بفائدتين 0.51 و0.49
    /// يتناوبان كل نصف ثانية فتبدو الوحدة مصابة بالهلع. هذا ليس تحسينًا
    /// بل شرط لسلوك عقلاني.
    /// </summary>
    public sealed class UtilityAiTests
    {
        private static BtContext Context(IAiUnitView self = null)
        {
            var unit = self ?? new FakeUnit { Id = 1 };
            return new BtContext(unit, new List<IAiUnitView> { unit }, new BtBlackboard());
        }

        /// <summary>سلوك بفائدة ثابتة (لمراجعة العتبة).</summary>
        private static UtilityBehavior Constant(string name, BehavioralIntent kind, float value)
        {
            return new UtilityBehavior(name, kind,
                _ => new[] { new UtilityFactor("ثابت", 1f, value) });
        }

        // ═══════════════════ المعادلة ═══════════════════

        /// <summary>الفائدة = مجموع (القيمة × الوزن).</summary>
        [Test]
        public void Evaluate_SumsFactorContributions()
        {
            var behavior = new UtilityBehavior("اختبار", BehavioralIntent.Engage,
                _ => new[]
                {
                    new UtilityFactor("أ", 0.5f, 2f),   // 1.0
                    new UtilityFactor("ب", 0.25f, 4f)   // 1.0
                });

            Assert.AreEqual(2f, behavior.Evaluate(Context()), 1e-4f);
        }

        /// <summary>العامل ذو الوزن السالب يُخفّض الفائدة (عقوبة).</summary>
        [Test]
        public void Evaluate_NegativeWeight_Reduces()
        {
            var behavior = new UtilityBehavior("عقوبة", BehavioralIntent.Advance,
                _ => new[]
                {
                    new UtilityFactor("مكافأة", 1f, 1f),
                    new UtilityFactor("عقوبة", 1f, -0.6f)
                });

            Assert.AreEqual(0.4f, behavior.Evaluate(Context()), 1e-4f);
        }

        /// <summary>القيم تُطبَّع إلى [0,1] — قيمة 5 لا تعطي وزنًا مضاعفًا.</summary>
        [Test]
        public void Factor_ValueIsClampedToOne()
        {
            var factor = new UtilityFactor("مفرط", 5f, 1f);

            Assert.AreEqual(1f, factor.Value, 1e-5f);
            Assert.AreEqual(1f, factor.Contribution, 1e-5f);
        }

        /// <summary>القيمة السالبة تُطبَّع إلى صفر لا إلى سالب.</summary>
        [Test]
        public void Factor_NegativeValueClampsToZero()
        {
            Assert.AreEqual(0f, new UtilityFactor("سالب", -3f, 1f).Value, 1e-5f);
        }

        /// <summary>التفسير يذكر كل العوامل (للشفافية).</summary>
        [Test]
        public void Explain_ListsAllFactors()
        {
            var behavior = new UtilityBehavior("تفسير", BehavioralIntent.Engage,
                _ => new[]
                {
                    new UtilityFactor("خطر", 0.8f, 1.5f),
                    new UtilityFactor("ذخيرة", 0.2f, 1f)
                });

            string text = behavior.Explain(Context());

            Assert.That(text, Does.Contain("خطر"));
            Assert.That(text, Does.Contain("ذخيرة"));
            Assert.That(text, Does.Contain("="));
        }

        // ═══════════════════ الاختيار والعتبة ═══════════════════

        /// <summary>يختار الأعلى فائدة.</summary>
        [Test]
        public void Choose_PicksHighestUtility()
        {
            var ai = new UtilityAi(new[]
            {
                Constant("ضعيف", BehavioralIntent.Observe, 0.5f),
                Constant("قوي", BehavioralIntent.Engage, 3f),
                Constant("متوسط", BehavioralIntent.Advance, 1.5f)
            });

            Assert.AreEqual(BehavioralIntent.Engage, ai.Choose(Context(), BehavioralIntent.Idle, out _));
        }

        /// <summary>
        /// **حرج:** فرق صغير لا يستدعي تغيير السلوك (منع الرفرفة).
        ///
        /// أفضل سلوك 2.05، الحالي 2.00، العتبة 0.15 ← يبقى على الحالي.
        /// </summary>
        [Test]
        public void Choose_SmallGain_KeepsCurrentBehavior()
        {
            var ai = new UtilityAi(new[]
            {
                Constant("الحالي", BehavioralIntent.Hold, 2.0f),
                Constant("أفضل قليلًا", BehavioralIntent.Advance, 2.05f)
            }, hysteresis: 0.15f);

            BehavioralIntent chosen = ai.Choose(Context(), BehavioralIntent.Hold, out string why);

            Assert.AreEqual(BehavioralIntent.Hold, chosen, "غيّر السلوك لفرق 0.05 < عتبة 0.15");
            Assert.That(why, Does.Contain("بقي"), "التفسير لا يوضّح سبب البقاء");
        }

        /// <summary>فرق كبير يستدعي التغيير فعلًا.</summary>
        [Test]
        public void Choose_LargeGain_SwitchesBehavior()
        {
            var ai = new UtilityAi(new[]
            {
                Constant("الحالي", BehavioralIntent.Hold, 1.0f),
                Constant("أفضل بكثير", BehavioralIntent.Retreat, 3.0f)
            }, hysteresis: 0.15f);

            Assert.AreEqual(BehavioralIntent.Retreat,
                ai.Choose(Context(), BehavioralIntent.Hold, out _));
        }

        /// <summary>بيانات رتبة مرتّبة تنازليًا (للتشخيص).</summary>
        [Test]
        public void Rank_ReturnsSortedDescending()
        {
            var ai = new UtilityAi(new[]
            {
                Constant("منخفض", BehavioralIntent.Observe, 0.2f),
                Constant("مرتفع", BehavioralIntent.Engage, 2f),
                Constant("متوسط", BehavioralIntent.Advance, 1f)
            });

            var ranked = ai.Rank(Context());

            Assert.AreEqual(3, ranked.Length);
            Assert.AreEqual("مرتفع", ranked[0].Name);
            Assert.AreEqual("متوسط", ranked[1].Name);
            Assert.AreEqual("منخفض", ranked[2].Name);
        }

        /// <summary>محرّك بلا سلوكيات يُرفض.</summary>
        [Test]
        public void Constructor_NoBehaviors_Throws()
        {
            Assert.Throws<System.ArgumentException>(() => new UtilityAi(new UtilityBehavior[0]));
        }

        /// <summary>عتبة سالبة تُرفض.</summary>
        [Test]
        public void Constructor_NegativeHysteresis_Throws()
        {
            Assert.Throws<System.ArgumentOutOfRangeException>(
                () => new UtilityAi(new[] { Constant("أ", BehavioralIntent.Engage, 1f) }, -1f));
        }

        /// <summary>
        /// 500 اختيار متتالٍ على نفس السلوك الحالي لا يُنتج تبذيرات.
        /// هذا اختبار استقرار (Hysteresis تعمل عبر دورات متعددة لا مرة واحدة).
        /// </summary>
        [Test]
        public void Choose_OverManyCycles_DoesNotOscillate()
        {
            var ai = new UtilityAi(new[]
            {
                Constant("أ", BehavioralIntent.Hold, 1.00f),
                Constant("ب", BehavioralIntent.Advance, 1.08f)
            }, hysteresis: 0.15f);

            var context = Context();
            BehavioralIntent current = BehavioralIntent.Hold;
            int switches = 0;

            for (int i = 0; i < 500; i++)
            {
                BehavioralIntent next = ai.Choose(context, current, out _);
                if (next != current) switches++;
                current = next;
            }

            Assert.AreEqual(0, switches,
                $"تبدّل السلوك {switches} مرة في 500 دورة — رفرفة");
        }
    }
}

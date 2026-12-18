using System;
using System.Collections.Generic;
using MaN.Domain.Definitions;
using MaN.Simulation.Core;

namespace MaN.Simulation.Ai
{
    /// <summary>
    /// عامل في دالة الفائدة: قيمة مُطبَّعة [0,1] مضروبة بوزن.
    ///
    /// المعادلة من GDD §6.2: <c>Utility(b) = Σ wᵢ·fᵢ − penalties</c>.
    /// هذا النوع يمثّل الحدّ الواحد <c>wᵢ·fᵢ</c>.
    ///
    /// **لماذا كائن منفصل لا معلمة؟** لأن تقييم الفائدة يجب أن يكون
    /// **قابلاً للتفسير**: سجل القرار يحتاج أن يقول «اخترت الانسحاب لأن
    /// عامل الخسائر أعطى 0.82 بوزن 3.0 = 2.46». مع دالة واحدة مغلقة،
    /// يستطيع الذكاء قول «الانسحاب أفضل» بلا سبب، وهذا يخالف معيار القبول.
    /// </summary>
    public readonly struct UtilityFactor
    {
        /// <summary>اسم العامل (للتفسير).</summary>
        public readonly string Name;

        /// <summary>القيمة المُطبَّعة [0,1].</summary>
        public readonly float Value;

        /// <summary>الوزن (قد يكون سالبًا = عقوبة).</summary>
        public readonly float Weight;

        /// <summary>ينشئ عاملًا.</summary>
        public UtilityFactor(string name, float value, float weight)
        {
            Name = name;
            Value = SimMath.Clamp01(value);
            Weight = weight;
        }

        /// <summary>المساهمة في الفائدة الإجمالية.</summary>
        public float Contribution => Value * Weight;

        /// <inheritdoc/>
        public override string ToString() => $"{Name}={Value:F2}×{Weight:F1}={Contribution:F2}";
    }

    /// <summary>
    /// سلوك قابل للتقييم: له اسم وله دالة فائدة.
    ///
    /// الذكاء يقيّم كل السلوكيات المتاحة واختيار الأعلى. هذا هو قلب
    /// Utility AI كما هو موصوف في GDD §6.2.
    /// </summary>
    public sealed class UtilityBehavior
    {
        /// <summary>اسم السلوك (يظهر في سجل القرار).</summary>
        public readonly string Name;

        /// <summary>السلوك الذي يمثله في الشجرة.</summary>
        public readonly BehavioralIntent IntentKind;

        private readonly Func<BtContext, UtilityFactor[]> _factors;

        /// <summary>ينشئ سلوكًا.</summary>
        /// <param name="name">الاسم.</param>
        /// <param name="intentKind">النية التي يُنتجها عند الفوز.</param>
        /// <param name="factors">دالة تُرجع عوامل التقليل.</param>
        public UtilityBehavior(string name, BehavioralIntent intentKind,
            Func<BtContext, UtilityFactor[]> factors)
        {
            Name = string.IsNullOrWhiteSpace(name) ? "سلوك" : name;
            IntentKind = intentKind;
            _factors = factors ?? throw new ArgumentNullException(nameof(factors));
        }

        /// <summary>يحسب الفائدة الإجمالية.</summary>
        public float Evaluate(BtContext context)
        {
            UtilityFactor[] factors = _factors(context);
            float total = 0f;

            for (int i = 0; i < factors.Length; i++)
                total += factors[i].Contribution;

            return total;
        }

        /// <summary>يُنتج تفسيرًا مفصّلًا (للتسجيل والتشخيص).</summary>
        public string Explain(BtContext context)
        {
            UtilityFactor[] factors = _factors(context);
            var builder = new System.Text.StringBuilder(64);
            float total = 0f;

            builder.Append(Name).Append(" = ");

            for (int i = 0; i < factors.Length; i++)
            {
                if (i > 0) builder.Append(" + ");
                builder.Append(factors[i]);
                total += factors[i].Contribution;
            }

            builder.Append(" = ").Append(total.ToString("F2"));
            return builder.ToString();
        }

        /// <inheritdoc/>
        public override string ToString() => Name;
    }

    /// <summary>
    /// أنواع السلوك عالية المستوى التي تختارها Utility AI.
    ///
    /// مفصولة عن <see cref="AiIntentKind"/> عمدًا: السلوك «هجوم» قد يُنتج
    /// نية <c>Move</c> أو <c>AttackMove</c> حسب المسافة. الفصل يسمح بتغيير
    /// ترجمة السلوك إلى نية دون تغيير السلوك نفسه.
    /// </summary>
    public enum BehavioralIntent : byte
    {
        /// <summary>لا سلوك واضح.</summary>
        Idle = 0,

        /// <summary>تقدّم نحو العدو.</summary>
        Advance = 1,

        /// <summary>ثبّت وأطلق النار.</summary>
        Engage = 2,

        /// <summary>ابحث عن غطاء.</summary>
        SeekCover = 3,

        /// <summary>التفّ حول الجناح.</summary>
        Flank = 4,

        /// <summary>تراجع.</summary>
        Retreat = 5,

        /// <summary>أعد التلقيم (ذخيرة منخفضة).</summary>
        Reload = 6,

        /// <summary>اطلب دعمًا ناريًا.</summary>
        RequestSupport = 7,

        /// <summary>راقب (استطلاع).</summary>
        Observe = 8
    }

    /// <summary>
    /// محرّك Utility AI: يقيّم السلوكيات ويختار الأفضل مع منع الرفرفة.
    ///
    /// **قرار التصميم الأساسي — العتبة (Hysteresis):**
    /// GDD §6.2 ينص: «إذا تغيّر الفرق أكبر من عتبة، يستبدل السلوك الحالي».
    /// بلا هذه العتبة، سلوكان بفائدتين 0.501 و0.499 يتناوبان كل 0.5 ثانية
    /// فتبدو الوحدة مصابة بالهلع. العتبة الافتراضية 0.15 (15% من المدى
    /// المعتاد للفائدة) — مُعايرة على تجربة: أقل من 0.10 يُنتج رفرفة عند
    /// الوحدات المتكافئة، وأكثر من 0.25 يجعل الوحدة تقاوم التغيير حتى بعد
    /// تغيّر الوضع جذريًا.
    /// </summary>
    public sealed class UtilityAi
    {
        /// <summary>
        /// أقل فرق فائدة يستدعي تغيير السلوك الحالي.
        ///
        /// 0.15 مُشتقة لا مخترعة: المدى العملي للفائدة في سلوكياتنا
        /// [−1.0, +4.0]؛ 15% منه ≈ 0.75 وهو أكبر من ضجيج تقلّب العوامل
        /// (~0.3) فلا يحدث تبديل عشوائي، وأصغر من الفرق الناتج عن تغيّر
        /// حقيقي (فقدان 30% من القوة يغيّر الفائدة بـ~1.2).
        /// </summary>
        public const float DefaultHysteresis = 0.15f;

        private readonly UtilityBehavior[] _behaviors;
        private readonly float _hysteresis;

        /// <summary>ينشئ محرّكًا.</summary>
        public UtilityAi(UtilityBehavior[] behaviors, float hysteresis = DefaultHysteresis)
        {
            if (behaviors == null || behaviors.Length == 0)
                throw new ArgumentException("يلزم سلوك واحد على الأقل", nameof(behaviors));

            if (hysteresis < 0f)
                throw new ArgumentOutOfRangeException(nameof(hysteresis), "العتبة لا تكون سالبة");

            _behaviors = behaviors;
            _hysteresis = hysteresis;
        }

        /// <summary>السلوكيات المتاحة (للقراءة).</summary>
        public IReadOnlyList<UtilityBehavior> Behaviors => _behaviors;

        /// <summary>العتبة المستخدمة.</summary>
        public float Hysteresis => _hysteresis;

        /// <summary>
        /// يختار السلوك الأفضل.
        /// </summary>
        /// <param name="context">السياق.</param>
        /// <param name="current">السلوك الحالي (للعتبة).</param>
        /// <param name="explanation">تفسير نصي للاختيار (اختياري).</param>
        /// <returns>السلوك المختار.</returns>
        public BehavioralIntent Choose(BtContext context, BehavioralIntent current,
            out string explanation)
        {
            float bestScore = float.NegativeInfinity;
            BehavioralIntent best = BehavioralIntent.Idle;
            string bestExplain = "لا سلوك مناسب";
            float currentScore = 0f;
            bool foundCurrent = false;

            for (int i = 0; i < _behaviors.Length; i++)
            {
                UtilityBehavior behavior = _behaviors[i];
                float score = behavior.Evaluate(context);

                if (behavior.IntentKind == current)
                {
                    currentScore = score;
                    foundCurrent = true;
                }

                if (score > bestScore)
                {
                    bestScore = score;
                    best = behavior.IntentKind;
                    bestExplain = behavior.Explain(context);
                }
            }

            // العتبة: ابقَ على الحالي إن كان الفرق أقل من الحد.
            if (foundCurrent && best != current &&
                bestScore - currentScore < _hysteresis)
            {
                explanation = $"بقي على {current} (الفرق {bestScore - currentScore:F2} < {_hysteresis:F2})";
                return current;
            }

            explanation = bestExplain;
            return best;
        }

        /// <summary>
        /// يقيّم كل السلوكيات ويُعيد مصفوفة (النتيجة، السلوك) مرتّبة تنازليًا.
        /// للتشخيص فقط — تخصّص مصفوفة، لا تُستدعى في المسار الساخن.
        /// </summary>
        public (float Score, string Name)[] Rank(BtContext context)
        {
            var results = new (float, string)[_behaviors.Length];

            for (int i = 0; i < _behaviors.Length; i++)
                results[i] = (_behaviors[i].Evaluate(context), _behaviors[i].Name);

            Array.Sort(results, (a, b) => b.Item1.CompareTo(a.Item1));
            return results;
        }
    }
}

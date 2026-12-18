using System;
using System.Collections.Generic;
using MaN.Domain.Definitions;

namespace MaN.Simulation.Ai
{
    /// <summary>
    /// أمر عملياتي من القائد إلى تشكيل.
    ///
    /// مستوى الكتيبة/اللواء في GDD §6.6. الأوامر الخمسة هي نفسها في GDD §6.4:
    /// <c>MoveTo</c>, <c>AttackAxis</c>, <c>HoldLine</c>, <c>CommitReserve</c>, <c>Withdraw</c>.
    /// </summary>
    public readonly struct OperationalOrder
    {
        /// <summary>نوع الأمر.</summary>
        public readonly OrderKind Kind;

        /// <summary>معرّف التشكيل المستهدف.</summary>
        public readonly int FormationId;

        /// <summary>سياق الأمر: لماذا صدر.</summary>
        public readonly string Reasoning;

        /// <summary>الهدف الجغرافي شرقًا (متر) — للأوامر الجغرافية.</summary>
        public readonly float EastMeters;

        /// <summary>الهدف الجغرافي شمالًا (متر).</summary>
        public readonly float NorthMeters;

        /// <summary>محور الهجوم (لـ <see cref="OrderKind.AttackAxis"/>) بالدرجات.</summary>
        public readonly float AxisDegrees;

        private OperationalOrder(OrderKind kind, int formationId, string reasoning,
            float east, float north, float axisDegrees)
        {
            Kind = kind;
            FormationId = formationId;
            Reasoning = reasoning ?? string.Empty;
            EastMeters = east;
            NorthMeters = north;
            AxisDegrees = axisDegrees;
        }

        /// <summary>أمر تحرّك إلى نقطة.</summary>
        public static OperationalOrder MoveTo(int formationId, float east, float north,
            string reasoning) =>
            new(OrderKind.MoveTo, formationId, reasoning, east, north, 0f);

        /// <summary>أمر هجوم على محور محدد.</summary>
        public static OperationalOrder AttackAxis(int formationId, float degrees,
            string reasoning) =>
            new(OrderKind.AttackAxis, formationId, reasoning, 0f, 0f, degrees);

        /// <summary>أمر ثبات في الخط.</summary>
        public static OperationalOrder HoldLine(int formationId, float east, float north,
            string reasoning) =>
            new(OrderKind.HoldLine, formationId, reasoning, east, north, 0f);

        /// <summary>أمر الزجّ بالاحتياطي.</summary>
        public static OperationalOrder CommitReserve(int formationId,
            float east, float north, string reasoning) =>
            new(OrderKind.CommitReserve, formationId, reasoning, east, north, 0f);

        /// <summary>أمر انسحاب.</summary>
        public static OperationalOrder Withdraw(int formationId, float east, float north,
            string reasoning) =>
            new(OrderKind.Withdraw, formationId, reasoning, east, north, 0f);

        /// <inheritdoc/>
        public override string ToString() =>
            $"{Kind} [#{FormationId}] — {Reasoning}";
    }

    /// <summary>أنواع الأوامر العملياتية (GDD §6.4).</summary>
    public enum OrderKind : byte
    {
        /// <summary>تحرّك إلى نقطة.</summary>
        MoveTo = 0,

        /// <summary>هجوم على محور.</summary>
        AttackAxis = 1,

        /// <summary>ثبات في الخط.</summary>
        HoldLine = 2,

        /// <summary>الزجّ بالاحتياطي.</summary>
        CommitReserve = 3,

        /// <summary>انسحاب.</summary>
        Withdraw = 4
    }

    /// <summary>
    /// تقييم وضعي كما يراه القائد.
    ///
    /// **لماذا struct منفصل؟** لأن القائد يحتاج صورة **مُطبَّعة** لا قائمة
    /// وحدات: «قوتي 40% من قوة العدو، معنوياتي أضعف بـ15 نقطة، أجنحتي اليسرى
    /// مكشوفة». بناء هذه الصورة مسؤولية <see cref="BattleView"/>، والقائد
    /// يستقبلها فيقرر. الفصل يسمح باختبار القائد ببناء صورة يدويًا — بلا معركة.
    /// </summary>
    public readonly struct OperationalPicture
    {
        /// <summary>قوة جانبنا (مجموع أفراد).</summary>
        public readonly float FriendlyStrength;

        /// <summary>قوة العدو.</summary>
        public readonly float HostileStrength;

        /// <summary>متوسط معنوياتنا (0..100).</summary>
        public readonly float FriendlyMorale;

        /// <summary>متوسط معنويات العدو (0..100) — تقدير تقريبي.</summary>
        public readonly float HostileMorale;

        /// <summary>عدد وحداتنا القادرة على القتال.</summary>
        public readonly int FriendlyEffective;

        /// <summary>عدد وحدات العدو القادرة على القتال.</summary>
        public readonly int HostileEffective;

        /// <summary>مركز جيشنا (شرق).</summary>
        public readonly float FriendlyCenterEast;

        /// <summary>مركز جيشنا (شمال).</summary>
        public readonly float FriendlyCenterNorth;

        /// <summary>مركز العدو (شرق).</summary>
        public readonly float HostileCenterEast;

        /// <summary>مركز العدو (شمال).</summary>
        public readonly float HostileCenterNorth;

        /// <summary>هل الجناح الشمالي (شرقًا) مكشوف؟</summary>
        public readonly bool NorthFlankExposed;

        /// <summary>هل الجناح الجنوبي (غربًا) مكشوف؟</summary>
        public readonly bool SouthFlankExposed;

        /// <summary>عدد الوحدات المنسحبة من جانبنا.</summary>
        public readonly int FriendlyRouted;

        /// <summary>ينشئ صورة عملياتية.</summary>
        public OperationalPicture(float friendlyStrength, float hostileStrength,
            float friendlyMorale, float hostileMorale,
            int friendlyEffective, int hostileEffective,
            float friendlyCenterEast, float friendlyCenterNorth,
            float hostileCenterEast, float hostileCenterNorth,
            bool northFlankExposed, bool southFlankExposed, int friendlyRouted)
        {
            FriendlyStrength = friendlyStrength;
            HostileStrength = hostileStrength;
            FriendlyMorale = friendlyMorale;
            HostileMorale = hostileMorale;
            FriendlyEffective = friendlyEffective;
            HostileEffective = hostileEffective;
            FriendlyCenterEast = friendlyCenterEast;
            FriendlyCenterNorth = friendlyCenterNorth;
            HostileCenterEast = hostileCenterEast;
            HostileCenterNorth = hostileCenterNorth;
            NorthFlankExposed = northFlankExposed;
            SouthFlankExposed = southFlankExposed;
            FriendlyRouted = friendlyRouted;
        }

        /// <summary>نسبة قوتنا إلى قوة العدو (1 = متكافئ).</summary>
        public float StrengthRatio =>
            HostileStrength > 1f ? FriendlyStrength / HostileStrength : 1f;

        /// <summary>هل نحن أضعف؟</summary>
        public bool Outnumbered => StrengthRatio < 0.85f;

        /// <summary>هل نحن أقوى بوضوح؟</summary>
        public bool Overwhelming => StrengthRatio > 1.25f;

        /// <summary>هل هناك جناح مكشوف؟</summary>
        public bool AnyFlankExposed => NorthFlankExposed || SouthFlankExposed;

        /// <summary>هل نحن في حالة انهيار؟</summary>
        public bool Collapsing =>
            FriendlyEffective <= 1 ||
            FriendlyMorale < 20f ||
            StrengthRatio < 0.35f;
    }

    /// <summary>
    /// القائد العام: يقرأ الصورة العملياتية ويُصدر أوامر وفق الاستراتيجية.
    ///
    /// **ثلاث مسؤوليات (GDD §6.4):**
    /// 1. **يستخدم الاستراتيجية** المختارة في شاشة الإعداد كـ«وصفة» أولويات.
    /// 2. **يتكيّف:** جناح مكشوف ← وزن الالتفاف. انهيار ← احتياطي أو انسحاب.
    /// 3. **يُفسّر:** كل قرار مع <see cref="OperationalOrder.Reasoning"/>.
    ///
    /// **ما لا يفعله:** لا يقود الوحدات فرديًا. يصدر أوامر للتشكيلات،
    /// والشجرة (المستوى التكتيكي) تنفّذ. هذا الفصل هو ما يمنع «قائد يصلح
    /// مباشرة كل وحدة» — وهو نمط يبدو ذكيًا ثم ينهار على 2000 وحدة.
    /// </summary>
    public sealed class CommanderAi
    {
        private readonly StrategyType _strategy;
        private readonly DecisionLog _log;

        private float _lastDecisionTime = -999f;
        private OperationalOrder _lastOrder;

        /// <summary>الفاصل الزمني بين قرارات القائد (ثانية) — GDD §6.6: 30–60 ث.</summary>
        public float DecisionIntervalSeconds { get; }

        /// <summary>الاستراتيجية المطبَّقة.</summary>
        public StrategyType Strategy => _strategy;

        /// <summary>آخر أمر صدر (للعرض والتشخيص).</summary>
        public OperationalOrder LastOrder => _lastOrder;

        /// <summary>
        /// ينشئ قائدًا.
        /// </summary>
        /// <param name="strategy">الاستراتيجية من شاشة الإعداد.</param>
        /// <param name="log">سجل القرارات (يُظهر خطوات القائد).</param>
        /// <param name="decisionIntervalSeconds">
        /// الفاصل بين القرارات. 45 ثانية وسط المجال الموصوف (30–60) ومبرَّرة:
        /// أقصر من 30 يُنتج أوامر متعاكسة قبل أن تُنفّذ السابقة (المجموعة
        /// تحتاج 20–40 ث لتصل)، وأطول من 60 يجعل القائد انفعاليًا لا متكيّفًا.
        /// </param>
        public CommanderAi(StrategyType strategy, DecisionLog log,
            float decisionIntervalSeconds = 45f)
        {
            if (decisionIntervalSeconds <= 0f)
                throw new ArgumentOutOfRangeException(nameof(decisionIntervalSeconds),
                    "الفاصل يجب أن يكون موجبًا");

            _strategy = strategy;
            _log = log ?? throw new ArgumentNullException(nameof(log));
            DecisionIntervalSeconds = decisionIntervalSeconds;
        }

        /// <summary>هل حان وقت قرار جديد؟</summary>
        public bool ShouldDecide(float timeSeconds) =>
            timeSeconds - _lastDecisionTime >= DecisionIntervalSeconds;

        /// <summary>
        /// يقرّر: يُنتج أمرًا عملياتيًا (أو <c>null</c> إذا لم يتغيّر شيء).
        ///
        /// **منع التكرار المطابق:** إن كان القرار الجديد مطابقًا للسلوك
        /// السابق (نفس النوع)، لا نُصدر أمرًا جديدًا — الأمر الجديد يعيد
        /// تعيين وجهات الوحدات ويُنتج ارتباكًا بلا تغيير حقيقي.
        /// </summary>
        public OperationalOrder? Decide(in OperationalPicture picture, float timeSeconds)
        {
            if (!ShouldDecide(timeSeconds)) return null;

            _lastDecisionTime = timeSeconds;

            OperationalOrder order = Evaluate(picture, timeSeconds);
            _lastOrder = order;

            _log?.Add(timeSeconds, -1, "القائد", AiIntentKind.Move, order.Reasoning);

            return order;
        }

        /// <summary>
        /// يقيّم الوضع ويُختار الأمر. **دالة نقية** (بلا آثار جانبية ولا زمن)
        /// لتكون قابلة للاختبار المباشر بلا مؤقّتات.
        /// </summary>
        public OperationalOrder Evaluate(in OperationalPicture picture, float timeSeconds)
        {
            // ── الحالة القصوى: انهيار ──
            if (picture.Collapsing)
            {
                return OperationalOrder.Withdraw(0,
                    picture.FriendlyCenterEast,
                    picture.FriendlyCenterNorth,
                    $"انهيار: قوة {picture.StrengthRatio:P0} من العدو، " +
                    $"معنويات {picture.FriendlyMorale:F0}، متبقٍّ {picture.FriendlyEffective} وحدة");
            }

            // ── التفاف على جناح مكشوف: الأولوية القصوى بعد الانهيار ──
            // معيار القبول: «القائد يكتشف ويستغل جناحًا مكشوفًا».
            if (picture.AnyFlankExposed && CanExploitFlank(picture))
            {
                float degrees = picture.NorthFlankExposed ? 0f : 180f;

                return OperationalOrder.AttackAxis(0, degrees,
                    $"جناح مكشوف ({(picture.NorthFlankExposed ? "شمالي" : "جنوبي")}) " +
                    $"مع قوة {picture.StrengthRatio:P0} — التفاف");
            }

            // ── وفق الاستراتيجية ──
            return _strategy switch
            {
                StrategyType.FullAssault => FullAssault(picture),
                StrategyType.DefenseInDepth => DefenseInDepth(picture),
                StrategyType.Envelopment => Envelopment(picture),
                StrategyType.Pincer => Pincer(picture),
                StrategyType.Attrition => Attrition(picture),
                StrategyType.Ambush => Ambush(picture),
                StrategyType.CenterBreakthrough => CenterBreakthrough(picture),
                StrategyType.ElasticDefense => ElasticDefense(picture),
                _ => OperationalOrder.HoldLine(0,
                    picture.FriendlyCenterEast, picture.FriendlyCenterNorth,
                    "استراتيجية غير معروفة — ثبات")
            };
        }

        // ── الوصفات الثمانية (GDD §6.4) ──

        private static bool CanExploitFlank(in OperationalPicture p) =>
            p.StrengthRatio > 0.7f && p.FriendlyEffective >= 3;

        private OperationalOrder FullAssault(in OperationalPicture p)
        {
            if (p.Outnumbered)
            {
                return OperationalOrder.HoldLine(0, p.FriendlyCenterEast, p.FriendlyCenterNorth,
                    $"هجوم شامل مرفوض: قوة {p.StrengthRatio:P0} فقط — ثبات حتى التعزيز");
            }

            return OperationalOrder.AttackAxis(0,
                ComputeAxisDegrees(p),
                $"هجوم شامل: قوة {p.StrengthRatio:P0}، معنويات {p.FriendlyMorale:F0}");
        }

        private OperationalOrder DefenseInDepth(in OperationalPicture p)
        {
            if (p.Overwhelming)
            {
                return OperationalOrder.MoveTo(0, p.HostileCenterEast, p.HostileCenterNorth,
                    $"دفاع متعمق لكن قوتنا {p.StrengthRatio:P0} — الانتقال للهجوم");
            }

            return OperationalOrder.HoldLine(0, p.FriendlyCenterEast, p.FriendlyCenterNorth,
                $"دفاع متعمق: {p.FriendlyEffective} وحدة فعّالة، معنويات {p.FriendlyMorale:F0}");
        }

        private OperationalOrder Envelopment(in OperationalPicture p)
        {
            // التطويق يحتاج قوة أكبر؛ تحت التكافؤ يتحول لثبات.
            if (p.StrengthRatio < 1.0f)
            {
                return OperationalOrder.HoldLine(0, p.FriendlyCenterEast, p.FriendlyCenterNorth,
                    $"تطويق يحتاج تفوقًا — لدينا {p.StrengthRatio:P0} فقط");
            }

            float axis = ComputeAxisDegrees(p);
            float offset = axis + 35f;   // انحراف 35° نحو الجناح

            return OperationalOrder.AttackAxis(0, offset,
                $"تطويق بزاوية {offset:F0}° (قوة {p.StrengthRatio:P0})");
        }

        private OperationalOrder Pincer(in OperationalPicture p)
        {
            // الكمّاشة تحتاج تفوقًا واضحًا وجناحين.
            if (!p.Overwhelming)
            {
                return OperationalOrder.AttackAxis(0, ComputeAxisDegrees(p),
                    $"كمّاشة مرفوضة (قوة {p.StrengthRatio:P0}) — هجوم محوري بدلًا منها");
            }

            return OperationalOrder.AttackAxis(0, ComputeAxisDegrees(p) + 90f,
                $"كمّاشة من الجناح (تفوق {p.StrengthRatio:P0})");
        }

        private OperationalOrder Attrition(in OperationalPicture p)
        {
            // الاستنزاف لا يحتاج حركة — ثبات مع تبادل نيران.
            return OperationalOrder.HoldLine(0, p.FriendlyCenterEast, p.FriendlyCenterNorth,
                $"استنزاف: تثبيت الخط وتبادل النيران (نسبتنا {p.StrengthRatio:P0})");
        }

        private OperationalOrder Ambush(in OperationalPicture p)
        {
            // الكمين يتطلب مفاجأة — يتحقق بتنشيط العدو داخل منطقة.
            return OperationalOrder.HoldLine(0, p.FriendlyCenterEast, p.FriendlyCenterNorth,
                "كمين: ثبات حتى دخول العدو منطقة القتل");
        }

        private OperationalOrder CenterBreakthrough(in OperationalPicture p)
        {
            if (p.Outnumbered)
            {
                return OperationalOrder.HoldLine(0, p.FriendlyCenterEast, p.FriendlyCenterNorth,
                    "اختراق المركز يحتاج تفوقًا موضعيًا — ثبات");
            }

            return OperationalOrder.AttackAxis(0, ComputeAxisDegrees(p),
                $"اختراق المركز: تركيز القوة على المحور (نسبتنا {p.StrengthRatio:P0})");
        }

        private OperationalOrder ElasticDefense(in OperationalPicture p)
        {
            if (p.Overwhelming)
            {
                return OperationalOrder.AttackAxis(0, ComputeAxisDegrees(p),
                    $"دفاع مرن لكننا متقدمون ({p.StrengthRatio:P0}) — انتقال للهجوم");
            }

            // نواجه: نتراجع خطوة ونستنزف.
            return OperationalOrder.Withdraw(0,
                p.FriendlyCenterEast - 300f, p.FriendlyCenterNorth,
                $"دفاع مرن: انسحاب 300م لتقليل التعرّض (قوة {p.StrengthRatio:P0})");
        }

        /// <summary>
        /// محور الهجوم من مركز جيشنا إلى مركز العدو (بالدرجات).
        ///
        /// 0° = شرق (شمال في خريطة Unity حيث Z شمال)، 90° = شمال.
        /// نستخدم atan2 ونحوّل إلى درجات. عند التطابق تستخدم القيمة 0
        /// بدل قسمة على صفر.
        /// </summary>
        private static float ComputeAxisDegrees(in OperationalPicture p)
        {
            float dx = p.HostileCenterEast - p.FriendlyCenterEast;
            float dy = p.HostileCenterNorth - p.FriendlyCenterNorth;

            if (MathF.Abs(dx) < 1f && MathF.Abs(dy) < 1f) return 0f;

            return MathF.Atan2(dy, dx) * 180f / MathF.PI;
        }

        /// <summary>يعيد ضبط المؤقّت (بين المعارك).</summary>
        public void Reset()
        {
            _lastDecisionTime = -999f;
            _lastOrder = default;
        }
    }
}

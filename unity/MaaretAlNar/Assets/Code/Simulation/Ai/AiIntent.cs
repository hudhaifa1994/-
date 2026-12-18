using System;
using MaN.Domain.Definitions;

namespace MaN.Simulation.Ai
{
    /// <summary>
    /// نية الذكاء: ما تريد الوحدة فعله في هذه الدورة.
    ///
    /// **لماذا struct وليس تعديلاً مباشرًا؟**
    /// ثلاث فوائد ملموسة:
    ///
    /// 1. **قابلية الاختبار:** الشجرة تُنتج نية، والاختبار يتحقق منها بلا
    ///    تشغيل محاكاة — «عند معنويات 15 يجب أن تكون النية <c>Retreat</c>».
    ///
    /// 2. **قابلية التفسير:** كل نية تُسجَّل في <see cref="DecisionLog"/> مع
    ///    السبب، فيستطيع اللاعب رؤية *لماذا* تحركت وحدة (معيار القبول).
    ///
    /// 3. **الأمان:** الشجرة لا تستطيع إفراغ قوة وحدة أو تغيير جانبها —
    ///    أخطر ما تنتجه نية هو أمر حركة أو تغيير هدف.
    ///
    /// **صفر تخصيص:** struct بحجم 24 بايت، يُعاد استخدامه لكل وحدة.
    /// </summary>
    public readonly struct AiIntent
    {
        /// <summary>نوع النية.</summary>
        public readonly AiIntentKind Kind;

        /// <summary>الهدف المقترح (-1 = لا تغيير).</summary>
        public readonly int TargetUnitId;

        /// <summary>الوجهة شرقًا (متر) — تُقرأ فقط عند <see cref="AiIntentKind.Move"/>.</summary>
        public readonly float DestinationEast;

        /// <summary>الوجهة شمالًا (متر).</summary>
        public readonly float DestinationNorth;

        /// <summary>سبب النية (نص قصير للتسجيل — لا يخصص في المسار الساخن لأنه ثابت).</summary>
        public readonly string Reason;

        private AiIntent(AiIntentKind kind, int targetUnitId,
            float east, float north, string reason)
        {
            Kind = kind;
            TargetUnitId = targetUnitId;
            DestinationEast = east;
            DestinationNorth = north;
            Reason = reason;
        }

        /// <summary>لا تغيير — الوحدة تُكمل سلوكها الحالي.</summary>
        public static AiIntent None => new(AiIntentKind.None, -1, 0f, 0f, "لا تغيير");

        /// <summary>تغيير الهدف إلى وحدة محددة.</summary>
        public static AiIntent Target(int unitId, string reason = "هدف جديد") =>
            new(AiIntentKind.SetTarget, unitId, 0f, 0f, reason);

        /// <summary>تحرّك إلى وجهة (تعني «اترك الموقع واذهب»).</summary>
        public static AiIntent MoveTo(float east, float north, string reason = "تحرّك") =>
            new(AiIntentKind.Move, -1, east, north, reason);

        /// <summary>ثبّت في المكان (توقف وأطلق النار).</summary>
        public static AiIntent Hold(string reason = "ثبات") =>
            new(AiIntentKind.Hold, -1, 0f, 0f, reason);

        /// <summary>تراجع إلى الخلف (اتجاه محدَّد).</summary>
        public static AiIntent Retreat(float east, float north, string reason = "انسحاب") =>
            new(AiIntentKind.Retreat, -1, east, north, reason);

        /// <summary>تقدّم نحو نقطة (هجوم) — تُترجم إلى حركة مع نية هجومية.</summary>
        public static AiIntent AttackMove(float east, float north, string reason = "هجوم متقدم") =>
            new(AiIntentKind.AttackMove, -1, east, north, reason);

        /// <summary>طلب دعم ناري من وحدة أعلى (مدفعية/كتيبة).</summary>
        public static AiIntent CallSupport(int targetUnitId, string reason = "طلب دعم") =>
            new(AiIntentKind.CallSupport, targetUnitId, 0f, 0f, reason);

        /// <summary>هل هذه النية «لا شيء»؟</summary>
        public bool IsNone => Kind == AiIntentKind.None;

        /// <summary>وصف مختصر للنية (للتسجيل).</summary>
        public string Describe() => Kind switch
        {
            AiIntentKind.None => "لا تغيير",
            AiIntentKind.SetTarget => $"استهدف #{TargetUnitId}",
            AiIntentKind.Move => $"تحرّك → ({DestinationEast:F0}E, {DestinationNorth:F0}N)",
            AiIntentKind.AttackMove => $"هجوم → ({DestinationEast:F0}E, {DestinationNorth:F0}N)",
            AiIntentKind.Hold => "ثبات",
            AiIntentKind.Retreat => $"انسحاب → ({DestinationEast:F0}E, {DestinationNorth:F0}N)",
            AiIntentKind.CallSupport => $"طلب دعم على #{TargetUnitId}",
            _ => "?"
        };

        /// <inheritdoc/>
        public override string ToString() => Describe();
    }

    /// <summary>
    /// أنواع النية — كل نوع يقابله تنفيذ واحد في طبقة الربط.
    /// </summary>
    public enum AiIntentKind : byte
    {
        /// <summary>لا تغيير.</summary>
        None = 0,

        /// <summary>تغيير الهدف.</summary>
        SetTarget = 1,

        /// <summary>تحرّك إلى وجهة.</summary>
        Move = 2,

        /// <summary>هجوم متقدم (حركة + نية اشتباك).</summary>
        AttackMove = 3,

        /// <summary>ثبات.</summary>
        Hold = 4,

        /// <summary>انسحاب.</summary>
        Retreat = 5,

        /// <summary>طلب دعم ناري.</summary>
        CallSupport = 6
    }

    /// <summary>
    /// سجل القرارات: **لماذا** فعلت كل وحدة ما فعلته.
    ///
    /// معيار القبول يطلب «قرارات مفسّرة» — وهذا هو تحقيقه. السجل دائري
    /// بحجم ثابت: لا ينمو مع طول المعركة (2000 وحدة × 600 ثانية × 20 هرتز
    /// = 24 مليون قرار؛ تخزينها كلها يستهلك غيغابايتات).
    ///
    /// **السلوك عند الامتلاء:** الكتابة فوق الأقدم (حلقة). هذا يعطي آخر N
    /// قرارًا دائمًا — وهو ما يحتاجه اللاعب في AAR، لا تاريخًا كاملًا.
    /// </summary>
    public sealed class DecisionLog
    {
        /// <summary>سجل قرار واحد.</summary>
        public readonly struct Entry
        {
            /// <summary>الزمن (ثانية).</summary>
            public readonly float TimeSeconds;

            /// <summary>معرّف الوحدة.</summary>
            public readonly int UnitId;

            /// <summary>اسم الوحدة.</summary>
            public readonly string UnitName;

            /// <summary>نوع النية.</summary>
            public readonly AiIntentKind Kind;

            /// <summary>السبب.</summary>
            public readonly string Reason;

            /// <summary>ينشئ سجلًا.</summary>
            public Entry(float timeSeconds, int unitId, string unitName,
                AiIntentKind kind, string reason)
            {
                TimeSeconds = timeSeconds;
                UnitId = unitId;
                UnitName = unitName;
                Kind = kind;
                Reason = reason;
            }

            /// <inheritdoc/>
            public override string ToString() =>
                $"[{TimeSeconds:F1}s] {UnitName}: {Kind} — {Reason}";
        }

        private readonly Entry[] _entries;
        private int _next;
        private int _count;

        /// <summary>أقصى عدد قرارات محفوظة.</summary>
        public readonly int Capacity;

        /// <summary>ينشئ سجلًا بسعة محددة.</summary>
        public DecisionLog(int capacity = 512)
        {
            if (capacity <= 0)
                throw new ArgumentOutOfRangeException(nameof(capacity), "السعة يجب أن تكون موجبة");

            Capacity = capacity;
            _entries = new Entry[capacity];
        }

        /// <summary>عدد القرارات المخزَّنة حاليًا.</summary>
        public int Count => _count;

        /// <summary>هل امتلأ السجل (بدأ الكتابة فوق بيانات قديمة)؟</summary>
        public bool IsFull => _count >= Capacity;

        /// <summary>
        /// يسجّل قرارًا. تقييم «هل هو قرار جديد؟» مسؤولية المستدعي —
        /// نسجّل كل تغيير نية فقط، لا كل tick (وإلا امتلأ السجل في 25 ثانية).
        /// </summary>
        public void Add(float timeSeconds, int unitId, string unitName,
            AiIntentKind kind, string reason)
        {
            _entries[_next] = new Entry(timeSeconds, unitId, unitName, kind, reason);
            _next = (_next + 1) % Capacity;
            if (_count < Capacity) _count++;
        }

        /// <summary>يقرأ قرارًا بالترتيب الزمني (0 = الأقدم المخزَّن).</summary>
        public Entry this[int index]
        {
            get
            {
                if ((uint)index >= (uint)_count)
                    throw new ArgumentOutOfRangeException(nameof(index));

                int start = _count == Capacity ? _next : 0;
                return _entries[(start + index) % Capacity];
            }
        }

        /// <summary>آخر قرار لوحدة محددة، أو null.</summary>
        public Entry? LastFor(int unitId)
        {
            for (int i = _count - 1; i >= 0; i--)
            {
                Entry e = this[i];
                if (e.UnitId == unitId) return e;
            }

            return null;
        }

        /// <summary>يمسح السجل.</summary>
        public void Clear()
        {
            Array.Clear(_entries, 0, _entries.Length);
            _next = 0;
            _count = 0;
        }

        /// <summary>يُنتج تقريرًا نصيًا لآخر <paramref name="maxLines"/> قرارًا.</summary>
        public string BuildReport(int maxLines = 20)
        {
            if (_count == 0) return "لا قرارات بعد.";

            int count = Math.Min(maxLines, _count);
            var builder = new System.Text.StringBuilder(count * 64);

            for (int i = _count - count; i < _count; i++)
                builder.AppendLine(this[i].ToString());

            return builder.ToString();
        }
    }
}

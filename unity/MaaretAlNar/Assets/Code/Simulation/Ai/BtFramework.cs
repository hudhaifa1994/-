using System;
using System.Collections.Generic;

namespace MaN.Simulation.Ai
{
    /// <summary>
    /// نتيجة عقدة سلوك في شجرة السلوك.
    ///
    /// ثلاث حالات لا اثنتان: العقدة التي «تعمل» الآن (Running) ليست نجحت ولا
    /// فشلت — وهي الفرق بين شجرة تُعيد التقييم كل إطار وشجرة تتذكر موقعها.
    /// إسقاط Running إلى Success يُنتج وحدات تبدأ الفعل من جديد كل استدعاء
    /// (رفرفة لا نهائية)، وإسقاطه إلى Failure يُنتج وحدات عالقة.
    /// </summary>
    public enum BtStatus : byte
    {
        /// <summary>لم تبدأ أو لم تُقيَّم بعد.</summary>
        Idle = 0,

        /// <summary>تعمل الآن؛ تُستدعى مرة أخرى في الإطار التالي.</summary>
        Running = 1,

        /// <summary>أنجزت هدفها.</summary>
        Success = 2,

        /// <summary>فشلت؛ على الأب تجربة بديل.</summary>
        Failure = 3
    }

    /// <summary>
    /// الذاكرة المشتركة لشجرة سلوك واحدة (Blackboard).
    ///
    /// الوحدة تحتفظ بـ<see cref="AiState"/> الخاص بها، والشجرة تقرأ منه
    /// وتكتب فيه. الفصل مقصود: الشجرة منطق قابل لإعادة الاستخدام، والحالة
    /// بيانات قابلة للحفظ وإعادة التشغيل (Replay في المرحلة 9).
    ///
    /// التخزين عبر مفاتيح نصية بسيطة مع <c>Dictionary</c> واحدة لكل شجرة —
    /// لا تخصيص heap داخل حلقة الـ tick لأن المفاتيح تُضاف مرة واحدة عند
    /// البناء وتبقى.
    /// </summary>
    public sealed class BtBlackboard
    {
        private readonly Dictionary<string, float> _numbers = new(8);
        private readonly Dictionary<string, int> _ids = new(4);

        /// <summary>يضبط قيمة عددية (يُنشئ المفتاح عند الحاجة).</summary>
        public void SetNumber(string key, float value) => _numbers[key] = value;

        /// <summary>يقرأ قيمة عددية؛ يعيد <paramref name="fallback"/> إن غاب المفتاح.</summary>
        public float GetNumber(string key, float fallback = 0f) =>
            _numbers.TryGetValue(key, out float v) ? v : fallback;

        /// <summary>يضبط معرّف وحدة (هدف، غطاء، قائد...).</summary>
        public void SetUnitId(string key, int value) => _ids[key] = value;

        /// <summary>يقرأ معرّف وحدة؛ يعيد -1 إن غاب.</summary>
        public int GetUnitId(string key) => _ids.TryGetValue(key, out int v) ? v : -1;

        /// <summary>يمسح كل المفاتيح (بين المعارك).</summary>
        public void Clear()
        {
            _numbers.Clear();
            _ids.Clear();
        }
    }

    /// <summary>
    /// السياق المار عبر شجرة السلوك.
    ///
    /// يحوي مرجع الوحدة وقائمة الوحدات الكاملة (للقراءة فقط) والزمن.
    /// **لا يحوي <c>BattleSimulation</c> نفسه** عمدًا: الشجرة تستطيع قراءة
    /// العالم وإصدار «نية» (Intent) لكنها لا تستطيع تعديل المحاكاة مباشرة.
    /// كل تعديل يمر عبر <see cref="AiIntent"/> التي يستهلكها <see cref="AiDirector"/>.
    ///
    /// هذا الفصل يمنع الشجرة من قتل وحدة بإفراغ قوتها، ويجعل كل أثر للذكاء
    /// قابلاً للتسجيل والتفسير في <see cref="DecisionLog"/>.
    /// </summary>
    public sealed class BtContext
    {
        /// <summary>
        /// الوحدة التي تعمل عليها الشجرة.
        ///
        /// **قابل للتبديل** — يُعاد تعيينه لكل وحدة قبل تنفيذ الشجرة، لأن
        /// كائن السياق يُعاد استخدامه لكل الوحدات (تخصيص واحد لا 2000).
        /// </summary>
        public IAiUnitView Self { get; set; }

        /// <summary>كل الوحدات في المعركة (للقراءة فقط).</summary>
        public IReadOnlyList<IAiUnitView> AllUnits { get; }

        /// <summary>الزمن الحالي للمعركة (ثانية).</summary>
        public float TimeSeconds { get; set; }

        /// <summary>الزمن منذ آخر استدعاء (ثانية).</summary>
        public float DeltaSeconds { get; set; }

        /// <summary>الذاكرة المشتركة للشجرة.</summary>
        public BtBlackboard Blackboard { get; private set; }

        /// <summary>
        /// النية التي تملؤها العقد أثناء التنفيذ.
        ///
        /// **لماذا خاصية قابلة للكتابة لا حقلًا للقراءة فقط؟** لأن العقد
        /// تكتب فيها أثناء التنفيذ (`context.Intent = AiIntent.Hold(...)`)،
        /// والسياق نفسه يُعاد استخدامه لكل الوحدات. حقل للقراءة فقط يفرض
        /// إنشاء سياق جديد لكل وحدة = 2000 تخصيص كل 0.5 ثانية.
        /// </summary>
        public AiIntent Intent { get; set; }

        /// <summary>ينشئ سياقًا لوحدة (تُستبدل لاحقًا).</summary>
        public BtContext(IAiUnitView self, IReadOnlyList<IAiUnitView> allUnits,
            BtBlackboard blackboard)
        {
            Self = self;
            AllUnits = allUnits ?? throw new ArgumentNullException(nameof(allUnits));
            Blackboard = blackboard ?? throw new ArgumentNullException(nameof(blackboard));
            Intent = AiIntent.None;
        }

        /// <summary>
        /// يهيّئ السياق لوحدة جديدة قبل التنفيذ.
        /// يُستدعى 2000 مرة في الدورة لكنه لا يُخصّص شيئًا.
        /// </summary>
        public void Prepare(IAiUnitView self, float timeSeconds, float deltaSeconds)
        {
            Self = self;
            TimeSeconds = timeSeconds;
            DeltaSeconds = deltaSeconds;
            Intent = AiIntent.None;
        }

        /// <summary>
        /// يبدّل الذاكرة إلى بلاك بورد وحدة معيّنة.
        ///
        /// **ضروري:** الذاكرة تحوي حالة خاصة بكل وحدة (عدّادات تهدئة، وجهات،
        /// آخر تماس). مشاركة ذاكرة واحدة بين 2000 وحدة تُنتج تعارضًا صامتًا:
        /// عدّاد تهدئة وحدة يمنع أخرى، ووجهة وحدة تُمحى بوجهة أختها.
        /// </summary>
        public void UseBlackboard(BtBlackboard blackboard)
        {
            Blackboard = blackboard ?? throw new ArgumentNullException(nameof(blackboard));
        }
    }

    /// <summary>
    /// عقدة في شجرة السلوك.
    ///
    /// كل عقدة تُنفَّذ عبر <see cref="Tick"/> وتعيد <see cref="BtStatus"/>.
    /// العقدة **لا تحتفظ بحالة داخلية** بقدر الإمكان — الحالة في
    /// <see cref="BtBlackboard"/> — لأن ذلك يجعل الشجرة قابلة للمشاركة بين
    /// وحدات كثيرة بلا نسخ، ويكفي لكل وحدة بلاك بورد صغير.
    ///
    /// الاستثناء الوحيد: العقد المركّبة تحتفظ بمؤشر الابن الحالي، وهذا ضروري
    /// لمعنى <see cref="BtStatus.Running"/>.
    /// </summary>
    public abstract class BtNode
    {
        /// <summary>اسم العقدة (للتسجيل في <see cref="DecisionLog"/>).</summary>
        public abstract string Name { get; }

        /// <summary>ينفّذ العقدة خطوة واحدة.</summary>
        public abstract BtStatus Tick(BtContext context);

        /// <summary>يعيد الشجرة إلى بدايتها (بين المعارك أو بعد اكتمال سلوك).</summary>
        public abstract void Reset();

        /// <summary>عدد العقد في هذا الفرع (للتشخيص ومنع الأشجار العميقة).</summary>
        public virtual int NodeCount => 1;

        /// <inheritdoc/>
        public override string ToString() => Name;
    }

    /// <summary>
    /// عقدة مركّبة: تُنجح عند نجاح **أول** ابن، وتفشل عند فشل كلهم.
    ///
    /// هذا هو «المُحدِّد» (Selector) في أشجار السلوك: جرّب الأول، فإن فشل جرّب
    /// الثاني، وهكذا. تُستخدم لترتيب الأولويات: «إن كان هناك هدف، هاجمه؛
    /// وإلا إن كانت الذخيرة منخفضة، أعد التلقيم؛ وإلا تحرّك نحو الهدف».
    ///
    /// **الالتفاف (wrap):** بعد اكتمال الابن الأخير يعود الاختيار للأول في
    /// الاستدعاء التالي. بلا ذلك تتوقف الشجرة نهائيًا بعد أول دورة.
    /// </summary>
    public sealed class BtSelector : BtNode
    {
        private readonly BtNode[] _children;
        private int _current;

        /// <summary>ينشئ مُحدِّدًا من أبنائه بالترتيب.</summary>
        public BtSelector(params BtNode[] children)
        {
            if (children == null || children.Length == 0)
                throw new ArgumentException("المُحدِّد يحتاج ابنًا واحدًا على الأقل", nameof(children));

            _children = children;
        }

        /// <inheritdoc/>
        public override string Name => "Selector";

        /// <inheritdoc/>
        public override int NodeCount
        {
            get
            {
                int n = 1;
                for (int i = 0; i < _children.Length; i++) n += _children[i].NodeCount;
                return n;
            }
        }

        /// <inheritdoc/>
        public override BtStatus Tick(BtContext context)
        {
            for (int guard = 0; guard < _children.Length; guard++)
            {
                BtStatus status = _children[_current].Tick(context);

                if (status == BtStatus.Running) return BtStatus.Running;

                if (status == BtStatus.Success)
                {
                    // اكتمل الابن: ابدأ من الأول في المرة القادمة.
                    _current = 0;
                    return BtStatus.Success;
                }

                // فشل → جرّب التالي.
                _current++;
                if (_current >= _children.Length) _current = 0;
            }

            // كل الأبناء فشلوا.
            _current = 0;
            return BtStatus.Failure;
        }

        /// <inheritdoc/>
        public override void Reset()
        {
            _current = 0;
            for (int i = 0; i < _children.Length; i++) _children[i].Reset();
        }
    }

    /// <summary>
    /// عقدة مركّبة: تُنجح فقط عند نجاح **كل** أبنائه بالترتيب.
    ///
    /// هذا هو «التسلسل» (Sequence): افعل أ، ثم ب، ثم ج. يُستخدم للسلوكيات
    /// المركّبة: «اقترب إلى المدى، ثم توقّف، ثم أطلق».
    ///
    /// أي فشل لابن يُفشل التسلسل كله ويعيده إلى البداية.
    /// </summary>
    public sealed class BtSequence : BtNode
    {
        private readonly BtNode[] _children;
        private int _current;

        /// <summary>ينشئ تسلسلًا من أبنائه بالترتيب.</summary>
        public BtSequence(params BtNode[] children)
        {
            if (children == null || children.Length == 0)
                throw new ArgumentException("التسلسل يحتاج ابنًا واحدًا على الأقل", nameof(children));

            _children = children;
        }

        /// <inheritdoc/>
        public override string Name => "Sequence";

        /// <inheritdoc/>
        public override int NodeCount
        {
            get
            {
                int n = 1;
                for (int i = 0; i < _children.Length; i++) n += _children[i].NodeCount;
                return n;
            }
        }

        /// <inheritdoc/>
        public override BtStatus Tick(BtContext context)
        {
            while (_current < _children.Length)
            {
                BtStatus status = _children[_current].Tick(context);

                if (status == BtStatus.Running) return BtStatus.Running;

                if (status == BtStatus.Failure)
                {
                    _current = 0;
                    return BtStatus.Failure;
                }

                _current++;
            }

            _current = 0;
            return BtStatus.Success;
        }

        /// <inheritdoc/>
        public override void Reset()
        {
            _current = 0;
            for (int i = 0; i < _children.Length; i++) _children[i].Reset();
        }
    }

    /// <summary>
    /// مُزيِّن: يقلب نجاح الابن إلى فشل والعكس، ويمرّر Running كما هو.
    ///
    /// يُستخدم لعكس الشروط: «إن لم يكن هناك هدف...».
    /// </summary>
    public sealed class BtInverter : BtNode
    {
        private readonly BtNode _child;

        /// <summary>ينشئ مُزيِّنًا حول عقدة.</summary>
        public BtInverter(BtNode child) =>
            _child = child ?? throw new ArgumentNullException(nameof(child));

        /// <inheritdoc/>
        public override string Name => "Inverter";

        /// <inheritdoc/>
        public override int NodeCount => 1 + _child.NodeCount;

        /// <inheritdoc/>
        public override BtStatus Tick(BtContext context)
        {
            BtStatus status = _child.Tick(context);

            return status switch
            {
                BtStatus.Success => BtStatus.Failure,
                BtStatus.Failure => BtStatus.Success,
                _ => status
            };
        }

        /// <inheritdoc/>
        public override void Reset() => _child.Reset();
    }

    /// <summary>
    /// عدّاد تهدئة: يمنع تكرار الفعل بسرعة أكبر من حد أدنى.
    ///
    /// هذا هو الحل المباشر لمشكلة «الرفرفة» (Thrashing): وحدة تنتقل بين
    /// التقدّم والتراجع كل tick لأن الشرطين متقاربان. مع عدّاد زمني، يبقى
    /// القرار ثابتًا لمدة لا تقل عن <see cref="Seconds"/>.
    ///
    /// **التنفيذ بلا حالة في العقدة:** الوقت محفوظ في البلاك بورد تحت مفتاح
    /// مشتق من اسم العقدة، فتشترك الوحدات في كود العقدة وتفترق في الحالة.
    /// </summary>
    public sealed class BtCooldown : BtNode
    {
        private readonly BtNode _child;
        private readonly string _key;

        /// <summary>أقل مدة بين تنفيذين متتاليين (ثانية).</summary>
        public readonly float Seconds;

        /// <summary>ينشئ عدّادًا حول عقدة.</summary>
        /// <param name="key">مفتاح فريد في البلاك بورد.</param>
        /// <param name="seconds">أقل مدة بين تنفيذين.</param>
        /// <param name="child">العقدة المحمية.</param>
        public BtCooldown(string key, float seconds, BtNode child)
        {
            if (string.IsNullOrWhiteSpace(key))
                throw new ArgumentException("المفتاح مطلوب", nameof(key));
            if (seconds < 0f)
                throw new ArgumentOutOfRangeException(nameof(seconds), "المدة لا تكون سالبة");

            _key = "cd:" + key;
            Seconds = seconds;
            _child = child ?? throw new ArgumentNullException(nameof(child));
        }

        /// <inheritdoc/>
        public override string Name => "Cooldown";

        /// <inheritdoc/>
        public override int NodeCount => 1 + _child.NodeCount;

        /// <inheritdoc/>
        public override BtStatus Tick(BtContext context)
        {
            float last = context.Blackboard.GetNumber(_key, -999f);

            if (context.TimeSeconds - last < Seconds)
                return BtStatus.Failure;

            BtStatus status = _child.Tick(context);

            if (status != BtStatus.Running)
                context.Blackboard.SetNumber(_key, context.TimeSeconds);

            return status;
        }

        /// <inheritdoc/>
        public override void Reset() => _child.Reset();
    }

    /// <summary>
    /// شرط بسيط: عقدة بلا أبناء تقيّم دالة.
    ///
    /// تُستخدم كأوراق في المُحدِّد: «هل هناك هدف؟»، «هل الذخيرة منخفضة؟».
    /// </summary>
    public sealed class BtCondition : BtNode
    {
        private readonly Func<BtContext, bool> _predicate;
        private readonly string _name;

        /// <summary>ينشئ شرطًا باسم ودالة.</summary>
        public BtCondition(string name, Func<BtContext, bool> predicate)
        {
            _name = string.IsNullOrWhiteSpace(name) ? "Condition" : name;
            _predicate = predicate ?? throw new ArgumentNullException(nameof(predicate));
        }

        /// <inheritdoc/>
        public override string Name => _name;

        /// <inheritdoc/>
        public override BtStatus Tick(BtContext context) =>
            _predicate(context) ? BtStatus.Success : BtStatus.Failure;

        /// <inheritdoc/>
        public override void Reset() { }
    }

    /// <summary>
    /// ورقة فعل: تنفّذ دالة وتعيد ما تُرجعه.
    ///
    /// هذا هو الجسر بين إطار الشجرة وبين الأفعال الحقيقية. كل ورقة من
    /// الأوراق الاثنتي عشرة في <see cref="UnitBehaviors"/> مبنية عليها.
    ///
    /// **قاعدة صارمة:** الدالة **لا تعدّل المحاكاة**، بل تملأ
    /// <see cref="BtContext.Intent"/> فقط. التطبيق مسؤولية
    /// <see cref="AiDirector"/>.
    /// </summary>
    public sealed class BtAction : BtNode
    {
        private readonly Func<BtContext, BtStatus> _action;
        private readonly string _name;

        /// <summary>ينشئ ورقة فعل.</summary>
        public BtAction(string name, Func<BtContext, BtStatus> action)
        {
            _name = string.IsNullOrWhiteSpace(name) ? "Action" : name;
            _action = action ?? throw new ArgumentNullException(nameof(action));
        }

        /// <inheritdoc/>
        public override string Name => _name;

        /// <inheritdoc/>
        public override BtStatus Tick(BtContext context) => _action(context);

        /// <inheritdoc/>
        public override void Reset() { }
    }
}

using System;
using MaN.Domain.Definitions;
using MaN.Simulation.Battle;
using MaN.Simulation.Combat;

namespace MaN.Simulation.Ai
{
    /// <summary>
    /// واجهة قراءة للوحدة كما تراها شجرة السلوك.
    ///
    /// **لماذا واجهة لا <see cref="BattleUnit"/> مباشرة؟**
    /// لأن الذكاء يجب أن يكون قابلاً للاختبار بلا معركة كاملة: اختبار سلوك
    /// «الانسحاب عند معنويات 15» لا يحتاج بناء 200 وحدة وتشغيل 4000 tick،
    /// بل كائنًا وهميًا يُرجع الأرقام المطلوبة. هذا يقلّل زمن اختبار المرحلة 6
    /// من دقائق إلى أجزاء من الثانية، ويسمح باختبار حالات نادرة (جناح مكشوف،
    /// ذخيرة صفر، قائد مفقود) دون انتظار أن تُنتجها المحاكاة عشوائيًا.
    ///
    /// الواجهة **للقراءة فقط** عمدًا: كل تغيير يمر عبر <see cref="AiIntent"/>.
    /// </summary>
    public interface IAiUnitView
    {
        /// <summary>المعرّف الفريد.</summary>
        int Id { get; }

        /// <summary>الجانب.</summary>
        Affiliation Side { get; }

        /// <summary>الاسم المعروض.</summary>
        string DisplayName { get; }

        /// <summary>الموقع شرقًا (متر).</summary>
        float EastMeters { get; }

        /// <summary>الموقع شمالًا (متر).</summary>
        float NorthMeters { get; }

        /// <summary>الأفراد الأحياء.</summary>
        int Strength { get; }

        /// <summary>الأفراد عند البداية (لحساب نسبة الخسائر).</summary>
        int InitialStrength { get; }

        /// <summary>المعنويات (0..100).</summary>
        float Morale { get; }

        /// <summary>التماسك التنظيمي (0..1).</summary>
        float Cohesion { get; }

        /// <summary>نسبة الذخيرة (0..1).</summary>
        float AmmoRatio { get; }

        /// <summary>التثبيت بالنيران (0..100).</summary>
        float Suppression { get; }

        /// <summary>هل ما زالت قادرة على القتال؟</summary>
        bool IsCombatEffective { get; }

        /// <summary>هل خرجت من القتال (انسحاب أو تدمير)؟</summary>
        bool IsOutOfFight { get; }

        /// <summary>هل هي عنصر قيادة؟</summary>
        bool IsCommandElement { get; }

        /// <summary>معرّف الهدف الحالي (-1 = لا هدف).</summary>
        int TargetUnitId { get; }

        /// <summary>ثقة الكشف في الهدف (0..1).</summary>
        float TargetConfidence { get; }

        /// <summary>هل تملك خط نظر للهدف؟</summary>
        bool HasLineOfSightToTarget { get; }

        /// <summary>هل تحرّكت مؤخرًا؟</summary>
        bool IsMoving { get; }

        /// <summary>المدى الفعّال للسلاح الأساسي (متر).</summary>
        float EffectiveRangeMeters { get; }

        /// <summary>المدى الأقصى للسلاح الأساسي (متر).</summary>
        float MaximumRangeMeters { get; }

        /// <summary>هل تُطلق نارًا الآن؟</summary>
        bool IsFiring { get; }

        /// <summary>سرعة الحركة الحالية (م/ث).</summary>
        float SpeedMps { get; }

        /// <summary>سرعة المشي القصوى (م/ث) — لقياس «هل وصلت».</summary>
        float MaxSpeedMps { get; }

        /// <summary>الدور (مشاة/مدرع/مدفعية...) — لاختيار السلوك.</summary>
        UnitRole Role { get; }

        /// <summary>نسبة الخسائر (0..1).</summary>
        float CasualtyRatio { get; }

        /// <summary>نسبة القوة المتبقية (0..1).</summary>
        float StrengthRatio { get; }

        /// <summary>هل الوحدة في حالة «منسحبة»؟</summary>
        bool IsRouted { get; }

        /// <summary>المسافة الأفقية إلى وحدة أخرى (متر).</summary>
        float DistanceTo(IAiUnitView other);
    }

    /// <summary>
    /// مُهايِئ يحوّل <see cref="BattleUnit"/> إلى <see cref="IAiUnitView"/>.
    ///
    /// هذا هو الرابط الوحيد بين طبقة الذكاء وطبقة المحاكاة. صنفه
    /// <c>readonly struct</c> لأنه يُنشأ لكل وحدة في كل تقييم — تخصيص صف
    /// لكل وحدة في كل tick ينتج مئات الآلاف من الكائنات في الدقيقة
    /// ويستهلك جامع القمامة (وهو مخالف لهدف «no GC allocations في الحالة
    /// المستقرة» في المرحلة 9).
    ///
    /// **تكلفة الصيانة:** كل خاصية جديدة في <see cref="BattleUnit"/> يحتاجها
    /// الذكاء تُضاف هنا فقط — الشجرة لا ترى <see cref="BattleUnit"/> إطلاقًا.
    /// </summary>
    public readonly struct BattleUnitAdapter : IAiUnitView
    {
        private readonly BattleUnit _unit;

        /// <summary>ينشئ مُهايِئًا حول وحدة محاكاة.</summary>
        public BattleUnitAdapter(BattleUnit unit) =>
            _unit = unit ?? throw new ArgumentNullException(nameof(unit));

        /// <summary>الوحدة الأصلية (للوصول من طبقة الربط).</summary>
        public BattleUnit Unit => _unit;

        /// <inheritdoc/>
        public int Id => _unit.Id;

        /// <inheritdoc/>
        public Affiliation Side => _unit.Side;

        /// <inheritdoc/>
        public string DisplayName => _unit.DisplayName;

        /// <inheritdoc/>
        public float EastMeters => _unit.EastMeters;

        /// <inheritdoc/>
        public float NorthMeters => _unit.NorthMeters;

        /// <inheritdoc/>
        public int Strength => _unit.Combat.Strength;

        /// <inheritdoc/>
        public int InitialStrength => _unit.Combat.InitialStrength;

        /// <inheritdoc/>
        public float Morale => _unit.Combat.Morale;

        /// <inheritdoc/>
        public float Cohesion => _unit.Combat.Cohesion;

        /// <inheritdoc/>
        public float AmmoRatio => _unit.Combat.AmmoRatio;

        /// <inheritdoc/>
        public float Suppression => _unit.Combat.Suppression;

        /// <inheritdoc/>
        public bool IsCombatEffective => _unit.Combat.IsCombatEffective;

        /// <inheritdoc/>
        public bool IsOutOfFight => _unit.Combat.IsOutOfFight;

        /// <inheritdoc/>
        public bool IsCommandElement => _unit.IsCommandElement;

        /// <inheritdoc/>
        public int TargetUnitId => _unit.TargetUnitId;

        /// <inheritdoc/>
        public float TargetConfidence => _unit.TargetConfidence;

        /// <inheritdoc/>
        public bool HasLineOfSightToTarget => _unit.HasLineOfSightToTarget;

        /// <inheritdoc/>
        public bool IsMoving => _unit.IsMoving;

        /// <inheritdoc/>
        public float EffectiveRangeMeters => _unit.PrimaryWeapon != null
            ? _unit.PrimaryWeapon.EffectiveRangeMeters
            : 300f;

        /// <inheritdoc/>
        public float MaximumRangeMeters => _unit.PrimaryWeapon != null
            ? _unit.PrimaryWeapon.MaximumRangeMeters
            : 400f;

        /// <inheritdoc/>
        public bool IsFiring => _unit.IsFiring;

        /// <inheritdoc/>
        public float SpeedMps => _unit.SpeedMps;

        /// <inheritdoc/>
        public float MaxSpeedMps => _unit.MaxSpeedMps;

        /// <inheritdoc/>
        public UnitRole Role => _unit.Role;

        /// <inheritdoc/>
        public float CasualtyRatio => _unit.Combat.CasualtyRatio;

        /// <inheritdoc/>
        public float StrengthRatio => InitialStrength > 0
            ? (float)Strength / InitialStrength
            : 0f;

        /// <inheritdoc/>
        public bool IsRouted => _unit.Combat.State == CombatState.UnitState.Routed;

        /// <inheritdoc/>
        public float DistanceTo(IAiUnitView other) => _unit.DistanceTo(other switch
        {
            BattleUnitAdapter adapter => adapter.Unit,
            _ => throw new ArgumentException("مُهايِئ غير متوافق", nameof(other))
        });
    }
}

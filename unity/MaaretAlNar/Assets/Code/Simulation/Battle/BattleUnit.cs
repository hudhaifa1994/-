using System;
using MaN.Domain.Definitions;
using MaN.Simulation.Combat;
using MaN.Simulation.Core;
using MaN.Simulation.Vision;

namespace MaN.Simulation.Battle
{
    /// <summary>
    /// وحدة في المعركة: بيانات ثابتة (من <see cref="UnitTemplate"/>) + حالة متغيرة.
    /// هذا هو الكيان الوحيد الذي «تعرفه» المحاكاة — لا MonoBehaviour، لا GameObject.
    ///
    /// الفصل: <see cref="UnitTemplate"/> تعريف قابل للتحرير في المحرر،
    /// و<see cref="BattleUnit"/> حالة وقت التشغيل. تغيير التصميم لا يمس الحالة.
    /// </summary>
    public sealed class BattleUnit
    {
        // ── الهوية والبيانات الثابتة ──

        /// <summary>معرّف فريد في المعركة (يُستخدم في الأحداث والاستهداف).</summary>
        public int Id { get; }

        /// <summary>الجانب (Friendly/Hostile).</summary>
        public Affiliation Side { get; }

        /// <summary>معرّف القالب المصدر (للتتبع إلى <c>UnitTemplate</c>).</summary>
        public string TemplateId { get; }

        /// <summary>اسم العرض بالعربية.</summary>
        public string DisplayName { get; }

        /// <summary>السلاح الأساسي (قد يكون null لوحدة بلا سلاح).</summary>
        public WeaponDefinition PrimaryWeapon { get; }

        /// <summary>عدد النسخ الفعّالة من السلاح الأساسي (شخص-سلاح).</summary>
        public int WeaponCount { get; }

        public TrainingLevel Training { get; }
        public float VisualRangeMeters { get; }
        /// <summary>نوع الحركة (پائي/مجنزرة/مدولبة/جوية) — يؤثر على الدقة عليه كهدف.</summary>
        public MovementType MovementType { get; }

        /// <summary>هل هذه وحدة قيادة؟ (انقطاعها = خسارة C2)</summary>
        public bool IsCommandElement { get; }

        /// <summary>
        /// الدور التكتيكي (مشاة، مدرع، مدفعية، استطلاع...) — يقرأه الذكاء
        /// لاختيار السلوك، وتقرأه المحاكاة لتخصيص قدرات خاصة.
        /// </summary>
        public UnitRole Role { get; }

        /// <summary>
        /// سرعة المشي القصوى (م/ث) — سقف ما تستطيع الوحدة تحقيقه.
        ///
        /// تُستخدم في قرارات الذكاء («هل وصلت؟» = السرعة الحالية قريبة من
        /// الصفر) وفي كشف التعليق («أمرت بالحركة ولم تتحرك 5 ثوانٍ»).
        /// </summary>
        public float MaxSpeedMps { get; }

        private float _baseHitProbabilityCache = -1f;

        // ── الحالة المتغيرة ──

        /// <summary>الحالة القتالية الحيّة — تُعدَّل داخل المحاكاة فقط.</summary>
        public CombatState Combat;

        /// <summary>الموقع المحلي (شرق، شمال) بالمتر.</summary>
        public Position3 Position;

        /// <summary>سرعة الحركة (م/ث).</summary>
        public float SpeedMps { get; set; }

        /// <summary>هل يتحرك هذا الـ tick؟ (بعيدًا عن التجمّد).</summary>
        public bool IsMoving { get; set; }

        /// <summary>هل أطلق نارًا **هذا الـ tick**؟ (علم لحظي يُصفَّر كل tick).</summary>
        public bool IsFiring { get; set; }

        /// <summary>
        /// الثواني المتبقية في نافذة «أطلق نارًا حديثًا» — يقرأها نظام الكشف
        /// لأنه يعمل كل 0.5 ث لا كل tick (انظر تعليق <c>FiredRecentlyWindowSeconds</c>).
        /// </summary>
        public float FiredRecentlySeconds { get; set; }

        /// <summary>هل مموّه/متخفٍّ؟</summary>
        public bool IsCamouflaged { get; set; }

        /// <summary>سماكة الدرع الأمامي (مم) — 0 للمشاة.</summary>
        public float ArmorMm { get; }

        /// <summary>الهدف الحالي (معرّف). -1 = لا هدف.</summary>
        public int TargetUnitId { get; set; } = -1;

        /// <summary>هل يستطيع الرؤية في هذا الـ tick؟ (يحسبه Detection)</summary>
        public bool HasLineOfSightToTarget { get; set; }

        /// <summary>الثقة في رؤية الهدف (0..1).</summary>
        public float TargetConfidence { get; set; }

        /// <summary>هل الوحدة مدمّرة/منسحبة (تُستبعد من القتال).</summary>
        public bool IsActive => Combat.State is CombatState.UnitState.Fighting or CombatState.UnitState.Frozen;

        /// <summary>الوقت المتراكم لاستخدامه في حساب معدلات النيران.</summary>
        public float SecondsSinceSpawn { get; set; }

        public BattleUnit(
            int id,
            Affiliation side,
            string templateId,
            string displayName,
            WeaponDefinition primaryWeapon,
            int weaponCount,
            TrainingLevel training,
            float visualRangeMeters,
            MovementType movementType,
            int strength,
            float morale,
            float cohesion,
            float armorMm = 0f,
            bool isCommandElement = false,
            UnitRole role = UnitRole.Infantry,
            float maxSpeedMps = 1.4f)
        {
            Id = id;
            Side = side;
            TemplateId = templateId ?? string.Empty;
            DisplayName = displayName ?? string.Empty;
            PrimaryWeapon = primaryWeapon;
            WeaponCount = Math.Max(0, weaponCount);
            Training = training;
            VisualRangeMeters = Math.Max(50f, visualRangeMeters);
            MovementType = movementType;
            ArmorMm = Math.Max(0f, armorMm);
            IsCommandElement = isCommandElement;
            Role = role;
            Combat = CombatState.New(Math.Max(0, strength), morale, cohesion);

            // سرعة افتراضية حسب نوع الحركة إن لم تُمرَّر صريحة.
            // الأرقام مشتقة من MoveProfile في طبقة اللعب (مشاة ~1.4،
            // مدولبة ~8، مجنزرة ~6، جوية ~40) — مرجع ADR-033.
            MaxSpeedMps = maxSpeedMps > 0f
                ? maxSpeedMps
                : movementType switch
                {
                    MovementType.Foot => 1.4f,
                    MovementType.Wheeled => 8f,
                    MovementType.Tracked => 6f,
                    MovementType.Air => 40f,
                    _ => 0f
                };
        }

        /// <summary>الموقع في فضاء الميدان (شرق، شمال).</summary>
        public float EastMeters => Position.East;
        public float NorthMeters => Position.North;

        /// <summary>المسافة الأفقية لوحدة أخرى.</summary>
        public float DistanceTo(in BattleUnit other) =>
            Position.HorizontalDistanceTo(other.Position);

        /// <summary>نسخة مُخزّنة مؤقتًا من الدقة الأساسية (لتفادي حساب متكرر).</summary>
        public float CachedBaseHitProbability
        {
            get
            {
                if (_baseHitProbabilityCache < 0f)
                    _baseHitProbabilityCache = PrimaryWeapon != null ? PrimaryWeapon.BaseHitProbability : 0f;

                return _baseHitProbabilityCache;
            }
        }

        /// <summary>هل يمكن لهذه الوحدة أن تضرب تلك؟ (مدى + حياة)</summary>
        public bool CanEngage(in BattleUnit other)
        {
            if (other == null || other.Id == Id) return false;
            if (!IsActive || !other.IsActive) return false;
            if (PrimaryWeapon == null || WeaponCount <= 0) return false;
            if (Side == other.Side) return false;

            return DistanceTo(other) <= PrimaryWeapon.MaximumRangeMeters;
        }

        public override string ToString() =>
            $"#{Id} {DisplayName} ({Side}) @ {EastMeters:F0}E,{NorthMeters:F0}N · {Combat}";
    }
}

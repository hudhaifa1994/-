using System.Collections.Generic;
using MaN.Domain.Definitions;
using MaN.Simulation.Ai;

namespace MaN.Tests.EditMode
{
    /// <summary>
    /// وحدة وهمية لاختبار الذكاء بلا معركة.
    ///
    /// **لماذا كائن وهمي لا <see cref="BattleUnit"/> حقيقي؟**
    /// اختبار «تنسحب عند معنويات 20» لا يحتاج أن تُنتج المحاكاة معنويات 20
    /// — قد يحتاج 4000 tick وضبط ستة معاملات. الكائن الوهمي يضبط المعنويات
    /// مباشرة فيُنفَّذ الاختبار في ميكروثانية، ويسمح باختبار حالات نادرة
    /// (جناح مكشوف، ذخيرة صفر، قائد مفقود) لا تُنتجها المحاكاة عشوائيًا.
    ///
    /// **قاعدة:** كل خصائصه قابلة للضبط. الافتراضيات تمثّل وحدة مشاة
    /// عادية في وضع جيد، فأي اختبار يضبط فقط ما يختبره.
    /// </summary>
    internal sealed class FakeUnit : IAiUnitView
    {
        /// <inheritdoc/>
        public int Id { get; set; }

        /// <inheritdoc/>
        public Affiliation Side { get; set; } = Affiliation.Friendly;

        /// <inheritdoc/>
        public string DisplayName { get; set; } = "وحدة اختبار";

        /// <inheritdoc/>
        public float EastMeters { get; set; }

        /// <inheritdoc/>
        public float NorthMeters { get; set; }

        /// <inheritdoc/>
        public int Strength { get; set; } = 100;

        /// <inheritdoc/>
        public int InitialStrength { get; set; } = 100;

        /// <inheritdoc/>
        public float Morale { get; set; } = 80f;

        /// <inheritdoc/>
        public float Cohesion { get; set; } = 0.9f;

        /// <inheritdoc/>
        public float AmmoRatio { get; set; } = 1f;

        /// <inheritdoc/>
        public float Suppression { get; set; }

        /// <inheritdoc/>
        public bool IsCombatEffective { get; set; } = true;

        /// <inheritdoc/>
        public bool IsOutOfFight { get; set; }

        /// <inheritdoc/>
        public bool IsCommandElement { get; set; }

        /// <inheritdoc/>
        public int TargetUnitId { get; set; } = -1;

        /// <inheritdoc/>
        public float TargetConfidence { get; set; }

        /// <inheritdoc/>
        public bool HasLineOfSightToTarget { get; set; }

        /// <inheritdoc/>
        public bool IsMoving { get; set; }

        /// <inheritdoc/>
        public float EffectiveRangeMeters { get; set; } = 600f;

        /// <inheritdoc/>
        public float MaximumRangeMeters { get; set; } = 800f;

        /// <inheritdoc/>
        public bool IsFiring { get; set; }

        /// <inheritdoc/>
        public float SpeedMps { get; set; }

        /// <inheritdoc/>
        public float MaxSpeedMps { get; set; } = 1.4f;

        /// <inheritdoc/>
        public UnitRole Role { get; set; } = UnitRole.Infantry;

        /// <inheritdoc/>
        public float CasualtyRatio => InitialStrength > 0
            ? 1f - (float)Strength / InitialStrength
            : 1f;

        /// <inheritdoc/>
        public float StrengthRatio => InitialStrength > 0
            ? (float)Strength / InitialStrength
            : 0f;

        /// <inheritdoc/>
        public bool IsRouted { get; set; }

        /// <inheritdoc/>
        public float DistanceTo(IAiUnitView other)
        {
            float dx = EastMeters - other.EastMeters;
            float dy = NorthMeters - other.NorthMeters;

            return (float)System.Math.Sqrt(dx * dx + dy * dy);
        }

        /// <summary>
        /// يبني سياقًا جاهزًا لاختبار الشجرة على هذه الوحدة مع بقية الوحدات.
        /// </summary>
        internal BtContext BuildContext(IReadOnlyList<IAiUnitView> all = null,
            BtBlackboard blackboard = null)
        {
            var units = all ?? new List<IAiUnitView> { this };

            return new BtContext(this, units, blackboard ?? new BtBlackboard());
        }
    }
}

using MaN.Domain.Definitions;

namespace MaN.Gameplay.Movement
{
    /// <summary>
    /// ملفّ حركة الوحدة: سرعتها القصوى، تسارعها، ومعدّل دورانها.
    ///
    /// القيم **تقديرية للتوازن** (ADR-017): سرعة مشاة تكتيكية ~5 كم/س، عجلات ~29 كم/س،
    /// مجنزرة ~22 كم/س. مضاعف البيئة (طقس/تضاريس) يُطبَّق على السرعة القصوى فقط،
    /// لأن الطين/الغبار/الليل يبطئ الحركة ولا يغيّر التسارع الميكانيكي.
    /// </summary>
    public readonly struct MoveProfile
    {
        /// <summary>السرعة القصوى بعد تطبيق مضاعف البيئة (م/ث).</summary>
        public readonly float MaxSpeed;

        /// <summary>التسارع (م/ث²).</summary>
        public readonly float Acceleration;

        /// <summary>التباطؤ عند الاقتراب من الهدف (م/ث²).</summary>
        public readonly float Deceleration;

        /// <summary>معدّل الدوران الأقصى (درجة/ث).</summary>
        public readonly float TurnRateDegPerSec;

        /// <summary>معدّل تغيّر الارتفاع (م/ث) — يمنع «القفز» على المنحدرات.</summary>
        public readonly float ClimbRateMps;

        public MoveProfile(float maxSpeed, float acceleration, float deceleration,
            float turnRateDegPerSec, float climbRateMps)
        {
            MaxSpeed = maxSpeed < 0f ? 0f : maxSpeed;
            Acceleration = acceleration <= 0f ? 0.1f : acceleration;
            Deceleration = deceleration <= 0f ? 0.1f : deceleration;
            TurnRateDegPerSec = turnRateDegPerSec <= 0f ? 1f : turnRateDegPerSec;
            ClimbRateMps = climbRateMps <= 0f ? 1f : climbRateMps;
        }

        /// <summary>
        /// الملف الأساسي لنوع الحركة مع مضاعف بيئي (1 = طبيعي، 0.44 = عاصفة رملية).
        /// </summary>
        public static MoveProfile For(MovementType type, float environmentMultiplier = 1f)
        {
            float m = environmentMultiplier;
            if (m <= 0f) m = 1f;

            switch (type)
            {
                case MovementType.Foot:
                    return new MoveProfile(1.45f * m, 2.5f, 3.5f, 180f, 3f);

                case MovementType.Wheeled:
                    return new MoveProfile(8.0f * m, 4.0f, 6.0f, 90f, 4f);

                case MovementType.Tracked:
                    return new MoveProfile(6.0f * m, 3.0f, 4.5f, 60f, 4f);

                case MovementType.Air:
                    // الطيران لا يتأثر بالطين لكنه يتأثر بالريح/الرؤية — نطبّق نصف المضاعف
                    return new MoveProfile(45f * (0.5f + 0.5f * m), 12f, 10f, 120f, 25f);

                case MovementType.Static:
                    return new MoveProfile(0f, 0.1f, 0.1f, 1f, 1f);

                default:
                    return new MoveProfile(1.45f * m, 2.5f, 3.5f, 180f, 3f);
            }
        }

        /// <summary>هل الوحدة ثابتة (لا تتحرك)؟</summary>
        public bool IsStatic => MaxSpeed <= 0.001f;

        public override string ToString() =>
            $"v≤{MaxSpeed:F1}m/s a={Acceleration:F1} turn={TurnRateDegPerSec:F0}°/s";
    }
}

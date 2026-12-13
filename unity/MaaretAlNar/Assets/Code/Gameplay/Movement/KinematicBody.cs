using System;
using UnityEngine;

namespace MaN.Gameplay.Movement
{
    /// <summary>
    /// تكامل حركة بسيط + حتمي (deterministic) على مستوى الوحدة.
    ///
    /// لماذا لا نستخدم NavMeshAgent لكل وحدة؟
    ///   - 2000+ وحدة × NavMeshAgent ،لكل منها تحديث دوري، يقتل الأداء في Unity.
    ///   - NavMeshAgent يخزّن حالة داخلية غير حتمية (repath عشوائي، avoidance إطاري).
    ///     نحن نحتاج حتمية لإعادة التشغيل (المرحلة 9) وللـ Replay.
    ///
    /// الحل (معتمد في GDD §7): الوحدة تتبع **مسارًا** (بولي لاين) محسوبًا مسبقًا
    /// عبر NavMesh.SamplePosition + NavMesh.CalculatePath (مكلف لكن متقطع)،
    /// ثم يتحرك الجسم عبر هذا المكوّن بمعادلات رياضية بحتة. النتيجة:
    ///   - لا repath عشوائي (الحتمية مضمونة).
    ///   - لا Update لكل وحدة في C# (هذا المكوّن يُدار من نظام أعلى يجمعها).
    ///   - التحقق ممكن في EditMode (هذا الملف نقي رياضيًا).
    ///
    /// هذا المكوّن لا يعرف شيئًا عن Unity's NavMesh ولا ECS — لذلك قابل للاختبار مباشرة.
    /// </summary>
    [Serializable]
    public struct KinematicBody
    {
        public Vector3 Position;
        public Vector3 Velocity;

        /// <summary>الاتجاه الحالي (yaw بالدرجات، 0 = شمال، مع عقارب الساعة).</summary>
        public float HeadingDegrees;

        public KinematicBody(Vector3 position, float headingDegrees = 0f)
        {
            Position = position;
            Velocity = Vector3.zero;
            HeadingDegrees = NormalizeAngle(headingDegrees);
        }

        public float Speed => Velocity.magnitude;

        /// <summary>
        /// خطوة تكامل واحدة نحو <paramref name="target"/>.
        ///
        /// القاعدة:
        ///   1. الاتجاه المطلوب = (target - position) أفقيًا.
        ///   2. تدوير الرأس نحو الاتجاه بحد أقصى TurnRate × dt.
        ///   3. السرعة المستهدفة = min(maxSpeed, √(2·decel·distance)) — «فرملة» قبل الهدف.
        ///   4. اقتراب خطي من السرعة المستهدفة.
        ///   5. تحرك أفقي فقط؛ الارتفاع يتبع أرضًا يزوّدها المستدعي (ClimbRate).
        ///
        /// ترجع true عند الوصول (المسافة الأفقية ≤ arrivalRadius).
        /// </summary>
        public bool StepTowards(Vector3 target, in MoveProfile profile, float deltaTime, float arrivalRadius)
        {
            if (deltaTime <= 0f || profile.IsStatic) return IsNear(target, arrivalRadius);

            Vector3 toTarget = target - Position;
            toTarget.y = 0f;
            float distance = toTarget.magnitude;

            if (distance <= arrivalRadius)
            {
                // داخل نطاق الوصول: نُبطئ لا نوقف فجأة
                Velocity = Vector3.MoveTowards(Velocity, Vector3.zero, profile.Deceleration * deltaTime);
                Position += Velocity * deltaTime;
                return true;
            }

            Vector3 desiredDirection = toTarget / distance;

            // --- 1. الدوران ---
            float desiredHeading = HeadingFromDirection(desiredDirection);
            float maxTurn = profile.TurnRateDegPerSec * deltaTime;
            HeadingDegrees = MoveTowardsAngle(HeadingDegrees, desiredHeading, maxTurn);

            // --- 2. السرعة المستهدفة (مع الفرملة قبل الهدف) ---
            float brakeSpeed = (float)Math.Sqrt(2.0 * profile.Deceleration * Math.Max(0f, distance - arrivalRadius));
            float targetSpeed = Math.Min(profile.MaxSpeed, brakeSpeed);

            // لا نتقدّم إلا إذا كان الرأس قريبًا من الاتجاه المطلوب (± 35°)
            // (وحدة تتحرك جانبيًا تبدو مكسورة وتكسر التشكيلات)
            float headingError = Math.Abs(AngleDelta(HeadingDegrees, desiredHeading));
            if (headingError > 35f)
                targetSpeed *= 0.15f;

            // --- 3. الاقتراب الخطي من السرعة ---
            float currentSpeed = Velocity.magnitude;
            float rate = targetSpeed > currentSpeed ? profile.Acceleration : profile.Deceleration;
            float newSpeed = Mathf.MoveTowards(currentSpeed, targetSpeed, rate * deltaTime);

            // --- 4. الحركة في اتجاه الرأس (لا في اتجاه الهدف) ---
            Vector3 forward = DirectionFromHeading(HeadingDegrees);
            Velocity = forward * newSpeed;
            Position += Velocity * deltaTime;

            return distance - newSpeed * deltaTime <= arrivalRadius;
        }

        /// <summary>يوقف الحركة فورًا (أمر Hold).</summary>
        public void Halt() => Velocity = Vector3.zero;

        public bool IsNear(Vector3 target, float radius)
        {
            float dx = target.x - Position.x;
            float dz = target.z - Position.z;
            return dx * dx + dz * dz <= radius * radius;
        }

        /// <summary>الاتجاه (yaw) من متجه مستوى أفقي. 0 = +Z (شمال)، 90 = +X (شرق).</summary>
        public static float HeadingFromDirection(Vector3 direction)
        {
            float heading = (float)(Math.Atan2(direction.x, direction.z) * 180.0 / Math.PI);
            return NormalizeAngle(heading);
        }

        /// <summary>متجه الوحدة من yaw.</summary>
        public static Vector3 DirectionFromHeading(float headingDegrees)
        {
            float rad = headingDegrees * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad));
        }

        /// <summary>يُعيد الزاوية إلى [0, 360).</summary>
        public static float NormalizeAngle(float degrees)
        {
            degrees %= 360f;
            if (degrees < 0f) degrees += 360f;
            return degrees;
        }

        /// <summary>أقصر فرق زاوي بين a و b في [-180, 180].</summary>
        public static float AngleDelta(float a, float b)
        {
            float delta = NormalizeAngle(b) - NormalizeAngle(a);
            if (delta > 180f) delta -= 360f;
            if (delta < -180f) delta += 360f;
            return delta;
        }

        /// <summary>يدور من current نحو target بحد أقصى maxDelta (بأقصر مسار).</summary>
        public static float MoveTowardsAngle(float current, float target, float maxDelta)
        {
            float delta = AngleDelta(current, target);
            if (Math.Abs(delta) <= maxDelta) return NormalizeAngle(target);
            return NormalizeAngle(current + Math.Sign(delta) * maxDelta);
        }
    }
}

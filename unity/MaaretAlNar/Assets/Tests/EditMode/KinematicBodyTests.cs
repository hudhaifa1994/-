using MaN.Domain.Definitions;
using MaN.Gameplay.Movement;
using NUnit.Framework;
using UnityEngine;

namespace MaN.Tests.EditMode
{
    /// <summary>
    /// اختبارات KinematicBody: التكامل، الدوران، الفرملة، والوصول.
    ///
    /// هذه أهم اختبارات المرحلة 4: كل حركة الوحدات تمر من هنا، وخطأ رياضي واحد
    /// يعني وحدات تتجاوز أهدافها أو تهتز في المكان أو تدور بلا توقف.
    /// </summary>
    public sealed class KinematicBodyTests
    {
        private static MoveProfile Foot => MoveProfile.For(MovementType.Foot);

        [Test]
        public void HeadingFromDirection_NorthIsZero_EastIsNinety()
        {
            Assert.That(KinematicBody.HeadingFromDirection(Vector3.forward), Is.EqualTo(0f).Within(0.01f));
            Assert.That(KinematicBody.HeadingFromDirection(Vector3.right), Is.EqualTo(90f).Within(0.01f));
            Assert.That(KinematicBody.HeadingFromDirection(Vector3.back), Is.EqualTo(180f).Within(0.01f));
            Assert.That(KinematicBody.HeadingFromDirection(Vector3.left), Is.EqualTo(270f).Within(0.01f));
        }

        [Test]
        public void DirectionFromHeading_IsInverseOfHeadingFromDirection()
        {
            for (float heading = 0f; heading < 360f; heading += 37f)
            {
                Vector3 dir = KinematicBody.DirectionFromHeading(heading);
                float back = KinematicBody.HeadingFromDirection(dir);
                Assert.That(KinematicBody.AngleDelta(heading, back), Is.EqualTo(0f).Within(0.01f),
                    $"فشل عند {heading}°");
            }
        }

        [Test]
        public void NormalizeAngle_WrapsIntoZeroTo360()
        {
            Assert.That(KinematicBody.NormalizeAngle(-90f), Is.EqualTo(270f).Within(0.001f));
            Assert.That(KinematicBody.NormalizeAngle(450f), Is.EqualTo(90f).Within(0.001f));
            Assert.That(KinematicBody.NormalizeAngle(360f), Is.EqualTo(0f).Within(0.001f));
            Assert.That(KinematicBody.NormalizeAngle(0f), Is.EqualTo(0f).Within(0.001f));
        }

        [Test]
        public void AngleDelta_TakesShortestPath()
        {
            // من 350 إلى 10 = +20 (لا -340)
            Assert.That(KinematicBody.AngleDelta(350f, 10f), Is.EqualTo(20f).Within(0.001f));
            Assert.That(KinematicBody.AngleDelta(10f, 350f), Is.EqualTo(-20f).Within(0.001f));
            Assert.That(KinematicBody.AngleDelta(0f, 180f), Is.EqualTo(180f).Within(0.001f));
        }

        [Test]
        public void MoveTowardsAngle_DoesNotOvershoot()
        {
            float result = KinematicBody.MoveTowardsAngle(10f, 15f, 30f);
            Assert.That(result, Is.EqualTo(15f).Within(0.001f), "لا يجب أن يتجاوز الهدف.");
        }

        [Test]
        public void StepTowards_MovesTowardsTarget()
        {
            var body = new KinematicBody(Vector3.zero, 0f);
            var target = new Vector3(0f, 0f, 100f);

            for (int i = 0; i < 50; i++)
                body.StepTowards(target, Foot, 0.05f, arrivalRadius: 2f);

            Assert.That(body.Position.z, Is.GreaterThan(0f), "يجب أن يتقدم.");
            Assert.That(body.Position.z, Is.LessThanOrEqualTo(100f), "لا يجب أن يتجاوز (بلا فرملة).");
        }

        [Test]
        public void StepTowards_ArrivesAndStops()
        {
            var body = new KinematicBody(Vector3.zero, 0f);
            var target = new Vector3(0f, 0f, 10f);

            bool arrived = false;
            for (int i = 0; i < 2000 && !arrived; i++)
                arrived = body.StepTowards(target, Foot, 0.05f, arrivalRadius: 1f);

            Assert.IsTrue(arrived, "كان يجب الوصول خلال 100 ثانية لمسافة 10م.");
            Assert.That(body.Position.z, Is.EqualTo(10f).Within(1.5f), "يجب أن يتوقف قرب الهدف.");
        }

        [Test]
        public void StepTowards_TurnsInsteadOfStrafing()
        {
            // الجسم متجه شمالًا، الهدف شرقًا → يجب أن يدور ثم يتحرك شرقًا
            var body = new KinematicBody(Vector3.zero, 0f);
            var target = new Vector3(100f, 0f, 0f);

            for (int i = 0; i < 100; i++)
                body.StepTowards(target, Foot, 0.05f, arrivalRadius: 2f);

            Assert.That(body.HeadingDegrees, Is.EqualTo(90f).Within(15f),
                "بعد ثوانٍ من الحركة شرقًا يجب أن يكون الرأس شرقًا.");
        }

        [Test]
        public void StepTowards_DoesNotMoveWhenAlreadyNear()
        {
            var body = new KinematicBody(new Vector3(5f, 0f, 5f), 0f);
            var target = new Vector3(5.2f, 0f, 5.1f);

            bool arrived = body.StepTowards(target, Foot, 0.05f, arrivalRadius: 2f);

            Assert.IsTrue(arrived);
            Assert.That(body.Speed, Is.LessThan(0.5f), "لا يجب أن يتحرك.");
        }

        [Test]
        public void StaticProfile_NeverMoves()
        {
            var body = new KinematicBody(Vector3.zero, 0f);
            var staticProfile = MoveProfile.For(MovementType.Static);

            for (int i = 0; i < 100; i++)
                body.StepTowards(new Vector3(1000f, 0f, 1000f), staticProfile, 0.05f, 2f);

            Assert.That(body.Position.magnitude, Is.LessThan(0.001f));
        }

        [Test]
        public void Halt_StopsImmediately()
        {
            var body = new KinematicBody(Vector3.zero, 0f);
            body.StepTowards(new Vector3(0f, 0f, 500f), Foot, 0.1f, 2f);
            body.Halt();

            Assert.That(body.Speed, Is.EqualTo(0f).Within(0.0001f));
        }

        [Test]
        public void ZeroDeltaTime_IsSafe()
        {
            var body = new KinematicBody(Vector3.zero, 0f);
            bool arrived = body.StepTowards(new Vector3(0f, 0f, 100f), Foot, 0f, 2f);

            Assert.IsFalse(arrived);
            Assert.That(body.Position.magnitude, Is.LessThan(0.001f));
        }

        [Test]
        public void Arrival_IsMonotonic_DoesNotOscillate()
        {
            var body = new KinematicBody(Vector3.zero, 0f);
            var target = new Vector3(0f, 0f, 30f);

            float previousDistance = float.MaxValue;
            int increases = 0;

            for (int i = 0; i < 3000; i++)
            {
                body.StepTowards(target, Foot, 0.05f, arrivalRadius: 1f);
                float distance = Vector3.Distance(body.Position, target);

                if (distance > previousDistance + 0.01f) increases++;
                previousDistance = distance;
            }

            Assert.That(increases, Is.LessThan(5), "الاقتراب يجب أن يكون رتيبًا — الاهتزاز عيب.");
        }

        [Test]
        public void MoveTowardsAngle_HandlesWrapAround()
        {
            // من 359 إلى 1 → يجب أن يدور +2 لا -358
            float result = KinematicBody.MoveTowardsAngle(359f, 1f, 5f);
            Assert.That(result, Is.EqualTo(1f).Within(0.001f));
        }

        [Test]
        public void IsNear_IsHorizontalOnly()
        {
            var body = new KinematicBody(new Vector3(0f, 500f, 0f), 0f);
            Assert.IsTrue(body.IsNear(Vector3.zero, 1f), "فرق الارتفاع لا يهم للوصول الأفقي.");
        }
    }
}

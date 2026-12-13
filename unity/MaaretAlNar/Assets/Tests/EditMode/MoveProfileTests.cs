using MaN.Domain.Definitions;
using MaN.Gameplay.Movement;
using NUnit.Framework;
using UnityEngine;

namespace MaN.Tests.EditMode
{
    /// <summary>
    /// اختبارات MoveProfile: الأرقام واقعية، البيئة تُبطئ، والثابت لا يتحرك.
    /// </summary>
    public sealed class MoveProfileTests
    {
        [Test]
        public void Foot_SpeedIsWalkingPace()
        {
            var profile = MoveProfile.For(MovementType.Foot);

            // مشاة تكتيكيون: ~1.4 م/ث (5 كم/س) — لا 10 م/ث (عدّاء أولمبي)
            Assert.That(profile.MaxSpeed, Is.InRange(1.0f, 2.5f));
            Assert.IsFalse(profile.IsStatic);
        }

        [Test]
        public void Tracked_IsFasterThanFoot_SlowerThanWheeled()
        {
            float foot = MoveProfile.For(MovementType.Foot).MaxSpeed;
            float wheeled = MoveProfile.For(MovementType.Wheeled).MaxSpeed;
            float tracked = MoveProfile.For(MovementType.Tracked).MaxSpeed;

            Assert.That(tracked, Is.GreaterThan(foot));
            Assert.That(tracked, Is.LessThan(wheeled));
        }

        [Test]
        public void Sandstorm_SlowsGroundUnitsButNotFully()
        {
            var clear = MoveProfile.For(MovementType.Foot, 1f);
            var storm = MoveProfile.For(MovementType.Foot, 0.44f);

            Assert.That(storm.MaxSpeed, Is.LessThan(clear.MaxSpeed));
            Assert.That(storm.MaxSpeed, Is.GreaterThan(clear.MaxSpeed * 0.3f),
                "لا نُجمّد الحركة تمامًا في العاصفة.");
        }

        [Test]
        public void Air_IsLessAffectedByGroundWeather()
        {
            var clear = MoveProfile.For(MovementType.Air, 1f);
            var storm = MoveProfile.For(MovementType.Air, 0.44f);

            float airLoss = 1f - storm.MaxSpeed / clear.MaxSpeed;
            float footLoss = 1f - MoveProfile.For(MovementType.Foot, 0.44f).MaxSpeed
                                  / MoveProfile.For(MovementType.Foot, 1f).MaxSpeed;

            Assert.That(airLoss, Is.LessThan(footLoss),
                "المروحيات تتأثر أقل بالطين/الغبار من المشاة.");
        }

        [Test]
        public void Static_HasZeroSpeedAndIsStatic()
        {
            var profile = MoveProfile.For(MovementType.Static);

            Assert.That(profile.MaxSpeed, Is.EqualTo(0f));
            Assert.IsTrue(profile.IsStatic);
        }

        [Test]
        public void ZeroOrNegativeMultiplier_FallsBackToNormal()
        {
            var zero = MoveProfile.For(MovementType.Foot, 0f);
            var normal = MoveProfile.For(MovementType.Foot, 1f);

            Assert.That(zero.MaxSpeed, Is.EqualTo(normal.MaxSpeed).Within(0.001f),
                "مضاعف صفري لا يجب أن يوقف الوحدات (خطأ بيانات لا يجمّد المحاكاة).");
        }

        [Test]
        public void NegativeAcceleration_IsClampedToPositive()
        {
            var profile = new MoveProfile(5f, -1f, -1f, -1f, -1f);

            Assert.That(profile.Acceleration, Is.GreaterThan(0f));
            Assert.That(profile.Deceleration, Is.GreaterThan(0f));
            Assert.That(profile.TurnRateDegPerSec, Is.GreaterThan(0f));
        }
    }
}

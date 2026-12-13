using System.Collections.Generic;
using MaN.Gameplay.Movement;
using NUnit.Framework;
using UnityEngine;

namespace MaN.Tests.EditMode
{
    /// <summary>
    /// اختبارات متتبّع المسار: تتجاوز النقاط، لا ترتد، وتكتشف تغيّر الهدف.
    /// </summary>
    public sealed class PathFollowerTests
    {
        private static PathFollower WithPath(params Vector3[] points)
        {
            var follower = new PathFollower();
            follower.SetPath(new List<Vector3>(points));
            return follower;
        }

        [Test]
        public void EmptyPath_HasNoPath()
        {
            var follower = new PathFollower();

            Assert.IsFalse(follower.HasPath);
            Assert.IsTrue(follower.IsArrived(Vector3.zero));
        }

        [Test]
        public void SetPath_RemovesDuplicates()
        {
            var follower = WithPath(
                Vector3.zero,
                Vector3.zero,
                new Vector3(0f, 0f, 10f),
                new Vector3(0f, 0f, 10f));

            Assert.That(follower.Path.Count, Is.EqualTo(2));
        }

        [Test]
        public void SetPath_CopiesInput()
        {
            var source = new List<Vector3> { Vector3.zero, new Vector3(10f, 0f, 0f) };
            var follower = new PathFollower();
            follower.SetPath(source);

            source.Clear();

            Assert.That(follower.Path.Count, Is.EqualTo(2), "التغيير الخارجي يجب ألا يؤثر على المسار.");
        }

        [Test]
        public void Advance_SkipsReachedWaypoints()
        {
            var follower = WithPath(
                new Vector3(0f, 0f, 10f),
                new Vector3(0f, 0f, 20f),
                new Vector3(0f, 0f, 30f));

            Vector3 waypoint = follower.Advance(new Vector3(0f, 0f, 9f), radiusOverride: 5f);

            Assert.That(waypoint.z, Is.EqualTo(20f).Within(0.01f),
                "نقطة 10 تم بلوغها → يجب استهداف 20.");
        }

        [Test]
        public void Advance_StopsAtLastWaypoint()
        {
            var follower = WithPath(
                new Vector3(0f, 0f, 10f),
                new Vector3(0f, 0f, 20f));

            // نمشي مع المسار
            Vector3 current = Vector3.zero;

            for (int i = 0; i < 20; i++)
                current = follower.Advance(current, radiusOverride: 1f);
            // لم نتحرك فعليًا؛ الهدف الحالي يبقى 10
            Assert.That(current.z, Is.EqualTo(10f).Within(0.01f));

            var next = follower.Advance(new Vector3(0f, 0f, 10f), radiusOverride: 1f);
            Assert.That(next.z, Is.EqualTo(20f).Within(0.01f));

            // عند آخر نقطة يبقى عندها
            var final = follower.Advance(new Vector3(0f, 0f, 20f), radiusOverride: 1f);
            Assert.That(final.z, Is.EqualTo(20f).Within(0.01f));
        }

        [Test]
        public void IsArrived_TrueOnlyNearEnd()
        {
            var follower = WithPath(Vector3.zero, new Vector3(0f, 0f, 100f));

            Assert.IsFalse(follower.IsArrived(Vector3.zero, radius: 5f));
            Assert.IsTrue(follower.IsArrived(new Vector3(0f, 0f, 99f), radius: 5f));
        }

        [Test]
        public void ShouldRepath_DetectsMajorDestinationChange()
        {
            var follower = WithPath(Vector3.zero, new Vector3(0f, 0f, 100f));

            Assert.IsFalse(follower.ShouldRepath(new Vector3(0f, 0f, 105f), thresholdMeters: 25f),
                "تغيير صغير لا يستدعي إعادة حساب.");
            Assert.IsTrue(follower.ShouldRepath(new Vector3(0f, 0f, 200f), thresholdMeters: 25f));
        }

        [Test]
        public void ShouldRepath_TrueWhenNoPath()
        {
            var follower = new PathFollower();
            Assert.IsTrue(follower.ShouldRepath(Vector3.zero));
        }

        [Test]
        public void RemainingDistance_SumsSegments()
        {
            var follower = WithPath(
                new Vector3(0f, 0f, 10f),
                new Vector3(0f, 0f, 20f),
                new Vector3(0f, 0f, 40f));

            float distance = follower.RemainingDistance(Vector3.zero);

            // 10 + 10 + 20 = 40
            Assert.That(distance, Is.EqualTo(40f).Within(0.01f));
        }

        [Test]
        public void RemainingDistance_DecreasesAsWeAdvance()
        {
            var follower = WithPath(
                new Vector3(0f, 0f, 50f),
                new Vector3(0f, 0f, 100f));

            float before = follower.RemainingDistance(Vector3.zero);
            follower.Advance(new Vector3(0f, 0f, 50f), radiusOverride: 1f);
            float after = follower.RemainingDistance(new Vector3(0f, 0f, 50f));

            Assert.That(after, Is.LessThan(before));
        }

        [Test]
        public void SetStraightPath_SkipsStartPoint()
        {
            var follower = new PathFollower();
            follower.SetStraightPath(Vector3.zero, new Vector3(0f, 0f, 100f));

            Assert.That(follower.CurrentWaypoint.z, Is.EqualTo(100f).Within(0.01f),
                "المسار المستقيم يجب أن يستهدف النهاية مباشرة.");
        }

        [Test]
        public void Clear_RemovesPath()
        {
            var follower = WithPath(Vector3.zero, new Vector3(10f, 0f, 0f));
            follower.Clear();

            Assert.IsFalse(follower.HasPath);
        }

        [Test]
        public void FinalDestination_IsLastPoint()
        {
            var follower = WithPath(Vector3.zero, new Vector3(5f, 0f, 5f), new Vector3(9f, 0f, 9f));
            Assert.That(follower.FinalDestination, Is.EqualTo(new Vector3(9f, 0f, 9f)));
        }

        [Test]
        public void Advance_NullPath_ReturnsCurrentPosition()
        {
            var follower = new PathFollower();
            follower.SetPath(null);

            Vector3 position = new Vector3(3f, 0f, 4f);
            Assert.That(follower.Advance(position), Is.EqualTo(position));
        }
    }
}

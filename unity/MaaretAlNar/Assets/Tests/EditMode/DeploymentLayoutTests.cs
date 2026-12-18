using System.Collections.Generic;
using MaN.Domain.Definitions;
using MaN.Gameplay.Deployment;
using NUnit.Framework;
using UnityEngine;

namespace MaN.Tests.EditMode
{
    /// <summary>
    /// اختبارات توزيع الوحدات على الأرض: داخل الميدان، غير متراكبة، والاحتياطي في الخلف.
    /// </summary>
    public sealed class DeploymentLayoutTests
    {
        private const float Width = 8000f;
        private const float Depth = 8000f;

        private static ScenarioFieldRect Area(float east, float north, float w, float d, float rot = 0f) =>
            new ScenarioFieldRect(east, north, w, d, rot);

        [Test]
        public void FillArea_ReturnsExactCount()
        {
            var area = Area(0f, -3400f, 8000f, 1200f);

            for (int count = 1; count <= 50; count++)
                Assert.That(DeploymentLayout.FillArea(area, count, Affiliation.Friendly).Count,
                    Is.EqualTo(count));
        }

        [Test]
        public void FillArea_ZeroCount_IsEmpty()
        {
            var area = Area(0f, 0f, 1000f, 1000f);
            Assert.That(DeploymentLayout.FillArea(area, 0, Affiliation.Friendly).Count, Is.EqualTo(0));
        }

        [Test]
        public void FillArea_AllPositionsInsideField()
        {
            var area = Area(0f, -3400f, 7000f, 1000f);
            var positions = DeploymentLayout.FillArea(area, 40, Affiliation.Friendly);

            foreach (var position in positions)
                Assert.IsTrue(DeploymentLayout.IsInsideField(position, Width, Depth),
                    $"الموقع {position} خارج الميدان.");
        }

        [Test]
        public void FillArea_UnitsAreSeparated()
        {
            var area = Area(0f, -3400f, 4000f, 1200f);
            var positions = DeploymentLayout.FillArea(area, 24, Affiliation.Friendly, gapMeters: 60f);

            for (int i = 0; i < positions.Count; i++)
            {
                for (int j = i + 1; j < positions.Count; j++)
                {
                    float distance = Vector2.Distance(
                        new Vector2(positions[i].x, positions[i].z),
                        new Vector2(positions[j].x, positions[j].z));

                    Assert.That(distance, Is.GreaterThan(1f),
                        $"وحدتان متراكبتان في {positions[i]} و{positions[j]}.");
                }
            }
        }

        [Test]
        public void FillArea_HostileStartsFromNorth()
        {
            var area = Area(0f, 3400f, 4000f, 1000f);

            var friendly = DeploymentLayout.FillArea(area, 4, Affiliation.Friendly);
            var hostile = DeploymentLayout.FillArea(area, 4, Affiliation.Hostile);

            // الزرقاء تبدأ من الصف الجنوبي للمنطقة (north أصغر)، الحمراء من الشمالي
            float friendlyMin = float.MaxValue, friendlyMax = float.MinValue;
            float hostileMin = float.MaxValue, hostileMax = float.MinValue;

            foreach (var p in friendly) { friendlyMin = Mathf.Min(friendlyMin, p.z); friendlyMax = Mathf.Max(friendlyMax, p.z); }
            foreach (var p in hostile) { hostileMin = Mathf.Min(hostileMin, p.z); hostileMax = Mathf.Max(hostileMax, p.z); }

            Assert.That(friendlyMin, Is.LessThan(hostileMin),
                "الجانبان يبدآن من حافتين متقابلتين.");
        }

        [Test]
        public void FillArea_CrowdedArea_ShrinksGapInsteadOfOverflowing()
        {
            // 200 وحدة في منطقة 500×200 — مستحيل بالتباعد الأصلي
            var area = Area(0f, 0f, 500f, 200f);
            var positions = DeploymentLayout.FillArea(area, 200, Affiliation.Friendly, gapMeters: 50f);

            foreach (var position in positions)
            {
                Assert.That(position.x, Is.InRange(-251f, 251f));
                Assert.That(position.z, Is.InRange(-101f, 101f));
            }
        }

        // ── التوزيع حسب الاستراتيجية ──

        [Test]
        public void Distribute_ReserveStaysBack()
        {
            var plan = new ScenarioDeployment
            {
                Side = Affiliation.Friendly,
                AssemblyArea = Area(0f, -3500f, 6000f, 800f),
                DepartureFromEast = 0f,
                DepartureFromNorth = -2000f,
                DepartureToEast = 0f,
                DepartureToNorth = -1800f,
                LimitOfAdvanceEast = 0f,
                LimitOfAdvanceNorth = 3000f,
                ReserveRatio = 0.25f
            };

            var positions = DeploymentLayout.Distribute(plan, 40);

            Assert.That(positions.Count, Is.EqualTo(40));

            // آخر 10 مواقع (احتياطي 25%) يجب أن تكون جنوب الموقع الأمامي
            for (int i = 30; i < positions.Count; i++)
                Assert.That(positions[i].z, Is.LessThan(-3000f),
                    "الاحتياطي يجب أن يبقى في منطقة التجمّع.");
        }

        [Test]
        public void Distribute_ZeroReserve_AllForward()
        {
            var plan = new ScenarioDeployment
            {
                AssemblyArea = Area(0f, -3500f, 6000f, 800f),
                DepartureFromEast = -1000f,
                DepartureFromNorth = 0f,
                DepartureToEast = 1000f,
                DepartureToNorth = 0f,
                ReserveRatio = 0f
            };

            var positions = DeploymentLayout.Distribute(plan, 12);

            foreach (var p in positions)
                Assert.That(p.z, Is.EqualTo(0f).Within(0.01f), "لا احتياطي → كل الوحدات على خط التقدم.");
        }

        [Test]
        public void Distribute_MaxReserve_ReservePortionIsInAssembly()
        {
            var plan = new ScenarioDeployment
            {
                AssemblyArea = Area(0f, -3600f, 6000f, 600f),
                DepartureFromNorth = 0f,
                ReserveRatio = 0.4f
            };

            var positions = DeploymentLayout.Distribute(plan, 10);

            Assert.That(positions.Count, Is.EqualTo(10));

            // 40% احتياطي → 4 وحدات في منطقة التجمّع (آخر القائمة)
            int inAssembly = 0;
            foreach (var p in positions)
                if (p.z < -3000f) inAssembly++;

            Assert.That(inAssembly, Is.EqualTo(4), "الاحتياطي يجب أن يساوي 40% من القوة.");
        }

        [Test]
        public void Distribute_NullPlan_FallsBackToArea()
        {
            var fallback = Area(0f, -3000f, 5000f, 800f);
            var positions = DeploymentLayout.Distribute(null, 8, fallback);

            Assert.That(positions.Count, Is.EqualTo(8));
        }

        [Test]
        public void Distribute_NullEverything_IsEmpty()
        {
            Assert.That(DeploymentLayout.Distribute(null, 8).Count, Is.EqualTo(0));
        }

        // ── الخط ──

        [Test]
        public void FillLine_SpreadsEvenly()
        {
            var points = DeploymentLayout.FillLine(
                new Vector3(-100f, 0f, 0f), new Vector3(100f, 0f, 0f), 5);

            Assert.That(points.Count, Is.EqualTo(5));
            Assert.That(points[0].x, Is.EqualTo(-100f).Within(0.01f));
            Assert.That(points[2].x, Is.EqualTo(0f).Within(0.01f));
            Assert.That(points[4].x, Is.EqualTo(100f).Within(0.01f));
        }

        [Test]
        public void FillLine_SinglePoint_IsAtStart()
        {
            var points = DeploymentLayout.FillLine(Vector3.zero, new Vector3(100f, 0f, 0f), 1);

            Assert.That(points.Count, Is.EqualTo(1));
            Assert.That(points[0], Is.EqualTo(Vector3.zero));
        }

        [Test]
        public void FillLine_ShortLine_IsExtended()
        {
            var points = DeploymentLayout.FillLine(
                Vector3.zero, new Vector3(10f, 0f, 0f), 5, gapMeters: 50f);

            // 5 وحدات بتباعد 50 → 200م على الأقل
            Assert.That(Vector3.Distance(points[0], points[4]), Is.GreaterThanOrEqualTo(199f));
        }

        // ── الأدوات ──

        [Test]
        public void IsInsideField_RespectsBounds()
        {
            Assert.IsTrue(DeploymentLayout.IsInsideField(new Vector3(3999f, 0f, -3999f), 8000f, 8000f));
            Assert.IsFalse(DeploymentLayout.IsInsideField(new Vector3(4002f, 0f, 0f), 8000f, 8000f));
            Assert.IsFalse(DeploymentLayout.IsInsideField(new Vector3(0f, 0f, -4002f), 8000f, 8000f));
        }

        [Test]
        public void ClampToField_PullsInside()
        {
            var clamped = DeploymentLayout.ClampToField(
                new Vector3(9000f, 0f, -9000f), 8000f, 8000f, margin: 100f);

            Assert.That(clamped.x, Is.EqualTo(3900f).Within(0.01f));
            Assert.That(clamped.z, Is.EqualTo(-3900f).Within(0.01f));
        }

        [Test]
        public void ToWorld_RotatedArea_MovesPoint()
        {
            var area = Area(1000f, 2000f, 100f, 100f, 90f);

            Vector3 world = DeploymentLayout.ToWorld(new Vector2(10f, 0f), area);

            // دوران 90°: +x يصبح باتجاه +z… نتحقق من المسافة فقط (لا نعتمد الإشارة)
            float distance = new Vector2(world.x - 1000f, world.z - 2000f).magnitude;
            Assert.That(distance, Is.EqualTo(10f).Within(0.01f));
        }
    }
}

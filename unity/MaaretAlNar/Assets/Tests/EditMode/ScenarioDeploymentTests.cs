using System.Collections.Generic;
using MaN.Domain.Definitions;
using Newtonsoft.Json;
using NUnit.Framework;
using UnityEngine;

namespace MaN.Tests.EditMode
{
    /// <summary>
    /// اختبارات نسخة الانتشار في الدومين: الاتجاه، الصلاحية، والتسلسل.
    /// </summary>
    public sealed class ScenarioDeploymentTests
    {
        [Test]
        public void AdvanceHeading_FriendlyNorth_IsZero()
        {
            var plan = new ScenarioDeployment
            {
                Side = Affiliation.Friendly,
                DepartureFromEast = 0f,
                DepartureFromNorth = -2000f,
                LimitOfAdvanceEast = 0f,
                LimitOfAdvanceNorth = 2000f
            };

            Assert.That(plan.AdvanceHeadingDegrees, Is.EqualTo(0f).Within(0.01f));
        }

        [Test]
        public void AdvanceHeading_HostileSouth_IsOneEighty()
        {
            var plan = new ScenarioDeployment
            {
                Side = Affiliation.Hostile,
                DepartureFromEast = 0f,
                DepartureFromNorth = 2000f,
                LimitOfAdvanceEast = 0f,
                LimitOfAdvanceNorth = -2000f
            };

            Assert.That(plan.AdvanceHeadingDegrees, Is.EqualTo(180f).Within(0.01f));
        }

        [Test]
        public void AdvanceHeading_EastIsNinety()
        {
            var plan = new ScenarioDeployment
            {
                DepartureFromEast = -1000f,
                DepartureFromNorth = 0f,
                LimitOfAdvanceEast = 1000f,
                LimitOfAdvanceNorth = 0f
            };

            Assert.That(plan.AdvanceHeadingDegrees, Is.EqualTo(90f).Within(0.01f));
        }

        [Test]
        public void AdvanceDirection_ZeroLength_FallsBackToSide()
        {
            var friendly = new ScenarioDeployment { Side = Affiliation.Friendly };
            var hostile = new ScenarioDeployment { Side = Affiliation.Hostile };

            friendly.AdvanceDirection(out _, out float fn);
            hostile.AdvanceDirection(out _, out float hn);

            Assert.That(fn, Is.GreaterThan(0f), "الزرقاء تتقدم شمالًا افتراضيًا.");
            Assert.That(hn, Is.LessThan(0f), "الحمراء تتقدم جنوبًا افتراضيًا.");
        }

        [Test]
        public void DepartureMidpoint_IsAverage()
        {
            var plan = new ScenarioDeployment
            {
                DepartureFromEast = 0f,
                DepartureFromNorth = -2000f,
                DepartureToEast = 1000f,
                DepartureToNorth = -1000f
            };

            plan.DepartureMidpoint(out float east, out float north);

            Assert.That(east, Is.EqualTo(500f).Within(0.01f));
            Assert.That(north, Is.EqualTo(-1500f).Within(0.01f));
        }

        [Test]
        public void Facing_FriendlyAssembledSouth_FacesNorth()
        {
            var plan = new ScenarioDeployment
            {
                Side = Affiliation.Friendly,
                AssemblyArea = new ScenarioFieldRect(0f, -3400f, 8000f, 1200f)
            };

            Assert.That(plan.FacingHeadingDegrees, Is.EqualTo(0f).Within(1f));
        }

        [Test]
        public void Facing_HostileAssembledNorth_FacesSouth()
        {
            var plan = new ScenarioDeployment
            {
                Side = Affiliation.Hostile,
                AssemblyArea = new ScenarioFieldRect(0f, 3400f, 8000f, 1200f)
            };

            Assert.That(Mathf.Abs(plan.FacingHeadingDegrees), Is.EqualTo(180f).Within(1f));
        }

        [Test]
        public void Facing_DefensiveStrategy_StillFacesEnemy()
        {
            // الدفاع المتعمق للحمراء: متجه التقدم (LD→LOA) يشير للخلف (شمالًا)
            var plan = new ScenarioDeployment
            {
                Side = Affiliation.Hostile,
                AssemblyArea = new ScenarioFieldRect(0f, 3400f, 8000f, 1200f),
                DepartureFromNorth = -1200f,
                DepartureToNorth = -1200f,
                LimitOfAdvanceNorth = -400f
            };

            // متجه التقدم = +800 شمالًا (للخلف) → 0°
            Assert.That(Mathf.Abs(plan.AdvanceHeadingDegrees), Is.EqualTo(0f).Within(1f));

            // لكن المواجهة يجب أن تكون جنوبًا (نحو العدو)
            Assert.That(Mathf.Abs(plan.FacingHeadingDegrees), Is.EqualTo(180f).Within(1f),
                "الوحدات المدافعة تواجه العدو، لا متجه التراجع.");
        }

        [Test]
        public void Facing_AssemblyAtCenter_IsSideDefault()
        {
            var friendly = new ScenarioDeployment
            {
                Side = Affiliation.Friendly,
                AssemblyArea = new ScenarioFieldRect(0f, 0f, 100f, 100f)
            };

            Assert.That(friendly.FacingHeadingDegrees, Is.EqualTo(0f).Within(0.01f));
        }

        [Test]
        public void IsValid_DefaultPlan_IsValid()
        {
            var plan = new ScenarioDeployment();

            Assert.IsTrue(plan.IsValid(out string error), error);
        }

        [Test]
        public void IsValid_ReserveTooHigh_Fails()
        {
            var plan = new ScenarioDeployment { ReserveRatio = 0.9f };

            Assert.IsFalse(plan.IsValid(out string error));
            Assert.That(error, Does.Contain("الاحتياطي"));
        }

        [Test]
        public void IsValid_NegativeReserve_Fails()
        {
            var plan = new ScenarioDeployment { ReserveRatio = -0.1f };
            Assert.IsFalse(plan.IsValid(out _));
        }

        [Test]
        public void IsValid_BadCorridor_Fails()
        {
            var plan = new ScenarioDeployment();
            plan.Corridors.Add(new ScenarioCorridor { Id = "bad", WidthMeters = 0f });

            Assert.IsFalse(plan.IsValid(out string error));
            Assert.That(error, Does.Contain("bad"));
        }

        [Test]
        public void IsValid_NullAssemblyArea_Fails()
        {
            var plan = new ScenarioDeployment { AssemblyArea = null };
            Assert.IsFalse(plan.IsValid(out _));
        }

        [Test]
        public void ScenarioFieldRect_ZeroWidth_Fails()
        {
            var rect = new ScenarioFieldRect(0f, 0f, 0f, 100f);
            Assert.IsFalse(rect.IsValid(out _));
        }

        [Test]
        public void ScenarioFieldRect_BadRotation_Fails()
        {
            var rect = new ScenarioFieldRect(0f, 0f, 100f, 100f, 400f);
            Assert.IsFalse(rect.IsValid(out _));
        }

        [Test]
        public void Deployment_SurvivesJsonRoundTrip()
        {
            var plan = new ScenarioDeployment
            {
                Side = Affiliation.Hostile,
                AssemblyArea = new ScenarioFieldRect(100f, 200f, 300f, 400f, 45f),
                ReserveRatio = 0.25f
            };

            plan.PhaseLines.Add(new ScenarioPhaseLine { Id = "PL-X", NorthMeters = -500f, Kind = "Elastic" });
            plan.Corridors.Add(new ScenarioCorridor
            {
                Id = "c1", WidthMeters = 120f, AxisDegrees = 30f,
                StartEast = 10f, StartNorth = 20f, LengthMeters = 900f
            });

            string json = JsonConvert.SerializeObject(plan);
            var restored = JsonConvert.DeserializeObject<ScenarioDeployment>(json);

            Assert.IsNotNull(restored);
            Assert.That(restored.Side, Is.EqualTo(Affiliation.Hostile));
            Assert.That(restored.ReserveRatio, Is.EqualTo(0.25f).Within(0.0001f));
            Assert.That(restored.AssemblyArea.RotationDegrees, Is.EqualTo(45f).Within(0.01f));
            Assert.That(restored.PhaseLines.Count, Is.EqualTo(1));
            Assert.That(restored.Corridors[0].LengthMeters, Is.EqualTo(900f).Within(0.01f));
        }

        [Test]
        public void ScenarioDefinition_CarriesDeployments()
        {
            var anchor = ScriptableObject.CreateInstance<MapAnchor>();
            var scenario = ScriptableObject.CreateInstance<ScenarioDefinition>();

            try
            {
                var friendly = new ScenarioDeployment { Side = Affiliation.Friendly };
                var hostile = new ScenarioDeployment { Side = Affiliation.Hostile };

                scenario.Configure(
                    "dep-test", "اختبار", "", anchor, "clear", "morning", 30f, 3f, 315f,
                    false, 24f, new ArmyComposition(), new ArmyComposition(),
                    new List<VictoryCondition>(),
                    friendlyDeployment: friendly,
                    hostileDeployment: hostile,
                    fieldWidthMeters: 7000f,
                    fieldDepthMeters: 9000f);

                Assert.That(scenario.FriendlyDeployment, Is.Not.Null);
                Assert.That(scenario.HostileDeployment.Side, Is.EqualTo(Affiliation.Hostile));
                Assert.That(scenario.FieldWidthMeters, Is.EqualTo(7000f).Within(0.01f));
                Assert.That(scenario.FieldDepthMeters, Is.EqualTo(9000f).Within(0.01f));
            }
            finally
            {
                Object.DestroyImmediate(scenario);
                Object.DestroyImmediate(anchor);
            }
        }

        [Test]
        public void ScenarioDefinition_InvalidDeployment_FailsValidation()
        {
            var anchor = ScriptableObject.CreateInstance<MapAnchor>();
            var scenario = ScriptableObject.CreateInstance<ScenarioDefinition>();

            try
            {
                scenario.Configure(
                    "dep-bad", "اختبار", "", anchor, "clear", "morning", 30f, 3f, 315f,
                    false, 24f, new ArmyComposition(), new ArmyComposition(),
                    new List<VictoryCondition>(),
                    friendlyDeployment: new ScenarioDeployment { ReserveRatio = 5f });

                Assert.IsFalse(scenario.IsValid(out string error));
                Assert.That(error, Does.Contain("انتشار"));
            }
            finally
            {
                Object.DestroyImmediate(scenario);
                Object.DestroyImmediate(anchor);
            }
        }

        [Test]
        public void ScenarioDefinition_DeploymentsSurviveJson()
        {
            var anchor = ScriptableObject.CreateInstance<MapAnchor>();
            var scenario = ScriptableObject.CreateInstance<ScenarioDefinition>();
            ScenarioDefinition restored = null;

            try
            {
                scenario.Configure(
                    "dep-json", "اختبار", "", anchor, "clear", "morning", 30f, 3f, 315f,
                    false, 24f, new ArmyComposition(), new ArmyComposition(),
                    new List<VictoryCondition>(),
                    friendlyDeployment: new ScenarioDeployment { Side = Affiliation.Friendly, ReserveRatio = 0.2f },
                    fieldWidthMeters: 5500f,
                    fieldDepthMeters: 6500f);

                restored = ScenarioDefinition.FromJson(scenario.ToJson(), anchor);

                Assert.That(restored.FriendlyDeployment, Is.Not.Null);
                Assert.That(restored.FriendlyDeployment.ReserveRatio, Is.EqualTo(0.2f).Within(0.0001f));
                Assert.That(restored.FieldWidthMeters, Is.EqualTo(5500f).Within(0.01f));
                Assert.That(restored.FieldDepthMeters, Is.EqualTo(6500f).Within(0.01f));
            }
            finally
            {
                if (restored != null) Object.DestroyImmediate(restored);
                Object.DestroyImmediate(scenario);
                Object.DestroyImmediate(anchor);
            }
        }
    }
}

using System.Collections.Generic;
using MaN.Domain.Definitions;
using MaN.Gameplay.Formations;
using NUnit.Framework;
using UnityEngine;

namespace MaN.Tests.EditMode
{
    /// <summary>
    /// اختبارات التشكيلات: العدد، التناظر، الاتجاه، والتباعد.
    ///
    /// العيب الأخطر في أنظمة RTS هو «تشكيل لا يحفظ المسافة» أو «وحدات متراكبة».
    /// هذه الاختبارات تمنع الحالتين رياضيًا.
    /// </summary>
    public sealed class FormationOffsetsTests
    {
        [TestCase(FormationType.Column)]
        [TestCase(FormationType.Line)]
        [TestCase(FormationType.Wedge)]
        [TestCase(FormationType.Echelon)]
        [TestCase(FormationType.Diamond)]
        public void Build_ReturnsExactCount(FormationType type)
        {
            for (int count = 1; count <= 40; count++)
            {
                var offsets = FormationOffsets.Build(type, count, 10f);
                Assert.That(offsets.Count, Is.EqualTo(count), $"{type} مع {count} وحدة");
            }
        }

        [Test]
        public void Build_ZeroOrNegativeCount_ReturnsEmpty()
        {
            Assert.That(FormationOffsets.Build(FormationType.Line, 0, 10f).Count, Is.EqualTo(0));
            Assert.That(FormationOffsets.Build(FormationType.Line, -5, 10f).Count, Is.EqualTo(0));
        }

        [TestCase(FormationType.Column)]
        [TestCase(FormationType.Line)]
        [TestCase(FormationType.Wedge)]
        [TestCase(FormationType.Echelon)]
        [TestCase(FormationType.Diamond)]
        public void Build_NoTwoUnitsShareSameSpot(FormationType type)
        {
            var offsets = FormationOffsets.Build(type, 12, 10f);

            for (int i = 0; i < offsets.Count; i++)
            {
                for (int j = i + 1; j < offsets.Count; j++)
                {
                    float distance = Vector3.Distance(offsets[i], offsets[j]);
                    Assert.That(distance, Is.GreaterThan(0.5f),
                        $"{type}: الوحدة {i} و{j} متراكبتان.");
                }
            }
        }

        [Test]
        public void Column_ExtendsBackwards()
        {
            var offsets = FormationOffsets.Build(FormationType.Column, 5, 10f);

            Assert.That(offsets[0].z, Is.EqualTo(0f).Within(0.001f), "القائد في المقدمة.");
            Assert.That(offsets[4].z, Is.EqualTo(-40f).Within(0.01f));
        }

        [Test]
        public void Line_IsCenteredOnZero()
        {
            var offsets = FormationOffsets.Build(FormationType.Line, 5, 10f);

            // 5 وحدات بتباعد 10 → من -20 إلى +20
            Assert.That(offsets[0].x, Is.EqualTo(-20f).Within(0.01f));
            Assert.That(offsets[4].x, Is.EqualTo(20f).Within(0.01f));

            float sum = 0f;
            foreach (var offset in offsets) sum += offset.x;
            Assert.That(sum, Is.EqualTo(0f).Within(0.01f), "الخط يجب أن يكون متمركزًا.");
        }

        [Test]
        public void Line_IsWiderThanColumn()
        {
            var line = FormationOffsets.Build(FormationType.Line, 10, 10f);
            var column = FormationOffsets.Build(FormationType.Column, 10, 10f);

            Assert.That(FormationOffsets.EstimatedWidth(FormationType.Line, 10, 10f),
                Is.GreaterThan(FormationOffsets.EstimatedWidth(FormationType.Column, 10, 10f)));
        }

        [Test]
        public void Wedge_StartsWithPointAtOrigin()
        {
            var offsets = FormationOffsets.Build(FormationType.Wedge, 7, 10f);

            Assert.That(offsets[0], Is.EqualTo(Vector3.zero), "الرأس عند المركز.");
        }

        [Test]
        public void Wedge_IsSymmetricLeftRight()
        {
            var offsets = FormationOffsets.Build(FormationType.Wedge, 9, 10f);

            // نجمع الإزاحات؛ التماثل يعني أن مجموع x = 0
            float sumX = 0f;
            foreach (var offset in offsets) sumX += offset.x;

            Assert.That(sumX, Is.EqualTo(0f).Within(0.001f), "الوتد يجب أن يكون متماثلًا.");
        }

        [Test]
        public void Echelon_StepsBackAsItStepsAside()
        {
            var offsets = FormationOffsets.Build(FormationType.Echelon, 4, 10f);

            for (int i = 1; i < offsets.Count; i++)
            {
                Assert.That(offsets[i].x, Is.GreaterThan(offsets[i - 1].x));
                Assert.That(offsets[i].z, Is.LessThan(offsets[i - 1].z),
                    "المائل يجب أن يتقهقر كلما ابتعد جانبيًا.");
            }
        }

        [Test]
        public void Diamond_CenterIsFirst_OthersSurroundIt()
        {
            var offsets = FormationOffsets.Build(FormationType.Diamond, 9, 10f);

            Assert.That(offsets[0], Is.EqualTo(Vector3.zero));

            for (int i = 1; i < offsets.Count; i++)
                Assert.That(offsets[i].magnitude, Is.GreaterThan(1f), "البقية حول المركز.");
        }

        // ── التوجيه في العالم ──

        [Test]
        public void ToWorld_ZeroHeading_IsAxisAligned()
        {
            var center = new Vector3(100f, 0f, 200f);
            var result = FormationOffsets.ToWorld(new Vector3(0f, 0f, 10f), center, 0f);

            // أمام = +Z عند heading 0
            Assert.That(result.x, Is.EqualTo(100f).Within(0.01f));
            Assert.That(result.z, Is.EqualTo(210f).Within(0.01f));
        }

        [Test]
        public void ToWorld_NinetyHeading_RotatesToEast()
        {
            var center = Vector3.zero;
            var result = FormationOffsets.ToWorld(new Vector3(0f, 0f, 10f), center, 90f);

            // heading 90 = شرق → أمام يصبح +X
            Assert.That(result.x, Is.EqualTo(10f).Within(0.01f));
            Assert.That(result.z, Is.EqualTo(0f).Within(0.01f));
        }

        [Test]
        public void ToWorld_PreservesDistances()
        {
            var center = new Vector3(500f, 0f, -300f);
            var offset = new Vector3(30f, 0f, 40f);

            foreach (float heading in new[] { 0f, 37f, 90f, 180f, 271f })
            {
                Vector3 world = FormationOffsets.ToWorld(offset, center, heading);

                Assert.That(new Vector2(world.x - center.x, world.z - center.z).magnitude,
                    Is.EqualTo(50f).Within(0.01f), $"الدوران يجب ألا يغيّر المسافة (heading {heading}).");
            }
        }

        [Test]
        public void BuildWorldPositions_RespectsMaxWidth()
        {
            var positions = FormationOffsets.BuildWorldPositions(
                FormationType.Line, 20, Vector3.zero, 0f, spacingMeters: 50f, maxWidthMeters: 200f);

            float maxX = 0f;
            foreach (var position in positions)
                maxX = Mathf.Max(maxX, Mathf.Abs(position.x));

            Assert.That(maxX, Is.LessThanOrEqualTo(101f),
                "التباعد يجب أن يتقلّص ليبقى الخط داخل عرض الممر.");
        }

        [Test]
        public void BuildWorldPositions_AllPositionsUnique()
        {
            var positions = FormationOffsets.BuildWorldPositions(
                FormationType.Wedge, 15, new Vector3(1200f, 0f, -800f), 42f, 40f);

            Assert.That(positions.Count, Is.EqualTo(15));

            for (int i = 0; i < positions.Count; i++)
                for (int j = i + 1; j < positions.Count; j++)
                    Assert.That(Vector3.Distance(positions[i], positions[j]), Is.GreaterThan(0.5f));
        }

        // ── التوصية ──

        [Test]
        public void Recommend_NarrowTerrainAlwaysColumn()
        {
            Assert.That(FormationOffsets.Recommend(UnitRole.Armor, true, narrowTerrain: true),
                Is.EqualTo(FormationType.Column));
            Assert.That(FormationOffsets.Recommend(UnitRole.Infantry, false, narrowTerrain: true),
                Is.EqualTo(FormationType.Column));
        }

        [Test]
        public void Recommend_ReconMoving_IsWedge()
        {
            Assert.That(FormationOffsets.Recommend(UnitRole.Recon, moving: true, narrowTerrain: false),
                Is.EqualTo(FormationType.Wedge));
        }

        [Test]
        public void Recommend_DefendingInfantry_IsLine()
        {
            Assert.That(FormationOffsets.Recommend(UnitRole.Infantry, moving: false, narrowTerrain: false),
                Is.EqualTo(FormationType.Line));
        }

        [Test]
        public void Recommend_DefendingArmor_IsDiamond()
        {
            Assert.That(FormationOffsets.Recommend(UnitRole.Armor, moving: false, narrowTerrain: false),
                Is.EqualTo(FormationType.Diamond));
        }

        [Test]
        public void Recommend_SupplyMoving_IsColumn()
        {
            Assert.That(FormationOffsets.Recommend(UnitRole.Supply, moving: true, narrowTerrain: false),
                Is.EqualTo(FormationType.Column));
        }

        [TestCase(FormationType.Column, "عمود")]
        [TestCase(FormationType.Line, "خط")]
        [TestCase(FormationType.Wedge, "وتد")]
        [TestCase(FormationType.Echelon, "مائل")]
        [TestCase(FormationType.Diamond, "ماسة")]
        public void Describe_ReturnsArabic(FormationType type, string expected)
        {
            Assert.That(FormationOffsets.Describe(type), Is.EqualTo(expected));
        }
    }
}

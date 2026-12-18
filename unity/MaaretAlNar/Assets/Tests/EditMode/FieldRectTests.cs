using MaN.Setup.Model;
using NUnit.Framework;
using UnityEngine;

namespace MaN.Tests.EditMode
{
    /// <summary>
    /// اختبارات FieldRect: الحدود، الدوران، الاحتواء، وزوايا الرسم.
    /// </summary>
    public sealed class FieldRectTests
    {
        [Test]
        public void ValidRect_Passes()
        {
            var rect = new FieldRect(0f, 0f, 1000f, 500f, 0f);
            Assert.IsTrue(rect.IsValid(8000f, 8000f, out string error), error);
        }

        [Test]
        public void ZeroWidth_Fails()
        {
            var rect = new FieldRect(0f, 0f, 0f, 500f);
            Assert.IsFalse(rect.IsValid(8000f, 8000f, out _));
        }

        [Test]
        public void RotationOutOfRange_Fails()
        {
            var rect = new FieldRect(0f, 0f, 100f, 100f, 360f);
            Assert.IsFalse(rect.IsValid(8000f, 8000f, out _));
        }

        [Test]
        public void ContainsPoint_Inside_IsTrue()
        {
            var rect = new FieldRect(0f, 0f, 1000f, 400f);
            Assert.IsTrue(rect.ContainsPoint(0f, 0f));
            Assert.IsTrue(rect.ContainsPoint(480f, 190f));
        }

        [Test]
        public void ContainsPoint_Outside_IsFalse()
        {
            var rect = new FieldRect(0f, 0f, 1000f, 400f);
            Assert.IsFalse(rect.ContainsPoint(600f, 0f));
            Assert.IsFalse(rect.ContainsPoint(0f, 300f));
        }

        [Test]
        public void ContainsPoint_RespectsMargin()
        {
            var rect = new FieldRect(0f, 0f, 1000f, 400f);
            Assert.IsFalse(rect.ContainsPoint(520f, 0f));
            Assert.IsTrue(rect.ContainsPoint(520f, 0f, marginMeters: 50f));
        }

        [Test]
        public void RotatedRect_ContainsPointOnRotatedAxis()
        {
            // مستطيل 1000×200 مُدوّر 90° ⇒ يمتد فعليًا 200 شرقًا و1000 شمالًا
            var rect = new FieldRect(0f, 0f, 1000f, 200f, 90f);

            Assert.IsTrue(rect.ContainsPoint(0f, 400f), "نقطة على المحور الشمالي يجب أن تكون داخلة");
            Assert.IsFalse(rect.ContainsPoint(400f, 0f), "نقطة على المحور الشرقي يجب أن تكون خارجة");
        }

        [Test]
        public void GetCorners_ReturnsFourPoints()
        {
            var rect = new FieldRect(0f, 0f, 100f, 50f);
            var corners = rect.GetCorners();

            Assert.That(corners.Length, Is.EqualTo(4));
            // مساحة المستطيل من الزوايا = العرض × العمق
            float area = Mathf.Abs(
                (corners[0].x * (corners[1].y - corners[3].y) +
                 corners[1].x * (corners[2].y - corners[0].y) +
                 corners[2].x * (corners[3].y - corners[1].y) +
                 corners[3].x * (corners[0].y - corners[2].y)) * 0.5f);

            Assert.That(area, Is.EqualTo(100f * 50f).Within(1f));
        }

        [Test]
        public void EdgeBand_South_IsAtBottom()
        {
            var band = FieldRect.EdgeBand(8000f, 8000f, FieldRect.Side.South, 1200f);
            Assert.That(band.CenterNorthMeters, Is.LessThan(0f));
            Assert.That(band.WidthMeters, Is.EqualTo(8000f));
            Assert.That(band.DepthMeters, Is.EqualTo(1200f));
        }

        [Test]
        public void EdgeBand_North_IsAtTop()
        {
            var band = FieldRect.EdgeBand(8000f, 8000f, FieldRect.Side.North, 1000f);
            Assert.That(band.CenterNorthMeters, Is.GreaterThan(0f));
            Assert.That(band.CenterNorthMeters, Is.EqualTo(3500f).Within(1f));
        }

        [Test]
        public void EdgeBand_WestAndEast_UseDepthAsWidth()
        {
            var west = FieldRect.EdgeBand(8000f, 8000f, FieldRect.Side.West, 800f);
            Assert.That(west.WidthMeters, Is.EqualTo(800f));
            Assert.That(west.DepthMeters, Is.EqualTo(8000f));
            Assert.That(west.CenterEastMeters, Is.LessThan(0f));
        }

        [Test]
        public void EdgeBand_SouthIsInsideField()
        {
            var band = FieldRect.EdgeBand(8000f, 8000f, FieldRect.Side.South, 1200f);
            Assert.IsTrue(band.IsValid(8000f, 8000f, out string error), error);
            Assert.IsTrue(band.ContainsPoint(0f, -3400f));
        }
    }
}

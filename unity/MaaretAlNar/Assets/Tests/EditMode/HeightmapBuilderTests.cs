using MaN.Map.Dem;
using NUnit.Framework;
using UnityEngine;

namespace MaN.Tests.EditMode
{
    /// <summary>
    /// اختبارات HeightmapBuilder: صحة البناء، التطبيع، ودقة أخذ العينات.
    /// </summary>
    public sealed class HeightmapBuilderTests
    {
        [Test]
        public void Build_FlatTerrain_ProducesNonDegenerateData()
        {
            var heights = new float[16 * 16];
            for (int i = 0; i < heights.Length; i++) heights[i] = 100f;

            TerrainData data = HeightmapBuilder.Build(heights, 16, 16, 5000f, 5000f, 33);

            Assert.IsNotNull(data);
            Assert.That(data.heightmapResolution, Is.EqualTo(33));
            Assert.That(data.size.x, Is.EqualTo(5000f));
            Assert.That(data.size.z, Is.EqualTo(5000f));
            // تسطّح: الارتفاع من 0 إلى 1 متر (حماية)
            Assert.That(data.size.y, Is.InRange(0.5f, 1.5f));

            Object.DestroyImmediate(data);
        }

        [Test]
        public void Build_RampTerrain_PreservesGradient()
        {
            const int size = 32;
            var heights = new float[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    heights[y * size + x] = x * 10f; // 0..310 من الغرب للشرق

            TerrainData data = HeightmapBuilder.Build(heights, size, size, 8000f, 8000f, 65);
            float west = data.GetInterpolatedHeight(0.05f, 0.5f);
            float east = data.GetInterpolatedHeight(0.95f, 0.5f);

            Assert.That(east, Is.GreaterThan(west + 100f),
                "التدرّج من الغرب للشرق لم يُحفظ.");
            Object.DestroyImmediate(data);
        }

        [Test]
        public void Build_InvalidInput_Throws()
        {
            var heights = new float[10];
            Assert.Throws<System.ArgumentException>(() =>
                HeightmapBuilder.Build(heights, 4, 4, 1000f, 1000f, 33));
        }
    }
}

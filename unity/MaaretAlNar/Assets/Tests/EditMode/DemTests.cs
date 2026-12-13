using System.IO;
using MaN.Map.Dem;
using NUnit.Framework;
using UnityEngine;

namespace MaN.Tests.EditMode
{
    /// <summary>
    /// اختبارات DEM: التوليد، القراءة، التحقق من metadata، والتطابق مع الـ anchor.
    /// </summary>
    public sealed class DemTests
    {
        private string _tempDir;

        [SetUp]
        public void SetUp()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "MaN_DemTests_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_tempDir))
                Directory.Delete(_tempDir, recursive: true);
        }

        [Test]
        public void GenerateAndSave_ProducesValidFiles()
        {
            var options = new DemGenerator.Options
            {
                Id = "test-terrain",
                Width = 64,
                Height = 48,
                CenterLat = 14.7950,
                CenterLon = 42.9530,
                SizeKmX = 8.0,
                SizeKmY = 8.0,
                MinElevation = 0f,
                MaxElevation = 250f,
                Seed = 42
            };

            DemMetadata meta = DemGenerator.GenerateAndSave(options, _tempDir);

            Assert.IsTrue(meta.IsValid(out string error), error);
            Assert.That(meta.width, Is.EqualTo(64));
            Assert.That(meta.height, Is.EqualTo(48));
            Assert.IsTrue(File.Exists(Path.Combine(_tempDir, meta.fileName)));
            Assert.IsTrue(File.Exists(Path.Combine(_tempDir, "test-terrain.json")));
        }

        [Test]
        public void GeneratedHeights_AreWithinRequestedRange()
        {
            var options = new DemGenerator.Options
            {
                Id = "range-test",
                Width = 32,
                Height = 32,
                MinElevation = 10f,
                MaxElevation = 90f,
                Seed = 7
            };

            float[] heights = DemGenerator.GenerateHeights(options);
            foreach (float h in heights)
            {
                Assert.That(h, Is.InRange(10f - 1f, 90f + 1f));
                Assert.IsFalse(float.IsNaN(h));
            }
        }

        [Test]
        public void LoadHeightsAsync_RoundTripsGeneratedData()
        {
            var options = new DemGenerator.Options
            {
                Id = "round-trip",
                Width = 24,
                Height = 20,
                MinElevation = 5f,
                MaxElevation = 55f,
                Seed = 99
            };

            DemMetadata meta = DemGenerator.GenerateAndSave(options, _tempDir);

            float[] heights = DemLoader.LoadHeightsAsync(
                meta,
                Path.Combine(_tempDir, meta.fileName)).GetAwaiter().GetResult();

            Assert.That(heights.Length, Is.EqualTo(24 * 20));
            foreach (float h in heights)
                Assert.IsFalse(float.IsNaN(h));
        }

        [Test]
        public void DemMetadata_InvalidValues_AreRejected()
        {
            var meta = new DemMetadata
            {
                width = 0,
                height = 10,
                centerLat = 14.0,
                centerLon = 42.0,
                sizeKmX = 8.0,
                sizeKmY = 8.0,
                fileName = "x.raw"
            };

            Assert.IsFalse(meta.IsValid(out _));

            meta.width = 10;
            Assert.IsTrue(meta.IsValid(out _));

            meta.centerLat = 100.0;
            Assert.IsFalse(meta.IsValid(out _));
        }

        [Test]
        public void MatchesAnchor_AcceptsMatchingDimensions()
        {
            var anchor = ScriptableObject.CreateInstance<MaN.Map.Georeference.MapAnchor>();
            var meta = new DemMetadata
            {
                width = 100,
                height = 100,
                centerLat = anchor.LatitudeDeg,
                centerLon = anchor.LongitudeDeg,
                sizeKmX = anchor.WidthKm,
                sizeKmY = anchor.HeightKm,
                fileName = "match.raw"
            };

            Assert.IsTrue(DemLoader.MatchesAnchor(meta, anchor));

            meta.centerLat += 0.01; // ~1.1 كم بعيدًا
            Assert.IsFalse(DemLoader.MatchesAnchor(meta, anchor));

            Object.DestroyImmediate(anchor);
        }
    }
}

using System;
using System.IO;
using System.Text;
using MaN.Foundation.Core;
using Newtonsoft.Json;
using UnityEngine;

namespace MaN.Map.Dem
{
    /// <summary>
    /// مولّد DEM إجرائي للاختبار والتطوير فقط (بديل عند غياب بيانات حقيقية).
    ///
    /// ⚠️ لا يُستخدم في الإنتاج: التضاريس هنا ليست حقيقية.
    /// الإنتاج: حمّل Copernicus GLO-30 / SRTM عبر أداة المرحلة (سكربت بايثون خارجي)
    /// أو من مزوّد مرخّص، ثم ضع الملفات في StreamingAssets/Dem/.
    ///
    /// يولّد:
    ///   - heightmap بضجيج Perlin متعدد الأوكتافات (منخفض التردد).
    ///   - تدرّجًا ساحليًا (من 0 عند الحافة الغربية إلى ارتفاع عند الشرق) لساحات مثل الحديدة.
    ///   - ملفات: <id>.raw (int16 LE) + <id>.json (metadata).
    /// </summary>
    public static class DemGenerator
    {
        public sealed class Options
        {
            public string Id = "procedural";
            public string DisplayName = "Procedural Test Terrain";
            public int Width = 256;
            public int Height = 256;
            public double CenterLat = 14.7950;
            public double CenterLon = 42.9530;
            public double SizeKmX = 8.0;
            public double SizeKmY = 8.0;
            public float MinElevation = 0f;
            public float MaxElevation = 120f;
            public int Seed = 12345;
            public bool CoastalGradient = true;
            public float BaseFrequency = 4.0f;
            public int Octaves = 5;
            public float Persistence = 0.5f;
            public float Lacunarity = 2.0f;
        }

        /// <summary>
        /// يولّد DEM ويحفظه على القرص (raw + json). يُستدعى من محرر أو أداة أو وضع Play.
        /// </summary>
        public static DemMetadata GenerateAndSave(Options options, string outputDirectory)
        {
            Guard.NotNull(options, nameof(options));
            Guard.NotNullOrWhiteSpace(outputDirectory, nameof(outputDirectory));
            Guard.InRange(options.Width, 2, 8192, nameof(options.Width));
            Guard.InRange(options.Height, 2, 8192, nameof(options.Height));

            Directory.CreateDirectory(outputDirectory);

            float[] heights = GenerateHeights(options);

            var meta = new DemMetadata
            {
                id = options.Id,
                source = "procedural-test",
                width = options.Width,
                height = options.Height,
                centerLat = options.CenterLat,
                centerLon = options.CenterLon,
                sizeKmX = options.SizeKmX,
                sizeKmY = options.SizeKmY,
                minElevation = options.MinElevation,
                maxElevation = options.MaxElevation,
                noDataValue = -32768.0,
                format = "int16-le",
                fileName = $"{options.Id}.raw",
                license = "Generated in-project — free to use for development/testing.",
                attribution = "Ma'rakat Al-Nar procedural DEM (Phase 1 test only).",
                generatedAtUtc = DateTime.UtcNow.ToString("O"),
                notes = $"Procedural (seed={options.Seed}, octaves={options.Octaves}). NOT real terrain."
            };

            string rawPath = Path.Combine(outputDirectory, meta.fileName);
            WriteRawInt16(rawPath, heights);

            string jsonPath = Path.Combine(outputDirectory, $"{options.Id}.json");
            File.WriteAllText(jsonPath, JsonConvert.SerializeObject(meta, Formatting.Indented), Encoding.UTF8);

            return meta;
        }

        /// <summary>
        /// ينتج مصفوفة ارتفاعات من الضجيج (بدون كتابة ملفات).
        /// </summary>
        public static float[] GenerateHeights(Options options)
        {
            int w = options.Width;
            int h = options.Height;
            var heights = new float[w * h];

            var random = new System.Random(options.Seed);
            // إزاحات عشوائية لكل أوكتاف (لتفادي تكرار النمط عند 0,0)
            var offsets = new Vector2[options.Octaves];
            for (int i = 0; i < offsets.Length; i++)
            {
                offsets[i] = new Vector2(
                    (float)random.NextDouble() * 1000f,
                    (float)random.NextDouble() * 1000f);
            }

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)(w - 1);
                    float v = y / (float)(h - 1);

                    float amplitude = 1f;
                    float frequency = options.BaseFrequency;
                    float noiseSum = 0f;
                    float amplitudeSum = 0f;

                    for (int o = 0; o < options.Octaves; o++)
                    {
                        noiseSum += Mathf.PerlinNoise(
                            u * frequency + offsets[o].x,
                            v * frequency + offsets[o].y) * amplitude;
                        amplitudeSum += amplitude;
                        amplitude *= options.Persistence;
                        frequency *= options.Lacunarity;
                    }

                    float normalized = amplitudeSum > 0f ? noiseSum / amplitudeSum : 0.5f;

                    // تدرّج ساحلي: الغرب منخفض (بحر/ساحل) والشرق مرتفع
                    if (options.CoastalGradient)
                    {
                        float coastFalloff = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u * 1.4f - 0.2f));
                        normalized *= coastFalloff;
                    }

                    heights[y * w + x] = Mathf.Lerp(options.MinElevation, options.MaxElevation, Mathf.Clamp01(normalized));
                }
            }

            // تطويع الحواف (منع الانقطاع عند التجانب)
            ApplyEdgeFeather(heights, w, h, options.MinElevation, featherCells: Mathf.Max(1, w / 64));
            return heights;
        }

        private static void ApplyEdgeFeather(float[] heights, int w, int h, float minElevation, int featherCells)
        {
            int f = Math.Max(1, featherCells);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int distX = Math.Min(x, w - 1 - x);
                    int distY = Math.Min(y, h - 1 - y);
                    int dist = Math.Min(distX, distY);
                    if (dist >= f) continue;

                    float t = dist / (float)f; // 0 على الحافة → 1 بالداخل
                    int idx = y * w + x;
                    heights[idx] = Mathf.Lerp(minElevation, heights[idx], t);
                }
            }
        }

        private static void WriteRawInt16(string path, float[] heights)
        {
            using var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16);
            using var writer = new BinaryWriter(stream, Encoding.UTF8);
            foreach (float height in heights)
            {
                int v = Mathf.RoundToInt(Mathf.Clamp(height, -32000f, 32000f));
                writer.Write((short)v);
            }
        }
    }
}

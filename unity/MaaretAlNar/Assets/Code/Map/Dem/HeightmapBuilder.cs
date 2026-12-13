using MaN.Foundation.Core;
using UnityEngine;

namespace MaN.Map.Dem
{
    /// <summary>
    /// يبني <see cref="TerrainData"/> من مصفوفة ارتفاعات DEM.
    ///
    /// المسؤوليات:
    ///   1. تحويل heights (meter) إلى normalized heights [0,1] (متطلب Unity Terrain).
    ///   2. تطبيق Terrain Layers (مواد أرضية) حسب الارتفاع/الانحدار.
    ///   3. إنشاء TerrainData مع resolution مدروس للأداء.
    ///   4. تعيين TerrainCollider (Heightmap).
    ///
    /// الأداء:
    ///   - resolution 513 (2^9+1) لساحة 8 كم → 15.6م/بكسل (مناسب للعبة).
    ///   - resolution 1025 لساحة 5 كم → 4.9م/بكسل (لقطات قريبة).
    ///   - لا يزيد عن 2049 (خطر ذاكرة).
    /// </summary>
    public static class HeightmapBuilder
    {
        public const int DefaultResolution = 513;
        public const int HighResolution = 1025;
        public const int MaxResolution = 2049;

        /// <summary>
        /// يبني TerrainData من heights مأخوذة من DEM.
        /// </summary>
        /// <param name="heights">ارتفاعات بالمتر (length = demWidth*demHeight).</param>
        /// <param name="demWidth">عرض DEM.</param>
        /// <param name="demHeight">ارتفاع DEM.</param>
        /// <param name="widthMeters">عرض الساحة (متر).</param>
        /// <param name="heightMeters">طول الساحة (متر).</param>
        /// <param name="targetResolution">دقة Terrain (يُفضّل 513).</param>
        /// <param name="terrainLayers">طبقات الأرض (Sand/Gravel/Rock/Urban اختيارية).</param>
        public static TerrainData Build(
            float[] heights,
            int demWidth,
            int demHeight,
            float widthMeters,
            float heightMeters,
            int targetResolution = DefaultResolution,
            TerrainLayer[] terrainLayers = null)
        {
            Guard.NotNull(heights, nameof(heights));
            Guard.InRange(demWidth, 2, 8192, nameof(demWidth));
            Guard.InRange(demHeight, 2, 8192, nameof(demHeight));
            if (heights.Length != demWidth * demHeight)
                throw new System.ArgumentException(
                    $"length heights ({heights.Length}) != demWidth*demHeight ({demWidth * demHeight}).");

            int resolution = Mathf.Clamp(targetResolution, 33, MaxResolution);

            // 1. تطبيع الارتفاعات إلى [0,1] مع الحفاظ على min/max الحقيقيين لحساب الارتفاع الفعلي.
            float minElevation = float.MaxValue;
            float maxElevation = float.MinValue;
            for (int i = 0; i < heights.Length; i++)
            {
                float h = heights[i];
                if (h < minElevation) minElevation = h;
                if (h > maxElevation) maxElevation = h;
            }

            // حماية من التسطّح (كل الارتفاعات متساوية)
            if (Mathf.Approximately(minElevation, maxElevation))
                maxElevation = minElevation + 1f;

            float elevationRange = maxElevation - minElevation;
            var normalized = new float[resolution, resolution];

            // 2. إعادة أخذ العينات (bilinear) من DEM إلى الدقة المطلوبة
            for (int y = 0; y < resolution; y++)
            {
                float v = y / (float)(resolution - 1) * (demHeight - 1);
                int y0 = Mathf.FloorToInt(v);
                int y1 = Mathf.Min(y0 + 1, demHeight - 1);
                float ty = v - y0;

                for (int x = 0; x < resolution; x++)
                {
                    float u = x / (float)(resolution - 1) * (demWidth - 1);
                    int x0 = Mathf.FloorToInt(u);
                    int x1 = Mathf.Min(x0 + 1, demWidth - 1);
                    float tx = u - x0;

                    float h00 = heights[y0 * demWidth + x0];
                    float h10 = heights[y0 * demWidth + x1];
                    float h01 = heights[y1 * demWidth + x0];
                    float h11 = heights[y1 * demWidth + x1];

                    float h0 = Mathf.Lerp(h00, h10, tx);
                    float h1 = Mathf.Lerp(h01, h11, tx);
                    float h = Mathf.Lerp(h0, h1, ty);

                    normalized[y, x] = Mathf.Clamp01((h - minElevation) / elevationRange);
                }
            }

            // 3. إنشاء TerrainData
            // Unity Terrain يستخدم SetHeights(x, y, float[,]) حيث y = الصف (شمال/جنوب)
            int clampedResolution = Mathf.Min(resolution, (int)(Mathf.Max(widthMeters, heightMeters) / 2f));
            if (clampedResolution < resolution)
            {
                // لا نقلل الدقة الصريحة، لكن نحذر عند الحاجة
                Debug.LogWarning($"[HeightmapBuilder] الدقة {resolution} قد تكون مفرطة لحجم {widthMeters}م.");
            }

            var data = new TerrainData
            {
                heightmapResolution = resolution,
                size = new Vector3(widthMeters, elevationRange, heightMeters),
                alphamapResolution = Mathf.Clamp(resolution, 64, 1024),
                baseMapResolution = Mathf.Clamp(resolution / 2, 32, 1024)
            };

            data.SetHeights(0, 0, normalized);
            data.SetBaseMapDirty();

            // 4. Terrain Layers (اختياري — يظهر بدون مواد إن لم تُمرَّر)
            if (terrainLayers != null && terrainLayers.Length > 0)
            {
                data.terrainLayers = terrainLayers;
                ApplyLayerBlend(data, terrainLayers.Length, resolution);
            }

            return data;
        }

        /// <summary>
        /// يمزج طبقات الأرض حسب الارتفاع: منخفض = رمل، مرتفع = صخر.
        /// يبني alphamap بقنوات متعددة (حتى 8 طبقات مدعومة في URP Terrain).
        /// </summary>
        private static void ApplyLayerBlend(TerrainData data, int layerCount, int resolution)
        {
            int alphaRes = data.alphamapResolution;
            int channels = layerCount;
            var splat = new float[alphaRes, alphaRes, channels];

            for (int y = 0; y < alphaRes; y++)
            {
                float v = y / (float)(alphaRes - 1);
                for (int x = 0; x < alphaRes; x++)
                {
                    float u = x / (float)(alphaRes - 1);
                    float heightNorm = data.GetInterpolatedHeight(u, v) / Mathf.Max(0.01f, data.size.y);

                    for (int c = 0; c < channels; c++)
                    {
                        // توزيع الجاوسي حول مستوى ارتفاع الطبقة (0..1)
                        float target = channels == 1 ? 0f : c / (float)(channels - 1);
                        float d = Mathf.Abs(heightNorm - target);
                        splat[y, x, c] = Mathf.Exp(-d * d * 8f);
                    }

                    // تطبيع
                    float sum = 0f;
                    for (int c = 0; c < channels; c++) sum += splat[y, x, c];
                    if (sum > 1e-5f)
                        for (int c = 0; c < channels; c++) splat[y, x, c] /= sum;
                }
            }

            data.SetAlphamaps(0, 0, splat);
        }
    }
}

using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using MaN.Map.Dem;
using MaN.Map.Georeference;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace MaN.Map.Runtime
{
    /// <summary>
    /// خدمة تحميل الخريطة: تنفّذ pipeline المرحلة 1 كاملًا:
    ///
    ///   MapDefinition → DEM (metadata + raw) → HeightmapBuilder → Terrain GameObject
    ///
    /// خصائص:
    ///   - Async لا يحجب الـ main thread (DEM في Task، Terrain يُبنى على main).
    ///   - Fallback إجرائي عند غياب DEM (للتطوير).
    ///   - يصدر MapLoadResult للتشخيص/العرض.
    ///   - لا يعتمد على أي مزوّد خارجي (OSM/Cesium) — تلك طبقات لاحقة.
    ///
    /// الاستخدام:
    ///   var service = new MapLoaderService();
    ///   MapLoadResult result = await service.LoadAsync(definition, parentTransform, mapOrigin);
    /// </summary>
    public sealed class MapLoaderService
    {
        private readonly Action<string> _log;

        public MapLoaderService(Action<string> log = null)
        {
            _log = log ?? Debug.Log;
        }

        /// <summary>
        /// يحمّل الخريطة كاملة. تُستدعى من MonoBehaviour أو من test.
        /// </summary>
        /// <param name="definition">تعريف الخريطة.</param>
        /// <param name="parent">الجذر الذي يُوضع تحته Terrain (عادة WorldRoot).</param>
        /// <param name="mapOrigin">MapOrigin لتهيئة التحويلات (أو null لإنشاء واحد).</param>
        /// <param name="generatedDemOutputDirectory">
        /// مجلد كتابة DEM الإجرائي عند الفشل (عادة Application.streamingAssetsPath/Dem).
        /// </param>
        public async Task<MapLoadResult> LoadAsync(
            MapDefinition definition,
            Transform parent,
            MapOrigin mapOrigin = null,
            string generatedDemOutputDirectory = null,
            CancellationToken ct = default)
        {
            var swTotal = Stopwatch.StartNew();
            var result = new MapLoadResult
            {
                MapId = definition != null && definition.Anchor != null ? definition.Anchor.Id : "unknown",
                Attribution = definition != null ? definition.AttributionText : string.Empty,
                CompletedAtUtc = DateTime.UtcNow
            };

            if (definition == null)
            {
                result.Success = false;
                result.ErrorMessage = "MapDefinition فارغ.";
                return result;
            }

            if (!definition.IsValid(out string definitionError))
            {
                result.Success = false;
                result.ErrorMessage = definitionError;
                return result;
            }

            if (mapOrigin != null)
                mapOrigin.Initialize(definition.Anchor, parent);

            // 1) تحميل DEM
            var swDem = Stopwatch.StartNew();
            float[] heights;
            DemMetadata meta;

            try
            {
                (heights, meta) = await LoadDemOrFallbackAsync(
                    definition, generatedDemOutputDirectory, ct);
            }
            catch (OperationCanceledException)
            {
                result.Success = false;
                result.ErrorMessage = "تم إلغاء تحميل الخريطة.";
                return result;
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.ErrorMessage = $"فشل تحميل DEM: {ex.Message}";
                Debug.LogException(ex);
                return result;
            }

            swDem.Stop();
            result.DemLoadDurationMs = swDem.Elapsed.TotalMilliseconds;
            result.DemWidth = meta.width;
            result.DemHeight = meta.height;
            result.UsedProceduralFallback = meta.source == "procedural-test";

            (result.MinElevation, result.MaxElevation, result.MeanElevation) = ComputeStats(heights);

            // 2) بناء Terrain (main thread)
            var swTerrain = Stopwatch.StartNew();
            try
            {
                TerrainData terrainData = HeightmapBuilder.Build(
                    heights,
                    meta.width,
                    meta.height,
                    definition.Anchor.WidthMeters,
                    definition.Anchor.HeightMeters_,
                    definition.HeightmapResolution,
                    definition.TerrainLayers);

                var terrainGo = new GameObject($"Terrain_{definition.Anchor.Id}");
                if (parent != null) terrainGo.transform.SetParent(parent, false);

                var terrain = terrainGo.AddComponent<Terrain>();
                terrain.terrainData = terrainData;
                terrain.drawInstanced = true;
                terrain.heightmapPixelError = 2f;
                terrain.basemapDistance = 1500f;

                var collider = terrainGo.AddComponent<TerrainCollider>();
                collider.terrainData = terrainData;

                swTerrain.Stop();
                result.TerrainBuildDurationMs = swTerrain.Elapsed.TotalMilliseconds;
                result.WidthMeters = definition.Anchor.WidthMeters;
                result.HeightMeters = definition.Anchor.HeightMeters_;
                result.Success = true;

                _log($"[MapLoader] تم بناء Terrain '{terrainGo.name}' بدقة {terrainData.heightmapResolution}.");
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.ErrorMessage = $"فشل بناء Terrain: {ex.Message}";
                Debug.LogException(ex);
                return result;
            }

            swTotal.Stop();
            result.LoadDurationMs = swTotal.Elapsed.TotalMilliseconds;
            result.CompletedAtUtc = DateTime.UtcNow;
            return result;
        }

        /// <summary>
        /// يحمّل DEM من الملف، أو يولّد DEM إجرائيًا عند غيابه (إن كان مسموحًا).
        /// </summary>
        private async Task<(float[] heights, DemMetadata meta)> LoadDemOrFallbackAsync(
            MapDefinition definition,
            string generatedDemOutputDirectory,
            CancellationToken ct)
        {
            string metadataPath = DemLoader.ResolvePath(definition.DemMetadataRelativePath);

            if (System.IO.File.Exists(metadataPath))
            {
                DemMetadata meta = DemLoader.LoadMetadata(metadataPath);
                if (!DemLoader.MatchesAnchor(meta, definition.Anchor))
                {
                    Debug.LogWarning(
                        $"[MapLoader] DEM لا يطابق الساحة (مركز/حجم): {meta.centerLat},{meta.centerLon} vs " +
                        $"{definition.Anchor.LatitudeDeg},{definition.Anchor.LongitudeDeg}. سيُستخدم مع تحذير.");
                }

                string rawPath = System.IO.Path.Combine(
                    System.IO.Path.GetDirectoryName(metadataPath) ?? string.Empty,
                    meta.fileName);

                float[] heights = await DemLoader.LoadHeightsAsync(meta, rawPath, noDataValue: 0f, ct);
                return (heights, meta);
            }

            if (!definition.AllowProceduralFallback)
                throw new System.IO.FileNotFoundException($"DEM غير موجود: {metadataPath}");

            _log("[MapLoader] DEM غير موجود — توليد تضاريس إجرائية (للتطوير فقط).");

            string outputDir = generatedDemOutputDirectory ?? Application.streamingAssetsPath + "/Dem";
            System.IO.Directory.CreateDirectory(outputDir);

            var options = new DemGenerator.Options
            {
                Id = $"{definition.Anchor.Id}-procedural",
                DisplayName = $"{definition.Anchor.DisplayName} (procedural)",
                Width = 256,
                Height = 256,
                CenterLat = definition.Anchor.LatitudeDeg,
                CenterLon = definition.Anchor.LongitudeDeg,
                SizeKmX = definition.Anchor.WidthKm,
                SizeKmY = definition.Anchor.HeightKm,
                MinElevation = 0f,
                MaxElevation = definition.Anchor.KnownMaxElevationMeters > 0f
                    ? definition.Anchor.KnownMaxElevationMeters
                    : 120f,
                Seed = definition.Anchor.Id.GetHashCode()
            };

            DemMetadata generated = DemGenerator.GenerateAndSave(options, outputDir);

            float[] heights = await DemLoader.LoadHeightsAsync(
                generated,
                System.IO.Path.Combine(outputDir, generated.fileName),
                noDataValue: 0f,
                ct);

            return (heights, generated);
        }

        private static (float min, float max, float mean) ComputeStats(float[] heights)
        {
            float min = float.MaxValue;
            float max = float.MinValue;
            double sum = 0.0;

            for (int i = 0; i < heights.Length; i++)
            {
                float h = heights[i];
                if (h < min) min = h;
                if (h > max) max = h;
                sum += h;
            }

            float mean = heights.Length > 0 ? (float)(sum / heights.Length) : 0f;
            return (min, max, mean);
        }
    }
}

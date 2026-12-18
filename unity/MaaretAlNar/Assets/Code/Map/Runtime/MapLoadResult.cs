using System;

namespace MaN.Map.Runtime
{
    /// <summary>
    /// نتيجة تحميل الخريطة: تُستخدم للتشخيص والعرض في HUD/Console.
    /// </summary>
    public sealed class MapLoadResult
    {
        public bool Success;
        public string MapId;
        public string ErrorMessage;

        public double LoadDurationMs;
        public double DemLoadDurationMs;
        public double TerrainBuildDurationMs;

        public int DemWidth;
        public int DemHeight;
        public float MinElevation;
        public float MaxElevation;
        public float MeanElevation;

        public float WidthMeters;
        public float HeightMeters;

        public bool UsedProceduralFallback;
        public string Attribution;

        public DateTime CompletedAtUtc;

        public override string ToString()
        {
            if (!Success)
                return $"MapLoad FAILED: {ErrorMessage}";

            return $"MapLoad OK: {MapId} | {DemWidth}x{DemHeight} | " +
                   $"elev[{MinElevation:F0}..{MaxElevation:F0}]m | " +
                   $"{LoadDurationMs:F0}ms (dem {DemLoadDurationMs:F0}ms, terrain {TerrainBuildDurationMs:F0}ms)" +
                   (UsedProceduralFallback ? " | PROCEDURAL FALLBACK" : string.Empty);
        }
    }
}

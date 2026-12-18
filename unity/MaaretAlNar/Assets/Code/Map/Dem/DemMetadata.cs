using System;
using MaN.Foundation.Core;

namespace MaN.Map.Dem
{
    /// <summary>
    /// وصف بيانات DEM (Digital Elevation Model) — يُقرأ من ملف JSON مرافق أو من رأس الملف.
    ///
    /// الصيغة الافتراضية: Raw Int16 little-endian (شائع في SRTM/Copernicus exports).
    /// القيم بوحدة المتر. NoData يُعامَل كـ 0 ارتفاع (يُعالَج لاحقًا في HeightmapBuilder).
    /// </summary>
    [Serializable]
    public sealed class DemMetadata
    {
        public string id = "";
        public string source = "";       // copernicus-glo30 / srtm-1arcsec / custom
        public int width = 0;
        public int height = 0;
        public double centerLat = 0.0;
        public double centerLon = 0.0;
        public double sizeKmX = 0.0;
        public double sizeKmY = 0.0;
        public double minElevation = 0.0;
        public double maxElevation = 0.0;
        public double noDataValue = -32768.0;
        public string format = "int16-le";  // int16-le | float32-le | png16
        public string fileName = "";
        public string license = "";
        public string attribution = "";
        public string generatedAtUtc = "";
        public string notes = "";

        public int ExpectedSampleCount => width * height;

        public bool IsValid(out string error)
        {
            if (width <= 1 || height <= 1)
            {
                error = "DEM width/height غير صالحين.";
                return false;
            }

            if (!GeoMath.IsValidLatLon(centerLat, centerLon))
            {
                error = "DEM centerLat/centerLon غير صالحين.";
                return false;
            }

            if (sizeKmX <= 0.0 || sizeKmY <= 0.0)
            {
                error = "DEM sizeKmX/sizeKmY يجب أن يكونا > 0.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(fileName))
            {
                error = "DEM fileName فارغ.";
                return false;
            }

            error = null;
            return true;
        }

        public DemMetadata Clone() => (DemMetadata)MemberwiseClone();
    }
}

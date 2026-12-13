using System;
using System.IO;
using System.Text;
using MaN.Foundation.Core;
using Newtonsoft.Json;
using UnityEngine;

namespace MaN.Map.Dem
{
    /// <summary>
    /// محوّل ملفات SRTM .hgt (Big-endian Int16، نموذج شائع من NASA/USGS) إلى
    /// صيغة DEM الداخلية (int16-le + metadata.json).
    ///
    /// ملفات SRTM 1°×1°:
    ///   - N14E042.hgt → يغطي (14..15N, 42..43E).
    ///   - الحجم: 3601×3601×2 = 25.9MB لـ 1-arcsec، أو 1201×1201×2 = 2.9MB لـ 3-arcsec.
    ///   - الصف الأول (row 0) = أقصى شمال (lat_max)، والعمود 0 = أقصى غرب (lon_min).
    ///
    /// الأداة تقتطع من الملف الكبير المربع الذي يغطي الساحة المطلوبة.
    /// </summary>
    public static class SrtmHgtConverter
    {
        /// <summary>
        /// يقتطع من .hgt ويحفظ DEM داخلي (raw int16-le + json).
        /// </summary>
        /// <param name="hgtPath">مسار الملف .hgt.</param>
        /// <param name="sampleCount">عدد العينات لكل ضلع (1201 أو 3601).</param>
        /// <param name="south">خط العرض الجنوبي للساحة (مثلاً 14.70).</param>
        /// <param name="west">خط الطول الغربي (مثلاً 42.90).</param>
        /// <param name="sizeKmX">عرض الساحة (كم).</param>
        /// <param name="sizeKmY">طول الساحة (كم).</param>
        /// <param name="outputDirectory">مجلد الحفظ.</param>
        /// <param name="id">معرّف الخريطة (مثلاً al-hudaydah).</param>
        /// <param name="attribution">نص الإسناد (مثلاً "SRTM 1-arcsec, NASA/USGS — public domain").</param>
        public static DemMetadata Convert(
            string hgtPath,
            int sampleCount,
            double south,
            double west,
            double sizeKmX,
            double sizeKmY,
            string outputDirectory,
            string id,
            string attribution)
        {
            Guard.NotNullOrWhiteSpace(hgtPath, nameof(hgtPath));
            Guard.NotNullOrWhiteSpace(outputDirectory, nameof(outputDirectory));

            if (!File.Exists(hgtPath))
                throw new FileNotFoundException($"ملف SRTM غير موجود: {hgtPath}");

            long expectedBytes = (long)sampleCount * sampleCount * 2;
            var info = new FileInfo(hgtPath);
            if (info.Length != expectedBytes)
                throw new InvalidDataException(
                    $"حجم {hgtPath} غير متوقع: {info.Length} بايت (المتوقع {expectedBytes} لـ {sampleCount}).");

            // ملف SRTM يغطي درجة واحدة كاملة:
            // lat: [tileSouth .. tileSouth+1] ; lon: [tileWest .. tileWest+1]
            int tileSouth = (int)Math.Floor(south);
            int tileWest = (int)Math.Floor(west);

            // مركز الساحة
            double centerLat = south + (sizeKmY * 1000.0 * 0.5) / 111_320.0;
            double centerLon = west + (sizeKmX * 1000.0 * 0.5) / (111_320.0 * Math.Cos(south * GeoConstants.DegreesToRadians));

            // حدود الساحة بالدرجات
            double latSpan = sizeKmY / 111.32;
            double lonSpan = sizeKmX / (111.32 * Math.Cos(south * GeoConstants.DegreesToRadians));

            // مؤشرات البكسل داخل الـ tile:
            // row = (tileNorth - lat) * (sampleCount - 1)
            // col = (lon - tileWest) * (sampleCount - 1)
            double tileNorth = tileSouth + 1.0;
            double tileEast = tileWest + 1.0;

            double north = south + latSpan;
            double east = west + lonSpan;

            int rowTop = Clamp((int)Math.Round((tileNorth - north) * (sampleCount - 1)), 0, sampleCount - 1);
            int rowBottom = Clamp((int)Math.Round((tileNorth - south) * (sampleCount - 1)), 0, sampleCount - 1);
            int colLeft = Clamp((int)Math.Round((west - tileWest) * (sampleCount - 1)), 0, sampleCount - 1);
            int colRight = Clamp((int)Math.Round((east - tileWest) * (sampleCount - 1)), 0, sampleCount - 1);

            if (rowBottom <= rowTop || colRight <= colLeft)
                throw new InvalidDataException("نطاق الاقتطاع غير صالح.");

            int outWidth = colRight - colLeft;
            int outHeight = rowBottom - rowTop;
            var heights = new float[outWidth * outHeight];

            using (var stream = new FileStream(hgtPath, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16))
            {
                var rowBuffer = new byte[sampleCount * 2];
                for (int y = 0; y < outHeight; y++)
                {
                    int srcRow = rowTop + y;
                    stream.Position = (long)srcRow * sampleCount * 2;
                    ReadExact(stream, rowBuffer, rowBuffer.Length);

                    for (int x = 0; x < outWidth; x++)
                    {
                        int srcCol = colLeft + x;
                        int offset = srcCol * 2;
                        short big = (short)((rowBuffer[offset] << 8) | rowBuffer[offset + 1]);
                        heights[y * outWidth + x] = big == -32768 ? 0f : big; // NoData SRTM
                    }
                }
            }

            Directory.CreateDirectory(outputDirectory);

            var meta = new DemMetadata
            {
                id = id,
                source = $"srtm-{sampleCount}",
                width = outWidth,
                height = outHeight,
                centerLat = centerLat,
                centerLon = centerLon,
                sizeKmX = sizeKmX,
                sizeKmY = sizeKmY,
                minElevation = 0,
                maxElevation = 0,
                noDataValue = -32768,
                format = "int16-le",
                fileName = $"{id}.raw",
                license = "SRTM is public domain (NASA/USGS).",
                attribution = attribution,
                generatedAtUtc = DateTime.UtcNow.ToString("O"),
                notes = $"Cropped from {Path.GetFileName(hgtPath)} rows[{rowTop}..{rowBottom}] cols[{colLeft}..{colRight}]."
            };

            WriteRawInt16(Path.Combine(outputDirectory, meta.fileName), heights);
            File.WriteAllText(
                Path.Combine(outputDirectory, $"{id}.json"),
                JsonConvert.SerializeObject(meta, Formatting.Indented),
                Encoding.UTF8);

            return meta;
        }

        private static void ReadExact(Stream stream, byte[] buffer, int count)
        {
            int read = 0;
            while (read < count)
            {
                int n = stream.Read(buffer, read, count - read);
                if (n <= 0) throw new EndOfStreamException("نهاية ملف SRTM مبكرة.");
                read += n;
            }
        }

        private static void WriteRawInt16(string path, float[] heights)
        {
            using var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16);
            using var writer = new BinaryWriter(stream, Encoding.UTF8);
            foreach (float h in heights)
                writer.Write((short)Mathf.Clamp(Mathf.RoundToInt(h), -32000, 32000));
        }

        private static int Clamp(int v, int min, int max) => v < min ? min : v > max ? max : v;
    }
}

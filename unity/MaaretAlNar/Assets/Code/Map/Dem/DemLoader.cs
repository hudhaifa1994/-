using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using MaN.Foundation.Core;
using MaN.Map.Georeference;
using Newtonsoft.Json;
using UnityEngine;

namespace MaN.Map.Dem
{
    /// <summary>
    /// تحميل بيانات DEM من ملفات محلية (StreamingAssets أو مسار مطلق).
    ///
    /// الوظائف:
    ///   1. قراءة metadata.json (وصف الملف).
    ///   2. تحميل raw int16/float32 إلى مصفوفة heights.
    ///   3. معالجة NoData (استبدال بقيمة محددة).
    ///
    /// التصميم:
    ///   - القراءة في ThreadPool عبر Task (لا تحجب الـ main thread).
    ///   - مسارات تعمل على Windows/Linux/macOS وAndroid (StreamingAssets تُنسخ).
    ///   - لا تعتمد على Unity API داخل الـ Task إلا للـ File IO.
    /// </summary>
    public static class DemLoader
    {
        /// <summary>
        /// يقرأ metadata.json بجانب ملف DEM.
        /// </summary>
        public static DemMetadata LoadMetadata(string metadataJsonPath)
        {
            Guard.NotNullOrWhiteSpace(metadataJsonPath, nameof(metadataJsonPath));
            if (!File.Exists(metadataJsonPath))
                throw new FileNotFoundException($"ملف metadata غير موجود: {metadataJsonPath}");

            string json = File.ReadAllText(metadataJsonPath);
            DemMetadata meta = JsonConvert.DeserializeObject<DemMetadata>(json);
            if (meta == null)
                throw new InvalidDataException($"فشل تحليل JSON لـ DEM: {metadataJsonPath}");
            return meta;
        }

        /// <summary>
        /// يحمّل بيانات DEM إلى float[] بشكل غير متزامن.
        /// </summary>
        /// <param name="metadata">وصف DEM.</param>
        /// <param name="rawFilePath">مسار الملف الخام (نسبي أو مطلق).</param>
        /// <param name="noDataValue">قيمة NoData المعالجة.</param>
        /// <param name="ct">توكن إلغاء.</param>
        /// <returns>ارتفاعات بالمتر (طول = width*height).</returns>
        public static async Task<float[]> LoadHeightsAsync(
            DemMetadata metadata,
            string rawFilePath,
            float noDataValue = 0f,
            CancellationToken ct = default)
        {
            Guard.NotNull(metadata, nameof(metadata));
            if (!metadata.IsValid(out var err))
                throw new InvalidDataException($"DEM metadata غير صالح: {err}");

            string resolvedPath = ResolvePath(rawFilePath);
            if (!File.Exists(resolvedPath))
                throw new FileNotFoundException($"ملف DEM غير موجود: {resolvedPath}");

            return await Task.Run(() => ReadRaw(resolvedPath, metadata, noDataValue, ct), ct);
        }

        /// <summary>
        /// يقرأ الملف الخام (int16 LE أو float32 LE) إلى float[].
        /// </summary>
        private static float[] ReadRaw(
            string path, DemMetadata metadata, float noDataValue, CancellationToken ct)
        {
            int expected = metadata.ExpectedSampleCount;
            var heights = new float[expected];

            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16))
            {
                if (stream.Length < expected * 2L)
                    throw new InvalidDataException(
                        $"ملف DEM أصغر من المتوقع: {stream.Length} بايت مقابل {expected * 2} متوقعة.");

                var buffer = new byte[1 << 16];
                int sampleIndex = 0;

                switch (metadata.format)
                {
                    case "int16-le":
                    case "raw-int16":
                    {
                        // قراءة كسول: بايتان لكل عيّنة
                        int bytesRemaining = expected * 2;
                        while (bytesRemaining > 0)
                        {
                            ct.ThrowIfCancellationRequested();
                            int toRead = Math.Min(buffer.Length, bytesRemaining);
                            int read = stream.Read(buffer, 0, toRead);
                            if (read <= 0) throw new EndOfStreamException("نهاية ملف DEM مبكرة.");

                            for (int i = 0; i + 1 < read; i += 2)
                            {
                                short v = (short)(buffer[i] | (buffer[i + 1] << 8));
                                heights[sampleIndex++] = v == (short)metadata.noDataValue ? noDataValue : v;
                            }

                            bytesRemaining -= read;
                        }

                        break;
                    }

                    case "float32-le":
                    case "raw-float":
                    {
                        int bytesRemaining = expected * 4;
                        while (bytesRemaining > 0)
                        {
                            ct.ThrowIfCancellationRequested();
                            int toRead = Math.Min(buffer.Length, bytesRemaining);
                            int read = stream.Read(buffer, 0, toRead);
                            if (read <= 0) throw new EndOfStreamException("نهاية ملف DEM مبكرة.");

                            for (int i = 0; i + 3 < read; i += 4)
                            {
                                float v = BitConverter.ToSingle(buffer, i);
                                heights[sampleIndex++] = Math.Abs(v - (float)metadata.noDataValue) < 0.01f
                                    ? noDataValue
                                    : v;
                            }

                            bytesRemaining -= read;
                        }

                        break;
                    }

                    default:
                        throw new NotSupportedException(
                            $"صيغة DEM غير مدعومة: {metadata.format}. المدعوم: int16-le, float32-le.");
                }
            }

            if (sampleIndex != expected)
                throw new InvalidDataException($"عدد العينات المقروءة ({sampleIndex}) لا يطابق المتوقع ({expected}).");

            return heights;
        }

        /// <summary>
        /// يحوّل مسارًا نسبيًا (تحت StreamingAssets) إلى مسار مطلق.
        /// </summary>
        public static string ResolvePath(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return path;
            if (Path.IsPathRooted(path)) return path;

            string streaming = Application.streamingAssetsPath;
            return Path.Combine(streaming, path.Replace('/', Path.DirectorySeparatorChar));
        }

        /// <summary>
        /// يتحقق من تطابق DEM مع الساحة (حجم/مركز) — يستخدمه MapRegistry.
        /// </summary>
        public static bool MatchesAnchor(DemMetadata meta, MapAnchor anchor, double toleranceMeters = 50.0)
        {
            if (meta == null || anchor == null) return false;

            double distance = GeoMath.HorizontalDistanceMeters(
                meta.centerLat, meta.centerLon, anchor.LatitudeDeg, anchor.LongitudeDeg);
            if (distance > toleranceMeters) return false;

            double widthMeters = meta.sizeKmX * 1000.0;
            double heightMeters = meta.sizeKmY * 1000.0;
            return Math.Abs(widthMeters - anchor.WidthMeters) <= toleranceMeters
                && Math.Abs(heightMeters - anchor.HeightMeters_) <= toleranceMeters;
        }
    }
}

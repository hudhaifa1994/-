using System;
using MaN.Simulation.Core;

namespace MaN.Simulation.Vision
{
    /// <summary>
    /// حقل ارتفاعات منتظم (heightfield) لفحص خط البصر (LoS).
    ///
    /// لماذا نسخة خاصة بنا بدل استعلام Terrain.SampleHeight؟
    ///   1. **الحتمية:** Terrain معتمد على الفيزياء/الدقة الداخلية؛ قيمته قد تتغير
    ///      بين المنصات. هنا القيم ثابتة.
    ///   2. **الأداء:** استعلام 10 آلاف مرة/ثانية على Terrain مكلف؛ قراءة مصفوفة رخيصة.
    ///   3. **الاختبار:** يبنى في EditMode من مصفوفة plain float[] بلا مشهد.
    ///
    /// التمثيل: شبكة منتظمة بخطوة metersPerCell متمركزة على (0,0) في فضاء WorldRoot.
    /// الارتفاع عند أي نقطة يُقرأ بالاستيفاء الثنائي (bilinear) — ليس تكرارًا لأقرب خلية،
    /// لأن LoS الحاد (جبل 300م) يحتاج دقة أعلى من حجم الخلية.
    /// </summary>
    public sealed class TerrainHeightField
    {
        private readonly float[] _heights;
        private readonly int _width;
        private readonly int _depth;

        /// <summary>متر لكل خلية (مثلًا 30م لـ DEM بدقة 513 على 8 كم).</summary>
        public float MetersPerCell { get; }

        /// <summary>الأبعاد بالمتر للتحقق من الحدود.</summary>
        public float SizeMetersX => (_width - 1) * MetersPerCell;
        public float SizeMetersZ => (_depth - 1) * MetersPerCell;

        public int Width => _width;
        /// <summary>عدد صفوف الارتفاعات (محور الشمال).</summary>
        public int Depth => _depth;

        /// <summary>أدنى/أعلى ارتفاع (للمقارنات السريعة وللـ HUD).</summary>
        public float MinHeight { get; private set; }
        public float MaxHeight { get; private set; }

        public bool IsEmpty => _heights == null || _heights.Length == 0;

        private TerrainHeightField(float[] heights, int width, int depth, float metersPerCell)
        {
            _heights = heights;
            _width = width;
            _depth = depth;
            MetersPerCell = metersPerCell;

            float min = float.MaxValue;
            float max = float.MinValue;

            for (int i = 0; i < heights.Length; i++)
            {
                if (heights[i] < min) min = heights[i];
                if (heights[i] > max) max = heights[i];
            }

            MinHeight = heights.Length > 0 ? min : 0f;
            MaxHeight = heights.Length > 0 ? max : 0f;
        }

        /// <summary>
        /// يبني الحقل من مصفوفة صفوف×أعمدة (ترتيب صفوف أولًا: index = z*width + x).
        /// </summary>
        public static TerrainHeightField FromArray(
            float[] heights, int width, int depth, float sizeMetersX, float sizeMetersZ)
        {
            if (heights == null || width < 2 || depth < 2 || heights.Length != width * depth)
            {
                // حقل فارغ صالح: كل الاستعلامات ترجع 0 (لا LoS حجب)
                return new TerrainHeightField(Array.Empty<float>(), 0, 0, 1f);
            }

            float cellX = sizeMetersX / (width - 1);
            float cellZ = sizeMetersZ / (depth - 1);
            float cell = Math.Max(0.01f, (cellX + cellZ) * 0.5f);

            return new TerrainHeightField((float[])heights.Clone(), width, depth, cell);
        }

        /// <summary>أرض مسطحة (للتطوير والاختبار) — LoS بلا حجب.</summary>
        public static TerrainHeightField Flat(float sizeMeters, float height = 0f)
        {
            float cell = Math.Max(1f, sizeMeters / 256f);
            int n = 257;
            var heights = new float[n * n];

            for (int i = 0; i < heights.Length; i++) heights[i] = height;

            return new TerrainHeightField(heights, n, n, cell);
        }

        /// <summary>
        /// الارتفاع عند نقطة (east, north) بالمتر — استيفاء ثنائي.
        /// النقاط خارج الحدود تُقصّ إلى الحافة (السلوك آمن: لا استثناء في الحركة).
        /// </summary>
        public float HeightAt(float east, float north)
        {
            if (IsEmpty) return 0f;

            // تحويل المتر إلى إحداثي خلية، بحيث يقع المركز (0,0) في منتصف الشبكة
            float halfW = SizeMetersX * 0.5f;
            float halfD = SizeMetersZ * 0.5f;

            float fx = (east + halfW) / MetersPerCell;
            float fz = (north + halfD) / MetersPerCell;

            fx = SimMath.Clamp(fx, 0f, _width - 1.001f);
            fz = SimMath.Clamp(fz, 0f, _depth - 1.001f);

            int x0 = (int)fx;
            int z0 = (int)fz;
            int x1 = Math.Min(x0 + 1, _width - 1);
            int z1 = Math.Min(z0 + 1, _depth - 1);

            float tx = fx - x0;
            float tz = fz - z0;

            float h00 = _heights[z0 * _width + x0];
            float h10 = _heights[z0 * _width + x1];
            float h01 = _heights[z1 * _width + x0];
            float h11 = _heights[z1 * _width + x1];

            float bottom = h00 + (h10 - h00) * tx;
            float top = h01 + (h11 - h01) * tx;
            return bottom + (top - bottom) * tz;
        }

        /// <summary>هل النقطة داخل الميدان؟</summary>
        public bool Contains(float east, float north)
        {
            if (IsEmpty) return true;
            return Math.Abs(east) <= SizeMetersX * 0.5f && Math.Abs(north) <= SizeMetersZ * 0.5f;
        }

        public override string ToString() =>
            IsEmpty ? "HeightField (فارغ)" :
            $"HeightField {_width}×{_depth} @ {MetersPerCell:F1}m · {MinHeight:F0}..{MaxHeight:F0}m";
    }
}

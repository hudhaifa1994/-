using System;

namespace MaN.Setup.Model
{
    /// <summary>
    /// بحسبان (bounding box) لمنطقة الانتشار/الاقتراب في مساحة الميدان المحلية
    /// (x = شرق، z = شمال، بالمتر، نسبةً إلى مركز الساحة).
    ///
    /// تُمثَّل كمنطقة مستطيلة موجّهة بزاوية — لأن جبهات القتال في اليمن
    /// نادرًا ما تكون موازية لمحور الشمال (وادي/ساحل/جبل).
    ///
    /// الصلاحية: أبعاد موجبة داخل حدود الميدان، وزاوية [0,360).
    /// </summary>
    [Serializable]
    public struct FieldRect
    {
        public float CenterEastMeters;
        public float CenterNorthMeters;
        public float WidthMeters;    // على المحور المحلي X بعد الدوران
        public float DepthMeters;    // على المحور المحلي Z بعد الدوران
        public float RotationDegrees;

        public FieldRect(
            float centerEastMeters,
            float centerNorthMeters,
            float widthMeters,
            float depthMeters,
            float rotationDegrees = 0f)
        {
            CenterEastMeters = centerEastMeters;
            CenterNorthMeters = centerNorthMeters;
            WidthMeters = widthMeters;
            DepthMeters = depthMeters;
            RotationDegrees = rotationDegrees;
        }

        /// <summary>منطقة تمتد على كامل عرض الميدان بعمق محدد عند حافة معيّنة.</summary>
        public static FieldRect EdgeBand(
            float fieldWidth, float fieldDepth, Side side, float bandDepth, float insetMeters = 0f)
        {
            float halfD = fieldDepth * 0.5f;
            float halfW = fieldWidth * 0.5f;

            return side switch
            {
                Side.South => new FieldRect(0f, -halfD + bandDepth * 0.5f + insetMeters,
                    fieldWidth, bandDepth, 0f),
                Side.North => new FieldRect(0f, halfD - bandDepth * 0.5f - insetMeters,
                    fieldWidth, bandDepth, 0f),
                Side.West => new FieldRect(-halfW + bandDepth * 0.5f + insetMeters, 0f,
                    bandDepth, fieldDepth, 0f),
                _ => new FieldRect(halfW - bandDepth * 0.5f - insetMeters, 0f,
                    bandDepth, fieldDepth, 0f)
            };
        }

        public enum Side
        {
            South = 0,
            North = 1,
            West = 2,
            East = 3
        }

        public bool IsValid(float fieldWidth, float fieldDepth, out string error)
        {
            if (WidthMeters <= 0f || DepthMeters <= 0f)
            {
                error = "أبعاد المنطقة يجب أن تكون موجبة.";
                return false;
            }

            if (RotationDegrees < 0f || RotationDegrees >= 360f)
            {
                error = $"زاوية المنطقة خارج [0,360): {RotationDegrees}";
                return false;
            }

            // يجب أن يقع مركز المنطقة داخل الميدان (لا نمنع تجاوز الحواف الجزئي —
            // مناطق التجمّع قد تمتد قليلًا خارجه في الواقع).
            float halfW = fieldWidth * 0.5f;
            float halfD = fieldDepth * 0.5f;

            if (CenterEastMeters < -halfW || CenterEastMeters > halfW ||
                CenterNorthMeters < -halfD || CenterNorthMeters > halfD)
            {
                error = $"مركز المنطقة ({CenterEastMeters:F0}E, {CenterNorthMeters:F0}N) خارج الميدان " +
                        $"({fieldWidth:F0}×{fieldDepth:F0}).";
                return false;
            }

            error = null;
            return true;
        }

        /// <summary>هل نقطة محلية داخل المنطقة (مع هامش)؟ مستخدمة في تحقق خطوط التقدم.</summary>
        public bool ContainsPoint(float east, float north, float marginMeters = 0f)
        {
            float dx = east - CenterEastMeters;
            float dy = north - CenterNorthMeters;

            double rad = -RotationDegrees * Math.PI / 180.0;
            double cos = Math.Cos(rad);
            double sin = Math.Sin(rad);

            double localX = dx * cos - dy * sin;
            double localY = dx * sin + dy * cos;

            return Math.Abs(localX) <= WidthMeters * 0.5f + marginMeters
                && Math.Abs(localY) <= DepthMeters * 0.5f + marginMeters;
        }

        /// <summary>الزوايا الأربع في مساحة الميدان (لرسم خط مضلّع في UI/العالم).</summary>
        public UnityEngine.Vector2[] GetCorners()
        {
            double rad = RotationDegrees * Math.PI / 180.0;
            double cos = Math.Cos(rad);
            double sin = Math.Sin(rad);

            float hw = WidthMeters * 0.5f;
            float hd = DepthMeters * 0.5f;

            UnityEngine.Vector2[] corners = new UnityEngine.Vector2[4];
            float[] ex = { -hw, hw, hw, -hw };
            float[] ny = { -hd, -hd, hd, hd };

            for (int i = 0; i < 4; i++)
            {
                double x = ex[i] * cos - ny[i] * sin;
                double y = ex[i] * sin + ny[i] * cos;
                corners[i] = new UnityEngine.Vector2(
                    CenterEastMeters + (float)x,
                    CenterNorthMeters + (float)y);
            }

            return corners;
        }

        public override string ToString() =>
            $"FieldRect({CenterEastMeters:F0}E, {CenterNorthMeters:F0}N, {WidthMeters:F0}×{DepthMeters:F0}, {RotationDegrees:F0}°)";
    }
}

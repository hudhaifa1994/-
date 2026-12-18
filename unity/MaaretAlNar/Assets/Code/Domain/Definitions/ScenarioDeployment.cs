using System;
using System.Collections.Generic;

namespace MaN.Domain.Definitions
{
    /// <summary>
    /// مستطيل موجّه قابل للتسلسل (منطقة تجمّع / ممر).
    /// مِرآة <c>FieldRect</c> من طبقة الإعداد (MaN.Setup.Model) في طبقة الدومين،
    /// كي لا يعتمد مشهد المعركة على MaN.Setup.
    ///
    /// الإحداثيات **محلية بالمتر** نسبةً لمركز الساحة (x = الشرق، z = الشمال).
    /// </summary>
    [Serializable]
    public sealed class ScenarioFieldRect
    {
        public float CenterEastMeters = 0f;
        public float CenterNorthMeters = 0f;
        public float WidthMeters = 8000f;
        public float DepthMeters = 1200f;
        public float RotationDegrees = 0f;

        public ScenarioFieldRect() { }

        public ScenarioFieldRect(float east, float north, float width, float depth, float rotation = 0f)
        {
            CenterEastMeters = east;
            CenterNorthMeters = north;
            WidthMeters = width;
            DepthMeters = depth;
            RotationDegrees = rotation;
        }

        public bool IsValid(out string error)
        {
            if (WidthMeters <= 0f || DepthMeters <= 0f)
            {
                error = "أبعاد المستطيل يجب أن تكون موجبة.";
                return false;
            }

            if (RotationDegrees < 0f || RotationDegrees >= 360f)
            {
                error = $"زاوية المستطيل خارج [0,360): {RotationDegrees}.";
                return false;
            }

            error = null;
            return true;
        }

        public override string ToString() =>
            $"({CenterEastMeters:F0}E,{CenterNorthMeters:F0}N) {WidthMeters:F0}×{DepthMeters:F0}";
    }

    /// <summary>خط مرحلة قابل للتسلسل (Advance / Defensive / Elastic / Withdrawal).</summary>
    [Serializable]
    public sealed class ScenarioPhaseLine
    {
        public string Id = "PL-1";
        public float NorthMeters = 0f;
        public string Kind = "Advance";
    }

    /// <summary>ممر اقتراب قابل للتسلسل.</summary>
    [Serializable]
    public sealed class ScenarioCorridor
    {
        public string Id = "corridor";
        public float WidthMeters = 500f;
        public float AxisDegrees = 0f;
        public float StartEast = 0f;
        public float StartNorth = 0f;
        public float LengthMeters = 2000f;

        public bool IsValid(out string error)
        {
            if (WidthMeters <= 0f || LengthMeters <= 0f)
            {
                error = $"الممر {Id}: الأبعاد يجب أن تكون موجبة.";
                return false;
            }

            if (AxisDegrees < 0f || AxisDegrees >= 360f)
            {
                error = $"الممر {Id}: المحور خارج [0,360): {AxisDegrees}.";
                return false;
            }

            error = null;
            return true;
        }
    }

    /// <summary>
    /// خطة انتشار جيش واحد، بنسخة قابلة للتسلسل تعيش في <see cref="ScenarioDefinition"/>.
    ///
    /// لماذا هنا وليس في MaN.Setup؟ لأن مشهد المعركة (المرحلة 4) يجب أن يعرف:
    ///   - من أين تبدأ الوحدات (AssemblyArea).
    ///   - إلى أين تتقدّم (Line of Departure → Limit of Advance).
    ///   - أين الاحتياطي والممرات.
    /// ولأن الطبقة العليا (Simulation) لا يجوز أن تعتمد على واجهة الإعداد.
    /// </summary>
    [Serializable]
    public sealed class ScenarioDeployment
    {
        public Affiliation Side = Affiliation.Friendly;
        public ScenarioFieldRect AssemblyArea = new ScenarioFieldRect(0f, -3400f, 8000f, 1200f);

        public float DepartureFromEast = 0f;
        public float DepartureFromNorth = -2800f;
        public float DepartureToEast = 0f;
        public float DepartureToNorth = -2400f;

        public float LimitOfAdvanceEast = 0f;
        public float LimitOfAdvanceNorth = 2500f;

        public float ReserveRatio = 0.15f;

        public List<ScenarioPhaseLine> PhaseLines = new List<ScenarioPhaseLine>();
        public List<ScenarioCorridor> Corridors = new List<ScenarioCorridor>();

        /// <summary>مركز خط التقدم (نقطة الانطلاق الفعلية للحركة).</summary>
        public void DepartureMidpoint(out float east, out float north)
        {
            east = (DepartureFromEast + DepartureToEast) * 0.5f;
            north = (DepartureFromNorth + DepartureToNorth) * 0.5f;
        }

        /// <summary>متجه اتجاه التقدم (مُطبَّع) في المستوى الأفقي.</summary>
        public void AdvanceDirection(out float east, out float north)
        {
            east = LimitOfAdvanceEast - DepartureFromEast;
            north = LimitOfAdvanceNorth - DepartureFromNorth;

            float len = (float)Math.Sqrt(east * east + north * north);
            if (len < 0.0001f)
            {
                // لا اتجاه → نستخدم إشارة الجانب (الزرقاء شمالًا، الحمراء جنوبًا)
                east = 0f;
                north = Side == Affiliation.Friendly ? 1f : -1f;
                return;
            }

            east /= len;
            north /= len;
        }

        /// <summary>
        /// **زاوية مواجهة الوحدات** — الاتجاه من منطقة التجمّع نحو مركز الميدان.
        ///
        /// لماذا منفصلة عن <see cref="AdvanceHeadingDegrees"/>؟
        /// لأن في الاستراتيجيات الدفاعية (الدفاع المتعمق، الاستنزاف، المرن) يكون متجه
        /// (خط التقدم → خط الالتزام) **متجهًا للخلف** (التراجع إلى خطوط العمق).
        /// لو وجهنا الوحدات به لوقفت العدو بظهرها — عيب واضح.
        /// المواجهة الصحيحة دائمًا: نحو العدو (مركز الميدان).
        /// </summary>
        public float FacingHeadingDegrees
        {
            get
            {
                float east = -AssemblyArea.CenterEastMeters;
                float north = -AssemblyArea.CenterNorthMeters;

                if (Math.Abs(east) < 0.001f && Math.Abs(north) < 0.001f)
                    return Side == Affiliation.Friendly ? 0f : 180f;

                return (float)(Math.Atan2(east, north) * 180.0 / Math.PI);
            }
        }

        /// <summary>زاوية الاتجاه بالدرجات (0 = شمال، مع عقارب الساعة) — مطابقة لتحويل الوحدات.</summary>
        public float AdvanceHeadingDegrees
        {
            get
            {
                AdvanceDirection(out float east, out float north);
                return (float)(Math.Atan2(east, north) * 180.0 / Math.PI);
            }
        }

        public bool IsValid(out string error)
        {
            if (AssemblyArea == null)
            {
                error = "AssemblyArea مفقود.";
                return false;
            }

            if (!AssemblyArea.IsValid(out string rectError))
            {
                error = rectError;
                return false;
            }

            if (ReserveRatio < 0f || ReserveRatio > 0.4f)
            {
                error = $"نسبة الاحتياطي خارج [0,0.4]: {ReserveRatio}.";
                return false;
            }

            if (Corridors != null)
            {
                foreach (var corridor in Corridors)
                {
                    if (corridor == null) continue;
                    if (!corridor.IsValid(out string cError))
                    {
                        error = cError;
                        return false;
                    }
                }
            }

            error = null;
            return true;
        }

        public override string ToString() =>
            $"{Side}: {AssemblyArea} · احتياط {ReserveRatio:P0} · تقدم {AdvanceHeadingDegrees:F0}°";
    }
}

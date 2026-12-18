using System;
using System.Collections.Generic;
using MaN.Domain.Definitions;
using MaN.Domain.Model;

namespace MaN.Setup.Model
{
    /// <summary>
    /// خطة انتشار جيش واحد: منطقة البداية + خط التقدم + خط الالتزام +
    /// خطوط الاقتراب (approach lines) + الاحتياطي.
    ///
    /// المفاهيم (من العقيدة الميدانية):
    ///   - Assembly Area: منطقة تجمّع قبل البدء (الزرقاء جنوبًا، الحمراء شمالًا عادةً).
    ///   - Line of Departure (LD): خط عبور الهجوم — منه تبدأ الحركة.
    ///   - Phase Line (PL): خط سيطرة مرحلي يُستخدم لتنسيق التقدم والتوقيت.
    ///   - Objective / Limit of Advance: أقصى مدى تصله القوة.
    ///   - Reserve: نسبة من القوة تُحتفظ بها خارج القتال المباشر.
    ///
    /// كل الإحداثيات محلية (متر) لتعمل في المحرر بلا مشهد نشط.
    /// </summary>
    [Serializable]
    public sealed class DeploymentPlan
    {
        public Affiliation Side = Affiliation.Friendly;

        public FieldRect AssemblyArea = FieldRect.EdgeBand(8000f, 8000f, FieldRect.Side.South, 1200f);

        /// <summary>خط التقدم (Line of Departure) — نقطتان (شرق/شمال) في مساحة الميدان.</summary>
        public float DepartureFromEast = 0f;
        public float DepartureFromNorth = -2800f;
        public float DepartureToEast = 0f;
        public float DepartureToNorth = -2400f;

        /// <summary>خط الالتزام/التوقف (Limit of Advance).</summary>
        public float LimitOfAdvanceEast = 0f;
        public float LimitOfAdvanceNorth = 2500f;

        /// <summary>نسبة الاحتياطي (0..0.4) — لا يدخل القتال إلا بأمر.</summary>
        public float ReserveRatio = 0.15f;

        /// <summary>خطوط مرحلية (Phase Lines) — تنسيق التقدم.</summary>
        public List<PhaseLine> PhaseLines = new List<PhaseLine>();

        /// <summary>مناطق اقتراب إضافية اختيارية (ممرات جبلية/جسور).</summary>
        public List<ApproachCorridor> ApproachCorridors = new List<ApproachCorridor>();

        // ── نمط استراتيجي يقترح خطة جاهزة ──

        /// <summary>يبني خطة مناسبة للاستراتيجية (تُعدَّل بعدها يدويًا في الواجهة).</summary>
        public static DeploymentPlan ForStrategy(
            StrategyType strategy, Affiliation side, float fieldWidth, float fieldDepth)
        {
            bool friendly = side == Affiliation.Friendly;
            var plan = new DeploymentPlan
            {
                Side = side,
                AssemblyArea = FieldRect.EdgeBand(
                    fieldWidth, fieldDepth,
                    friendly ? FieldRect.Side.South : FieldRect.Side.North,
                    fieldDepth * 0.15f)
            };

            // الاتجاه الأساسي: الزرقاء تتقدّم شمالًا، الحمراء جنوبًا
            float dir = friendly ? 1f : -1f;
            float startNorth = dir * (fieldDepth * 0.35f);

            plan.DepartureFromEast = -fieldWidth * 0.3f;
            plan.DepartureToEast = fieldWidth * 0.3f;
            plan.DepartureFromNorth = startNorth;
            plan.DepartureToNorth = startNorth;
            plan.LimitOfAdvanceEast = 0f;
            plan.LimitOfAdvanceNorth = dir * fieldDepth * 0.4f;

            switch (strategy)
            {
                case StrategyType.FullAssault:
                    plan.ReserveRatio = 0.10f;
                    plan.LimitOfAdvanceNorth = dir * fieldDepth * 0.45f;
                    break;

                case StrategyType.DefenseInDepth:
                    // تقدم محدود + 3 خطوط دفاع متتالية
                    plan.ReserveRatio = 0.25f;
                    plan.DepartureFromNorth = dir * fieldDepth * 0.15f;
                    plan.DepartureToNorth = plan.DepartureFromNorth;
                    plan.LimitOfAdvanceNorth = dir * fieldDepth * 0.05f;
                    plan.PhaseLines = new List<PhaseLine>
                    {
                        new PhaseLine("PL-RED", dir * fieldDepth * 0.10f, PhaseLine.LineKind.Defensive),
                        new PhaseLine("PL-BLUE", dir * fieldDepth * 0.00f, PhaseLine.LineKind.Defensive),
                        new PhaseLine("PL-GREEN", -dir * fieldDepth * 0.12f, PhaseLine.LineKind.Defensive)
                    };
                    break;

                case StrategyType.Envelopment:
                    // التفاف: خط تقدم مائل من الجناح
                    plan.ReserveRatio = 0.15f;
                    plan.DepartureFromEast = friendly ? fieldWidth * 0.35f : -fieldWidth * 0.35f;
                    plan.DepartureToEast = friendly ? -fieldWidth * 0.10f : fieldWidth * 0.10f;
                    plan.DepartureFromNorth = dir * fieldDepth * 0.30f;
                    plan.DepartureToNorth = dir * fieldDepth * 0.30f;
                    plan.LimitOfAdvanceNorth = dir * fieldDepth * 0.42f;
                    plan.ApproachCorridors.Add(new ApproachCorridor
                    {
                        Id = "corridor-flank",
                        WidthMeters = fieldWidth * 0.35f,
                        AxisDegrees = friendly ? 20f : 200f,
                        StartEast = plan.DepartureFromEast,
                        StartNorth = plan.DepartureFromNorth,
                        LengthMeters = fieldDepth * 0.6f
                    });
                    break;

                case StrategyType.Pincer:
                    plan.ReserveRatio = 0.10f;
                    plan.ApproachCorridors.Add(new ApproachCorridor
                    {
                        Id = "pincer-west",
                        WidthMeters = fieldWidth * 0.20f,
                        AxisDegrees = friendly ? 340f : 160f,
                        StartEast = -fieldWidth * 0.30f,
                        StartNorth = startNorth,
                        LengthMeters = fieldDepth * 0.7f
                    });
                    plan.ApproachCorridors.Add(new ApproachCorridor
                    {
                        Id = "pincer-east",
                        WidthMeters = fieldWidth * 0.20f,
                        AxisDegrees = friendly ? 20f : 200f,
                        StartEast = fieldWidth * 0.30f,
                        StartNorth = startNorth,
                        LengthMeters = fieldDepth * 0.7f
                    });
                    break;

                case StrategyType.Attrition:
                    plan.ReserveRatio = 0.30f;
                    plan.DepartureFromNorth = dir * fieldDepth * 0.20f;
                    plan.DepartureToNorth = plan.DepartureFromNorth;
                    plan.LimitOfAdvanceNorth = dir * fieldDepth * 0.10f;
                    break;

                case StrategyType.Ambush:
                    plan.ReserveRatio = 0.35f;
                    plan.DepartureFromNorth = dir * fieldDepth * 0.05f;
                    plan.DepartureToNorth = plan.DepartureFromNorth;
                    plan.LimitOfAdvanceNorth = -dir * fieldDepth * 0.15f;
                    break;

                case StrategyType.CenterBreakthrough:
                    plan.ReserveRatio = 0.10f;
                    plan.DepartureFromEast = -fieldWidth * 0.10f;
                    plan.DepartureToEast = fieldWidth * 0.10f;
                    plan.ApproachCorridors.Add(new ApproachCorridor
                    {
                        Id = "schwerpunkt",
                        WidthMeters = fieldWidth * 0.15f,
                        AxisDegrees = friendly ? 0f : 180f,
                        StartEast = 0f,
                        StartNorth = startNorth,
                        LengthMeters = fieldDepth * 0.8f
                    });
                    break;

                case StrategyType.ElasticDefense:
                    plan.ReserveRatio = 0.30f;
                    plan.DepartureFromNorth = dir * fieldDepth * 0.18f;
                    plan.DepartureToNorth = plan.DepartureFromNorth;
                    plan.LimitOfAdvanceNorth = -dir * fieldDepth * 0.10f;
                    plan.PhaseLines = new List<PhaseLine>
                    {
                        new PhaseLine("PL-A", dir * fieldDepth * 0.12f, PhaseLine.LineKind.Elastic),
                        new PhaseLine("PL-B", 0f, PhaseLine.LineKind.Elastic),
                        new PhaseLine("PL-C", -dir * fieldDepth * 0.15f, PhaseLine.LineKind.Defensive)
                    };
                    break;
            }

            return plan;
        }

        public bool IsValid(float fieldWidth, float fieldDepth, out string error)
        {
            if (!AssemblyArea.IsValid(fieldWidth, fieldDepth, out error))
                return false;

            if (ReserveRatio < 0f || ReserveRatio > 0.4f)
            {
                error = $"نسبة الاحتياطي خارج [0, 0.4]: {ReserveRatio}";
                return false;
            }

            // خط التقدم يجب أن يكون داخل الميدان
            float halfW = fieldWidth * 0.5f;
            float halfD = fieldDepth * 0.5f;

            if (Math.Abs(DepartureFromEast) > halfW || Math.Abs(DepartureToEast) > halfW ||
                Math.Abs(DepartureFromNorth) > halfD || Math.Abs(DepartureToNorth) > halfD)
            {
                error = "خط التقدم خارج حدود الميدان.";
                return false;
            }

            foreach (var phaseLine in PhaseLines)
            {
                if (Math.Abs(phaseLine.NorthMeters) > halfD)
                {
                    error = $"خط المرحلة {phaseLine.Id} خارج الميدان.";
                    return false;
                }
            }

            foreach (var corridor in ApproachCorridors)
            {
                if (!corridor.IsValid(out string cError))
                {
                    error = cError;
                    return false;
                }
            }

            error = null;
            return true;
        }

        /// <summary>ملخص للعرض.</summary>
        public string Describe() =>
            $"{SideAr(Side)}: {AssemblyArea} · احتياط {ReserveRatio:P0} · {PhaseLines.Count} خط مرحلة · {ApproachCorridors.Count} ممر";

        private static string SideAr(Affiliation a) => a == Affiliation.Friendly ? "أزرق" : "أحمر";
    }

    /// <summary>خط سيطرة مرحلي (Phase Line) — يُستخدم لتنسيق التقدم والتوقيت.</summary>
    [Serializable]
    public sealed class PhaseLine
    {
        public enum LineKind
        {
            Advance = 0,
            Defensive = 1,
            Elastic = 2,
            Withdrawal = 3
        }

        public string Id = "PL-1";
        public float NorthMeters = 0f;
        public LineKind Kind = LineKind.Advance;

        public PhaseLine() { }

        public PhaseLine(string id, float northMeters, LineKind kind)
        {
            Id = id;
            NorthMeters = northMeters;
            Kind = kind;
        }
    }

    /// <summary>ممر اقتراب (وادي/جسر/طريق) له محور وطول وعرض.</summary>
    [Serializable]
    public sealed class ApproachCorridor
    {
        public string Id = "corridor-1";
        public float StartEast = 0f;
        public float StartNorth = -2000f;
        public float AxisDegrees = 0f;
        public float LengthMeters = 3000f;
        public float WidthMeters = 600f;

        public bool IsValid(out string error)
        {
            if (LengthMeters <= 0f || WidthMeters <= 0f)
            {
                error = $"الممر {Id}: الأبعاد يجب أن تكون موجبة.";
                return false;
            }

            if (AxisDegrees < 0f || AxisDegrees >= 360f)
            {
                error = $"الممر {Id}: المحور خارج [0,360).";
                return false;
            }

            error = null;
            return true;
        }
    }
}

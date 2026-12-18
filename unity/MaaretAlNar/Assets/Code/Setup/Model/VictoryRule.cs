using System;

namespace MaN.Setup.Model
{
    /// <summary>
    /// شرط نصر قابل للتقييم (يُستخدم في المرحلة 3 لإعداد السيناريو، ويُنفَّذ في المرحلة 5–9).
    ///
    /// خمسة أنواع (GDD §6): تدمير نسبة، احتلال هدف، انهيار معنويات، حدّ زمني، صمود.
    /// </summary>
    [Serializable]
    public sealed class VictoryRule
    {
        public enum RuleKind
        {
            DestroyPercent = 0,
            CaptureObjective = 1,
            MoraleCollapse = 2,
            TimeLimit = 3,
            Survive = 4
        }

        public RuleKind Kind = RuleKind.DestroyPercent;

        /// <summary>الجيش الذي يُقاس عليه الشرط (الطرف المستفيد).</summary>
        public MaN.Domain.Definitions.Affiliation Beneficiary = MaN.Domain.Definitions.Affiliation.Friendly;

        /// <summary>الجيش المقاس (الطرف المتضرر من الشرط).</summary>
        public MaN.Domain.Definitions.Affiliation Target = MaN.Domain.Definitions.Affiliation.Hostile;

        /// <summary>القيمة: نسبة (0-100) أو دقائق للحدّ الزمني.</summary>
        public float Value = 60f;

        /// <summary>معرّف الهدف (للاحتلال) — يقابل Objective.Id.</summary>
        public string ObjectiveId = "";

        /// <summary>وزن الشرط في تقييم النصر (يجمع مرجحًا).</summary>
        public float Weight = 1f;

        public VictoryRule() { }

        public VictoryRule(RuleKind kind, float value,
            MaN.Domain.Definitions.Affiliation beneficiary,
            MaN.Domain.Definitions.Affiliation target,
            string objectiveId = "", float weight = 1f)
        {
            Kind = kind;
            Value = value;
            Beneficiary = beneficiary;
            Target = target;
            ObjectiveId = objectiveId ?? "";
            Weight = weight;
        }

        public bool IsValid(out string error)
        {
            switch (Kind)
            {
                case RuleKind.DestroyPercent:
                case RuleKind.MoraleCollapse:
                    if (Value <= 0f || Value > 100f)
                    {
                        error = $"{Kind}: القيمة يجب أن تكون (0,100]، وجدنا {Value}.";
                        return false;
                    }
                    break;

                case RuleKind.TimeLimit:
                    if (Value <= 0f || Value > 1440f)
                    {
                        error = $"{Kind}: الحدّ الزمني (دقائق) يجب أن يكون (0,1440]، وجدنا {Value}.";
                        return false;
                    }
                    break;

                case RuleKind.CaptureObjective:
                    if (string.IsNullOrWhiteSpace(ObjectiveId))
                    {
                        error = "CaptureObjective يتطلب معرّف هدف.";
                        return false;
                    }
                    break;

                case RuleKind.Survive:
                    if (Value <= 0f)
                    {
                        error = "Survive يتطلب مدة موجبة (دقائق).";
                        return false;
                    }
                    break;
            }

            if (Weight <= 0f)
            {
                error = "وزن الشرط يجب أن يكون > 0.";
                return false;
            }

            if (Beneficiary == Target)
            {
                error = "الطرف المستفيد لا يمكن أن يكون هو himself.";
                return false;
            }

            error = null;
            return true;
        }

        public string Describe() => Kind switch
        {
            RuleKind.DestroyPercent =>
                $"تدمير {Value:F0}% من {Side( Target)}",
            RuleKind.CaptureObjective =>
                $"احتلال الهدف {ObjectiveId} بواسطة {Side(Beneficiary)}",
            RuleKind.MoraleCollapse =>
                $"انهيار معنويات {Side(Target)} تحت {Value:F0}",
            RuleKind.TimeLimit =>
                $"انتهاء الوقت بعد {Value:F0} دقيقة",
            RuleKind.Survive =>
                $"صمود {Side(Beneficiary)} لمدة {Value:F0} دقيقة",
            _ => Kind.ToString()
        };

        private static string Side(MaN.Domain.Definitions.Affiliation affiliation) =>
            affiliation == MaN.Domain.Definitions.Affiliation.Friendly ? "الأزرق" : "الأحمر";
    }
}

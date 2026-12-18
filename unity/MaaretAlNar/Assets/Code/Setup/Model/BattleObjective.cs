using System;
using MaN.Domain.Definitions;

namespace MaN.Setup.Model
{
    /// <summary>
    /// هدف ميداني (نقطة حيوية) يُحدَّد في الإعداد: ميناء، جسر، تقاطع طرق، مستشفى، محطة.
    ///
    /// الإحداثيات **محلية للميدان** (متر) — تُشتق منها الجغرافيا عبر MapOrigin عند التشغيل،
    /// فلا نحتاج MapOrigin أثناء الإعداد (يعمل في المحرر بدون مشهد نشط).
    /// </summary>
    [Serializable]
    public sealed class BattleObjective
    {
        public enum ObjectiveKind
        {
            Port = 0,
            Bridge = 1,
            Crossroads = 2,
            Airfield = 3,
            Hospital = 4,
            PowerStation = 5,
            GovernmentBuilding = 6,
            SupplyDepot = 7,
            Hilltop = 8,
            Village = 9
        }

        public string Id = "obj-1";
        public string DisplayName = "هدف 1";
        public ObjectiveKind Kind = ObjectiveKind.Crossroads;

        /// <summary>الموقع المحلي (شرق) بالمتر بالنسبة لمركز الساحة.</summary>
        public float EastMeters = 0f;

        /// <summary>الموقع المحلي (شمال) بالمتر.</summary>
        public float NorthMeters = 0f;

        /// <summary>نصف قطر السيطرة (متر) — من يملك نقطة داخل الدائرة يسيطر.</summary>
        public float CaptureRadiusMeters = 250f;

        /// <summary>القيمة التعبوية (0..100) — تُرجّح التقييم وتوجيه LLM.</summary>
        public int StrategicValue = 50;

        /// <summary>المالك الابتدائي عند بداية المعركة.</summary>
        public Affiliation InitialOwner = Affiliation.Neutral;

        public BattleObjective() { }

        public BattleObjective(
            string id, string displayName, ObjectiveKind kind,
            float east, float north, float captureRadiusMeters = 250f,
            int strategicValue = 50, Affiliation initialOwner = Affiliation.Neutral)
        {
            Id = id;
            DisplayName = displayName;
            Kind = kind;
            EastMeters = east;
            NorthMeters = north;
            CaptureRadiusMeters = captureRadiusMeters;
            StrategicValue = strategicValue;
            InitialOwner = initialOwner;
        }

        public bool IsValid(float fieldWidth, float fieldDepth, out string error)
        {
            if (string.IsNullOrWhiteSpace(Id))
            {
                error = "BattleObjective.id فارغ.";
                return false;
            }

            if (CaptureRadiusMeters <= 0f)
            {
                error = $"{Id}: نصف قطر السيطرة يجب أن يكون > 0.";
                return false;
            }

            if (StrategicValue < 0 || StrategicValue > 100)
            {
                error = $"{Id}: القيمة الاستراتيجية خارج [0,100]: {StrategicValue}";
                return false;
            }

            float halfW = fieldWidth * 0.5f;
            float halfD = fieldDepth * 0.5f;

            if (EastMeters < -halfW || EastMeters > halfW ||
                NorthMeters < -halfD || NorthMeters > halfD)
            {
                error = $"{Id}: الموقع ({EastMeters:F0}, {NorthMeters:F0}) خارج الميدان.";
                return false;
            }

            error = null;
            return true;
        }

        public override string ToString() =>
            $"{Id} ({Kind}) @ ({EastMeters:F0}E,{NorthMeters:F0}N) value={StrategicValue}";
    }
}

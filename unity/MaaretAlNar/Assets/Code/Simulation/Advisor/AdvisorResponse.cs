using System;
using System.Collections.Generic;

namespace MaN.Simulation.Advisor
{
    /// <summary>
    /// أنواع الثغرات المسموح بها (من مخطط <c>llm-response.schema.json</c>).
    ///
    /// **مطابقة حرفية للمخطط.** أي قيمة أخرى = رد غير صالح. هذا هو
    /// جوهر الأمان في هذه المرحلة: المستشار **لا يستطيع** اختراع نوع
    /// ثغرة، ولا اقتراح فعل خارج القائمة المغلقة.
    /// </summary>
    public enum VulnerabilityType : byte
    {
        /// <summary>جناح مكشوف.</summary>
        ExposedFlank = 0,

        /// <summary>فجوة بين وحدات.</summary>
        UnitGap = 1,

        /// <summary>نقص إمداد.</summary>
        SupplyShortage = 2,

        /// <summary>انتشار سيئ.</summary>
        BadPositioning = 3,

        /// <summary>تعرّض المدفعية.</summary>
        ArtilleryExposure = 4,

        /// <summary>معنويات منخفضة.</summary>
        LowMorale = 5,

        /// <summary>وحدة معزولة.</summary>
        IsolatedUnit = 6,

        /// <summary>خطر نقطة اختناق.</summary>
        ChokePointRisk = 7,

        /// <summary>اتصالات متدهورة.</summary>
        CommsDegraded = 8,

        /// <summary>احتياطي مُستنفَد.</summary>
        ReserveCommitted = 9
    }

    /// <summary>درجات الخطورة (من المخطط).</summary>
    public enum Severity : byte
    {
        /// <summary>منخفضة.</summary>
        Low = 0,

        /// <summary>متوسطة.</summary>
        Medium = 1,

        /// <summary>عالية.</summary>
        High = 2,

        /// <summary>حرجة.</summary>
        Critical = 3
    }

    /// <summary>
    /// الأفعال المسموح بها (من مخطط <c>llm-response.schema.json</c>).
    ///
    /// **قائمة مغلقة — هذا هو القيد الأمني الأساسي.** المستشار لا ينفّذ
    /// شيئًا بنفسه؛ يوصي، واللاعب ينفّذ. لكن حتى التوصية محدودة بما
    /// تعرف اللعبة تنفيذه. لو سمحنا بنص حرّ، لأمكن لرد مشوّه أن يطلب
    /// فعلًا لا وجود له ويُربك الواجهة.
    /// </summary>
    public enum RecommendedAction : byte
    {
        /// <summary>هجوم.</summary>
        Attack = 0,

        /// <summary>دفاع.</summary>
        Defend = 1,

        /// <summary>التفاف.</summary>
        Flank = 2,

        /// <summary>انسحاب.</summary>
        Withdraw = 3,

        /// <summary>تعزيز.</summary>
        Reinforce = 4,

        /// <summary>قصف.</summary>
        Bombard = 5,

        /// <summary>استطلاع.</summary>
        Recon = 6,

        /// <summary>إعادة تنظيم.</summary>
        Regroup = 7,

        /// <summary>إعادة إمداد.</summary>
        Resupply = 8,

        /// <summary>ثبات.</summary>
        Hold = 9,

        /// <summary>كمين.</summary>
        Ambush = 10,

        /// <summary>خدعة/شكل.</summary>
        Feint = 11
    }

    /// <summary>مستوى مخاطرة التوصية.</summary>
    public enum RiskLevel : byte
    {
        /// <summary>منخفض.</summary>
        Low = 0,

        /// <summary>متوسط.</summary>
        Medium = 1,

        /// <summary>عالٍ.</summary>
        High = 2
    }

    /// <summary>
    /// موقع جغرافي في الرد.
    ///
    /// struct بسيط بدل <c>GeoPoint</c> لأن هذا **عقد بيانات خارجي**:
    /// يجب أن يبقى مستقلًا عن أي نوع داخلي، حتى يمكن استبدال طبقة
    /// الخرائط دون كسر العقد.
    /// </summary>
    public readonly struct AdvisorLocation : IEquatable<AdvisorLocation>
    {
        /// <summary>خط العرض (درجة).</summary>
        public readonly float Lat;

        /// <summary>خط الطول (درجة).</summary>
        public readonly float Lon;

        /// <summary>الارتفاع (متر، اختياري).</summary>
        public readonly float AltMeters;

        /// <summary>ينشئ موقعًا.</summary>
        public AdvisorLocation(float lat, float lon, float altMeters = 0f)
        {
            Lat = lat;
            Lon = lon;
            AltMeters = altMeters;
        }

        /// <summary>هل الإحداثيات في المدى الصالح؟</summary>
        public bool IsValid => Lat >= -90f && Lat <= 90f && Lon >= -180f && Lon <= 180f;

        /// <inheritdoc/>
        public bool Equals(AdvisorLocation other) =>
            MathF.Abs(Lat - other.Lat) < 1e-6f && MathF.Abs(Lon - other.Lon) < 1e-6f;

        /// <inheritdoc/>
        public override bool Equals(object obj) => obj is AdvisorLocation other && Equals(other);

        /// <inheritdoc/>
        public override int GetHashCode() => (Lat, Lon).GetHashCode();

        /// <inheritdoc/>
        public override string ToString() => $"({Lat:F5}, {Lon:F5})";
    }

    /// <summary>ثغرة مكتشَفة.</summary>
    public sealed class AdvisorVulnerability
    {
        /// <summary>المعرّف — يجب أن يطابق <c>^VUL-[0-9A-Z-]{1,20}$</c>.</summary>
        public string Id { get; set; }

        /// <summary>نوع الثغرة.</summary>
        public VulnerabilityType Type { get; set; }

        /// <summary>الموقع.</summary>
        public AdvisorLocation Location { get; set; }

        /// <summary>درجة الخطورة.</summary>
        public Severity Severity { get; set; }

        /// <summary>الوصف النصي.</summary>
        public string Description { get; set; }

        /// <summary>الوحدات المتأثرة (اختياري).</summary>
        public List<string> AffectedUnitIds { get; set; } = new();

        /// <inheritdoc/>
        public override string ToString() => $"{Id} [{Type}/{Severity}] {Location}";
    }

    /// <summary>توصية.</summary>
    public sealed class AdvisorRecommendation
    {
        /// <summary>المعرّف — يجب أن يطابق <c>^REC-[0-9A-Z-]{1,20}$</c>.</summary>
        public string Id { get; set; }

        /// <summary>الفعل الموصى به.</summary>
        public RecommendedAction Action { get; set; }

        /// <summary>الوحدات المستهدفة (1–20).</summary>
        public List<string> Units { get; set; } = new();

        /// <summary>الهدف الجغرافي (اختياري).</summary>
        public AdvisorLocation? Target { get; set; }

        /// <summary>التفسير — لماذا هذه التوصية.</summary>
        public string Reasoning { get; set; }

        /// <summary>مستوى المخاطرة.</summary>
        public RiskLevel Risk { get; set; }

        /// <summary>النتيجة المتوقعة.</summary>
        public string ExpectedOutcome { get; set; }

        /// <summary>الأولوية (1–5، 1 أعلى).</summary>
        public int Priority { get; set; } = 3;

        /// <summary>المدة التقديرية (ثانية، اختياري).</summary>
        public float? EstimatedDurationSeconds { get; set; }

        /// <summary>معرّف الثغرة التي تستغلها (اختياري).</summary>
        public string ExploitsVulnerabilityId { get; set; }

        /// <inheritdoc/>
        public override string ToString() =>
            $"{Id} [{Action}/{Risk} p{Priority}] {Units.Count} وحدة — {Reasoning}";
    }

    /// <summary>فرصة لاستغلال ضعف العدو.</summary>
    public sealed class AdvisorWeaknessExploit
    {
        /// <summary>نوع الضعف.</summary>
        public string WeaknessType { get; set; }

        /// <summary>الsite.</summary>
        public AdvisorLocation Location { get; set; }

        /// <summary>الفعل المقترح.</summary>
        public string SuggestedAction { get; set; }

        /// <summary>الثقة (0..1).</summary>
        public float? Confidence { get; set; }
    }

    /// <summary>
    /// الرد الكامل للمستشار — يقابل <c>llm-response.schema.json</c> بالكامل.
    ///
    /// **هذا النوع هو العقد.** كل مصدر (محلي أو شبكي) يجب أن يُنتج ما
    /// يُترجم إليه. و<see cref="AdvisorResponseValidator"/> هو الحارس
    /// الذي يمنع أي رد لا يطابق المخطط من الوصول إلى اللاعب.
    /// </summary>
    public sealed class AdvisorResponse
    {
        /// <summary>نسخة المخطط — يجب أن تكون <c>"1.0.0"</c>.</summary>
        public string SchemaVersion { get; set; } = "1.0.0";

        /// <summary>معرّف الطلب (GUID) — يُستخدم لمطابقة الطلب بالرد.</summary>
        public string RequestId { get; set; }

        /// <summary>الملخص العام للوضع.</summary>
        public string Summary { get; set; }

        /// <summary>الثقة الإجمالية (0..1، اختياري).</summary>
        public float? Confidence { get; set; }

        /// <summary>الثغرات المكتشَفة.</summary>
        public List<AdvisorVulnerability> Vulnerabilities { get; set; } = new();

        /// <summary>التوصيات.</summary>
        public List<AdvisorRecommendation> Recommendations { get; set; } = new();

        /// <summary>فرص استغلال ضعف العدو.</summary>
        public List<AdvisorWeaknessExploit> ExploitEnemyWeakness { get; set; } = new();

        /// <summary>تحذيرات إضافية (اختياري).</summary>
        public List<string> Warnings { get; set; } = new();

        /// <summary>من أنتج الرد (يُضاف بعد التحقق — لا يخص المخطط).</summary>
        public string Source { get; set; }

        /// <summary>هل الرد خالٍ من المحتوى؟</summary>
        public bool IsEmpty =>
            Vulnerabilities.Count == 0 &&
            Recommendations.Count == 0 &&
            ExploitEnemyWeakness.Count == 0;

        /// <inheritdoc/>
        public override string ToString() =>
            $"[{Source}] {Vulnerabilities.Count} ثغرة · " +
            $"{Recommendations.Count} توصية · {ExploitEnemyWeakness.Count} استغلال";
    }
}

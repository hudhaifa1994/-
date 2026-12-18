using System;
using System.Collections.Generic;
using MaN.Domain.Definitions;

namespace MaN.Simulation.Advisor
{
    /// <summary>
    /// لقطة حالة المعركة التي يراها المستشار.
    ///
    /// **قاعدة صارمة (GDD §6.5):** تحتوي فقط ما يعرفه **جيش اللاعب**.
    /// لا حالة العدو الحقيقية — إلا ما رُصد بتقدير ثقة. هذا ليس تحسينًا
    /// بل شرط عدالة: مستشار يرى كل شيء يعطي نصيحة لا يستطيع اللاعب
    /// الوصول إليها، فيصبح اللاعب أداة لا قائدًا.
    ///
    /// النوع منفصل عن `AiDirector` و`BattleSimulation` عمدًا (لاحظ: أسماء
    /// عادية لا <c>cref</c> — تجميعة Simulation.Advisor **لا تعتمد** على
    /// `MaN.Simulation.Battle` أصلًا، وهذا جزء من ADR-041): المستشار
    /// يُغذَّى لقطة **منظَّمة** لا مؤشرًا حيًّا، فيبقى قابلاً
    /// للاختبار ببناء لقطة يدويًا، وقابلًا للإرسال عبر الشبكة لاحقًا بلا
    /// كشف حالة داخلية.
    /// </summary>
    public sealed class AdvisorRequest
    {
        /// <summary>نسخة المخطط.</summary>
        public string SchemaVersion { get; set; } = "1.0.0";

        /// <summary>معرّف الطلب (GUID، يطابق الرد).</summary>
        public string RequestId { get; set; } = Guid.NewGuid().ToString();

        /// <summary>زمن المعركة (ثانية).</summary>
        public float ElapsedSeconds { get; set; }

        /// <summary>الجانب الذي يُستشار له.</summary>
        public Affiliation Side { get; set; } = Affiliation.Friendly;

        /// <summary>معرّف السيناريو.</summary>
        public string ScenarioId { get; set; } = "scenario";

        /// <summary>اسم السيناريو.</summary>
        public string ScenarioName { get; set; } = "معركة";

        /// <summary>الاستراتيجية المختارة.</summary>
        public StrategyType Strategy { get; set; } = StrategyType.FullAssault;

        /// <summary>نوع الطقس.</summary>
        public string Weather { get; set; } = "صافٍ";

        /// <summary>إحداثيات أصل الخريطة (خط العرض) — لتحويل الإحداثيات المحلية.</summary>
        public double OriginLatitude { get; set; }

        /// <summary>إحداثيات أصل الخريطة (خط الطول).</summary>
        public double OriginLongitude { get; set; }

        /// <summary>عامل الرؤية (1 = صافٍ).</summary>
        public float VisibilityFactor { get; set; } = 1f;

        /// <summary>وحداتنا.</summary>
        public List<AdvisorUnitSnapshot> Units { get; set; } = new();

        /// <summary>أعداء تم رصدهم فقط.</summary>
        public List<AdvisorContactSnapshot> DetectedEnemies { get; set; } = new();

        /// <summary>أهداف المعركة (اختياري).</summary>
        public List<AdvisorObjectiveSnapshot> Objectives { get; set; } = new();

        /// <summary>الأفعال المسموح بها (تُمرَّر إلى المستشار كقيد).</summary>
        public List<RecommendedAction> AllowedActions { get; set; } = new();

        /// <summary>أقصى عدد توصيات مطلوب.</summary>
        public int MaxRecommendations { get; set; } = 5;

        /// <summary>
        /// هل اللقطة كافية للاستشارة؟
        ///
        /// **شرط الحد الأدنى:** وحدة واحدة على الأقل. لقطة بلا وحدات
        /// تُنتج «لا توصيات» حتمًا — استشارتها إهدار لدورة.
        /// </summary>
        public bool IsSufficient => Units != null && Units.Count > 0;

        /// <summary>ينشئ لقطة فارغة.</summary>
        public AdvisorRequest() { }

        /// <summary>يضيف لوحة الوحدات المسموح بها افتراضيًا.</summary>
        public static List<RecommendedAction> DefaultAllowedActions() => new()
        {
            RecommendedAction.Attack, RecommendedAction.Defend, RecommendedAction.Flank,
            RecommendedAction.Withdraw, RecommendedAction.Reinforce, RecommendedAction.Bombard,
            RecommendedAction.Recon, RecommendedAction.Regroup, RecommendedAction.Resupply,
            RecommendedAction.Hold, RecommendedAction.Ambush, RecommendedAction.Feint
        };
    }

    /// <summary>لقطة وحدة من جيش اللاعب.</summary>
    public sealed class AdvisorUnitSnapshot
    {
        /// <summary>معرّف الوحدة (يجب أن يطابق معرّفًا حقيقيًا).</summary>
        public string Id { get; set; }

        /// <summary>الاسم المعروض.</summary>
        public string Name { get; set; }

        /// <summary>الدور.</summary>
        public UnitRole Role { get; set; } = UnitRole.Infantry;

        /// <summary>الموقع شرقًا (متر محلي).</summary>
        public float EastMeters { get; set; }

        /// <summary>الموقع شمالًا (متر محلي).</summary>
        public float NorthMeters { get; set; }

        /// <summary>الأفراد الأحياء.</summary>
        public int Strength { get; set; }

        /// <summary>الأفراد عند البداية.</summary>
        public int InitialStrength { get; set; }

        /// <summary>المعنويات (0..100).</summary>
        public float Morale { get; set; } = 80f;

        /// <summary>التماسك (0..1).</summary>
        public float Cohesion { get; set; } = 1f;

        /// <summary>نسبة الذخيرة (0..1).</summary>
        public float AmmoRatio { get; set; } = 1f;

        /// <summary>هل تحت النيران الآن؟</summary>
        public bool UnderFire { get; set; }

        /// <summary>هل انسحبت؟</summary>
        public bool IsRouted { get; set; }

        /// <summary>هل هي وحدة قيادة؟</summary>
        public bool IsCommandElement { get; set; }

        /// <summary>نسبة القوة المتبقية.</summary>
        public float StrengthRatio => InitialStrength > 0
            ? (float)Strength / InitialStrength
            : 0f;

        /// <summary>هل هي فعّالة؟</summary>
        public bool IsEffective => Strength > 0 && !IsRouted;
    }

    /// <summary>عدو مرصود (بتقدير ثقة، لا حالة حقيقية).</summary>
    public sealed class AdvisorContactSnapshot
    {
        /// <summary>معرّف العدو المرصود.</summary>
        public string Id { get; set; }

        /// <summary>الموقع شرقًا.</summary>
        public float EastMeters { get; set; }

        /// <summary>الموقع شمالًا.</summary>
        public float NorthMeters { get; set; }

        /// <summary>ثقة الكشف (0..1).</summary>
        public float Confidence { get; set; } = 1f;

        /// <summary>القوة المقدَّرة.</summary>
        public int EstimatedStrength { get; set; }

        /// <summary>هل المعلومة قديمة؟</summary>
        public bool IsStale { get; set; }
    }

    /// <summary>هدف من أهداف المعركة.</summary>
    public sealed class AdvisorObjectiveSnapshot
    {
        /// <summary>المعرّف.</summary>
        public string Id { get; set; }

        /// <summary>الموقع شرقًا.</summary>
        public float EastMeters { get; set; }

        /// <summary>الموقع شمالًا.</summary>
        public float NorthMeters { get; set; }

        /// <summary>من يسيطر عليه.</summary>
        public Affiliation Owner { get; set; } = Affiliation.Unknown;

        /// <summary>الأولوية (0..1).</summary>
        public float Priority { get; set; } = 0.5f;
    }

    /// <summary>
    /// يحوّل الإحداثيات المحلية إلى خط طول وعرض.
    ///
    /// **لماذا نحتاج هذا؟** المخطط يطلب <c>lat/lon</c> في كل موقع. المحاكاة
    /// تعمل بالإحداثيات المحلية (متر). التحويل يمر عبر
    /// <c>GeoMath.EnuToGeodetic</c> من طبقة الـ Foundation (بلا Unity)،
    /// فالمستشار يستطيع العمل بلا مشهد.
    ///
    /// **إن لم تكن الإحداثيات معروفة:** نستخدم أصلًا افتراضيًا (0,0)
    /// ونضع تحذيرًا في الرد. الأسوأ من عدم الدقة هو اختراع موقع.
    /// </summary>
    public static class AdvisorGeo
    {
        /// <summary>
        /// يحوّل مترًا محليًا (شرق/شمال) إلى (lat، lon) عند أصل معروف.
        /// </summary>
        public static AdvisorLocation ToLocation(
            float eastMeters, float northMeters,
            double originLat, double originLon, float originAlt = 0f)
        {
            // أصل غير معروف → نُرجع الأصل نفسه (لا اختراع موقع).
            if (originLat == 0d && originLon == 0d)
                return new AdvisorLocation(0f, 0f, originAlt);

            // التوقيع: EnuToGeodetic(enu, originLat, originLon, originHeight)
            var enu = new MaN.Foundation.Core.GeoVector3(eastMeters, northMeters, 0d);

            MaN.Foundation.Core.GeoPoint point = MaN.Foundation.Core.GeoMath.EnuToGeodetic(
                enu, originLat, originLon, originAlt);

            return new AdvisorLocation(
                (float)point.LatitudeDeg,
                (float)point.LongitudeDeg,
                (float)point.HeightMeters);
        }
    }
}

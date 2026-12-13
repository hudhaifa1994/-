using System;

namespace MaN.Simulation.Advisor
{
    /// <summary>
    /// العقد بين المستشار وأي مصدر ردّ: محلي (Offline) أو نموذج لغوي (Online).
    ///
    /// **لماذا واجهة لا فئة واحدة بفرعين؟** لأن «Offline قابلة للتطوير»
    /// تعني بالضبط هذا: كل ما هو فوق هذه الواجهة (التحقق، التطبيق، العرض،
    /// الاختبار) **لا يعرف** من أنتج الرد. إضافة مسار Online في وقت لاحق
    /// تعني صنفًا جديدًا يُسجَّل هنا — وصفر تغيير في بقية النظام.
    ///
    /// وهذا أيضًا يجعل اختبار المسار Online ممكنًا اليوم بلا مفتاح API
    /// ولا شبكة: نكتب <see cref="StubAdvisorClient"/> يُرجع ردًا مُلفَّقًا.
    /// </summary>
    public interface IAdvisorClient
    {
        /// <summary>اسم المصدر (يظهر للاعب ولم يُستخدم في المنطق).</summary>
        string DisplayName { get; }

        /// <summary>
        /// هل يمكن الاستعلام الآن؟
        ///
        /// المسار المحلي: دائمًا <c>true</c>.
        /// المسار الشبكي: يعتمد على الاتصال والمفتاح.
        /// </summary>
        bool IsAvailable { get; }

        /// <summary>
        /// يستشير المصدر ويعيد الرد **الخام** (نص JSON).
        ///
        /// **لماذا نص لا كائن؟** لأن مسار LLM يعيد نصًا حرًا، وقد يُشوَّه.
        /// إن أعادت الواجهة كائنًا مُحلَّلًا، لكان التحقق من الصلاحية
        /// مسؤولية كل عميل على حدة. هذه الواجهة تُبقي النص خامًا
        /// و<see cref="AdvisorResponseParser"/> هو **المكان الوحيد** الذي
        /// يحوّله إلى كائن — فيُختبر مرة واحدة ويُطبَّق على كل المصادر.
        /// </summary>
        /// <param name="request">
        /// الطلب ككائن مُنمَّط.
        ///
        /// **لماذا يُمرَّر الكائن مع النص؟** لأن المصدرين يحتاجان شكلين
        /// مختلفين: عميل LLM شبكي يحتاج **النص** فقط (يرسله كما هو)،
        /// والمستشار المحلي يحتاج **الكائن** فقط (يحلّله مباشرة بلا
        /// قراءة نصه من جديد — القراءة العكسية تفقد الإحداثيات المحلية
        /// لأن المخطط يحمل lat/lon فقط).
        ///
        /// **البديل المرفوض:** عميل محلي يخزّن آخر طلب في حقل قابل
        /// للتغيير. حالة مخفية في كائن يُفترض أن يكون بلا حالة، وتجعل
        /// التزامن مصدر أخطاء. تمرير الشكلين صراحةً أرخص وأصدق.
        /// </param>
        /// <param name="requestJson">الطلب بصيغة JSON (مخطط llm-summary).</param>
        /// <returns>الرد الخام.</returns>
        /// <exception cref="AdvisorUnavailableException">
        /// إذا تعذّر الحصول على رد (شبكة، مهلة، مفتاح مفقود).
        /// </exception>
        string Request(AdvisorRequest request, string requestJson);
    }

    /// <summary>
    /// استثناء يدل على أن المصدر لم يُرجع ردًا أصلًا.
    ///
    /// منفصل عن «رد غير صالح» عمدًا: الأول عطل بنية تحتية (يستدعي
    /// Fallback)، والثاني خرق عقد (يستدعي الرفض والتسجيل). الخلط بينهما
    /// يجعل التشخيص صعبًا: «المستشار لا يعمل» قد يعني لا إنترنت أو
    /// رد مشوّه — وهما عطلان مختلفان تمامًا.
    /// </summary>
    public sealed class AdvisorUnavailableException : Exception
    {
        /// <summary>ينشئ استثناءً برسالة.</summary>
        public AdvisorUnavailableException(string message) : base(message) { }

        /// <summary>ينشئ استثناءً برسالة واستثناء داخلي.</summary>
        public AdvisorUnavailableException(string message, Exception inner)
            : base(message, inner) { }
    }

    /// <summary>
    /// عميل يُرجع ردًا ثابتًا — للاختبار وللتوضيح.
    ///
    /// يُستخدم في:
    ///   1. اختبارات التحقق (نحتاج ردًا سيئًا بعينه).
    ///   2. اختبار التطبيق (رد صالح دون بناء رد كامل يدويًا).
    ///   3. عرض توضيحي للمسار Online قبل وجود مفتاح API.
    /// </summary>
    public sealed class StubAdvisorClient : IAdvisorClient
    {
        private readonly string _responseJson;
        private readonly bool _throws;
        private readonly string _failMessage;

        /// <inheritdoc/>
        public string DisplayName { get; }

        /// <summary>ينشئ عميلًا يُرجع النص المعطى.</summary>
        public StubAdvisorClient(string responseJson, string displayName = "تمرين")
        {
            _responseJson = responseJson;
            DisplayName = displayName;
            _throws = false;
            _failMessage = null;
        }

        private StubAdvisorClient(string failMessage, bool throws)
        {
            _responseJson = null;
            DisplayName = "معطَّل";
            _throws = throws;
            _failMessage = failMessage;
        }

        /// <summary>ينشئ عميلًا يرمي <see cref="AdvisorUnavailableException"/> (لمحاكاة الانقطاع).</summary>
        public static StubAdvisorClient Failing(string message = "لا اتصال") =>
            new(message, true);

        /// <inheritdoc/>
        public bool IsAvailable => !_throws;

        /// <inheritdoc/>
        public string Request(AdvisorRequest request, string requestJson)
        {
            if (_throws) throw new AdvisorUnavailableException(_failMessage);
            return _responseJson;
        }
    }
}

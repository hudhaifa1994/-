using System;

namespace MaN.Simulation.Advisor
{
    /// <summary>
    /// عميل المستشار المحلي: يُنفّذ <see cref="IAdvisorClient"/> بتحليل قواعدي.
    ///
    /// **هذا هو حجر الأساس في «Offline قابلة للتطوير».** يُغلِّف
    /// <see cref="LocalAdvisor"/> خلف نفس العقد الذي سيُغلِّف فيه
    /// <c>LlmAdvisor</c> لاحقًا. الفرق الوحيد بينهما أنه يبني الرد من
    /// الكائن ثم يكتبه نصًا — عمدًا — ليأتي بنفس شكل رد LLM.
    ///
    /// **لماذا نكتب النص ثم نُعيده بدل إعادة الكائن؟** ليأخذ رد المحلي
    /// نفس مسار LLM كاملًا: نص → تحليل → تحقق. لو تجاوزناه، لكان القارئ
    /// يُختبر لأول مرة على رد LLM حقيقي — أي في أسوأ وقت ممكن.
    /// </summary>
    public sealed class LocalAdvisorClient : IAdvisorClient
    {
        private readonly LocalAdvisor _advisor;

        /// <summary>ينشئ العميل المحلي.</summary>
        /// <param name="advisor">المستشار القواعدي (يُنشأ افتراضيًا).</param>
        public LocalAdvisorClient(LocalAdvisor advisor = null) =>
            _advisor = advisor ?? new LocalAdvisor();

        /// <inheritdoc/>
        public string DisplayName => "محلي (قواعد)";

        /// <inheritdoc/>
        /// <remarks>المحلي متاح دائمًا — لا شبكة ولا مفتاح.</remarks>
        public bool IsAvailable => true;

        /// <inheritdoc/>
        /// <remarks>
        /// يستخدم <paramref name="request"/> المُنمَّط مباشرة (يحتفظ
        /// بالإحداثيات المحلية التي لا تُشفَّر في lat/lon).
        /// </remarks>
        public string Request(AdvisorRequest request, string requestJson)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));

            AdvisorResponse response = _advisor.Analyze(request);

            return AdvisorJsonWriter.WriteResponse(response);
        }
    }
}

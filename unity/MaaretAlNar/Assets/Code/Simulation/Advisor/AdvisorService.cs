using System;
using System.Collections.Generic;

namespace MaN.Simulation.Advisor
{
    /// <summary>
    /// نتيجة استشارة كاملة (بعد التحقق).
    /// </summary>
    public sealed class AdvisorConsultation
    {
        /// <summary>هل الرد صالح وجاهز للعرض؟</summary>
        public bool IsValid { get; set; }

        /// <summary>الرد (null إن فشل التحليل أو التحقق).</summary>
        public AdvisorResponse Response { get; set; }

        /// <summary>نتيجة التحقق.</summary>
        public AdvisorValidationResult Validation { get; set; }

        /// <summary>خطأ بنيوي (شبكة/تحليل) إن وُجد.</summary>
        public string FailureReason { get; set; }

        /// <summary>اسم المصدر الذي أنتج الرد.</summary>
        public string Source { get; set; }

        /// <summary>زمن المعركة عند الاستشارة.</summary>
        public float ElapsedSeconds { get; set; }

        /// <summary>يسجّل فشلاً.</summary>
        public static AdvisorConsultation Fail(string source, string reason, float elapsed) =>
            new()
            {
                IsValid = false,
                FailureReason = reason,
                Source = source,
                ElapsedSeconds = elapsed,
                Validation = new AdvisorValidationResult()
            };
    }

    /// <summary>
    /// خدمة المستشار — المدخل الوحيد لطلب استشارة.
    ///
    /// **مسار واحد لكل المصادر:**
    /// <code>
    /// لقطة → كتابة الطلب (JSON) → العميل → قراءة الرد → تحقق → نتيجة
    /// </code>
    ///
    /// لا يهمّ إن كان العميل محليًا أو شبكيًا: كلاهما يمرّ بالخطوات نفسها.
    /// هذا هو **التطوير** المقصود: إضافة Online لاحقًا = 3 أسطر هنا.
    ///
    /// **ما لا تفعله الخدمة:** لا تُنفّذ توصية، ولا تُحرّك وحدة، ولا تُصدر
    /// أمرًا. تعيد نتيجة للعرض. **المستشار يوصي، اللاعب يقرّر** (GDD §6.5).
    /// </summary>
    public sealed class AdvisorService
    {
        /// <summary>
        /// أقل فاصل بين استشارتين (ثانية).
        ///
        /// 5 ثوانٍ: الاستشارة تحليل حملات لا رد فعل لحظي. طلب كل إطار
        /// يستهلك حصة API بلا فائدة (الوضع لا يتغير جوهريًا في 0.02ث)،
        /// ويغرق اللاعب بتوصيات متضاربة متتالية. 5ث تسمح بـ 12 استشارة
        /// في الدقيقة — أكثر من كافية لقرار تكتيكي.
        /// </summary>
        public const float MinConsultationIntervalSeconds = 5f;

        private readonly IAdvisorClient _client;
        private readonly List<AdvisorConsultation> _history = new(16);

        private float _lastConsultationSeconds = float.NegativeInfinity;

        /// <summary>ينشئ الخدمة.</summary>
        /// <param name="client">المصدر (محلي افتراضيًا).</param>
        public AdvisorService(IAdvisorClient client = null) =>
            _client = client ?? new LocalAdvisorClient();

        /// <summary>المصدر الحالي.</summary>
        public IAdvisorClient Client => _client;

        /// <summary>هل يمكن الاستشارة الآن؟</summary>
        public bool IsAvailable => _client != null && _client.IsAvailable;

        /// <summary>سجل الاستشارات (الأحدث آخرًا).</summary>
        public IReadOnlyList<AdvisorConsultation> History => _history;

        /// <summary>
        /// يستشير. يُطبّق فاصلًا زمنيًا حتى لا يُغرق اللاعب.
        /// </summary>
        /// <param name="request">اللقطة.</param>
        /// <param name="knownUnitIds">
        /// معرّفات الوحدات الحقيقية للتحقق (اختياري لكنه مُستحسن بشدّة).
        /// </param>
        public AdvisorConsultation Consult(
            AdvisorRequest request, IReadOnlyCollection<string> knownUnitIds = null)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));

            string source = _client?.DisplayName ?? "لا مصدر";

            // ── 1. فحص التهيئة ──
            if (_client == null)
                return Record(AdvisorConsultation.Fail(
                    source, "لا يوجد مصدر استشارة.", request.ElapsedSeconds));

            if (!_client.IsAvailable)
                return Record(AdvisorConsultation.Fail(
                    source, "المصدر غير متاح الآن.", request.ElapsedSeconds));

            // ── 2. الفاصل الزمني ──
            float sinceLast = request.ElapsedSeconds - _lastConsultationSeconds;

            if (sinceLast < MinConsultationIntervalSeconds)
            {
                return Record(AdvisorConsultation.Fail(source,
                    $"الاستشارة السابقة قبل {sinceLast:F1}ث " +
                    $"(الحد {MinConsultationIntervalSeconds:F0}ث).",
                    request.ElapsedSeconds));
            }

            // ── 3. اللقطة كافية؟ ──
            if (!request.IsSufficient)
                return Record(AdvisorConsultation.Fail(
                    source, "اللقطة بلا وحدات — لا شيء للتحليل.", request.ElapsedSeconds));

            // ── 4. الطلب ──
            string requestJson;

            try
            {
                requestJson = AdvisorJsonWriter.WriteRequest(request, DateTime.UtcNow);
            }
            catch (Exception ex)
            {
                return Record(AdvisorConsultation.Fail(
                    source, $"تعذّر بناء الطلب: {ex.Message}", request.ElapsedSeconds));
            }

            // ── 5. النداء ──
            string responseJson;

            try
            {
                responseJson = _client.Request(request, requestJson);
            }
            catch (AdvisorUnavailableException ex)
            {
                return Record(AdvisorConsultation.Fail(
                    source, $"تعذّر الوصول للمصدر: {ex.Message}", request.ElapsedSeconds));
            }
            catch (Exception ex)
            {
                // عطل غير متوقع في عميل خارجي لا يجب أن يُسقط اللعبة.
                return Record(AdvisorConsultation.Fail(
                    source, $"خطأ غير متوقع في المصدر: {ex.Message}", request.ElapsedSeconds));
            }

            _lastConsultationSeconds = request.ElapsedSeconds;

            // ── 6. القراءة ──
            if (!AdvisorResponseParser.TryParse(responseJson, out AdvisorResponse parsed, out string parseError))
            {
                return Record(AdvisorConsultation.Fail(
                    source, parseError, request.ElapsedSeconds));
            }

            // ── 7. التحقق ──
            AdvisorValidationResult validation =
                AdvisorResponseValidator.Validate(parsed, knownUnitIds);

            var result = new AdvisorConsultation
            {
                IsValid = validation.IsValid,
                Response = parsed,
                Validation = validation,
                Source = source,
                ElapsedSeconds = request.ElapsedSeconds,
                FailureReason = validation.IsValid ? null : "الرد خالف المخطط."
            };

            return Record(result);
        }

        /// <summary>يُصفّر الفاصل الزمني (عند بدء معركة جديدة).</summary>
        public void Reset()
        {
            _lastConsultationSeconds = float.NegativeInfinity;
            _history.Clear();
        }

        /// <summary>يُبدّل المصدر (مثلًا محلي ← شبكي عند توفر المفتاح).</summary>
        public AdvisorService WithClient(IAdvisorClient client) => new(client);

        private AdvisorConsultation Record(AdvisorConsultation consultation)
        {
            // نحتفظ بآخر 16 استشارة فقط: أكثر من ذلك لا يُقرأ، ويستهلك ذاكرة بلا داعٍ.
            if (_history.Count >= 16) _history.RemoveAt(0);

            _history.Add(consultation);

            return consultation;
        }
    }
}

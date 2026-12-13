using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace MaN.Simulation.Advisor
{
    /// <summary>
    /// نتيجة التحقق: صالحة أو مرفوضة مع **قائمة أسباب**.
    ///
    /// **لماذا قائمة لا سبب واحد؟** لأن الرد المشوّه عادةً يخرق عدة قواعد
    /// معًا (معرّف خاطئ + فعل مجهول + إحداثيات خارج المدى). إرجاع أول سبب
    /// فقط يجعل التشخيص حلقة تصحيح طويلة. القائمة الكاملة تجعل المستخدم
    /// يرى الصورة مرة واحدة.
    /// </summary>
    public sealed class AdvisorValidationResult
    {
        /// <summary>هل الرد صالح بالكامل؟</summary>
        public bool IsValid => Errors.Count == 0;

        /// <summary>أسباب الرفض.</summary>
        public List<string> Errors { get; } = new();

        /// <summary>تحذيرات (لا تمنع القبول لكن تستحق العرض).</summary>
        public List<string> Warnings { get; } = new();

        /// <summary>يضيف سبب رفض.</summary>
        public void AddError(string message) => Errors.Add(message);

        /// <summary>يضيف تحذيرًا.</summary>
        public void AddWarning(string message) => Warnings.Add(message);

        /// <summary>تقرير نصي عربي.</summary>
        public string Describe()
        {
            if (IsValid)
                return Warnings.Count == 0
                    ? "✅ الرد صالح."
                    : $"✅ الرد صالح ({Warnings.Count} تحذير).";

            var builder = new System.Text.StringBuilder(128);
            builder.Append("❌ الرد مرفوض (").Append(Errors.Count).Append(" سبب):");

            for (int i = 0; i < Errors.Count; i++)
                builder.Append("\n   • ").Append(Errors[i]);

            return builder.ToString();
        }
    }

    /// <summary>
    /// حارس العقد: يرفض أي رد لا يطابق <c>llm-response.schema.json</c>.
    ///
    /// **هذه الطبقة هي الأمان الحقيقي في المرحلة 7.**
    /// GDD §6.5 ينص على «تحقق Schema + قائمة أفعال مسموحة + مراجعة اللاعب».
    /// المستشار لا ينفّذ شيئًا بنفسه أبدًا، لكنه يُنتج نصوصًا تُعرض على
    /// اللاعب وتُطبَّق إن وافق. لو تسلّل رد مشوّه:
    ///   - معرّف غير مطابق → تعارض في السجل عند التنفيذ.
    ///   - فعل غير معروف → الواجهة تنهار أو تُنفّذ الخطأ.
    ///   - إحداثيات خارج المدى → كاميرا تنتقل إلى ما لا نهاية.
    ///   - وحدات غير موجودة → أمر لسرايا وهمية.
    ///
    /// كل هذه تُرفض **قبل** أن يراها اللاعب.
    ///
    /// **مبدأ الفشل الآمن:** أي شك = رفض. لا إصلاح تلقائي ولا تخمين.
    /// رد مرفوض مع سبب واضح أفضل من رد «مُصلَّح» يُنفّذ خطأً.
    /// </summary>
    public static class AdvisorResponseValidator
    {
        /// <summary>نسخة المخطط المدعومة — موحَّدة في المخطط والكود.</summary>
        public const string SupportedSchemaVersion = "1.0.0";

        /// <summary>أقصى عدد ثغرات في الرد (حدّ المخطط).</summary>
        public const int MaxVulnerabilities = 12;

        /// <summary>أقصى عدد توصيات في الرد (حدّ المخطط).</summary>
        public const int MaxRecommendations = 10;

        /// <summary>أقصى عدد استغلالات في الرد (حدّ المخطط).</summary>
        public const int MaxWeaknessExploits = 10;

        /// <summary>أقصى عدد وحدات في توصية واحدة (حدّ المخطط).</summary>
        public const int MaxUnitsPerRecommendation = 20;

        /// <summary>أقصى طول للملخص (حدّ المخطط).</summary>
        public const int MaxSummaryLength = 1200;

        /// <summary>أقصى طول لتفسير توصية (حدّ المخطط).</summary>
        public const int MaxReasoningLength = 1200;

        /// <summary>أقصى طول للوصف (حدّ المخطط).</summary>
        public const int MaxDescriptionLength = 600;

        private static readonly Regex VulnerabilityIdPattern =
            new(@"^VUL-[0-9A-Z-]{1,20}$", RegexOptions.Compiled);

        private static readonly Regex RecommendationIdPattern =
            new(@"^REC-[0-9A-Z-]{1,20}$", RegexOptions.Compiled);

        /// <summary>
        /// يتحقق من رد كامل.
        /// </summary>
        /// <param name="response">الرد (إن كان null فمرفوض).</param>
        /// <param name="knownUnitIds">
        /// معرّفات الوحدات الحقيقية. إن مُرِّرت، تُرفض التوصيات التي تذكر
        /// وحدات غير موجودة — وهذا يمنع أمرًا لسرايا وهمية.
        /// </param>
        public static AdvisorValidationResult Validate(
            AdvisorResponse response, IReadOnlyCollection<string> knownUnitIds = null)
        {
            var result = new AdvisorValidationResult();

            if (response == null)
            {
                result.AddError("الرد فارغ (null).");
                return result;
            }

            // ── الحقول الإلزامية ──
            if (string.IsNullOrWhiteSpace(response.SchemaVersion))
                result.AddError("schemaVersion مفقود.");
            else if (response.SchemaVersion != SupportedSchemaVersion)
                result.AddError(
                    $"schemaVersion '{response.SchemaVersion}' غير مدعوم " +
                    $"(المطلوب {SupportedSchemaVersion}).");

            if (string.IsNullOrWhiteSpace(response.RequestId))
                result.AddError("requestId مفقود — لا يمكن مطابقة الرد بالطلب.");

            if (string.IsNullOrWhiteSpace(response.Summary))
                result.AddError("summary مفقود.");
            else if (response.Summary.Length > MaxSummaryLength)
                result.AddError(
                    $"summary أطول من {MaxSummaryLength} حرفًا " +
                    $"({response.Summary.Length}).");

            // ── الثقة ──
            if (response.Confidence.HasValue &&
                (response.Confidence.Value < 0f || response.Confidence.Value > 1f))
            {
                result.AddError(
                    $"confidence {response.Confidence.Value:F2} خارج المدى [0,1].");
            }

            // ── الثغرات ──
            ValidateVulnerabilities(response, result);

            // ── التوصيات ──
            ValidateRecommendations(response, result, knownUnitIds);

            // ── استغلال الضعف ──
            ValidateWeaknessExploits(response, result);

            // ── الاتساق الداخلي (تحذيرات لا أخطاء) ──
            CrossCheck(response, result);

            return result;
        }

        private static void ValidateVulnerabilities(
            AdvisorResponse response, AdvisorValidationResult result)
        {
            if (response.Vulnerabilities == null)
            {
                result.AddError("vulnerabilities مفقود.");
                return;
            }

            if (response.Vulnerabilities.Count > MaxVulnerabilities)
            {
                result.AddError(
                    $"{response.Vulnerabilities.Count} ثغرة تتجاوز الحد " +
                    $"({MaxVulnerabilities}).");
            }

            var seen = new HashSet<string>(StringComparer.Ordinal);

            for (int i = 0; i < response.Vulnerabilities.Count; i++)
            {
                AdvisorVulnerability v = response.Vulnerabilities[i];
                string where = $"ثغرة #{i + 1}";

                if (v == null)
                {
                    result.AddError($"{where}: عنصر فارغ.");
                    continue;
                }

                if (string.IsNullOrWhiteSpace(v.Id))
                    result.AddError($"{where}: id مفقود.");
                else if (!VulnerabilityIdPattern.IsMatch(v.Id))
                    result.AddError(
                        $"{where}: id '{v.Id}' لا يطابق ^VUL-[0-9A-Z-]{{1,20}}$.");
                else if (!seen.Add(v.Id))
                    result.AddError($"{where}: id '{v.Id}' مكرَّر.");

                if (!Enum.IsDefined(typeof(VulnerabilityType), v.Type))
                    result.AddError($"{where}: type '{v.Type}' غير معروف.");

                if (!v.Location.IsValid)
                    result.AddError(
                        $"{where}: إحداثيات خارج المدى " +
                        $"({v.Location.Lat:F2}, {v.Location.Lon:F2}).");

                if (!Enum.IsDefined(typeof(Severity), v.Severity))
                    result.AddError($"{where}: severity '{v.Severity}' غير معروفة.");

                if (string.IsNullOrWhiteSpace(v.Description))
                    result.AddError($"{where}: description مفقود.");
                else if (v.Description.Length > MaxDescriptionLength)
                    result.AddError(
                        $"{where}: description أطول من {MaxDescriptionLength}.");
            }
        }

        private static void ValidateRecommendations(
            AdvisorResponse response, AdvisorValidationResult result,
            IReadOnlyCollection<string> knownUnitIds)
        {
            if (response.Recommendations == null)
            {
                result.AddError("recommendations مفقود.");
                return;
            }

            if (response.Recommendations.Count > MaxRecommendations)
            {
                result.AddError(
                    $"{response.Recommendations.Count} توصية تتجاوز الحد " +
                    $"({MaxRecommendations}).");
            }

            var seen = new HashSet<string>(StringComparer.Ordinal);

            for (int i = 0; i < response.Recommendations.Count; i++)
            {
                AdvisorRecommendation r = response.Recommendations[i];
                string where = $"توصية #{i + 1}";

                if (r == null)
                {
                    result.AddError($"{where}: عنصر فارغ.");
                    continue;
                }

                if (string.IsNullOrWhiteSpace(r.Id))
                    result.AddError($"{where}: id مفقود.");
                else if (!RecommendationIdPattern.IsMatch(r.Id))
                    result.AddError(
                        $"{where}: id '{r.Id}' لا يطابق ^REC-[0-9A-Z-]{{1,20}}$.");
                else if (!seen.Add(r.Id))
                    result.AddError($"{where}: id '{r.Id}' مكرَّر.");

                // القيد الأمني الأساسي: فعل من القائمة المغلقة.
                if (!Enum.IsDefined(typeof(RecommendedAction), r.Action))
                    result.AddError(
                        $"{where}: action '{r.Action}' خارج القائمة المسموحة.");

                if (r.Units == null || r.Units.Count == 0)
                    result.AddError($"{where}: units مطلوبة (واحدة على الأقل).");
                else if (r.Units.Count > MaxUnitsPerRecommendation)
                    result.AddError(
                        $"{where}: {r.Units.Count} وحدة تتجاوز الحد " +
                        $"({MaxUnitsPerRecommendation}).");
                else
                {
                    for (int u = 0; u < r.Units.Count; u++)
                    {
                        if (string.IsNullOrWhiteSpace(r.Units[u]))
                            result.AddError($"{where}: معرّف وحدة فارغ في الموضع {u + 1}.");

                        // منع أوامر لوحدات وهمية.
                        else if (knownUnitIds != null && !knownUnitIds.Contains(r.Units[u]))
                            result.AddError(
                                $"{where}: الوحدة '{r.Units[u]}' غير موجودة في المعركة.");
                    }
                }

                if (r.Target.HasValue && !r.Target.Value.IsValid)
                    result.AddError($"{where}: target خارج المدى الجغرافي.");

                if (string.IsNullOrWhiteSpace(r.Reasoning))
                    result.AddError($"{where}: reasoning مفقود — توصية بلا تفسير مرفوضة.");
                else if (r.Reasoning.Length > MaxReasoningLength)
                    result.AddError($"{where}: reasoning أطول من {MaxReasoningLength}.");

                if (!Enum.IsDefined(typeof(RiskLevel), r.Risk))
                    result.AddError($"{where}: risk '{r.Risk}' غير معروف.");

                if (string.IsNullOrWhiteSpace(r.ExpectedOutcome))
                    result.AddError($"{where}: expectedOutcome مفقود.");

                if (r.Priority < 1 || r.Priority > 5)
                    result.AddError($"{where}: priority {r.Priority} خارج المدى [1,5].");

                if (r.EstimatedDurationSeconds.HasValue &&
                    r.EstimatedDurationSeconds.Value < 0f)
                {
                    result.AddError($"{where}: estimatedDurationSeconds سالبة.");
                }

                // الربط بثغرة: تحذير لا خطأ (قد تكون التوصية عامة).
                if (!string.IsNullOrWhiteSpace(r.ExploitsVulnerabilityId))
                {
                    bool found = false;
                    for (int v = 0; v < response.Vulnerabilities.Count; v++)
                    {
                        if (response.Vulnerabilities[v]?.Id == r.ExploitsVulnerabilityId)
                        {
                            found = true;
                            break;
                        }
                    }

                    if (!found)
                        result.AddWarning(
                            $"{where}: تستهدف الثغرة '{r.ExploitsVulnerabilityId}' " +
                            "غير الموجودة في الرد.");
                }
            }
        }

        private static void ValidateWeaknessExploits(
            AdvisorResponse response, AdvisorValidationResult result)
        {
            if (response.ExploitEnemyWeakness == null)
            {
                result.AddError("exploitEnemyWeakness مفقود.");
                return;
            }

            if (response.ExploitEnemyWeakness.Count > MaxWeaknessExploits)
            {
                result.AddError(
                    $"{response.ExploitEnemyWeakness.Count} استغلال يتجاوز الحد " +
                    $"({MaxWeaknessExploits}).");
            }

            for (int i = 0; i < response.ExploitEnemyWeakness.Count; i++)
            {
                AdvisorWeaknessExploit w = response.ExploitEnemyWeakness[i];
                string where = $"استغلال #{i + 1}";

                if (w == null)
                {
                    result.AddError($"{where}: عنصر فارغ.");
                    continue;
                }

                if (string.IsNullOrWhiteSpace(w.WeaknessType))
                    result.AddError($"{where}: weaknessType مفقود.");

                if (!w.Location.IsValid)
                    result.AddError($"{where}: إحداثيات خارج المدى.");

                if (string.IsNullOrWhiteSpace(w.SuggestedAction))
                    result.AddError($"{where}: suggestedAction مفقود.");

                if (w.Confidence.HasValue &&
                    (w.Confidence.Value < 0f || w.Confidence.Value > 1f))
                {
                    result.AddError(
                        $"{where}: confidence {w.Confidence.Value:F2} خارج المدى [0,1].");
                }
            }
        }

        /// <summary>
        /// فحوص اتساق لا تمنع القبول لكن تستحق العرض.
        /// </summary>
        private static void CrossCheck(
            AdvisorResponse response, AdvisorValidationResult result)
        {
            // رد بلا أي محتوى: صالح شكلًا، لكنه لا يقدّم شيئًا.
            if (response.IsEmpty)
                result.AddWarning("الرد لا يحتوي أي ثغرة أو توصية أو استغلال.");

            // توصيات بلا ثغرات: ممكن (توصية عامة)، لكن يُنبَّه.
            if (response.Recommendations.Count > 0 && response.Vulnerabilities.Count == 0)
                result.AddWarning("توصيات بلا ثغرات مبرِّرة.");

            // كل الثغرات حرجة: غالبًا إشارة إلى رد غير مُعايَر.
            if (response.Vulnerabilities.Count >= 3)
            {
                int critical = 0;
                for (int i = 0; i < response.Vulnerabilities.Count; i++)
                    if (response.Vulnerabilities[i]?.Severity == Severity.Critical)
                        critical++;

                if (critical == response.Vulnerabilities.Count)
                    result.AddWarning(
                        $"كل الثغرات ({critical}) حرجة — يستحسن مراجعة الرد.");
            }
        }

        /// <summary>
        /// يفحص هل النص JSON صالح للتحليل (بلا بناء كائن).
        ///
        /// مستخدم قبل <see cref="AdvisorResponseParser"/> لرفض النص المشوّه
        /// مبكرًا برسالة واضحة بدل استثناء تحليل غامض.
        /// </summary>
        public static bool LooksLikeJson(string text, out string error)
        {
            error = null;

            if (string.IsNullOrWhiteSpace(text))
            {
                error = "النص فارغ.";
                return false;
            }

            string trimmed = text.TrimStart();

            if (trimmed.Length == 0 || trimmed[0] != '{')
            {
                error = $"النص لا يبدأ بـ'{{' بل بـ'{trimmed[0]}'.";
                return false;
            }

            return true;
        }
    }
}

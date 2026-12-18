using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using MaN.Domain.Definitions;

namespace MaN.Simulation.Advisor
{
    /// <summary>
    /// يكتب طلب المستشار وردّه على شكل JSON مطابق للمخططين.
    ///
    /// **لماذا نحتاج كاتبًا وليس فقط قارئًا؟** لأن <see cref="IAdvisorClient"/>
    /// يعيد **نصًا**. المستشار المحلي يُنتج كائنًا مُنمَّطًا، فيجب تحويله إلى
    /// نص ليأخذ **نفس المسار** الذي يأخذه أي LLM: نص → تحليل → تحقق.
    ///
    /// هذه ليست بيروقراطية: لو مرّ المحلي بكائن مباشرة، لكانت هناك ثغرتان
    /// في الاختبار — (1) رد المحلي لم يُختبر يومًا ضد المخطط، (2) أي عيب في
    /// القارئ لا يظهر إلا مع LLM حقيقي. بتمرير الكل عبر النص، يصبح
    /// **المحلي هو حالة الاختبار المرجعية للقارئ**. إن نجح المحلي، فالقارئ
    /// سليم؛ وإن فشل، عرفنا قبل أن نضيف شبكة.
    ///
    /// **ملاحظة على الأداء:** هذا ليس مسارًا حرجًا (استشارة كل عدة ثوانٍ
    /// كحد أقصى)، فبناء نصوص هنا مقبول ولا يحتاج تجميعًا مسبقًا.
    /// </summary>
    public static class AdvisorJsonWriter
    {
        private const string Indent = "  ";

        // ═══════════════════════ الطلب ═══════════════════════

        /// <summary>
        /// يكتب طلبًا مطابقًا لـ <c>llm-summary.schema.json</c>.
        /// </summary>
        /// <param name="request">اللقطة.</param>
        /// <param name="utcTimestamp">الزمن (ISO 8601). يُمرَّر صراحة لعشوائية الاختبار.</param>
        public static string WriteRequest(
            AdvisorRequest request, DateTime utcTimestamp)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));

            var w = new Builder();

            w.BeginObject();

            w.Key("schemaVersion").Str(request.SchemaVersion ?? "1.0.0").Comma();
            w.Key("requestId").Str(NormalizeRequestId(request.RequestId)).Comma();
            w.Key("timestamp").Str(
                utcTimestamp.ToUniversalTime()
                    .ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture))
                .Comma();

            w.Key("side").Str(request.Side == Affiliation.Hostile ? "hostile" : "friendly")
                .Comma();

            // ── scenario ──
            w.Key("scenario").BeginObject();
            w.Key("id").Str(request.ScenarioId ?? "scenario").Comma();
            w.Key("displayName").Str(request.ScenarioName ?? "معركة").Comma();
            w.Key("strategy").Str(StrategyName(request.Strategy)).Comma();
            w.Key("elapsedSeconds").Num(request.ElapsedSeconds).Comma();
            w.Key("weather").Str(request.Weather ?? "صافٍ");
            w.EndObject().Comma();

            // ── units ──
            w.Key("units").BeginArray();

            for (int i = 0; i < (request.Units?.Count ?? 0); i++)
            {
                AdvisorUnitSnapshot u = request.Units[i];

                if (u == null) continue;
                if (i > 0) w.Comma();

                WriteUnit(w, u, request);
            }

            w.EndArray().Comma();

            // ── detectedEnemies ──
            w.Key("detectedEnemies").BeginArray();

            for (int i = 0; i < (request.DetectedEnemies?.Count ?? 0); i++)
            {
                AdvisorContactSnapshot e = request.DetectedEnemies[i];

                if (e == null) continue;
                if (i > 0) w.Comma();

                w.BeginObject();
                w.Key("id").Str(e.Id ?? $"ENY-{i + 1}").Comma();
                WriteLocation(w, "position", AdvisorGeo.ToLocation(
                    e.EastMeters, e.NorthMeters,
                    request.OriginLatitude, request.OriginLongitude)).Comma();

                w.Key("confidence").Num(Math.Clamp(e.Confidence, 0f, 1f)).Comma();
                w.Key("estimatedEchelon").Str("company").Comma();

                if (e.EstimatedStrength > 0)
                    w.Key("estimatedStrength").Int(e.EstimatedStrength).Comma();

                w.Key("status").Str(
                    e.IsStale ? "stale" : "confirmed");

                w.EndObject();
            }

            w.EndArray().Comma();

            // ── terrain (مبسَّط: المحاكاة لا تعرف تضاريس كاملة بعد) ──
            w.Key("terrain").BeginObject();
            w.Key("dominantTypes").BeginArray().Str("open").EndArray().Comma();
            w.Key("buildingsDensity").Num(0f);
            w.EndObject().Comma();

            // ── environment ──
            w.Key("environment").BeginObject();
            w.Key("visibilityMeters").Num(1500f * Math.Clamp(request.VisibilityFactor, 0.1f, 1f))
                .Comma();
            w.Key("isNight").Bool(false);
            w.EndObject().Comma();

            // ── objectives ──
            w.Key("objectives").BeginArray();

            for (int i = 0; i < (request.Objectives?.Count ?? 0); i++)
            {
                AdvisorObjectiveSnapshot o = request.Objectives[i];

                if (o == null) continue;
                if (i > 0) w.Comma();

                w.BeginObject();
                w.Key("id").Str(o.Id ?? $"OBJ-{i + 1}").Comma();
                WriteLocation(w, "position", AdvisorGeo.ToLocation(
                    o.EastMeters, o.NorthMeters,
                    request.OriginLatitude, request.OriginLongitude)).Comma();
                w.Key("status").Str(ObjectiveStatus(o.Owner)).Comma();
                w.Key("priority").Num(Math.Clamp(o.Priority, 0f, 1f));
                w.EndObject();
            }

            w.EndArray().Comma();

            // ── constraints ──
            w.Key("constraints").BeginObject();
            w.Key("allowedActions").BeginArray();

            List<RecommendedAction> allowed =
                request.AllowedActions != null && request.AllowedActions.Count > 0
                    ? request.AllowedActions
                    : AdvisorRequest.DefaultAllowedActions();

            for (int i = 0; i < allowed.Count; i++)
            {
                if (i > 0) w.Comma();
                w.Str(ActionName(allowed[i]));
            }

            w.EndArray().Comma();
            w.Key("maxRecommendations").Int(
                Math.Clamp(request.MaxRecommendations, 1, 10)).Comma();
            w.Key("language").Str("ar");
            w.EndObject();

            w.EndObject();

            return w.ToString();
        }

        private static void WriteUnit(Builder w, AdvisorUnitSnapshot u, AdvisorRequest request)
        {
            w.BeginObject();

            w.Key("id").Str(u.Id ?? "unknown").Comma();

            if (!string.IsNullOrWhiteSpace(u.Name))
                w.Key("name").Str(u.Name).Comma();

            w.Key("echelon").Str("company").Comma();
            w.Key("role").Str(RoleName(u.Role)).Comma();

            WriteLocation(w, "position", AdvisorGeo.ToLocation(
                u.EastMeters, u.NorthMeters,
                request.OriginLatitude, request.OriginLongitude)).Comma();

            // strength: كائن فيه المجموع والجاهز.
            w.Key("strength").BeginObject();
            w.Key("total").Int(Math.Max(u.InitialStrength, u.Strength)).Comma();
            w.Key("ready").Int(u.Strength).Comma();
            w.Key("wounded").Int(0).Comma();
            w.Key("kia").Int(Math.Max(0, u.InitialStrength - u.Strength));
            w.EndObject().Comma();

            w.Key("morale").Num(Math.Clamp(u.Morale, 0f, 100f)).Comma();
            w.Key("cohesion").Num(Math.Clamp(u.Cohesion, 0f, 1f)).Comma();
            w.Key("supply").Num(100f).Comma();

            // ammo: نسب مئوية (المخطط يطلب 0..100).
            w.Key("ammo").BeginObject();
            w.Key("lightPercent").Num(Math.Clamp(u.AmmoRatio, 0f, 1f) * 100f).Comma();
            w.Key("heavyPercent").Num(Math.Clamp(u.AmmoRatio, 0f, 1f) * 100f).Comma();
            w.Key("fuelPercent").Num(100f);
            w.EndObject().Comma();

            w.Key("readiness").Num(u.IsEffective ? 100f : 0f).Comma();
            w.Key("isUnderFire").Bool(u.UnderFire);

            w.EndObject();
        }

        private static void WriteLocation(
            Builder w, string key, AdvisorLocation location)
        {
            w.Key(key).BeginObject();
            w.Key("lat").Num(location.Lat).Comma();
            w.Key("lon").Num(location.Lon);

            if (location.AltMeters != 0f)
                w.Comma().Key("altMeters").Num(location.AltMeters);

            w.EndObject();
        }

        // ═══════════════════════ الرد ═══════════════════════

        /// <summary>
        /// يكتب ردًا مطابقًا لـ <c>llm-response.schema.json</c>.
        /// </summary>
        public static string WriteResponse(AdvisorResponse response)
        {
            if (response == null) throw new ArgumentNullException(nameof(response));

            var w = new Builder();

            w.BeginObject();

            w.Key("schemaVersion").Str(
                response.SchemaVersion ?? AdvisorResponseValidator.SupportedSchemaVersion)
                .Comma();
            w.Key("requestId").Str(NormalizeRequestId(response.RequestId)).Comma();
            w.Key("summary").Str(response.Summary ?? string.Empty);

            if (response.Confidence.HasValue)
                w.Comma().Key("confidence").Num(Math.Clamp(response.Confidence.Value, 0f, 1f));

            // ── vulnerabilities ──
            w.Comma().Key("vulnerabilities").BeginArray();

            for (int i = 0; i < (response.Vulnerabilities?.Count ?? 0); i++)
            {
                AdvisorVulnerability v = response.Vulnerabilities[i];

                if (v == null) continue;
                if (i > 0) w.Comma();

                w.BeginObject();
                w.Key("id").Str(v.Id ?? $"VUL-{i + 1:D2}").Comma();
                w.Key("type").Str(VulnerabilityName(v.Type)).Comma();
                WriteLocation(w, "location", v.Location).Comma();
                w.Key("severity").Str(SeverityName(v.Severity)).Comma();
                w.Key("description").Str(Truncate(v.Description,
                    AdvisorResponseValidator.MaxDescriptionLength));

                if (v.AffectedUnitIds != null && v.AffectedUnitIds.Count > 0)
                {
                    w.Comma().Key("affectedUnitIds").BeginArray();

                    for (int u = 0; u < v.AffectedUnitIds.Count; u++)
                    {
                        if (u > 0) w.Comma();
                        w.Str(v.AffectedUnitIds[u]);
                    }

                    w.EndArray();
                }

                w.EndObject();
            }

            w.EndArray();

            // ── recommendations ──
            w.Comma().Key("recommendations").BeginArray();

            for (int i = 0; i < (response.Recommendations?.Count ?? 0); i++)
            {
                AdvisorRecommendation r = response.Recommendations[i];

                if (r == null) continue;
                if (i > 0) w.Comma();

                w.BeginObject();
                w.Key("id").Str(r.Id ?? $"REC-{i + 1:D2}").Comma();
                w.Key("action").Str(ActionName(r.Action)).Comma();

                // units: مطلوبة. قد تكون فارغة (مثل «استطلع») لكن المخطط
                // يطلب وجود المصفوفة.
                w.Key("units").BeginArray();

                for (int u = 0; u < (r.Units?.Count ?? 0); u++)
                {
                    if (u > 0) w.Comma();
                    w.Str(r.Units[u]);
                }

                w.EndArray().Comma();

                if (r.Target.HasValue)
                    WriteLocation(w, "target", r.Target.Value).Comma();

                w.Key("reasoning").Str(
                    Truncate(r.Reasoning, AdvisorResponseValidator.MaxReasoningLength)).Comma();
                w.Key("risk").Str(RiskName(r.Risk)).Comma();
                w.Key("expectedOutcome").Str(
                    Truncate(r.ExpectedOutcome, AdvisorResponseValidator.MaxDescriptionLength))
                    .Comma();
                w.Key("priority").Int(Math.Clamp(r.Priority, 1, 5));

                if (r.EstimatedDurationSeconds.HasValue)
                    w.Comma().Key("estimatedDurationSeconds")
                        .Num(Math.Max(0f, r.EstimatedDurationSeconds.Value));

                if (!string.IsNullOrWhiteSpace(r.ExploitsVulnerabilityId))
                    w.Comma().Key("exploitsVulnerabilityId").Str(r.ExploitsVulnerabilityId);

                w.EndObject();
            }

            w.EndArray();

            // ── exploitEnemyWeakness ──
            w.Comma().Key("exploitEnemyWeakness").BeginArray();

            for (int i = 0; i < (response.ExploitEnemyWeakness?.Count ?? 0); i++)
            {
                AdvisorWeaknessExploit e = response.ExploitEnemyWeakness[i];

                if (e == null) continue;
                if (i > 0) w.Comma();

                w.BeginObject();
                w.Key("weaknessType").Str(e.WeaknessType ?? "unknown").Comma();
                WriteLocation(w, "location", e.Location).Comma();
                w.Key("suggestedAction").Str(e.SuggestedAction ?? string.Empty);

                if (e.Confidence.HasValue)
                    w.Comma().Key("confidence")
                        .Num(Math.Clamp(e.Confidence.Value, 0f, 1f));

                w.EndObject();
            }

            w.EndArray();

            // ── warnings ──
            if (response.Warnings != null && response.Warnings.Count > 0)
            {
                w.Comma().Key("warnings").BeginArray();

                for (int i = 0; i < response.Warnings.Count; i++)
                {
                    if (i > 0) w.Comma();
                    w.Str(response.Warnings[i]);
                }

                w.EndArray();
            }

            w.EndObject();

            return w.ToString();
        }

        // ═══════════════════════ أسماء المخطط (snake/kebab) ═══════════════════════

        /// <summary>اسم الثغرة كما في المخطط.</summary>
        public static string VulnerabilityName(VulnerabilityType type) => type switch
        {
            VulnerabilityType.ExposedFlank => "exposed-flank",
            VulnerabilityType.UnitGap => "unit-gap",
            VulnerabilityType.SupplyShortage => "supply-shortage",
            VulnerabilityType.BadPositioning => "bad-positioning",
            VulnerabilityType.ArtilleryExposure => "artillery-exposure",
            VulnerabilityType.LowMorale => "low-morale",
            VulnerabilityType.IsolatedUnit => "isolated-unit",
            VulnerabilityType.ChokePointRisk => "choke-point-risk",
            VulnerabilityType.CommsDegraded => "comms-degraded",
            VulnerabilityType.ReserveCommitted => "reserve-committed",
            _ => "bad-positioning"
        };

        /// <summary>اسم الفعل كما في المخطط.</summary>
        public static string ActionName(RecommendedAction action) => action switch
        {
            RecommendedAction.Attack => "attack",
            RecommendedAction.Defend => "defend",
            RecommendedAction.Flank => "flank",
            RecommendedAction.Withdraw => "withdraw",
            RecommendedAction.Reinforce => "reinforce",
            RecommendedAction.Bombard => "bombard",
            RecommendedAction.Recon => "recon",
            RecommendedAction.Regroup => "regroup",
            RecommendedAction.Resupply => "resupply",
            RecommendedAction.Hold => "hold",
            RecommendedAction.Ambush => "ambush",
            RecommendedAction.Feint => "feint",
            _ => "hold"
        };

        /// <summary>اسم الخطورة كما في المخطط.</summary>
        public static string SeverityName(Severity severity) => severity switch
        {
            Severity.Low => "low",
            Severity.Medium => "medium",
            Severity.High => "high",
            Severity.Critical => "critical",
            _ => "medium"
        };

        /// <summary>اسم المخاطرة كما في المخطط.</summary>
        public static string RiskName(RiskLevel risk) => risk switch
        {
            RiskLevel.Low => "low",
            RiskLevel.Medium => "medium",
            RiskLevel.High => "high",
            _ => "medium"
        };

        /// <summary>
        /// اسم الدور كما في مخطط الملخص.
        ///
        /// **تحفّظ مُوثَّق:** مخطط الملخص يعرف 10 أدوار، و<see cref="UnitRole"/>
        /// فيه 14. الأدوار الزائدة تُقارب إلى أقرب دور معروف بدل إرسال قيمة
        /// غير صالحة تُرفض. الإشارات → قيادة (جزء منها)، الطيران → استطلاع
        /// (مهمتهما الرصد)، القوات الخاصة والشرطة العسكرية → مشاة.
        /// </summary>
        public static string RoleName(UnitRole role) => role switch
        {
            UnitRole.Infantry => "infantry",
            UnitRole.Mechanized => "mechanized",
            UnitRole.Armor => "armor",
            UnitRole.Artillery => "artillery",
            UnitRole.Recon => "recon",
            UnitRole.AirDefense => "air-defense",
            UnitRole.Engineer => "engineer",
            UnitRole.Signals => "headquarters",
            UnitRole.Supply => "supply",
            UnitRole.Medical => "medical",
            UnitRole.Headquarters => "headquarters",
            UnitRole.SpecialForces => "infantry",
            UnitRole.Aviation => "recon",
            UnitRole.MilitaryPolice => "infantry",
            _ => "infantry"
        };

        /// <summary>اسم الاستراتيجية (نص حر في المخطط).</summary>
        public static string StrategyName(StrategyType strategy) => strategy switch
        {
            StrategyType.FullAssault => "full-assault",
            StrategyType.DefenseInDepth => "defense-in-depth",
            StrategyType.Envelopment => "envelopment",
            StrategyType.Pincer => "pincer",
            StrategyType.Attrition => "attrition",
            StrategyType.Ambush => "ambush",
            StrategyType.CenterBreakthrough => "center-breakthrough",
            StrategyType.ElasticDefense => "elastic-defense",
            _ => "full-assault"
        };

        private static string ObjectiveStatus(Affiliation owner) => owner switch
        {
            Affiliation.Friendly => "friendly",
            Affiliation.Hostile => "hostile",
            Affiliation.Neutral => "neutral",
            _ => "contested"
        };

        /// <summary>
        /// يضمن أن requestId بالصيغة التي يطلبها المخطط (36 حرفًا).
        /// المخطط يقبل <c>^[0-9a-fA-F-]{36}$</c> — أي GUID نصي.
        /// </summary>
        private static string NormalizeRequestId(string id)
        {
            if (!string.IsNullOrWhiteSpace(id) && id.Length == 36) return id;

            return Guid.NewGuid().ToString("D");
        }

        private static string Truncate(string text, int max)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;

            return text.Length <= max ? text : text.Substring(0, max);
        }

        /// <summary>
        /// باني JSON بسيط (StringBuilder + تتبّع الفواصل).
        ///
        /// **لماذا صنف داخلي بدل string.Format؟** لأن بناء JSON بـ
        /// استيفاء نصوص يُنتج فواصل زائدة تُفسد الملف. الباني يحتفظ
        /// بالحالة فيمنع ذلك بنيويًا.
        /// </summary>
        private sealed class Builder
        {
            private readonly StringBuilder _sb = new(1024);

            // لا تتبّع آلي للفواصل: كل نداء Comma() صريح في المستدعي.
            // الخيار مقصود — التتبّع الآلي («أضف فاصلة قبل كل عنصر إلا
            // الأول») يخفي الخطأ حين يُنسى عنصر، بينما النداء الصريح يجعل
            // الفاصلة المفقودة ظاهرة في مكانها.

            /// <summary>يفتح كائنًا: <c>{</c>.</summary>
            public Builder BeginObject() { _sb.Append('{'); return this; }

            /// <summary>يغلق كائنًا: <c>}</c>.</summary>
            public Builder EndObject() { _sb.Append('}'); return this; }

            /// <summary>يفتح مصفوفة: <c>[</c>.</summary>
            public Builder BeginArray() { _sb.Append('['); return this; }

            /// <summary>يغلق مصفوفة: <c>]</c>.</summary>
            public Builder EndArray() { _sb.Append(']'); return this; }

            /// <summary>يكتب فاصلًا: <c>,</c>.</summary>
            public Builder Comma() { _sb.Append(','); return this; }

            /// <summary>يكتب مفتاحًا مهروبًا متبوعًا بنقطتين.</summary>
            public Builder Key(string key)
            {
                AppendEscaped(key);
                _sb.Append(':');
                return this;
            }

            /// <summary>يكتب نصًا مهروبًا (null → نص فارغ).</summary>
            public Builder Str(string value)
            {
                AppendEscaped(value ?? string.Empty);
                return this;
            }

            /// <summary>يكتب رقمًا عشريًا بدقة سنتيمتر.</summary>
            public Builder Num(float value)
            {
                // نُدوّر إلى 2 خانة عشرية: الدقة الكاملة تُطيل الرد بلا فائدة،
                // و2 خانة = دقة سنتيمتر، وهي أدق من أي حساب في المحاكاة.
                _sb.Append(MathF.Round(value, 2).ToString("0.##", CultureInfo.InvariantCulture));
                return this;
            }

            /// <summary>يكتب رقمًا مزدوج الدقة (للإحداثيات).</summary>
            public Builder Num(double value)
            {
                _sb.Append(Math.Round(value, 7).ToString("0.#######", CultureInfo.InvariantCulture));
                return this;
            }

            /// <summary>يكتب عددًا صحيحًا.</summary>
            public Builder Int(int value)
            {
                _sb.Append(value.ToString(CultureInfo.InvariantCulture));
                return this;
            }

            /// <summary>يكتب <c>true</c> أو <c>false</c>.</summary>
            public Builder Bool(bool value)
            {
                _sb.Append(value ? "true" : "false");
                return this;
            }

            private void AppendEscaped(string text)
            {
                _sb.Append('"');

                for (int i = 0; i < text.Length; i++)
                {
                    char c = text[i];

                    switch (c)
                    {
                        case '"': _sb.Append("\\\""); break;
                        case '\\': _sb.Append("\\\\"); break;
                        case '\n': _sb.Append("\\n"); break;
                        case '\r': _sb.Append("\\r"); break;
                        case '\t': _sb.Append("\\t"); break;
                        default:
                            // نُبقي العربية كما هي (UTF-8)، لكن نُهرّب محارف
                            // التحكم لأن JSON لا يسمح بها خامًا.
                            if (c < 0x20)
                                _sb.Append("\\u").Append(((int)c).ToString("x4"));
                            else
                                _sb.Append(c);
                            break;
                    }
                }

                _sb.Append('"');
            }

            public override string ToString() => _sb.ToString();
        }
    }
}

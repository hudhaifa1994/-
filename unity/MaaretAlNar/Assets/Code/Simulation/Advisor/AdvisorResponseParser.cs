using System;
using System.Collections.Generic;

namespace MaN.Simulation.Advisor
{
    /// <summary>
    /// يحوّل نص JSON إلى <see cref="AdvisorResponse"/>.
    ///
    /// **مبدأ التسامح المُوجَّه:** الحقول الإلزامية تُرفض عند غيابها (خروج
    /// عن العقد)، والحقول الاختيارية تُهمَل بهدوء عند فسادها. السبب:
    /// نموذج لغوي قد يُخطئ في حقل اختياري، لكن رفض الرد كله لأجله يُفقدنا
    /// توصيات صحيحة. أما الحقول الإلزامية فغيابها يعني أن الرد ليس ردًا
    /// أصلًا.
    ///
    /// **التحقق المنفصل:** هذا الصنف **لا يتحقق** من صحة القيم (المعرّفات،
    /// المدى، الأفعال). مهمته القراءة فقط. الفصل مقصود:
    /// <see cref="AdvisorJsonReader"/> يقرأ، و
    /// <see cref="AdvisorResponseValidator"/> يحكم. لو خلطنا، لكان كل
    /// استدعاء قراءة يحمل سياسة، وسياسة واحدة مُخفاة في المحلّل أسوأ من
    /// سياسة صريحة في مكانها.
    /// </summary>
    public static class AdvisorResponseParser
    {
        /// <summary>
        /// يحلّل نصًا إلى رد.
        /// </summary>
        /// <param name="json">نص JSON.</param>
        /// <param name="response">الرد الناتج (null عند الفشل).</param>
        /// <param name="error">رسالة الخطأ (null عند النجاح).</param>
        /// <returns>هل نجح التحليل؟</returns>
        public static bool TryParse(string json, out AdvisorResponse response, out string error)
        {
            response = null;
            error = null;

            if (!AdvisorResponseValidator.LooksLikeJson(json, out error))
                return false;

            AdvisorJsonReader.Value root;

            try
            {
                root = AdvisorJsonReader.Parse(json);
            }
            catch (FormatException ex)
            {
                error = $"JSON غير صالح: {ex.Message}";
                return false;
            }

            if (root is not AdvisorJsonReader.JsonObject obj)
            {
                error = "الجذر ليس كائن JSON.";
                return false;
            }

            try
            {
                response = Build(obj);
                return true;
            }
            catch (Exception ex)
            {
                error = $"بنية الرد غير متوقعة: {ex.Message}";
                response = null;
                return false;
            }
        }

        /// <summary>يبني الرد من الكائن.</summary>
        private static AdvisorResponse Build(AdvisorJsonReader.JsonObject obj)
        {
            var response = new AdvisorResponse
            {
                SchemaVersion = ReadString(obj, "schemaVersion"),
                RequestId = ReadString(obj, "requestId"),
                Summary = ReadString(obj, "summary"),
                Confidence = ReadFloatNullable(obj, "confidence")
            };

            ReadVulnerabilities(obj, response);
            ReadRecommendations(obj, response);
            ReadWeaknessExploits(obj, response);
            ReadWarnings(obj, response);

            return response;
        }

        private static void ReadVulnerabilities(
            AdvisorJsonReader.JsonObject obj, AdvisorResponse response)
        {
            if (obj.Get("vulnerabilities") is not AdvisorJsonReader.JsonArray array) return;

            for (int i = 0; i < array.Count; i++)
            {
                if (array[i] is not AdvisorJsonReader.JsonObject item) continue;

                var v = new AdvisorVulnerability
                {
                    Id = ReadString(item, "id"),
                    Type = ParseVulnerabilityType(ReadString(item, "type")),
                    Severity = ParseSeverity(ReadString(item, "severity")),
                    Description = ReadString(item, "description")
                };

                if (item.Get("location") is AdvisorJsonReader.JsonObject loc)
                    v.Location = ReadLocation(loc);

                if (item.Get("affectedUnitIds") is AdvisorJsonReader.JsonArray ids)
                {
                    for (int u = 0; u < ids.Count; u++)
                        if (ids[u] is AdvisorJsonReader.JsonString s)
                            v.AffectedUnitIds.Add(s.Text);
                }

                response.Vulnerabilities.Add(v);
            }
        }

        private static void ReadRecommendations(
            AdvisorJsonReader.JsonObject obj, AdvisorResponse response)
        {
            if (obj.Get("recommendations") is not AdvisorJsonReader.JsonArray array) return;

            for (int i = 0; i < array.Count; i++)
            {
                if (array[i] is not AdvisorJsonReader.JsonObject item) continue;

                var r = new AdvisorRecommendation
                {
                    Id = ReadString(item, "id"),
                    Action = ParseAction(ReadString(item, "action")),
                    Reasoning = ReadString(item, "reasoning"),
                    Risk = ParseRisk(ReadString(item, "risk")),
                    ExpectedOutcome = ReadString(item, "expectedOutcome"),
                    Priority = ReadInt(item, "priority", 3),
                    EstimatedDurationSeconds = ReadFloatNullable(item, "estimatedDurationSeconds"),
                    ExploitsVulnerabilityId = ReadString(item, "exploitsVulnerabilityId")
                };

                if (item.Get("units") is AdvisorJsonReader.JsonArray units)
                {
                    for (int u = 0; u < units.Count; u++)
                        if (units[u] is AdvisorJsonReader.JsonString s)
                            r.Units.Add(s.Text);
                }

                if (item.Get("target") is AdvisorJsonReader.JsonObject target)
                    r.Target = ReadLocation(target);

                response.Recommendations.Add(r);
            }
        }

        private static void ReadWeaknessExploits(
            AdvisorJsonReader.JsonObject obj, AdvisorResponse response)
        {
            if (obj.Get("exploitEnemyWeakness") is not AdvisorJsonReader.JsonArray array) return;

            for (int i = 0; i < array.Count; i++)
            {
                if (array[i] is not AdvisorJsonReader.JsonObject item) continue;

                var w = new AdvisorWeaknessExploit
                {
                    WeaknessType = ReadString(item, "weaknessType"),
                    SuggestedAction = ReadString(item, "suggestedAction"),
                    Confidence = ReadFloatNullable(item, "confidence")
                };

                if (item.Get("location") is AdvisorJsonReader.JsonObject loc)
                    w.Location = ReadLocation(loc);

                response.ExploitEnemyWeakness.Add(w);
            }
        }

        private static void ReadWarnings(
            AdvisorJsonReader.JsonObject obj, AdvisorResponse response)
        {
            if (obj.Get("warnings") is not AdvisorJsonReader.JsonArray array) return;

            for (int i = 0; i < array.Count; i++)
                if (array[i] is AdvisorJsonReader.JsonString s)
                    response.Warnings.Add(s.Text);
        }

        // ── قراءة القيم الأساسية (تتسامح مع الفساد الاختياري) ──

        private static string ReadString(AdvisorJsonReader.JsonObject obj, string key)
        {
            return obj.Get(key) is AdvisorJsonReader.JsonString s ? s.Text : null;
        }

        private static int ReadInt(
            AdvisorJsonReader.JsonObject obj, string key, int fallback)
        {
            if (obj.Get(key) is not AdvisorJsonReader.JsonNumber n) return fallback;

            return (int)Math.Round(n.Number);
        }

        private static float? ReadFloatNullable(AdvisorJsonReader.JsonObject obj, string key)
        {
            return obj.Get(key) is AdvisorJsonReader.JsonNumber n
                ? (float)n.Number
                : null;
        }

        private static AdvisorLocation ReadLocation(AdvisorJsonReader.JsonObject obj)
        {
            float lat = obj.Get("lat") is AdvisorJsonReader.JsonNumber latN
                ? (float)latN.Number
                : float.NaN;

            float lon = obj.Get("lon") is AdvisorJsonReader.JsonNumber lonN
                ? (float)lonN.Number
                : float.NaN;

            float alt = obj.Get("altMeters") is AdvisorJsonReader.JsonNumber altN
                ? (float)altN.Number
                : 0f;

            return new AdvisorLocation(lat, lon, alt);
        }

        // ── تحويل النصوص إلى enums (سلسلة → قيمة، أو Unknown) ──

        private static VulnerabilityType ParseVulnerabilityType(string text) =>
            text switch
            {
                "exposed-flank" => VulnerabilityType.ExposedFlank,
                "unit-gap" => VulnerabilityType.UnitGap,
                "supply-shortage" => VulnerabilityType.SupplyShortage,
                "bad-positioning" => VulnerabilityType.BadPositioning,
                "artillery-exposure" => VulnerabilityType.ArtilleryExposure,
                "low-morale" => VulnerabilityType.LowMorale,
                "isolated-unit" => VulnerabilityType.IsolatedUnit,
                "choke-point-risk" => VulnerabilityType.ChokePointRisk,
                "comms-degraded" => VulnerabilityType.CommsDegraded,
                "reserve-committed" => VulnerabilityType.ReserveCommitted,

                // قيمة غير معروفة → خارج المدى (يرفضها المدقِّق).
                _ => (VulnerabilityType)255
            };

        private static Severity ParseSeverity(string text) => text switch
        {
            "low" => Severity.Low,
            "medium" => Severity.Medium,
            "high" => Severity.High,
            "critical" => Severity.Critical,
            _ => (Severity)255
        };

        private static RecommendedAction ParseAction(string text) => text switch
        {
            "attack" => RecommendedAction.Attack,
            "defend" => RecommendedAction.Defend,
            "flank" => RecommendedAction.Flank,
            "withdraw" => RecommendedAction.Withdraw,
            "reinforce" => RecommendedAction.Reinforce,
            "bombard" => RecommendedAction.Bombard,
            "recon" => RecommendedAction.Recon,
            "regroup" => RecommendedAction.Regroup,
            "resupply" => RecommendedAction.Resupply,
            "hold" => RecommendedAction.Hold,
            "ambush" => RecommendedAction.Ambush,
            "feint" => RecommendedAction.Feint,
            _ => (RecommendedAction)255
        };

        private static RiskLevel ParseRisk(string text) => text switch
        {
            "low" => RiskLevel.Low,
            "medium" => RiskLevel.Medium,
            "high" => RiskLevel.High,
            _ => (RiskLevel)255
        };

        /// <summary>
        /// يحوّل نجاح التحليل إلى نص عربي للعرض.
        /// </summary>
        public static string DescribeParseResult(
            bool ok, AdvisorResponse response, string error)
        {
            if (!ok)
                return $"❌ تعذّر قراءة الرد: {error}";

            return $"✅ قُرئ الرد: {response.Vulnerabilities.Count} ثغرة · " +
                   $"{response.Recommendations.Count} توصية · " +
                   $"{response.ExploitEnemyWeakness.Count} استغلال";
        }
    }
}

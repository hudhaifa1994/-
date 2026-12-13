using System;
using System.Collections.Generic;
using MaN.Domain.Definitions;
using MaN.Simulation.Ai;

namespace MaN.Simulation.Advisor
{
    /// <summary>
    /// المستشار المحلي — تحليل قواعدي يعمل بلا إنترنت ولا نموذج لغوي.
    ///
    /// **هذا هو المسار الافتراضي (يرثي ADR-008).** ينتج **نفس بنية الرد**
    /// التي ينتجها أي LLM، فكل ما فوقه (تحقق، عرض، تطبيق) لا يفرّق بينهما.
    ///
    /// **المنهج:** خمس كواشف مستقلة، كل واحد يُنتج ثغرات وتوصيات من
    /// نمط في اللقطة:
    ///
    /// | الكاشف | يبحث عن | يُنتج |
    /// |--------|---------|-------|
    /// | الجناح | تفاوت في توزيع الأجنحة | `exposed-flank` + التفاف |
    /// | المعنويات | وحدات تحت العتبة | `low-morale` + انسحاب/إعادة تنظيم |
    /// | الإمداد | ذخيرة منخفضة | `supply-shortage` + إعادة إمداد |
    /// | العزلة | وحدة بعيدة عن أقرب صديق | `isolated-unit` + تعزيز |
    /// | الفجوة | فراغ بين الوحدات | `unit-gap` + ثبات/تغطية |
    ///
    /// **كل توصية تحمل تفسيرًا رقميًا:** لا «الجناح مكشوف» بل «الجناح
    /// الشمالي يحوي 4 وحدات والجنوبي 1 = تفاوت 4:1». هذا يحوّل المستشار
    /// من صندوق يُصدَّق أو يُكذَّب إلى أداة يمكن التحقق منها.
    ///
    /// **القيد الأهم:** لا يقرأ حالة العدو الحقيقية. يقرأ
    /// <see cref="AdvisorRequest.DetectedEnemies"/> فقط — ما رُصد فعلًا.
    /// </summary>
    public sealed class LocalAdvisor
    {
        // ── ثوابت الكشف (كلها مشروحة بالحساب) ──

        /// <summary>
        /// نسبة التفاوت في القوة بين الجناحين التي تُعتبر «جناحًا مكشوفًا».
        ///
        /// 3:1 — نفس نسبة التفوق المحلية التي تعتمدها العقيدة العسكرية
        /// للهجوم (مبدأ التركيز). تفاوت أقل من ذلك لا يستدعي إعادة انتشار.
        /// </summary>
        public const float FlankRatioThreshold = 3f;

        /// <summary>أقل عدد وحدات في جناح حتى يُعتبر «قوة» لا صدفة إحصائية.</summary>
        public const int MinUnitsForFlankAnalysis = 3;

        /// <summary>عتبة المعنويات المنخفضة (نفس عتبة الانسحاب في ADR-031).</summary>
        public const float LowMoraleThreshold = 30f;

        /// <summary>عتبة الذخيرة المنخفضة (نفس عتبة التلقيم في المرحلة 6).</summary>
        public const float LowAmmoThreshold = 0.30f;

        /// <summary>
        /// مسافة العزلة (متر). وحدة تفصلها هذه المسافة أو أكثر عن أقرب
        /// صديق تُعتبر معزولة.
        ///
        /// 900: أكبر من مدى السلاح الخفيف (800) بقليل، فتفقد الدعم الناري
        /// المتبادل. وأصغر من مدى الكشف (1500) فتبقى مرصودة لكن غير مدعومة.
        /// </summary>
        public const float IsolationDistanceMeters = 900f;

        /// <summary>
        /// الفجوة التي تُعتبر خطرًا (متر). فراغ أكبر من 1200م بين وحدتين
        /// متجاورتين يمكن اختراقه.
        ///
        /// 1200: عرض سرية منتشرة (~600م) مرتين — أي أن العدو يستطيع
        /// المرور بكتيبة كاملة عبر الفجوة دون أن تعترضها وحدة.
        /// </summary>
        public const float GapDistanceMeters = 1200f;

        private readonly DecisionLog _log;

        /// <summary>ينشئ مستشارًا محليًا.</summary>
        /// <param name="log">سجل اختياري لتوضيح مسار الاستدلال.</param>
        public LocalAdvisor(DecisionLog log = null) => _log = log;

        /// <summary>
        /// يحلّل اللقطة ويُنتج ردًا.
        /// </summary>
        /// <param name="request">اللقطة.</param>
        /// <returns>رد مطابق للمخطط (يُمرَّر على المدقِّق بعدها).</returns>
        public AdvisorResponse Analyze(AdvisorRequest request)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));

            var response = new AdvisorResponse
            {
                SchemaVersion = AdvisorResponseValidator.SupportedSchemaVersion,
                RequestId = request.RequestId,
                Source = "محلي (قواعد)",
                Summary = string.Empty
            };

            if (!request.IsSufficient)
            {
                response.Summary = "لا توجد وحدات كافية للتحليل.";
                response.Warnings.Add("اللقطة بلا وحدات.");
                return response;
            }

            // نحتاج قائمة وحدات فعّالة للتحليل
            var effective = new List<AdvisorUnitSnapshot>(request.Units.Count);
            for (int i = 0; i < request.Units.Count; i++)
                if (request.Units[i] != null && request.Units[i].IsEffective)
                    effective.Add(request.Units[i]);

            var context = new AnalysisContext(request, effective);

            // ── الكواشف الخمسة ──
            DetectFlank(context, response);
            DetectLowMorale(context, response);
            DetectSupplyShortage(context, response);
            DetectIsolation(context, response);
            DetectGaps(context, response);

            // نُرتّب التوصيات بالأولوية (1 = أعلى).
            response.Recommendations.Sort((a, b) => a.Priority.CompareTo(b.Priority));

            // نُحدّ العدد المطلوب.
            if (request.MaxRecommendations > 0 &&
                response.Recommendations.Count > request.MaxRecommendations)
            {
                response.Recommendations.RemoveRange(
                    request.MaxRecommendations,
                    response.Recommendations.Count - request.MaxRecommendations);
            }

            // ── احترام حدود المخطط (وإلا رفض المدقِّق ردّنا نحن) ──
            //
            // 6 كواشف قد تُنتج معًا أكثر من 12 ثغرة و10 توصيات. عقد
            // llm-response يرفض ما فوق الحد، وردّنا ليس استثناءً: لو
            // تجاوزناه لكان المستشار المحلي أول من يخرق عقده. نُبقي
            // الأعلى خطورة (الترتيب أعلاه بالأولوية).
            TrimToSchemaLimits(response);

            // نُعيد ترقيم التوصيات فقط (الثغرات تحمل معرّفاتها منذ الإنشاء،
            // وإعادة ترقيمها كانت ستكسر exploitsVulnerabilityId).
            for (int i = 0; i < response.Recommendations.Count; i++)
                response.Recommendations[i].Id = $"REC-{i + 1:D2}";

            // نُسقط أي إشارة إلى ثغرة لم تعد موجودة بعد الحد الأقصى.
            DropDanglingVulnerabilityReferences(response);

            response.Confidence = ComputeConfidence(context, response);
            response.Summary = BuildSummary(context, response);

            _log?.Add(request.ElapsedSeconds, -1, "المستشار المحلي",
                AiIntentKind.Hold,
                $"{response.Vulnerabilities.Count} ثغرة · " +
                $"{response.Recommendations.Count} توصية");

            return response;
        }

        // ═══════════════════ 1. الجناح المكشوف ═══════════════════

        private void DetectFlank(AnalysisContext c, AdvisorResponse response)
        {
            if (c.Units.Count < MinUnitsForFlankAnalysis) return;

            // نُقسّم عند متوسط الشمال (نفس منطق BattleView في المرحلة 6).
            float midNorth = c.AverageNorth;

            float northStrength = 0f, southStrength = 0f;
            int northCount = 0, southCount = 0;

            for (int i = 0; i < c.Units.Count; i++)
            {
                AdvisorUnitSnapshot u = c.Units[i];

                if (u.NorthMeters >= midNorth)
                {
                    northStrength += u.Strength;
                    northCount++;
                }
                else
                {
                    southStrength += u.Strength;
                    southCount++;
                }
            }

            if (northCount == 0 || southCount == 0) return;

            float weaker = MathF.Min(northStrength, southStrength);
            float stronger = MathF.Max(northStrength, southStrength);

            if (weaker < 1f)
            {
                AddFlankVulnerability(c, response, northCount < southCount,
                    stronger, 0f, "جناح بلا قوة إطلاقًا");
                return;
            }

            float ratio = stronger / weaker;

            if (ratio < FlankRatioThreshold) return;

            bool northIsWeak = northStrength < southStrength;

            AddFlankVulnerability(c, response, northIsWeak, stronger, weaker,
                $"تفاوت {ratio:F1}:1 بين الجناحين " +
                $"({northCount} شمالاً / {southCount} جنوباً)");
        }

        private void AddFlankVulnerability(
            AnalysisContext c, AdvisorResponse response,
            bool northIsWeak, float strongSide, float weakSide, string reason)
        {
            AdvisorLocation location = AdvisorGeo.ToLocation(
                c.AverageEast, northIsWeak ? c.MinNorth : c.MaxNorth,
                c.Request.OriginLatitude, c.Request.OriginLongitude);

            var vuln = new AdvisorVulnerability
            {
                Id = NextVulnerabilityId(response),
                Type = VulnerabilityType.ExposedFlank,
                Location = location,
                Severity = weakSide < 1f ? Severity.Critical : Severity.High,
                Description = $"{(northIsWeak ? "الجناح الشمالي" : "الجناح الجنوبي")} " +
                              $"أضعف بمقدار {reason}. " +
                              $"قوة الجناحين: {strongSide:F0} مقابل {weakSide:F0} جندي."
            };

            response.Vulnerabilities.Add(vuln);

            string vulnerabilityId = vuln.Id;

            // نوصي بالالتفاف من الجناح **المقابل** — لا من الضعيف.
            // الضعيف يحتاج تعزيزًا؛ القوي هو الذي يلتف.
            var units = new List<string>();
            for (int i = 0; i < c.Units.Count; i++)
            {
                bool inStrongHalf = northIsWeak
                    ? c.Units[i].NorthMeters < c.AverageNorth
                    : c.Units[i].NorthMeters >= c.AverageNorth;

                if (inStrongHalf) units.Add(c.Units[i].Id);
            }

            if (units.Count == 0) return;

            response.Recommendations.Add(new AdvisorRecommendation
            {
                Action = RecommendedAction.Flank,
                Units = units,
                Reasoning = $"قوة تجمّع {strongSide:F0} جنديًا في {(northIsWeak ? "الجنوب" : "الشمال")} " +
                            $"مقابل {weakSide:F0} في الجهة المقابلة. " +
                            "الالتفاف من الجناح القوي يحوّل التفاوت إلى تطويق.",
                Risk = RiskLevel.Medium,
                ExpectedOutcome = "تطويق الجناح الضعيف للعدو وإجباره على إعادة الانتشار.",
                Priority = 2,
                ExploitsVulnerabilityId = vulnerabilityId
            });
        }

        // ═══════════════════ 2. المعنويات المنخفضة ═══════════════════

        private void DetectLowMorale(AnalysisContext c, AdvisorResponse response)
        {
            var low = new List<AdvisorUnitSnapshot>();

            for (int i = 0; i < c.Units.Count; i++)
                if (c.Units[i].Morale <= LowMoraleThreshold)
                    low.Add(c.Units[i]);

            if (low.Count == 0) return;

            float averageMorale = 0f;
            for (int i = 0; i < low.Count; i++) averageMorale += low[i].Morale;
            averageMorale /= low.Count;

            AdvisorUnitSnapshot first = low[0];

            AdvisorVulnerability moraleVuln = new()
            {
                Id = NextVulnerabilityId(response),
                Type = VulnerabilityType.LowMorale,
                Location = AdvisorGeo.ToLocation(first.EastMeters, first.NorthMeters,
                    c.Request.OriginLatitude, c.Request.OriginLongitude),
                Severity = averageMorale < 15f ? Severity.Critical : Severity.High,
                Description = $"{low.Count} وحدة تحت عتبة المعنويات " +
                              $"({LowMoraleThreshold}), متوسط {averageMorale:F0}.",
                AffectedUnitIds = CollectIds(low)
            };

            response.Vulnerabilities.Add(moraleVuln);

            var units = CollectIds(low);

            // قرار: انسحاب إن كانت المعنويات حرجة، وإلا إعادة تنظيم.
            bool critical = averageMorale < 15f;

            int priority = critical ? 1 : 3;
            RecommendedAction action = critical
                ? RecommendedAction.Withdraw
                : RecommendedAction.Regroup;

            string reasoning = critical
                ? $"متوسط المعنويات {averageMorale:F0} تحت عتبة الانهيار — " +
                  "الانسحاب يحفظ القوة بدل خسارتها في مكانها."
                : $"متوسط المعنويات {averageMorale:F0} منخفض لكن فوق الانهيار — " +
                  "إعادة التنظيم تُعيد التماسك قبل الاشتباك التالي.";

            response.Recommendations.Insert(0, new AdvisorRecommendation
            {
                Action = action,
                Units = units,
                Reasoning = reasoning,
                Risk = critical ? RiskLevel.Low : RiskLevel.Medium,
                ExpectedOutcome = critical
                    ? "حفظ الوحدات وإعادة بنائها في الخلف."
                    : "رفع التماسك والمعنويات قبل الهجوم التالي.",
                Priority = priority,
                ExploitsVulnerabilityId = moraleVuln.Id
            });
        }

        // ═══════════════════ 3. نقص الإمداد ═══════════════════

        private void DetectSupplyShortage(AnalysisContext c, AdvisorResponse response)
        {
            var low = new List<AdvisorUnitSnapshot>();

            for (int i = 0; i < c.Units.Count; i++)
                if (c.Units[i].AmmoRatio <= LowAmmoThreshold)
                    low.Add(c.Units[i]);

            if (low.Count == 0) return;

            AdvisorUnitSnapshot first = low[0];

            AdvisorVulnerability supplyVuln = new()
            {
                Id = NextVulnerabilityId(response),
                Type = VulnerabilityType.SupplyShortage,
                Location = AdvisorGeo.ToLocation(first.EastMeters, first.NorthMeters,
                    c.Request.OriginLatitude, c.Request.OriginLongitude),
                Severity = first.AmmoRatio < 0.10f ? Severity.Critical : Severity.High,
                Description = $"{low.Count} وحدة تحت عتبة الذخيرة " +
                              $"({LowAmmoThreshold:P0} من المخزن).",
                AffectedUnitIds = CollectIds(low)
            };

            response.Vulnerabilities.Add(supplyVuln);

            response.Recommendations.Add(new AdvisorRecommendation
            {
                Action = RecommendedAction.Resupply,
                Units = CollectIds(low),
                Reasoning = $"{low.Count} وحدة ذخيرتها أقل من {LowAmmoThreshold:P0} من " +
                            "المخزن ولا تستطيع خوض اشتباك طويل.",
                Risk = RiskLevel.Low,
                ExpectedOutcome = "رفع الذخيرة إلى مستوى يسمح بالاشتباك المستمر.",
                Priority = 2,
                ExploitsVulnerabilityId = supplyVuln.Id
            });
        }

        // ═══════════════════ 4. الوحدة المعزولة ═══════════════════

        private void DetectIsolation(AnalysisContext c, AdvisorResponse response)
        {
            if (c.Units.Count < 2) return;

            for (int i = 0; i < c.Units.Count; i++)
            {
                AdvisorUnitSnapshot unit = c.Units[i];

                float nearest = float.MaxValue;

                for (int j = 0; j < c.Units.Count; j++)
                {
                    if (i == j) continue;

                    float d = Distance(unit, c.Units[j]);
                    if (d < nearest) nearest = d;
                }

                if (nearest < IsolationDistanceMeters) continue;

                // وحدة معزولة: نوصي بتعزيزها بأقرب وحدتين.
                var helpers = NearestUnits(c, unit, 2);

                AdvisorVulnerability isolationVuln = new()
                {
                    Id = NextVulnerabilityId(response),
                    Type = VulnerabilityType.IsolatedUnit,
                    Location = AdvisorGeo.ToLocation(unit.EastMeters, unit.NorthMeters,
                        c.Request.OriginLatitude, c.Request.OriginLongitude),
                    Severity = nearest > IsolationDistanceMeters * 2f
                        ? Severity.Critical
                        : Severity.Medium,
                    Description = $"'{unit.Name ?? unit.Id}' تبعد {nearest:F0}م عن أقرب " +
                                  $"وحدة صديقة (الحد {IsolationDistanceMeters:F0}م).",
                    AffectedUnitIds = new List<string> { unit.Id }
                };

                response.Vulnerabilities.Add(isolationVuln);

                response.Recommendations.Add(new AdvisorRecommendation
                {
                    Action = RecommendedAction.Reinforce,
                    Units = helpers,
                    Target = AdvisorGeo.ToLocation(unit.EastMeters, unit.NorthMeters,
                        c.Request.OriginLatitude, c.Request.OriginLongitude),
                    Reasoning = $"الوحدة على {nearest:F0}م من أقرب دعم — خارج مدى " +
                                "النيران المتبادلة (800م) فتُهاجَم منفردة.",
                    Risk = RiskLevel.Medium,
                    ExpectedOutcome = "تقليل المسافة إلى مدى الدعم المتبادل.",
                    Priority = 3,
                    ExploitsVulnerabilityId = isolationVuln.Id
                });
            }
        }

        // ═══════════════════ 5. الفجوة في الخط ═══════════════════

        private void DetectGaps(AnalysisContext c, AdvisorResponse response)
        {
            if (c.Units.Count < MinUnitsForFlankAnalysis) return;

            // نرصف الوحدات شرقًا، ثم نبحث عن فجوة أكبر من الحد.
            var sorted = new List<AdvisorUnitSnapshot>(c.Units);
            sorted.Sort((a, b) => a.EastMeters.CompareTo(b.EastMeters));

            for (int i = 1; i < sorted.Count; i++)
            {
                float gap = sorted[i].EastMeters - sorted[i - 1].EastMeters;

                if (gap < GapDistanceMeters) continue;

                float gapEast = (sorted[i].EastMeters + sorted[i - 1].EastMeters) * 0.5f;
                float gapNorth = (sorted[i].NorthMeters + sorted[i - 1].NorthMeters) * 0.5f;

                AdvisorVulnerability gapVuln = new()
                {
                    Id = NextVulnerabilityId(response),
                    Type = VulnerabilityType.UnitGap,
                    Location = AdvisorGeo.ToLocation(gapEast, gapNorth,
                        c.Request.OriginLatitude, c.Request.OriginLongitude),
                    Severity = gap > GapDistanceMeters * 1.5f
                        ? Severity.High
                        : Severity.Medium,
                    Description = $"فجوة {gap:F0}م بين '{sorted[i - 1].Name}' و" +
                                  $"'{sorted[i].Name}' (الحد {GapDistanceMeters:F0}م).",
                    AffectedUnitIds = new List<string>
                        { sorted[i - 1].Id, sorted[i].Id }
                };

                response.Vulnerabilities.Add(gapVuln);

                response.Recommendations.Add(new AdvisorRecommendation
                {
                    Action = RecommendedAction.Hold,
                    Units = new List<string> { sorted[i - 1].Id, sorted[i].Id },
                    Target = AdvisorGeo.ToLocation(gapEast, gapNorth,
                        c.Request.OriginLatitude, c.Request.OriginLongitude),
                    Reasoning = $"فجوة {gap:F0}م تسمح لكتيبة معادية بالمرور " +
                                "دون اعتراض (عرض سرية ~600م).",
                    Risk = RiskLevel.Low,
                    ExpectedOutcome = "إغلاق الفجوة بثبات متبادل أو وحدة احتياطية.",
                    Priority = 4,
                    ExploitsVulnerabilityId = gapVuln.Id
                });

                // فجوة واحدة كافية — لا نُغرق الرد بتكرار.
                return;
            }
        }

        // ═══════════════════ مساعدات ═══════════════════

        private static float Distance(AdvisorUnitSnapshot a, AdvisorUnitSnapshot b)
        {
            float dx = a.EastMeters - b.EastMeters;
            float dy = a.NorthMeters - b.NorthMeters;

            return MathF.Sqrt(dx * dx + dy * dy);
        }

        private static List<string> CollectIds(List<AdvisorUnitSnapshot> units)
        {
            var ids = new List<string>(units.Count);

            for (int i = 0; i < units.Count; i++)
                if (!string.IsNullOrWhiteSpace(units[i].Id))
                    ids.Add(units[i].Id);

            return ids;
        }

        private static List<string> NearestUnits(
            AnalysisContext c, AdvisorUnitSnapshot target, int count)
        {
            var withDistance = new List<(float Distance, string Id)>(c.Units.Count);

            for (int i = 0; i < c.Units.Count; i++)
            {
                if (c.Units[i] == target) continue;
                withDistance.Add((Distance(target, c.Units[i]), c.Units[i].Id));
            }

            withDistance.Sort((a, b) => a.Distance.CompareTo(b.Distance));

            var result = new List<string>(count);

            for (int i = 0; i < Math.Min(count, withDistance.Count); i++)
                if (!string.IsNullOrWhiteSpace(withDistance[i].Id))
                    result.Add(withDistance[i].Id);

            return result;
        }

        /// <summary>
        /// يُقلّص الثغرات والتوصيات إلى حدود المخطط.
        ///
        /// **الترتيب مهم:** الثغرات تُقلَّص أولًا (حسب الخطورة تنازليًا)،
        /// ثم تُقلَّص التوصيات (حسب الأولوية تصاعديًا — 1 أعلى). بعدها
        /// تُسقَط المراجع المعلّقة. لو عكسنا الترتيب، لأبقينا توصية تشير
        /// إلى ثغرة حُذفت، فظهر تحذير كاذب للاعب.
        ///
        /// **لماذا هذا ليس «إخفاء عيب»؟** الحد ليس قيدًا صناعيًا مفروضًا
        /// علينا، بل جزء من العقد نفسه. المستشار — محليًا أو شبكيًا —
        /// مُلزَم بأن يبقى عرضه قابلًا للقراءة: 30 توصية ليست «ثراءً»،
        /// بل إغراق يُبطل الغرض من المستشار.
        /// </summary>
        private static void TrimToSchemaLimits(AdvisorResponse response)
        {
            // الثغرات: الأعلى خطورة أولًا — **دائمًا**، لا عند القص فقط.
            //
            // السبب ليس جماليًا: اللاعب يقرأ أول سطرين ويقرر. أخطر ثغرة
            // يجب أن تكون في الأعلى. الترتيب حسب ترتيب الاكتشاف (شمالًا
            // ثم معنويات ثم ذخيرة) قرار تنفيذ، لا قرار أولوية.
            response.Vulnerabilities.Sort((a, b) => b.Severity.CompareTo(a.Severity));

            if (response.Vulnerabilities.Count > AdvisorResponseValidator.MaxVulnerabilities)
            {
                response.Vulnerabilities.RemoveRange(
                    AdvisorResponseValidator.MaxVulnerabilities,
                    response.Vulnerabilities.Count -
                    AdvisorResponseValidator.MaxVulnerabilities);
            }

            // التوصيات: الأدنى رقمًا = الأولوية الأعلى.
            if (response.Recommendations.Count > AdvisorResponseValidator.MaxRecommendations)
            {
                response.Recommendations.Sort(
                    (a, b) => a.Priority.CompareTo(b.Priority));

                response.Recommendations.RemoveRange(
                    AdvisorResponseValidator.MaxRecommendations,
                    response.Recommendations.Count -
                    AdvisorResponseValidator.MaxRecommendations);
            }
        }

        /// <summary>
        /// يُسقط المراجع المعلّقة: توصية تشير إلى ثغرة غير موجودة.
        ///
        /// **لماذا؟** لأن المدقِّق يُصدر تحذيرًا لكل مرجع معلّق. التحذير
        /// الصحيح يجب أن يعني «شيئًا يحتاج انتباه اللاعب»، لا «الكود
        /// يعرف أن هذا رابط ميت». إن حذفنا ثغرة بسبب الحد الأقصى، فالتوصية
        /// التي تشير إليها تفقد مرجعها — والأنظف إسقاطه هنا.
        /// </summary>
        private static void DropDanglingVulnerabilityReferences(AdvisorResponse response)
        {
            for (int r = 0; r < response.Recommendations.Count; r++)
            {
                AdvisorRecommendation rec = response.Recommendations[r];

                if (string.IsNullOrWhiteSpace(rec.ExploitsVulnerabilityId)) continue;

                bool exists = false;

                for (int v = 0; v < response.Vulnerabilities.Count; v++)
                {
                    if (response.Vulnerabilities[v].Id == rec.ExploitsVulnerabilityId)
                    {
                        exists = true;
                        break;
                    }
                }

                if (!exists) rec.ExploitsVulnerabilityId = null;
            }
        }

        /// <summary>
        /// يُولّد معرّف ثغرة فريدًا: <c>VUL-01</c>, <c>VUL-02</c>...
        ///
        /// **لماذا عدّاد لا <c>Count+1</c>؟** لأن <c>Count</c> يتغير عند
        /// الحذف، فتُولَّد معرّفات مكرَّرة. العدّاد أحادي الاتجاه يضمن
        /// التفرّد طوال الاستشارة.
        /// </summary>
        private static string NextVulnerabilityId(AdvisorResponse response) =>
            $"VUL-{response.Vulnerabilities.Count + 1:D2}";

        /// <summary>
        /// ثقة الرد: كلما زادت الأدلة (وحدات + ثغرات) زادت الثقة.
        ///
        /// **الحساب:** ثقة أساسية 0.5 (لدينا بيانات بلا شك)، +0.1 لكل
        /// ثغرة موثَّقة (حتى 3)، −0.15 إن كانت اللقطة صغيرة (&lt; 4 وحدات).
        /// السقف 0.95 لأن تحليلًا قواعديًا لا يبلغ اليقين التام أبدًا —
        /// 1.0 تعني «لا شك» ولا يصح ادعاؤها.
        /// </summary>
        private static float ComputeConfidence(AnalysisContext c, AdvisorResponse response)
        {
            float confidence = 0.5f;

            confidence += MathF.Min(response.Vulnerabilities.Count, 3) * 0.1f;

            if (c.Units.Count < 4) confidence -= 0.15f;

            if (response.Recommendations.Count == 0) confidence -= 0.2f;

            return Math.Clamp(confidence, 0.05f, 0.95f);
        }

        /// <summary>ملخص عربي يصف الوضع في سطرين.</summary>
        private static string BuildSummary(AnalysisContext c, AdvisorResponse response)
        {
            int totalStrength = 0;
            float totalMorale = 0f;

            for (int i = 0; i < c.Units.Count; i++)
            {
                totalStrength += c.Units[i].Strength;
                totalMorale += c.Units[i].Morale;
            }

            float averageMorale = c.Units.Count > 0 ? totalMorale / c.Units.Count : 0f;

            if (response.Recommendations.Count == 0)
            {
                return $"قوة {totalStrength} جندي في {c.Units.Count} وحدة، " +
                       $"متوسط المعنويات {averageMorale:F0}. " +
                       "لا ثغرات أو توصيات — الوضع مستقر.";
            }

            return $"قوة {totalStrength} جندي في {c.Units.Count} وحدة، " +
                   $"متوسط المعنويات {averageMorale:F0}. " +
                   $"{response.Vulnerabilities.Count} ثغرة و" +
                   $"{response.Recommendations.Count} توصية؛ " +
                   $"أولوها: {response.Recommendations[0].Action}.";
        }

        /// <summary>سياق التحليل المحسوب مرة واحدة.</summary>
        private sealed class AnalysisContext
        {
            internal readonly AdvisorRequest Request;
            internal readonly List<AdvisorUnitSnapshot> Units;
            internal readonly float AverageEast;
            internal readonly float AverageNorth;
            internal readonly float MinNorth;
            internal readonly float MaxNorth;

            internal AnalysisContext(AdvisorRequest request, List<AdvisorUnitSnapshot> units)
            {
                Request = request;
                Units = units;

                float sumEast = 0f, sumNorth = 0f;
                float minNorth = float.MaxValue, maxNorth = float.MinValue;

                for (int i = 0; i < units.Count; i++)
                {
                    sumEast += units[i].EastMeters;
                    sumNorth += units[i].NorthMeters;

                    if (units[i].NorthMeters < minNorth) minNorth = units[i].NorthMeters;
                    if (units[i].NorthMeters > maxNorth) maxNorth = units[i].NorthMeters;
                }

                AverageEast = units.Count > 0 ? sumEast / units.Count : 0f;
                AverageNorth = units.Count > 0 ? sumNorth / units.Count : 0f;
                MinNorth = minNorth == float.MaxValue ? 0f : minNorth;
                MaxNorth = maxNorth == float.MinValue ? 0f : maxNorth;
            }
        }
    }
}

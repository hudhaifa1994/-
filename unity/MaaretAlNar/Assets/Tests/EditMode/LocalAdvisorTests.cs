using System.Collections.Generic;
using MaN.Domain.Definitions;
using MaN.Simulation.Advisor;
using NUnit.Framework;

namespace MaN.Tests.EditMode
{
    /// <summary>
    /// اختبارات المستشار المحلي.
    ///
    /// **ما نُثبته هنا:** كل كاشف يُطلق على النمط الذي وُجد له، و**لا**
    /// يُطلق على وضع سليم. الإيجابية الكاذبة هنا ليست إزعاجًا: توصية
    /// «الجناح مكشوف» في جيش متوازن تُعلّم اللاعب تجاهل المستشار كليًا.
    ///
    /// كل لقطة مبنية يدويًا — لا محاكاة، لا وقت. اختبار يكشف خطأً في
    /// 3 مللي ثانية أفضل من اختبار يمر بعد 40 ثانية.
    /// </summary>
    public sealed class LocalAdvisorTests
    {
        private static AdvisorUnitSnapshot Unit(
            string id, float east, float north,
            int strength = 100, float morale = 80f, float ammo = 1f,
            bool routed = false) => new()
        {
            Id = id,
            Name = id,
            EastMeters = east,
            NorthMeters = north,
            Strength = strength,
            InitialStrength = 100,
            Morale = morale,
            Cohesion = 0.9f,
            AmmoRatio = ammo,
            IsRouted = routed
        };

        private static AdvisorRequest Request(params AdvisorUnitSnapshot[] units) => new()
        {
            Units = new List<AdvisorUnitSnapshot>(units),
            MaxRecommendations = 10
        };

        private static bool Has(AdvisorResponse response, VulnerabilityType type)
        {
            for (int i = 0; i < response.Vulnerabilities.Count; i++)
                if (response.Vulnerabilities[i].Type == type)
                    return true;

            return false;
        }

        private static bool HasAction(AdvisorResponse response, RecommendedAction action)
        {
            for (int i = 0; i < response.Recommendations.Count; i++)
                if (response.Recommendations[i].Action == action)
                    return true;

            return false;
        }

        private static LocalAdvisor Advisor() => new();

        // ═══════════════ 1. الجناح المكشوف ═══════════════

        /// <summary>
        /// تفاوت 5:1 يُطلق <c>exposed-flank</c>: الشمال 100 والجنوب 500.
        /// التوصية بالتفاف تأتي من الجناح **القوي** — الضعيف لا يلتف.
        /// </summary>
        [Test]
        public void Analyze_FlankImbalance_DetectsExposedFlank()
        {
            AdvisorResponse response = Advisor().Analyze(Request(
                Unit("U-1", 0, -600), Unit("U-2", 100, -600), Unit("U-3", 200, -600),
                Unit("U-4", 300, -600), Unit("U-5", 0, 600, 50), Unit("U-6", 100, 600, 50)));

            Assert.IsTrue(Has(response, VulnerabilityType.ExposedFlank));
            Assert.IsTrue(HasAction(response, RecommendedAction.Flank));
        }

        /// <summary>
        /// جيش متوازن لا يُنتج <c>exposed-flank</c>. هذا اختبار سلبي —
        /// الأهم في هذه المجموعة.
        /// </summary>
        [Test]
        public void Analyze_BalancedArmy_NoFlankVulnerability()
        {
            AdvisorResponse response = Advisor().Analyze(Request(
                Unit("U-1", 0, -300), Unit("U-2", 100, -300), Unit("U-3", 200, -300),
                Unit("U-4", 0, 300), Unit("U-5", 100, 300), Unit("U-6", 200, 300)));

            Assert.IsFalse(Has(response, VulnerabilityType.ExposedFlank));
        }

        /// <summary>
        /// جناحان بقوة متساوية لكن عدد مختلف: لا ثغرة، لأن العبرة بالقوة
        /// لا بعدد الوحدات.
        /// </summary>
        [Test]
        public void Analyze_EqualStrengthDifferentCount_NoFlankVulnerability()
        {
            AdvisorResponse response = Advisor().Analyze(Request(
                Unit("U-1", 0, -500, 200),
                Unit("U-2", 0, 500, 100), Unit("U-3", 100, 500, 100)));

            Assert.IsFalse(Has(response, VulnerabilityType.ExposedFlank));
        }

        // ═══════════════ 2. المعنويات ═══════════════

        /// <summary>معنويات 20 و25 تُطلق <c>low-morale</c> وتوصي بإعادة تنظيم (فوق 15).</summary>
        [Test]
        public void Analyze_LowMorale_RecommendsRegroup()
        {
            AdvisorResponse response = Advisor().Analyze(Request(
                Unit("U-1", 0, 0, morale: 20f), Unit("U-2", 100, 0, morale: 25f),
                Unit("U-3", 200, 0, morale: 70f), Unit("U-4", 300, 0, morale: 80f)));

            Assert.IsTrue(Has(response, VulnerabilityType.LowMorale));
            Assert.IsTrue(HasAction(response, RecommendedAction.Regroup));
        }

        /// <summary>معنويات 10 تُطلق انسحابًا بأولوية 1 (الأخطر أولًا).</summary>
        [Test]
        public void Analyze_CriticalMorale_RecommendsWithdrawAtTopPriority()
        {
            AdvisorResponse response = Advisor().Analyze(Request(
                Unit("U-1", 0, 0, morale: 10f), Unit("U-2", 100, 0, morale: 12f),
                Unit("U-3", 200, 0, morale: 80f), Unit("U-4", 300, 0, morale: 80f)));

            Assert.IsTrue(HasAction(response, RecommendedAction.Withdraw));

            int best = 99;
            for (int i = 0; i < response.Recommendations.Count; i++)
                if (response.Recommendations[i].Action == RecommendedAction.Withdraw)
                    best = response.Recommendations[i].Priority;

            Assert.AreEqual(1, best, "الانسحاب الحرج يجب أن يكون أولوية 1");
        }

        /// <summary>معنويات سليمة لا تُنتج توصية معنويات.</summary>
        [Test]
        public void Analyze_HealthyMorale_NoMoraleRecommendation()
        {
            AdvisorResponse response = Advisor().Analyze(Request(
                Unit("U-1", 0, 0, morale: 90f), Unit("U-2", 100, 0, morale: 85f),
                Unit("U-3", 200, 0, morale: 80f), Unit("U-4", 300, 0, morale: 95f)));

            Assert.IsFalse(Has(response, VulnerabilityType.LowMorale));
            Assert.IsFalse(HasAction(response, RecommendedAction.Regroup));
            Assert.IsFalse(HasAction(response, RecommendedAction.Withdraw));
        }

        // ═══════════════ 3. الإمداد ═══════════════

        /// <summary>ذخيرة 15% تُطلق <c>supply-shortage</c> وتوصي بإعادة إمداد.</summary>
        [Test]
        public void Analyze_LowAmmo_RecommendsResupply()
        {
            AdvisorResponse response = Advisor().Analyze(Request(
                Unit("U-1", 0, 0, ammo: 0.15f), Unit("U-2", 100, 0, ammo: 0.5f),
                Unit("U-3", 200, 0, ammo: 0.9f), Unit("U-4", 300, 0, ammo: 1f)));

            Assert.IsTrue(Has(response, VulnerabilityType.SupplyShortage));
            Assert.IsTrue(HasAction(response, RecommendedAction.Resupply));
        }

        /// <summary>ذخيرة 5% تُصنَّف حرجة.</summary>
        [Test]
        public void Analyze_TraceAmmo_MarkedCritical()
        {
            AdvisorResponse response = Advisor().Analyze(Request(
                Unit("U-1", 0, 0, ammo: 0.05f), Unit("U-2", 100, 0, ammo: 1f),
                Unit("U-3", 200, 0, ammo: 1f), Unit("U-4", 300, 0, ammo: 1f)));

            bool critical = false;
            for (int i = 0; i < response.Vulnerabilities.Count; i++)
                if (response.Vulnerabilities[i].Type == VulnerabilityType.SupplyShortage)
                    critical = response.Vulnerabilities[i].Severity == Severity.Critical;

            Assert.IsTrue(critical, "ذخيرة 5% يجب أن تكون حرجة لا عالية فقط");
        }

        // ═══════════════ 4. العزلة ═══════════════

        /// <summary>
        /// وحدة على 6 كم من أقرب صديق تُعتبر معزولة. توصية التعزيز تذهب
        /// إلى **الوحدات القريبة** لا إلى المعزولة (التي يجب أن تثبت).
        /// </summary>
        [Test]
        public void Analyze_IsolatedUnit_RecommendsReinforce()
        {
            AdvisorResponse response = Advisor().Analyze(Request(
                Unit("U-1", 0, 0), Unit("U-2", 150, 0),
                Unit("U-3", 0, 300), Unit("U-4", 150, 300),
                Unit("U-5", 6000, 6000)));

            Assert.IsTrue(Has(response, VulnerabilityType.IsolatedUnit));

            bool found = false;
            for (int i = 0; i < response.Recommendations.Count; i++)
            {
                AdvisorRecommendation r = response.Recommendations[i];

                if (r.Action != RecommendedAction.Reinforce) continue;

                found = true;
                Assert.IsFalse(r.Units.Contains("U-5"),
                    "التعزيز يجب ألا يطلب من الوحدة المعزولة أن تعزّز نفسها");
            }

            Assert.IsTrue(found, "لا توصية تعزيز للوحدة المعزولة");
        }

        /// <summary>وحدات متلاصقة لا تُنتج عزلة.</summary>
        [Test]
        public void Analyze_ClusteredUnits_NoIsolation()
        {
            AdvisorResponse response = Advisor().Analyze(Request(
                Unit("U-1", 0, 0), Unit("U-2", 200, 0),
                Unit("U-3", 0, 400), Unit("U-4", 200, 400)));

            Assert.IsFalse(Has(response, VulnerabilityType.IsolatedUnit));
        }

        // ═══════════════ 5. الفجوة ═══════════════

        /// <summary>فجوة 1400م تُكتشف ويُوصى بالثبات على حافّتها.</summary>
        [Test]
        public void Analyze_WideGap_DetectsUnitGap()
        {
            AdvisorResponse response = Advisor().Analyze(Request(
                Unit("U-1", 0, 0), Unit("U-2", 100, 0),
                Unit("U-3", 1500, 0), Unit("U-4", 1600, 0)));

            Assert.IsTrue(Has(response, VulnerabilityType.UnitGap));
        }

        /// <summary>فجوة 700م لا تُكتشف (تحت الحد 1200م).</summary>
        [Test]
        public void Analyze_NarrowGap_NoUnitGap()
        {
            AdvisorResponse response = Advisor().Analyze(Request(
                Unit("U-1", 0, 0), Unit("U-2", 100, 0),
                Unit("U-3", 800, 0), Unit("U-4", 900, 0)));

            Assert.IsFalse(Has(response, VulnerabilityType.UnitGap));
        }

        // ═══════════════ عقد الرد ═══════════════

        /// <summary>كل رد مُنتَج صالح أمام المدقّق — حتى اللقطة القذرة.</summary>
        [Test]
        public void Analyze_AnySnapshot_ProducesValidResponse()
        {
            var units = new List<AdvisorUnitSnapshot>();

            for (int i = 0; i < 20; i++)
                units.Add(Unit($"U-{i}", i * 4000, i * 3000,
                    strength: 100, morale: 10f, ammo: 0.05f));

            var request = new AdvisorRequest
            {
                Units = units,
                MaxRecommendations = 10
            };

            AdvisorResponse response = Advisor().Analyze(request);

            AdvisorValidationResult validation = AdvisorResponseValidator.Validate(
                response, AdvisorSnapshotIds(units));

            Assert.IsTrue(validation.IsValid, validation.Describe());
        }

        private static List<string> AdvisorSnapshotIds(List<AdvisorUnitSnapshot> units)
        {
            var ids = new List<string>(units.Count);

            for (int i = 0; i < units.Count; i++) ids.Add(units[i].Id);

            return ids;
        }

        /// <summary>
        /// التوصيات لا تتجاوز الحد الأقصى المطلوب، والثغرات لا تتجاوز
        /// حدّ المخطط (12). هذا يحمي عقدنا من أنفسنا.
        /// </summary>
        [Test]
        public void Analyze_ManyProblems_RespectsSchemaLimits()
        {
            var units = new List<AdvisorUnitSnapshot>();

            for (int i = 0; i < 30; i++)
                units.Add(Unit($"U-{i}", i * 5000, 0, morale: 10f, ammo: 0.02f));

            AdvisorResponse response = Advisor().Analyze(new AdvisorRequest
            {
                Units = units,
                MaxRecommendations = 10
            });

            Assert.LessOrEqual(response.Vulnerabilities.Count,
                AdvisorResponseValidator.MaxVulnerabilities);
            Assert.LessOrEqual(response.Recommendations.Count,
                AdvisorResponseValidator.MaxRecommendations);
        }

        /// <summary>
        /// الثغرات مرتّبة بالخطورة تنازليًا دائمًا: اللاعب يقرأ أول سطرين.
        /// </summary>
        [Test]
        public void Analyze_Vulnerabilities_AreSortedBySeverityDescending()
        {
            AdvisorResponse response = Advisor().Analyze(Request(
                Unit("U-1", 0, 0, morale: 10f, ammo: 0.9f),
                Unit("U-2", 100, 0, morale: 10f), Unit("U-3", 200, 0),
                Unit("U-4", 300, 0), Unit("U-5", 9000, 9000)));

            for (int i = 1; i < response.Vulnerabilities.Count; i++)
            {
                Assert.LessOrEqual(
                    (int)response.Vulnerabilities[i].Severity,
                    (int)response.Vulnerabilities[i - 1].Severity,
                    $"الثغرة {i} أعلى خطورة من سابقتها");
            }
        }

        /// <summary>معرّفات التوصيات والثغرات مطابقة لنمط المخطط.</summary>
        [Test]
        public void Analyze_Ids_MatchSchemaPatterns()
        {
            AdvisorResponse response = Advisor().Analyze(Request(
                Unit("U-1", 0, 600, 50), Unit("U-2", 0, -600, 100),
                Unit("U-3", 100, -600, 100), Unit("U-4", 200, -600, 100),
                Unit("U-5", 300, -600, 100)));

            for (int i = 0; i < response.Recommendations.Count; i++)
                StringAssert.IsMatch(@"^REC-[0-9A-Z-]{1,20}$",
                    response.Recommendations[i].Id);

            for (int i = 0; i < response.Vulnerabilities.Count; i++)
                StringAssert.IsMatch(@"^VUL-[0-9A-Z-]{1,20}$",
                    response.Vulnerabilities[i].Id);
        }

        /// <summary>الرد يحمل requestId الطلب — الربط لا ينكسر.</summary>
        [Test]
        public void Analyze_CarriesRequestId()
        {
            var request = Request(Unit("U-1", 0, 0), Unit("U-2", 100, 0));
            request.RequestId = "abcdefgh-1234-5678-9abc-def012345678";

            Assert.AreEqual(request.RequestId,
                Advisor().Analyze(request).RequestId);
        }

        /// <summary>لقطة بلا وحدات: رد فارغ صالح بتحذير — لا اختلاق توصيات.</summary>
        [Test]
        public void Analyze_EmptySnapshot_ReturnsEmptyWithWarning()
        {
            AdvisorResponse response = Advisor().Analyze(new AdvisorRequest());

            Assert.IsTrue(response.IsEmpty);
            Assert.Greater(response.Warnings.Count, 0);
            Assert.IsTrue(AdvisorResponseValidator.Validate(response).IsValid);
        }

        /// <summary>
        /// الوحدات المنهارة (routed) لا تُحلَّل: نصيحة «التفف من الجناح»
        /// لوحدة هاربة بلا معنى.
        /// </summary>
        [Test]
        public void Analyze_RoutedUnits_AreExcluded()
        {
            AdvisorResponse response = Advisor().Analyze(Request(
                Unit("U-1", 0, 0, routed: true),
                Unit("U-2", 100, 0, routed: true),
                Unit("U-3", 200, 0, routed: true),
                Unit("U-4", 300, 0, routed: true)));

            Assert.IsTrue(response.IsEmpty,
                "لا وحدات فعّالة ⇒ لا توصيات");
        }

        /// <summary>المستشار لا يعدّل الطلب (دالة نقية من جهة المدخل).</summary>
        [Test]
        public void Analyze_DoesNotMutateRequest()
        {
            var units = new List<AdvisorUnitSnapshot>
            {
                Unit("U-1", 0, 0, morale: 10f),
                Unit("U-2", 100, 0),
                Unit("U-3", 200, 0)
            };

            var request = new AdvisorRequest { Units = units };
            int before = units.Count;

            Advisor().Analyze(request);

            Assert.AreEqual(before, request.Units.Count);
            Assert.AreEqual("U-1", request.Units[0].Id);
        }

        /// <summary>طلب null يرمي بدل انفجار غامض.</summary>
        [Test]
        public void Analyze_NullRequest_Throws()
        {
            Assert.Throws<System.ArgumentNullException>(() => Advisor().Analyze(null));
        }

        /// <summary>
        /// **رحلة كاملة:** اللقطة ← محلّل ← كاتب JSON ← محلّل ← مدقّق.
        ///
        /// هذه أهم حالة في المجموعة: تُثبت أن المحلي يمرّ بنفس مسار LLM.
        /// لو انكسر أي جزء من السلسلة، يظهر هنا — لا في أول تشغيل مع
        /// نموذج لغوي حقيقي.
        /// </summary>
        [Test]
        public void RoundTrip_ThroughJsonText_SurvivesValidation()
        {
            var request = Request(
                Unit("U-1", 0, -600), Unit("U-2", 100, -600), Unit("U-3", 200, -600),
                Unit("U-4", 300, -600), Unit("U-5", 0, 600, 50), Unit("U-6", 100, 600, 50));

            AdvisorResponse original = Advisor().Analyze(request);
            string text = AdvisorJsonWriter.WriteResponse(original);

            Assert.IsTrue(AdvisorResponseParser.TryParse(
                text, out AdvisorResponse reparsed, out string error), error);

            AdvisorValidationResult validation =
                AdvisorResponseValidator.Validate(reparsed);

            Assert.IsTrue(validation.IsValid, validation.Describe());
            Assert.AreEqual(original.Vulnerabilities.Count, reparsed.Vulnerabilities.Count);
            Assert.AreEqual(original.Recommendations.Count, reparsed.Recommendations.Count);
            Assert.AreEqual(original.Summary, reparsed.Summary);
        }
    }
}

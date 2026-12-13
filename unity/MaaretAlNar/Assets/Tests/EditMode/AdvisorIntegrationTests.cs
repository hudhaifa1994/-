using MaN.Domain.Definitions;
using MaN.Simulation.Advisor;
using NUnit.Framework;

namespace MaN.Tests.EditMode
{
    /// <summary>
    /// اختبارات التكامل: هل يُنجَز **هدف المرحلة** فعلًا؟
    ///
    /// المرحلة 7 ليست «كتابة محلّل JSON» — بل إثبات أن المستشار يعمل
    /// كاملًا من اللقطة إلى التوصية، وأن إضافة مصدر جديد لا تلمس شيئًا
    /// فوقه. هذه المجموعة تُثبت ذلك بحالات تقيس المسار الكامل.
    /// </summary>
    public sealed class AdvisorIntegrationTests
    {
        private static AdvisorRequest Snapshot() => new()
        {
            ElapsedSeconds = 60f,
            ScenarioId = "sc-demo",
            ScenarioName = "الوادي",
            Units =
            {
                new AdvisorUnitSnapshot
                {
                    Id = "U-1", Name = "سرية 1", EastMeters = 0f, NorthMeters = -800f,
                    Strength = 120, InitialStrength = 120, Morale = 85f, AmmoRatio = 1f
                },
                new AdvisorUnitSnapshot
                {
                    Id = "U-2", Name = "سرية 2", EastMeters = 200f, NorthMeters = -800f,
                    Strength = 120, InitialStrength = 120, Morale = 85f, AmmoRatio = 1f
                },
                new AdvisorUnitSnapshot
                {
                    Id = "U-3", Name = "سرية 3", EastMeters = 400f, NorthMeters = -800f,
                    Strength = 120, InitialStrength = 120, Morale = 85f, AmmoRatio = 1f
                },
                new AdvisorUnitSnapshot
                {
                    Id = "U-4", Name = "سرية 4", EastMeters = 100f, NorthMeters = 800f,
                    Strength = 40, InitialStrength = 120, Morale = 25f, AmmoRatio = 0.12f
                }
            }
        };

        /// <summary>
        /// المسار الكامل: لقطة → خدمة → محلي → نص → قراءة → تحقق ← نتيجة.
        /// لا شيء يتخطى خطوة.
        /// </summary>
        [Test]
        public void FullPath_LocalAdvisor_ProducesValidAdvice()
        {
            AdvisorConsultation result = new AdvisorService().Consult(
                Snapshot(), new[] { "U-1", "U-2", "U-3", "U-4" });

            Assert.IsTrue(result.IsValid, result.Validation?.Describe());
            Assert.IsNotNull(result.Response);
            Assert.IsNotEmpty(result.Response.Summary);
            Assert.Greater(result.Response.Recommendations.Count, 0,
                "لقطة بها جناح ضعيف ومعنويات منخفضة وذخيرة ناقصة يجب أن تُنتج توصيات");
        }

        /// <summary>
        /// المستشار يكتشف **ثلاث** مشكلات مستقلة في اللقطة نفسها — لا
        /// يكتفي بأولها. هذا ما يجعله مفيدًا: صورة كاملة لا إنذارًا واحدًا.
        /// </summary>
        [Test]
        public void FullPath_DetectsMultipleIndependentProblems()
        {
            AdvisorConsultation result = new AdvisorService().Consult(Snapshot());

            bool flank = false, morale = false, supply = false;

            foreach (AdvisorVulnerability v in result.Response.Vulnerabilities)
            {
                if (v.Type == VulnerabilityType.ExposedFlank) flank = true;
                if (v.Type == VulnerabilityType.LowMorale) morale = true;
                if (v.Type == VulnerabilityType.SupplyShortage) supply = true;
            }

            Assert.IsTrue(flank, "تفاوت 280:40 يجب أن يُكتشف كجناح مكشوف");
            Assert.IsTrue(morale, "معنويات 25 يجب أن تُكتشف");
            Assert.IsTrue(supply, "ذخيرة 12% يجب أن تُكتشف");
        }

        /// <summary>
        /// **إثبات «قابلة للتطوير»:** تبديل المصدر من محلي إلى «شبكي»
        /// (مُحاكى بصنف جديد) لا يتطلب تغييرًا في أي شيء آخر. نُمرّر نصًا
        /// جاهزًا كما لو جاء من LLM — ويمرّ بنفس المسار.
        /// </summary>
        [Test]
        public void SwappableSource_StubActsAsOnlineClient()
        {
            const string llmStyleResponse = @"{
                ""schemaVersion"":""1.0.0"",
                ""requestId"":""11111111-2222-3333-4444-555555555555"",
                ""summary"":""الجناح الشمالي مكشوف — يُنصح بالالتفاف من الجنوب."",
                ""confidence"":0.72,
                ""vulnerabilities"":[{
                    ""id"":""VUL-01"",
                    ""type"":""exposed-flank"",
                    ""location"":{""lat"":51.98,""lon"":4.15,""altMeters"":2.0},
                    ""severity"":""high"",
                    ""description"":""ثلاث سرايا جنوبًا مقابل واحدة شمالًا."",
                    ""affectedUnitIds"":[""U-1"",""U-2"",""U-3""]
                }],
                ""recommendations"":[{
                    ""id"":""REC-01"",
                    ""action"":""flank"",
                    ""units"":[""U-1"",""U-2"",""U-3""],
                    ""target"":{""lat"":52.01,""lon"":4.16},
                    ""reasoning"":""الجناح الجنوبي يحوي 3 أضعاف قوة الشمالي؛ الالتفاف منه يحاصر العدو."",
                    ""risk"":""medium"",
                    ""expectedOutcome"":""تطويق الجناح الأضعف."",
                    ""priority"":1,
                    ""estimatedDurationSeconds"":180.0,
                    ""exploitsVulnerabilityId"":""VUL-01""
                }],
                ""exploitEnemyWeakness"":[],
                ""warnings"":[]
            }";

            var service = new AdvisorService(
                new StubAdvisorClient(llmStyleResponse, "LLM (محاكى)"));

            AdvisorConsultation result = service.Consult(
                Snapshot(), new[] { "U-1", "U-2", "U-3", "U-4" });

            Assert.IsTrue(result.IsValid, result.Validation?.Describe());
            Assert.AreEqual("LLM (محاكى)", result.Source);
            Assert.AreEqual(1, result.Response.Recommendations.Count);
            Assert.AreEqual(RecommendedAction.Flank,
                result.Response.Recommendations[0].Action);
            Assert.AreEqual(0.72f, result.Response.Confidence.Value, 1e-4f);
        }

        /// <summary>
        /// **إثبات الفصل:** المصدر «الشبكي» يمرّ بنفس المدقّق — رد سيئ
        /// منه يُرفض كما يُرفض من المحلي. لا استثناء لمصدر «مهم».
        /// </summary>
        [Test]
        public void SwappableSource_OnlineStillValidated()
        {
            const string badResponse = @"{
                ""schemaVersion"":""1.0.0"",
                ""requestId"":""11111111-2222-3333-4444-555555555555"",
                ""summary"":""s"",
                ""recommendations"":[{
                    ""id"":""REC-01"",""action"":""nuke"",""units"":[],
                    ""reasoning"":""r"",""risk"":""low"",""expectedOutcome"":""e""
                }]
            }";

            AdvisorConsultation result = new AdvisorService(
                new StubAdvisorClient(badResponse, "LLM")).Consult(Snapshot());

            Assert.IsFalse(result.IsValid,
                "حتى مصدر «محاكى» لا يُعطى ثقة عمياء");
        }

        /// <summary>
        /// من لقطة سليمة: المستشار يقول «لا ثغرات» بدل اختلاق توصيات.
        /// **المستشار الصامت عند السلامة أثمن من المستشار النشِط دائمًا.**
        /// </summary>
        [Test]
        public void FullPath_HealthyArmy_ProducesNoNoise()
        {
            var request = new AdvisorRequest { ElapsedSeconds = 30f };

            for (int i = 0; i < 6; i++)
            {
                request.Units.Add(new AdvisorUnitSnapshot
                {
                    Id = $"U-{i + 1}",
                    Name = $"س{i + 1}",
                    EastMeters = i * 150f,
                    NorthMeters = i % 2 == 0 ? -200f : 200f,
                    Strength = 100,
                    InitialStrength = 100,
                    Morale = 85f,
                    AmmoRatio = 1f
                });
            }

            AdvisorConsultation result = new AdvisorService().Consult(request);

            Assert.IsTrue(result.IsValid);
            Assert.AreEqual(0, result.Response.Vulnerabilities.Count,
                "جيش متوازن سليم لا تُختلق له ثغرات");
            Assert.AreEqual(0, result.Response.Recommendations.Count);
        }

        /// <summary>
        /// السلسلة تعمل مع أصل خريطة حقيقي: كل موضع في الرد صالح
        /// جغرافيًا (لا NaN ولا خارج الحدود) — وهو شرط مخطط lat/lon.
        /// </summary>
        [Test]
        public void FullPath_AllLocationsAreGeographicallyValid()
        {
            AdvisorRequest request = Snapshot();
            request.OriginLatitude = 51.98;
            request.OriginLongitude = 4.15;

            AdvisorConsultation result = new AdvisorService().Consult(
                request, new[] { "U-1", "U-2", "U-3", "U-4" });

            Assert.IsTrue(result.IsValid, result.Validation?.Describe());

            foreach (AdvisorVulnerability v in result.Response.Vulnerabilities)
                Assert.IsTrue(v.Location.IsValid,
                    $"ثغرة {v.Id} بموضع غير صالح: {v.Location.Lat}/{v.Location.Lon}");
        }

        /// <summary>
        /// مفتاحان مختلفان لطلبين مختلفين ⇒ معرّفات مختلفة. المعرّف
        /// الفريد شرط ربط الرد بطلبه.
        /// </summary>
        [Test]
        public void FullPath_RequestIdsAreUnique()
        {
            var a = new AdvisorRequest { ElapsedSeconds = 1f };
            var b = new AdvisorRequest { ElapsedSeconds = 2f };

            Assert.AreNotEqual(a.RequestId, b.RequestId);
            Assert.AreEqual(36, a.RequestId.Length);
        }
    }
}

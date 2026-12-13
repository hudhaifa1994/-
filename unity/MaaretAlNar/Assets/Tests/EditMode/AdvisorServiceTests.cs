using System.Collections.Generic;
using MaN.Domain.Definitions;
using MaN.Simulation.Advisor;
using NUnit.Framework;

namespace MaN.Tests.EditMode
{
    /// <summary>
    /// اختبارات خدمة المستشار: التنسيق، بوابات الأمان، والفشل الآمن.
    ///
    /// **السؤال الحاكم:** ماذا يحدث عندما يُسيء المصدر التصرف؟ الخدمة هي
    /// المكان الذي يجب أن يبقى فيه كل عطل محصورًا — لا أن يصل إلى اللعبة.
    /// </summary>
    public sealed class AdvisorServiceTests
    {
        private const string ValidResponse = @"{
            ""schemaVersion"":""1.0.0"",
            ""requestId"":""11111111-2222-3333-4444-555555555555"",
            ""summary"":""الوضع مستقر"",
            ""vulnerabilities"":[],
            ""recommendations"":[],
            ""exploitEnemyWeakness"":[]
        }";

        private static AdvisorRequest Snapshot(float elapsed = 100f, int units = 4)
        {
            var request = new AdvisorRequest
            {
                ElapsedSeconds = elapsed,
                MaxRecommendations = 5
            };

            for (int i = 0; i < units; i++)
            {
                request.Units.Add(new AdvisorUnitSnapshot
                {
                    Id = $"U-{i + 1}",
                    Name = $"و{i + 1}",
                    EastMeters = i * 200f,
                    NorthMeters = 0f,
                    Strength = 100,
                    InitialStrength = 100,
                    Morale = 80f,
                    AmmoRatio = 1f
                });
            }

            return request;
        }

        // ═══════════════ المسار السعيد ═══════════════

        /// <summary>المحلي يُنتج استشارة صالحة.</summary>
        [Test]
        public void Consult_LocalAdvisor_ReturnsValid()
        {
            var service = new AdvisorService();
            AdvisorConsultation result = service.Consult(Snapshot());

            Assert.IsTrue(result.IsValid, result.Validation?.Describe());
            Assert.IsNotNull(result.Response);
            Assert.AreEqual("محلي (قواعد)", result.Source);
        }

        /// <summary>الرد يحتوي ملخصًا لا يقل عن جملة.</summary>
        [Test]
        public void Consult_LocalAdvisor_ProducesSummary()
        {
            AdvisorConsultation result = new AdvisorService().Consult(Snapshot());

            Assert.IsFalse(string.IsNullOrWhiteSpace(result.Response.Summary));
        }

        // ═══════════════ بوابات الأمان ═══════════════

        /// <summary>مصدر معطَّل: فشل واضح، لا استثناء يصل للعبة.</summary>
        [Test]
        public void Consult_UnavailableSource_FailsCleanly()
        {
            var service = new AdvisorService(StubAdvisorClient.Failing("لا شبكة"));

            AdvisorConsultation result = service.Consult(Snapshot());

            Assert.IsFalse(result.IsValid);
            Assert.IsNull(result.Response);
            StringAssert.Contains("غير متاح", result.FailureReason);
        }

        /// <summary>
        /// مصدر يرمي استثناءً أثناء الطلب: يُلتقط ويُحوَّل إلى فشل.
        /// **لا يُسمح لعطل في عميل خارجي بإسقاط المحاكاة.**
        /// </summary>
        [Test]
        public void Consult_ClientThrows_IsContained()
        {
            var service = new AdvisorService(new ThrowingClient());

            AdvisorConsultation result = service.Consult(Snapshot());

            Assert.IsFalse(result.IsValid);
            StringAssert.Contains("تعذّر الوصول للمصدر", result.FailureReason);
        }

        /// <summary>مصدر يُرجع نصًا مشوَّهًا: رفض برسالة، لا استثناء.</summary>
        [Test]
        public void Consult_MalformedResponse_FailsCleanly()
        {
            var service = new AdvisorService(
                new StubAdvisorClient("{\"schemaVersion\":"));

            AdvisorConsultation result = service.Consult(Snapshot());

            Assert.IsFalse(result.IsValid);
            Assert.IsNotNull(result.FailureReason);
        }

        /// <summary>
        /// مصدر يُرجع فعلًا مخترعًا: **المدقّق يرفضه**. هذه هي النقطة
        /// التي يتحقق فيها وعد «العقد المغلقة».
        /// </summary>
        [Test]
        public void Consult_InventedAction_IsRejected()
        {
            const string json = @"{
                ""schemaVersion"":""1.0.0"",
                ""requestId"":""11111111-2222-3333-4444-555555555555"",
                ""summary"":""s"",
                ""recommendations"":[{
                    ""id"":""REC-01"",""action"":""nuke"",""units"":[],
                    ""reasoning"":""r"",""risk"":""low"",""expectedOutcome"":""e""
                }]
            }";

            AdvisorConsultation result = new AdvisorService(
                new StubAdvisorClient(json)).Consult(Snapshot());

            Assert.IsFalse(result.IsValid);
            Assert.IsFalse(result.Validation.IsValid);
        }

        /// <summary>
        /// توصية تشير إلى وحدة غير موجودة تُرفض عند تمرير معرّفات
        /// الوحدات الحقيقية. هذا يمنع «أمرًا لسرايا وهمية».
        /// </summary>
        [Test]
        public void Consult_GhostUnit_IsRejectedWhenIdsKnown()
        {
            const string json = @"{
                ""schemaVersion"":""1.0.0"",
                ""requestId"":""11111111-2222-3333-4444-555555555555"",
                ""summary"":""s"",
                ""recommendations"":[{
                    ""id"":""REC-01"",""action"":""attack"",""units"":[""U-99""],
                    ""reasoning"":""r"",""risk"":""low"",""expectedOutcome"":""e""
                }]
            }";

            AdvisorConsultation result = new AdvisorService(
                new StubAdvisorClient(json)).Consult(Snapshot(), new[] { "U-1", "U-2" });

            Assert.IsFalse(result.IsValid);
        }

        /// <summary>الرد السليم مع معرّفات مطابقة يمرّ.</summary>
        [Test]
        public void Consult_KnownUnits_IsValid()
        {
            const string json = @"{
                ""schemaVersion"":""1.0.0"",
                ""requestId"":""11111111-2222-3333-4444-555555555555"",
                ""summary"":""s"",
                ""recommendations"":[{
                    ""id"":""REC-01"",""action"":""attack"",""units"":[""U-1""],
                    ""reasoning"":""r"",""risk"":""low"",""expectedOutcome"":""e""
                }]
            }";

            AdvisorConsultation result = new AdvisorService(
                new StubAdvisorClient(json)).Consult(Snapshot(), new[] { "U-1", "U-2" });

            Assert.IsTrue(result.IsValid, result.Validation.Describe());
        }

        // ═══════════════ الفاصل الزمني ═══════════════

        /// <summary>
        /// استشارتان متقاربتان: الثانية تُرفض بالفاصل الزمني. الغرض منع
        /// إغراق اللاعب وتكديس طلبات API.
        /// </summary>
        [Test]
        public void Consult_TooSoon_IsRejected()
        {
            var service = new AdvisorService(
                new StubAdvisorClient(ValidResponse));

            service.Consult(Snapshot(elapsed: 100f));
            AdvisorConsultation second = service.Consult(Snapshot(elapsed: 101f));

            Assert.IsFalse(second.IsValid);
            StringAssert.Contains("الاستشارة السابقة", second.FailureReason);
        }

        /// <summary>بعد انقضاء الفاصل تُقبل الاستشارة.</summary>
        [Test]
        public void Consult_AfterInterval_IsAccepted()
        {
            var service = new AdvisorService(
                new StubAdvisorClient(ValidResponse));

            service.Consult(Snapshot(elapsed: 100f));
            AdvisorConsultation second = service.Consult(
                Snapshot(elapsed: 100f + AdvisorService.MinConsultationIntervalSeconds));

            Assert.IsTrue(second.IsValid, second.FailureReason);
        }

        /// <summary>Reset يسمح باستشارة فورية (بداية معركة جديدة).</summary>
        [Test]
        public void Reset_AllowsImmediateConsultation()
        {
            var service = new AdvisorService(new StubAdvisorClient(ValidResponse));

            service.Consult(Snapshot(elapsed: 100f));
            service.Reset();

            Assert.IsTrue(service.Consult(Snapshot(elapsed: 100f)).IsValid);
        }

        /// <summary>الاستشارة المرفوضة لا تستهلك الفاصل الزمني.</summary>
        [Test]
        public void Consult_FailedAttempt_DoesNotConsumeInterval()
        {
            var failing = new AdvisorService(StubAdvisorClient.Failing());

            failing.Consult(Snapshot(elapsed: 100f));

            // نفس اللحظة، مصدر سليم: يجب أن تُقبل.
            var working = failing.WithClient(new StubAdvisorClient(ValidResponse));

            Assert.IsTrue(working.Consult(Snapshot(elapsed: 100f)).IsValid);
        }

        /// <summary>لقطة بلا وحدات تُرفض قبل النداء.</summary>
        [Test]
        public void Consult_EmptySnapshot_IsRejected()
        {
            AdvisorConsultation result = new AdvisorService()
                .Consult(new AdvisorRequest { ElapsedSeconds = 10f });

            Assert.IsFalse(result.IsValid);
            StringAssert.Contains("بلا وحدات", result.FailureReason);
        }

        /// <summary>السجل يحفظ الاستشارات ويُراكمها.</summary>
        [Test]
        public void History_RecordsConsultations()
        {
            var service = new AdvisorService(new StubAdvisorClient(ValidResponse));

            service.Consult(Snapshot(elapsed: 0f));
            service.Consult(Snapshot(elapsed: 20f));

            Assert.AreEqual(2, service.History.Count);
        }

        /// <summary>تبديل المصدر يعمل (محلي ← أي شيء).</summary>
        [Test]
        public void WithClient_SwapsSource()
        {
            var local = new AdvisorService();
            Assert.AreEqual("محلي (قواعد)", local.Client.DisplayName);

            AdvisorService swapped = local.WithClient(new StubAdvisorClient(ValidResponse, "شبكي"));
            Assert.AreEqual("شبكي", swapped.Client.DisplayName);
        }

        /// <summary>الطلب null يرمي.</summary>
        [Test]
        public void Consult_NullRequest_Throws()
        {
            Assert.Throws<System.ArgumentNullException>(
                () => new AdvisorService().Consult(null));
        }

        /// <summary>عميل يرمي استثناءً غير متوقع (خطأ برمجي) لا يُسقط اللعبة.</summary>
        private sealed class ThrowingClient : IAdvisorClient
        {
            public string DisplayName => "معطوب";

            public bool IsAvailable => true;

            public string Request(AdvisorRequest request, string requestJson) =>
                throw new AdvisorUnavailableException("انقطع الاتصال");
        }
    }
}

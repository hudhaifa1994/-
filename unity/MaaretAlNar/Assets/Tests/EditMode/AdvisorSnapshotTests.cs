using System.Collections.Generic;
using MaN.Domain.Definitions;
using MaN.Simulation.Advisor;
using MaN.Simulation.Ai;
using NUnit.Framework;

namespace MaN.Tests.EditMode
{
    /// <summary>
    /// اختبارات بناء اللقطة من وحدات المعركة.
    ///
    /// **القاعدة الأهم (GDD §6.5):** المستشار لا يرى من العدو إلا ما رُصد
    /// بخط رؤية. هذه المجموعة تُفشل أي محاولة لتوسيع الرؤية — وهي أشيع
    /// طريقة تتسلل بها «القدرة على الغش» إلى أنظمة المساعدة.
    /// </summary>
    public sealed class AdvisorSnapshotTests
    {
        private static FakeUnit Unit(int id, Affiliation side, float east, float north,
            int strength = 100) => new()
        {
            Id = id,
            Side = side,
            DisplayName = $"و{id}",
            EastMeters = east,
            NorthMeters = north,
            Strength = strength,
            InitialStrength = 100,
            Morale = 80f,
            Cohesion = 0.9f,
            AmmoRatio = 1f,
            Role = UnitRole.Infantry
        };

        private static AdvisorRequest Build(params FakeUnit[] units) =>
            AdvisorSnapshotBuilder.Build(
                units, Affiliation.Friendly, "sc1", "الوادي", 42f);

        /// <summary>وحداتنا فقط تدخل اللقطة.</summary>
        [Test]
        public void Build_IncludesOnlyOwnSide()
        {
            AdvisorRequest request = Build(
                Unit(1, Affiliation.Friendly, 0, 0),
                Unit(2, Affiliation.Friendly, 100, 0),
                Unit(3, Affiliation.Hostile, 5000, 5000));

            Assert.AreEqual(2, request.Units.Count);

            for (int i = 0; i < request.Units.Count; i++)
                Assert.IsFalse(request.Units[i].Id.Contains('3'));
        }

        /// <summary>
        /// **عدو غير مرصود لا يظهر إطلاقًا** — ولو كانت وحدتنا تعرف موقعه
        /// داخليًا. هذا هو الحد بين المستشار والمتسلل.
        /// </summary>
        [Test]
        public void Build_UnobservedEnemy_IsAbsent()
        {
            AdvisorRequest request = Build(
                Unit(1, Affiliation.Friendly, 0, 0),
                Unit(2, Affiliation.Hostile, 5000, 0));

            Assert.AreEqual(0, request.DetectedEnemies.Count);
        }

        /// <summary>عدو مرصود بخط رؤية يظهر بثقة الملاحظ.</summary>
        [Test]
        public void Build_ObservedEnemy_IsIncludedWithConfidence()
        {
            FakeUnit observer = Unit(1, Affiliation.Friendly, 0, 0);
            observer.TargetUnitId = 2;
            observer.TargetConfidence = 0.6f;
            observer.HasLineOfSightToTarget = true;

            FakeUnit enemy = Unit(2, Affiliation.Hostile, 800, 0);

            AdvisorRequest request = Build(observer, enemy);

            Assert.AreEqual(1, request.DetectedEnemies.Count);
            Assert.AreEqual(0.6f, request.DetectedEnemies[0].Confidence, 1e-4f);
        }

        /// <summary>
        /// تعيين هدف **بلا خط رؤية** لا يكفي. هذا يمنع حالة شائعة:
        /// وحدة تتذكّر هدفًا اختفى خلف تلّة — معلومة قديمة تُقدَّم كحاضرة.
        /// </summary>
        [Test]
        public void Build_TargetWithoutLineOfSight_IsExcluded()
        {
            FakeUnit observer = Unit(1, Affiliation.Friendly, 0, 0);
            observer.TargetUnitId = 2;
            observer.TargetConfidence = 0.9f;
            observer.HasLineOfSightToTarget = false;

            AdvisorRequest request = Build(observer, Unit(2, Affiliation.Hostile, 800, 0));

            Assert.AreEqual(0, request.DetectedEnemies.Count);
        }

        /// <summary>عدو يراه ملاحظان يظهر مرة واحدة.</summary>
        [Test]
        public void Build_EnemySeenByTwoObservers_AppearsOnce()
        {
            FakeUnit a = Unit(1, Affiliation.Friendly, 0, 0);
            a.TargetUnitId = 3;
            a.HasLineOfSightToTarget = true;
            a.TargetConfidence = 0.5f;

            FakeUnit b = Unit(2, Affiliation.Friendly, 100, 0);
            b.TargetUnitId = 3;
            b.HasLineOfSightToTarget = true;
            b.TargetConfidence = 0.8f;

            AdvisorRequest request = Build(a, b, Unit(3, Affiliation.Hostile, 800, 0));

            Assert.AreEqual(1, request.DetectedEnemies.Count);
        }

        /// <summary>أولوية رصد هدف صديق لا تُنتج «عدوًا» — خطأ تكوين لا يُصدَّق.</summary>
        [Test]
        public void Build_FriendlyTarget_IsNotReportedAsEnemy()
        {
            FakeUnit observer = Unit(1, Affiliation.Friendly, 0, 0);
            observer.TargetUnitId = 2;
            observer.HasLineOfSightToTarget = true;

            AdvisorRequest request = Build(observer, Unit(2, Affiliation.Friendly, 500, 0));

            Assert.AreEqual(0, request.DetectedEnemies.Count);
        }

        /// <summary>اللقطة تحمل هوية السيناريو والزمن.</summary>
        [Test]
        public void Build_CarriesScenarioMetadata()
        {
            AdvisorRequest request = Build(Unit(1, Affiliation.Friendly, 0, 0));

            Assert.AreEqual("sc1", request.ScenarioId);
            Assert.AreEqual("الوادي", request.ScenarioName);
            Assert.AreEqual(42f, request.ElapsedSeconds, 1e-4f);
        }

        /// <summary>المعرّفات نصية فريدة قابلة للتحقق.</summary>
        [Test]
        public void Build_ProducesVerifiableUnitIds()
        {
            AdvisorRequest request = Build(
                Unit(1, Affiliation.Friendly, 0, 0),
                Unit(2, Affiliation.Friendly, 100, 0));

            Assert.AreEqual("U-1", request.Units[0].Id);
            Assert.AreEqual("U-2", request.Units[1].Id);
        }

        /// <summary>معرّفات الوحدات الصديقة تُستخرج للتحقق.</summary>
        [Test]
        public void UnitIdsOf_ReturnsFriendlyOnly()
        {
            IReadOnlyCollection<string> ids = AdvisorSnapshotBuilder.UnitIdsOf(
                new[]
                {
                    Unit(1, Affiliation.Friendly, 0, 0),
                    Unit(2, Affiliation.Friendly, 100, 0),
                    Unit(3, Affiliation.Hostile, 500, 0)
                },
                Affiliation.Friendly);

            Assert.AreEqual(2, ids.Count);
            CollectionAssert.Contains(ids, "U-1");
            CollectionAssert.DoesNotContain(ids, "U-3");
        }

        /// <summary>
        /// اللقطة المبنية من وحدات حقيقية تنتج ردًا يمرّ التحقق بمعرّفاتها
        /// الحقيقية — السلسلة كاملة متصلة.
        /// </summary>
        [Test]
        public void Build_ThenAnalyze_PassesValidationWithRealIds()
        {
            var units = new List<IAiUnitView>
            {
                Unit(1, Affiliation.Friendly, 0, -600),
                Unit(2, Affiliation.Friendly, 100, -600),
                Unit(3, Affiliation.Friendly, 200, -600),
                Unit(4, Affiliation.Friendly, 0, 600, 40),
                Unit(5, Affiliation.Friendly, 100, 600, 40)
            };

            AdvisorRequest request = AdvisorSnapshotBuilder.Build(
                units, Affiliation.Friendly, "sc1", "الوادي", 30f);

            AdvisorResponse response = new LocalAdvisor().Analyze(request);

            AdvisorValidationResult validation = AdvisorResponseValidator.Validate(
                response, AdvisorSnapshotBuilder.UnitIdsOf(units, Affiliation.Friendly));

            Assert.IsTrue(validation.IsValid, validation.Describe());
        }
    }

    /// <summary>
    /// اختبارات التحويل الجغرافي للمستشار.
    ///
    /// المخطط يطلب <c>lat/lon</c>؛ المحاكاة تعمل بالمتر. خطأ هنا يعني
    /// خريطة توصيات في القطب الشمالي — أو أسوأ: مواضع مضلِّلة تُقنع
    /// اللاعب بإرسال وحدة إلى مكان خاطئ.
    /// </summary>
    public sealed class AdvisorGeoTests
    {
        /// <summary>أصل مجهول لا يُنتج موضعًا مخترعًا.</summary>
        [Test]
        public void ToLocation_UnknownOrigin_ReturnsZero()
        {
            AdvisorLocation location = AdvisorGeo.ToLocation(1000f, 500f, 0d, 0d);

            Assert.AreEqual(0f, location.Lat);
            Assert.AreEqual(0f, location.Lon);
        }

        /// <summary>الأصل يعيد نفسه.</summary>
        [Test]
        public void ToLocation_AtOrigin_ReturnsOrigin()
        {
            AdvisorLocation location =
                AdvisorGeo.ToLocation(0f, 0f, 51.98, 4.15, 2f);

            Assert.AreEqual(51.98f, location.Lat, 1e-4f);
            Assert.AreEqual(4.15f, location.Lon, 1e-4f);
        }

        /// <summary>
        /// 1000م شمالًا = +0.00899° خط عرض تقريبًا
        /// (1° ≈ 111.2 كم). نتحقق بحد 0.0001° ≈ 11م.
        /// </summary>
        [Test]
        public void ToLocation_OneKilometerNorth_ShiftsLatitudeCorrectly()
        {
            AdvisorLocation location =
                AdvisorGeo.ToLocation(0f, 1000f, 51.98, 4.15);

            Assert.AreEqual(51.98f + 0.00899f, location.Lat, 1e-4f);
            Assert.AreEqual(4.15f, location.Lon, 1e-4f);
        }

        /// <summary>
        /// **دورة ذهاب وعودة:** متر ← (lat/lon) ← متر.
        ///
        /// هذا الاختبار هو الحارس الحقيقي: أي خطأ في التوقيع أو في اتجاه
        /// المصفوفة يظهر هنا فورًا. يقيس <c>GeodeticToEnu</c> مقابل
        /// <c>EnuToGeodetic</c> — الاثنان من طبقة Foundation.
        /// </summary>
        [Test]
        public void ToLocation_RoundTrip_IsAccurate()
        {
            const double originLat = 51.98, originLon = 4.15;

            float[] easts = { 0f, 1000f, -2500f, 5000f, 10000f };
            float[] norths = { 0f, 1000f, 1500f, -5000f, 10000f };

            for (int i = 0; i < easts.Length; i++)
            {
                AdvisorLocation location = AdvisorGeo.ToLocation(
                    easts[i], norths[i], originLat, originLon);

                // التوقيع: GeodeticToEnu(lat, lon, height, originLat, originLon, originHeight)
                MaN.Foundation.Core.GeoVector3 back =
                    MaN.Foundation.Core.GeoMath.GeodeticToEnu(
                        location.Lat, location.Lon, location.AltMeters,
                        originLat, originLon, 0d);

                Assert.AreEqual(easts[i], (float)back.x, 0.05f,
                    $"خطأ شرقًا عند ({easts[i]}, {norths[i]})");
                Assert.AreEqual(norths[i], (float)back.y, 0.05f,
                    $"خطأ شمالًا عند ({easts[i]}, {norths[i]})");
            }
        }

        /// <summary>الموضع الناتج صالح دائمًا (داخل حدود lat/lon).</summary>
        [Test]
        public void ToLocation_ProducesValidLocation()
        {
            Assert.IsTrue(AdvisorGeo.ToLocation(20000f, -15000f, 51.98, 4.15).IsValid);
            Assert.IsTrue(AdvisorGeo.ToLocation(-30000f, 25000f, 51.98, 4.15).IsValid);
        }
    }
}

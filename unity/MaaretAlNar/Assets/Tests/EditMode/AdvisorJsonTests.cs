using System;
using MaN.Simulation.Advisor;
using NUnit.Framework;

namespace MaN.Tests.EditMode
{
    /// <summary>
    /// اختبارات محلّل JSON الذي نكتبه (بلا Newtonsoft في Simulation).
    ///
    /// **لماذا اختبار محلّل JSON يدويًا بهذه الكثافة؟** لأن هذا الكود هو
    /// **الحدود بيننا وبين نص خارجي غير موثوق**. كل عيب فيه يتحوّل إلى
    /// سلوك غامض في اللعبة. المحلّلات اليدوية تاريخيًا من أكثر الأماكن
    /// عيبًا — وهذه المجموعة تحرسها.
    ///
    /// الاختبارات مطابقة لمجموعة فيريت فيرهايلس سليمة وبسيطة:
    /// قيم صالحة تُقرأ صحيحة، وقيم فاسدة تُرفض بـ FormatException.
    /// </summary>
    public sealed class AdvisorJsonReaderTests
    {
        // ═══════════════ قيم صالحة ═══════════════

        /// <summary>كائن فارغ.</summary>
        [Test]
        public void Parse_EmptyObject_ReturnsEmptyObject()
        {
            var obj = AdvisorJsonReader.Parse("{}").AsObject();

            Assert.AreEqual(0, obj.Count);
        }

        /// <summary>مصفوفة فارغة.</summary>
        [Test]
        public void Parse_EmptyArray_ReturnsEmptyArray()
        {
            Assert.AreEqual(0, AdvisorJsonReader.Parse("[]").AsArray().Count);
        }

        /// <summary>أرقام: صحيحة وعشرية وأسية وسالبة.</summary>
        [Test]
        public void Parse_Numbers_AreCorrect()
        {
            Assert.AreEqual(1d, AdvisorJsonReader.Parse("{\"a\":1}").AsObject()
                .Get("a").AsNumber());
            Assert.AreEqual(1.5d, AdvisorJsonReader.Parse("{\"a\":1.5}").AsObject()
                .Get("a").AsNumber());
            Assert.AreEqual(-250d, AdvisorJsonReader.Parse("{\"a\":-0.25e3}").AsObject()
                .Get("a").AsNumber());
            Assert.AreEqual(1e-7d, AdvisorJsonReader.Parse("{\"a\":1e-7}").AsObject()
                .Get("a").AsNumber());
        }

        /// <summary>المنطقي وnull.</summary>
        [Test]
        public void Parse_Literals_AreCorrect()
        {
            var obj = AdvisorJsonReader.Parse(
                "{\"t\":true,\"f\":false,\"n\":null}").AsObject();

            Assert.IsTrue(obj.Get("t").AsBool());
            Assert.IsFalse(obj.Get("f").AsBool());
            Assert.IsTrue(obj.Get("n").IsNull);
        }

        /// <summary>نص عربي.</summary>
        [Test]
        public void Parse_ArabicText_PreservesContent()
        {
            const string text = "الجناح الشمالي مكشوف";

            Assert.AreEqual(text,
                AdvisorJsonReader.Parse($"{{\"s\":\"{text}\"}}").AsObject().Get("s").AsString());
        }

        /// <summary>تسلسلات الهروب كلها.</summary>
        [Test]
        public void Parse_Escapes_AreDecoded()
        {
            var obj = AdvisorJsonReader.Parse(
                "{\"s\":\"a\\\"b\\\\c\\/d\\ne\\tf\\rg\\bh\\fi\"}").AsObject();

            Assert.AreEqual("a\"b\\c/d\ne\tf\rg\bh\fi", obj.Get("s").AsString());
        }

        /// <summary>تسلسل \u.</summary>
        [Test]
        public void Parse_UnicodeEscape_IsDecoded()
        {
            Assert.AreEqual("Aا",
                AdvisorJsonReader.Parse("{\"s\":\"\\u0041\\u0627\"}").AsObject()
                    .Get("s").AsString());
        }

        /// <summary>تداخل عميق: كائنات ومصفوفات متشابكة.</summary>
        [Test]
        public void Parse_NestedStructures_AreCorrect()
        {
            var arr = AdvisorJsonReader.Parse(
                "{\"a\":[1,2,[3,{\"b\":\"c\"}]]}").AsObject()
                .Get("a").AsArray();

            Assert.AreEqual(3, arr.Count);
            Assert.AreEqual(2d, arr[1].AsNumber());
            Assert.AreEqual("c", arr[2].AsArray()[1].AsObject().Get("b").AsString());
        }

        /// <summary>بياض حول كل شيء مقبول.</summary>
        [Test]
        public void Parse_SurroundingWhitespace_IsIgnored()
        {
            var obj = AdvisorJsonReader.Parse(
                " \n\t {  \"a\" : 1 , \"b\" : [ 1 , 2 ] }  \r\n ").AsObject();

            Assert.AreEqual(2, obj.Count);
        }

        /// <summary>المفتاح المكرَّر: الأخير يفوز (نفس سلوك معظم المحلّلات).</summary>
        [Test]
        public void Parse_DuplicateKey_LastWins()
        {
            Assert.AreEqual(2d, AdvisorJsonReader.Parse("{\"a\":1,\"a\":2}").AsObject()
                .Get("a").AsNumber());
        }

        // ═══════════════ قيم فاسدة يجب رفضها ═══════════════

        /// <summary>
        /// كل هذه النصوص غير صالحة ويجب أن ترمي <see cref="FormatException"/>.
        ///
        /// القائمة تغطي أخطاء النماذج اللغوية الشائعة: نص مقطوع، فواصل
        /// زائدة، تعليقات، محارف تحكم خام.
        /// </summary>
        [TestCase("")]
        [TestCase("   ")]
        [TestCase("{")]
        [TestCase("}")]
        [TestCase("[")]
        [TestCase("{\"a\"}")]
        [TestCase("{\"a\":}")]
        [TestCase("{\"a\":1,}")]
        [TestCase("{\"a\":1 \"b\":2}")]
        [TestCase("{a:1}")]
        [TestCase("{'a':1}")]
        [TestCase("{\"a\":1}}")]
        [TestCase("{\"a\":1} x")]
        [TestCase("[1,]")]
        [TestCase("[1 2]")]
        [TestCase("\"unterminated")]
        [TestCase("{\"s\":\"\\q\"}")]
        [TestCase("{\"s\":\"\\u12\"}")]
        [TestCase("{\"s\":\"\\uZZZZ\"}")]
        [TestCase("tru")]
        [TestCase("nul")]
        [TestCase("{\"a\":.5}")]
        [TestCase("{\"a\":1.2.3}")]
        [TestCase("// comment\n{}")]
        [TestCase("{\"a\":1} // c")]
        [TestCase("{\"a\":01}")]
        [TestCase("{\"a\":2.}")]
        [TestCase("{\"a\":1e}")]
        public void Parse_InvalidText_Throws(string text)
        {
            Assert.Throws<FormatException>(() => AdvisorJsonReader.Parse(text));
        }

        /// <summary>
        /// محرف تحكم خام داخل نص: JSON يمنعه. هذا أشيع خطأ في ردود
        /// النماذج اللغوية (سطر جديد فعلي بدل <c>\n</c>).
        /// </summary>
        [Test]
        public void Parse_RawControlCharacterInString_Throws()
        {
            Assert.Throws<FormatException>(
                () => AdvisorJsonReader.Parse("{\"s\":\"a\nb\"}"));
        }

        /// <summary>النص null يرمي بدل انفجار مرجعي غامض.</summary>
        [Test]
        public void Parse_Null_Throws()
        {
            Assert.Throws<FormatException>(() => AdvisorJsonReader.Parse(null));
        }

        // ═══════════════ قراءة النوع الخطأ ═══════════════

        /// <summary>طلب نص من رقم يرمي بدل تحويل صامت.</summary>
        [Test]
        public void Value_WrongAccess_Throws()
        {
            var value = AdvisorJsonReader.Parse("{\"a\":1}").AsObject().Get("a");

            Assert.Throws<FormatException>(() => value.AsString());
            Assert.Throws<FormatException>(() => value.AsObject());
            Assert.Throws<FormatException>(() => value.AsArray());
        }
    }

    /// <summary>
    /// اختبارات قراءة رد المستشار من JSON.
    ///
    /// **الفلسفة:** الحقول الإلزامية الغائبة تُنتج ردًا ناقصًا **يرفضه
    /// المدقّق** (لا يُقبل هنا). الحقول الاختيارية تُهمَل بهدوء. هذا
    /// يفصل «القراءة» عن «الحكم».
    /// </summary>
    public sealed class AdvisorResponseParserTests
    {
        private const string MinimalValid = @"{
            ""schemaVersion"":""1.0.0"",
            ""requestId"":""11111111-2222-3333-4444-555555555555"",
            ""summary"":""ملخص"",
            ""vulnerabilities"":[],
            ""recommendations"":[],
            ""exploitEnemyWeakness"":[]
        }";

        /// <summary>رد أدنى صالح يُقرأ.</summary>
        [Test]
        public void TryParse_MinimalResponse_Succeeds()
        {
            bool ok = AdvisorResponseParser.TryParse(
                MinimalValid, out AdvisorResponse response, out string error);

            Assert.IsTrue(ok, error);
            Assert.AreEqual("1.0.0", response.SchemaVersion);
            Assert.AreEqual("ملخص", response.Summary);
            Assert.IsNotNull(response);
        }

        /// <summary>ثغرة كاملة تُقرأ بكل حقولها.</summary>
        [Test]
        public void TryParse_FullVulnerability_ReadsAllFields()
        {
            const string json = @"{
                ""schemaVersion"":""1.0.0"",
                ""requestId"":""11111111-2222-3333-4444-555555555555"",
                ""summary"":""s"",
                ""vulnerabilities"":[{
                    ""id"":""VUL-01"",
                    ""type"":""exposed-flank"",
                    ""location"":{""lat"":51.98,""lon"":4.15,""altMeters"":2.0},
                    ""severity"":""high"",
                    ""description"":""الجناح مكشوف"",
                    ""affectedUnitIds"":[""U-1"",""U-2""]
                }]
            }";

            Assert.IsTrue(AdvisorResponseParser.TryParse(
                json, out AdvisorResponse response, out string error), error);

            AdvisorVulnerability v = response.Vulnerabilities[0];

            Assert.AreEqual("VUL-01", v.Id);
            Assert.AreEqual(VulnerabilityType.ExposedFlank, v.Type);
            Assert.AreEqual(Severity.High, v.Severity);
            Assert.AreEqual(51.98f, v.Location.Lat, 1e-4f);
            Assert.AreEqual(2, v.AffectedUnitIds.Count);
        }

        /// <summary>
        /// نوع ثغرة غير معروف يُقرأ كقيمة خارج المدى — والمدقّق يرفضه.
        /// **لا تُسقَط الثغرة صامتة**: الإسقاط الصامت يجعل اللاعب يظن
        /// أن المستشار لم يلاحظ شيئًا، والحقيقة أنه اقترح شيئًا مرفوضًا.
        /// </summary>
        [Test]
        public void TryParse_UnknownType_ProducesOutOfRangeValue()
        {
            const string json = @"{
                ""schemaVersion"":""1.0.0"",
                ""requestId"":""11111111-2222-3333-4444-555555555555"",
                ""summary"":""s"",
                ""vulnerabilities"":[{
                    ""id"":""VUL-01"",""type"":""mind-control"",
                    ""location"":{""lat"":51.0,""lon"":4.0},
                    ""severity"":""high"",""description"":""d""
                }]
            }";

            Assert.IsTrue(AdvisorResponseParser.TryParse(
                json, out AdvisorResponse response, out string error), error);
            Assert.AreEqual(1, response.Vulnerabilities.Count);

            AdvisorValidationResult validation =
                AdvisorResponseValidator.Validate(response);

            Assert.IsFalse(validation.IsValid, "نوع مخترَع يجب أن يُرفض");
        }

        /// <summary>JSON غير صالح يُرفض برسالة.</summary>
        [Test]
        public void TryParse_MalformedJson_Fails()
        {
            bool ok = AdvisorResponseParser.TryParse(
                "{\"schemaVersion\":", out AdvisorResponse response, out string error);

            Assert.IsFalse(ok);
            Assert.IsNull(response);
            Assert.IsNotNull(error);
        }

        /// <summary>نص ليس JSON يُرفض قبل المحاولة.</summary>
        [TestCase("")]
        [TestCase("   ")]
        [TestCase("مرحبًا")]
        [TestCase(null)]
        public void TryParse_NotJson_Fails(string text)
        {
            Assert.IsFalse(AdvisorResponseParser.TryParse(
                text, out _, out string error));
            Assert.IsNotNull(error);
        }

        /// <summary>جذر مصفوفة (لا كائن) يُرفض.</summary>
        [Test]
        public void TryParse_ArrayRoot_Fails()
        {
            Assert.IsFalse(AdvisorResponseParser.TryParse(
                "[1,2,3]", out _, out _));
        }

        /// <summary>
        /// توصية بلا حقل priority: يُستخدم الافتراضي 3 (وسط السلم) —
        /// لا 1 (أعلى) ولا 5 (أدنى). الحقل الاختياري لا يجب أن يمنح
        /// التوصية أولوية لا يستحقها.
        /// </summary>
        [Test]
        public void TryParse_MissingPriority_DefaultsToMiddle()
        {
            const string json = @"{
                ""schemaVersion"":""1.0.0"",
                ""requestId"":""11111111-2222-3333-4444-555555555555"",
                ""summary"":""s"",
                ""recommendations"":[{
                    ""id"":""REC-01"",""action"":""hold"",""units"":[],
                    ""reasoning"":""r"",""risk"":""low"",""expectedOutcome"":""e""
                }]
            }";

            Assert.IsTrue(AdvisorResponseParser.TryParse(
                json, out AdvisorResponse response, out string error), error);

            Assert.AreEqual(3, response.Recommendations[0].Priority);
        }
    }
}

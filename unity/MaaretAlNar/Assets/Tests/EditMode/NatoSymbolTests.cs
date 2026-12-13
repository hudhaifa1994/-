using MaN.Domain.Definitions;
using MaN.Domain.Model;
using NUnit.Framework;

namespace MaN.Tests.EditMode
{
    /// <summary>
    /// اختبارات NatoSymbol: الترميز، التحليل، الذهاب-والعودة لكل تركيبة ممكنة.
    ///
    /// الاختبار المهم: RoundTrip_ForAllCombinations — يمنع تكرار الخطأ الذي وقع في المسودة
    /// (المستوى لم يكن مُرمَّزًا، فكانت الكتيبة تُقرأ كسرية).
    /// </summary>
    public sealed class NatoSymbolTests
    {
        [Test]
        public void ToCode_HasFifteenCharacters()
        {
            var symbol = new NatoSymbol(Affiliation.Friendly, UnitRole.Infantry, EchelonType.Company);
            Assert.That(symbol.ToCode().Length, Is.EqualTo(NatoSymbol.CodeLength));
        }

        [Test]
        public void ToCode_StartsWithSPrefix()
        {
            var symbol = new NatoSymbol(Affiliation.Hostile, UnitRole.Armor, EchelonType.Brigade);
            Assert.That(symbol.ToCode()[0], Is.EqualTo('S'));
        }

        [Test]
        public void ToCode_EncodesAffiliation()
        {
            Assert.That(Code(Affiliation.Friendly), Does.StartWith("SF"));
            Assert.That(Code(Affiliation.Hostile), Does.StartWith("SH"));
            Assert.That(Code(Affiliation.Neutral), Does.StartWith("SN"));
            Assert.That(Code(Affiliation.Unknown), Does.StartWith("SU"));
        }

        [TestCase(EchelonType.Soldier, '0')]
        [TestCase(EchelonType.FireTeam, '1')]
        [TestCase(EchelonType.Squad, '2')]
        [TestCase(EchelonType.Platoon, '3')]
        [TestCase(EchelonType.Company, '4')]
        [TestCase(EchelonType.Battalion, '5')]
        [TestCase(EchelonType.Brigade, '6')]
        [TestCase(EchelonType.Division, '7')]
        [TestCase(EchelonType.Corps, '8')]
        [TestCase(EchelonType.Army, '9')]
        public void ToCode_EncodesEchelonDigit(EchelonType echelon, char expectedDigit)
        {
            var symbol = new NatoSymbol(Affiliation.Friendly, UnitRole.Infantry, echelon);
            Assert.That(symbol.ToCode()[3], Is.EqualTo(expectedDigit));
        }

        [Test]
        public void TryParse_ReadsBackCompany()
        {
            var original = new NatoSymbol(Affiliation.Friendly, UnitRole.Infantry, EchelonType.Company);
            Assert.IsTrue(NatoSymbol.TryParse(original.ToCode(), out NatoSymbol parsed, out string error), error);
            Assert.AreEqual(original, parsed);
        }

        [Test]
        public void TryParse_ReadsBattalionNotCompany()
        {
            // هذه الحالة كانت تفشل في الترميز الروماني (II → I + I)
            var original = new NatoSymbol(Affiliation.Hostile, UnitRole.Armor, EchelonType.Battalion);
            Assert.IsTrue(NatoSymbol.TryParse(original.ToCode(), out NatoSymbol parsed, out _));
            Assert.That(parsed.Echelon, Is.EqualTo(EchelonType.Battalion));
            Assert.That(parsed.Role, Is.EqualTo(UnitRole.Armor));
        }

        [Test]
        public void TryParse_AcceptsCodeWithoutPadding()
        {
            Assert.IsTrue(NatoSymbol.TryParse("SFG4CI", out NatoSymbol parsed, out string error), error);
            Assert.AreEqual(new NatoSymbol(Affiliation.Friendly, UnitRole.Infantry, EchelonType.Company), parsed);
        }

        [Test]
        public void TryParse_IsCaseInsensitive()
        {
            Assert.IsTrue(NatoSymbol.TryParse("sfg4ci---------", out NatoSymbol parsed, out _));
            Assert.That(parsed.Affiliation, Is.EqualTo(Affiliation.Friendly));
        }

        [Test]
        public void TryParse_RejectsEmpty()
        {
            Assert.IsFalse(NatoSymbol.TryParse("", out _, out string error));
            Assert.IsNotEmpty(error);
        }

        [Test]
        public void TryParse_RejectsWrongPrefix()
        {
            Assert.IsFalse(NatoSymbol.TryParse("XFG4CI---------", out _, out string error));
            Assert.That(error, Does.Contain("S"));
        }

        [Test]
        public void TryParse_RejectsBadAffiliation()
        {
            Assert.IsFalse(NatoSymbol.TryParse("SZG4CI---------", out _, out string error));
            Assert.That(error, Does.Contain("انتماء"));
        }

        [Test]
        public void TryParse_RejectsBadFrame()
        {
            Assert.IsFalse(NatoSymbol.TryParse("SFX4CI---------", out _, out string error));
            Assert.That(error, Does.Contain("إطار"));
        }

        [Test]
        public void TryParse_RejectsNonDigitEchelon()
        {
            Assert.IsFalse(NatoSymbol.TryParse("SFGXCI---------", out _, out string error));
            Assert.That(error, Does.Contain("المستوى"));
        }

        [Test]
        public void TryParse_RejectsUnknownFunction()
        {
            Assert.IsFalse(NatoSymbol.TryParse("SFG4ZZ---------", out _, out string error));
            Assert.That(error, Does.Contain("وظيفة"));
        }

        [Test]
        public void RoundTrip_ForAllCombinations()
        {
            int checkedCount = 0;

            foreach (Affiliation affiliation in System.Enum.GetValues(typeof(Affiliation)))
            foreach (UnitRole role in System.Enum.GetValues(typeof(UnitRole)))
            foreach (EchelonType echelon in System.Enum.GetValues(typeof(EchelonType)))
            {
                var original = new NatoSymbol(affiliation, role, echelon);
                string code = original.ToCode();

                Assert.IsTrue(NatoSymbol.TryParse(code, out NatoSymbol parsed, out string error),
                    $"فشل تحليل {code}: {error}");
                Assert.AreEqual(original, parsed, $"عدم تطابق للذهاب-والعودة: {code}");
                checkedCount++;
            }

            // 4 × 14 × 10
            Assert.That(checkedCount, Is.EqualTo(560));
        }

        [Test]
        public void EchelonMark_MatchesDoctrine()
        {
            Assert.That(new NatoSymbol(Affiliation.Friendly, UnitRole.Infantry, EchelonType.Platoon).EchelonMark,
                Is.EqualTo("•••"));
            Assert.That(new NatoSymbol(Affiliation.Friendly, UnitRole.Infantry, EchelonType.Brigade).EchelonMark,
                Is.EqualTo("X"));
            Assert.That(new NatoSymbol(Affiliation.Friendly, UnitRole.Infantry, EchelonType.Army).EchelonMark,
                Is.EqualTo("XXXX"));
        }

        [Test]
        public void Equality_WorksOnValueSemantics()
        {
            var a = new NatoSymbol(Affiliation.Friendly, UnitRole.Infantry, EchelonType.Company);
            var b = new NatoSymbol(Affiliation.Friendly, UnitRole.Infantry, EchelonType.Company);
            var c = new NatoSymbol(Affiliation.Hostile, UnitRole.Infantry, EchelonType.Company);

            Assert.IsTrue(a == b);
            Assert.IsTrue(a != c);
            Assert.That(a.GetHashCode(), Is.EqualTo(b.GetHashCode()));
        }

        private static string Code(Affiliation affiliation) =>
            new NatoSymbol(affiliation, UnitRole.Infantry, EchelonType.Company).ToCode();
    }
}

using System;
using MaN.Domain.Definitions;

namespace MaN.Domain.Model
{
    /// <summary>
    /// رمز NATO APP-6 / MIL-STD-2525 — تمثيل نصي مبسّط قابل للتوليد والتحليل بشكل قاطع.
    ///
    /// ⚠️ مهم: هذا ترميز نصّي *خاص بالمشروع* مستوحى من APP-6، وليس ترميز SIDC الرسمي.
    ///    صيغة SIDC الحقيقية (20 رقمًا) أكبر بكثير من احتياج الواجهة هنا.
    ///
    /// صيغة الرمز (15 خانة، تُحشى بـ '-'):
    ///   S | انتماء | إطار | مستوى (رقم) | وظيفة (حرفان) | حشو
    ///   مثال: SFG4CI---------  (سرية مشاة صديقة)
    ///         SHG6CF---------  (لواء مدفعية معادٍ)
    ///
    /// لماذا رقم للمستوى بدل I/II/X؟
    ///   العميل السابق (Roman numerals) غامض: "II" يمكن قراءته كسرية + "I" وظيفة.
    ///   الرقم يساوي قيمة <see cref="EchelonType"/> مباشرة → تحويل ذهاب/عودة بلا لبس.
    ///
    /// أما <see cref="EchelonMark"/> فهو العلامة البصرية على الرمز (نقاط/römisch) للعرض في UI.
    /// </summary>
    [Serializable]
    public readonly struct NatoSymbol : IEquatable<NatoSymbol>
    {
        public const int CodeLength = 15;
        public const char Prefix = 'S';

        public readonly Affiliation Affiliation;
        public readonly UnitRole Role;
        public readonly EchelonType Echelon;

        public NatoSymbol(Affiliation affiliation, UnitRole role, EchelonType echelon)
        {
            Affiliation = affiliation;
            Role = role;
            Echelon = echelon;
        }

        // ─────────────────────────────────────────────────────────────
        //  رموز العرض القياسية (APP-6)
        // ─────────────────────────────────────────────────────────────

        /// <summary>حرف الانتماء: F/H/N/U.</summary>
        public char AffiliationCode => Affiliation switch
        {
            Definitions.Affiliation.Friendly => 'F',
            Definitions.Affiliation.Hostile => 'H',
            Definitions.Affiliation.Neutral => 'N',
            _ => 'U'
        };

        /// <summary>حرف الإطار: G = أرضي (كل وحداتنا برية في v1).</summary>
        public char FrameCode => 'G';

        /// <summary>علامة المستوى البصرية (APP-6): نقاط للفصائل، رومانية للسرايا وما فوق.</summary>
        public string EchelonMark => Echelon switch
        {
            EchelonType.Soldier => "•",
            EchelonType.FireTeam => "••",
            EchelonType.Squad => "•••",
            EchelonType.Platoon => "•••",
            EchelonType.Company => "I",
            EchelonType.Battalion => "II",
            EchelonType.Brigade => "X",
            EchelonType.Division => "XX",
            EchelonType.Corps => "XXX",
            EchelonType.Army => "XXXX",
            _ => "?"
        };

        /// <summary>رمز الوظيفة (حرفان) — مبسّط من APP-6 function codes.</summary>
        public string FunctionCode => Role switch
        {
            UnitRole.Infantry => "CI",
            UnitRole.Mechanized => "CM",
            UnitRole.Armor => "CA",
            UnitRole.Artillery => "CF",
            UnitRole.Recon => "CR",
            UnitRole.AirDefense => "CD",
            UnitRole.Engineer => "CE",
            UnitRole.Signals => "CS",
            UnitRole.Supply => "US",
            UnitRole.Medical => "UM",
            UnitRole.Headquarters => "HQ",
            UnitRole.SpecialForces => "SF",
            UnitRole.Aviation => "AV",
            UnitRole.MilitaryPolice => "MP",
            _ => "??"
        };

        // ─────────────────────────────────────────────────────────────
        //  الترميز النصي
        // ─────────────────────────────────────────────────────────────

        /// <summary>الرقم الممثّل للمستوى في الترميز النصي (0..9).</summary>
        public char EchelonDigit => (char)('0' + (byte)Echelon);

        /// <summary>الرمز النصي الكامل (15 خانة).</summary>
        public string ToCode()
        {
            string core = string.Concat(
                Prefix,
                AffiliationCode,
                FrameCode,
                EchelonDigit,
                FunctionCode);

            return core.Length >= CodeLength
                ? core.Substring(0, CodeLength)
                : core.PadRight(CodeLength, '-');
        }

        /// <summary>يحلّل رمزًا نصيًا.</summary>
        public static bool TryParse(string code, out NatoSymbol symbol, out string error)
        {
            symbol = default;

            if (string.IsNullOrWhiteSpace(code))
            {
                error = "الرمز فارغ.";
                return false;
            }

            string trimmed = code.Trim().ToUpperInvariant();
            // الحشو '-' غير مهم، لكن نحتاج 6 خانات فعلية على الأقل
            int firstPad = trimmed.IndexOf('-');
            string core = firstPad >= 0 ? trimmed.Substring(0, firstPad) : trimmed;

            if (core.Length < 6)
            {
                error = $"الرمز قصير جدًا ({core.Length}) — المطلوب 6 خانات على الأقل.";
                return false;
            }

            if (core[0] != Prefix)
            {
                error = "الرمز يجب أن يبدأ بـ S.";
                return false;
            }

            Affiliation affiliation;
            switch (core[1])
            {
                case 'F': affiliation = Definitions.Affiliation.Friendly; break;
                case 'H': affiliation = Definitions.Affiliation.Hostile; break;
                case 'N': affiliation = Definitions.Affiliation.Neutral; break;
                case 'U': affiliation = Definitions.Affiliation.Unknown; break;
                default:
                    error = $"حرف انتماء غير معروف: {core[1]} (المدعوم F/H/N/U).";
                    return false;
            }

            char frame = core[2];
            if (frame != 'G' && frame != 'A' && frame != 'N' && frame != 'S')
            {
                error = $"إطار غير معروف: {frame} (المدعوم G/A/N/S).";
                return false;
            }

            char digit = core[3];
            if (digit < '0' || digit > '9')
            {
                error = $"خانة المستوى يجب أن تكون رقمًا 0..9، وجدنا '{digit}'.";
                return false;
            }

            var echelon = (EchelonType)(digit - '0');
            if (!Enum.IsDefined(typeof(EchelonType), echelon))
            {
                error = $"مستوى غير معرّف: {(int)echelon}.";
                return false;
            }

            string func = core.Substring(4, 2);
            UnitRole role;
            switch (func)
            {
                case "CI": role = UnitRole.Infantry; break;
                case "CM": role = UnitRole.Mechanized; break;
                case "CA": role = UnitRole.Armor; break;
                case "CF": role = UnitRole.Artillery; break;
                case "CR": role = UnitRole.Recon; break;
                case "CD": role = UnitRole.AirDefense; break;
                case "CE": role = UnitRole.Engineer; break;
                case "CS": role = UnitRole.Signals; break;
                case "US": role = UnitRole.Supply; break;
                case "UM": role = UnitRole.Medical; break;
                case "HQ": role = UnitRole.Headquarters; break;
                case "SF": role = UnitRole.SpecialForces; break;
                case "AV": role = UnitRole.Aviation; break;
                case "MP": role = UnitRole.MilitaryPolice; break;
                default:
                    error = $"رمز وظيفة غير معروف: '{func}'.";
                    return false;
            }

            symbol = new NatoSymbol(affiliation, role, echelon);
            error = null;
            return true;
        }

        /// <summary>نص عرض عربي/إنجليزي مختصر للواجهة.</summary>
        public string ToDisplayString() =>
            $"{AffiliationCode}{FrameCode} {EchelonMark} {Role}";

        // ─────────────────────────────────────────────────────────────
        //  المساواة
        // ─────────────────────────────────────────────────────────────

        public bool Equals(NatoSymbol other) =>
            Affiliation == other.Affiliation && Role == other.Role && Echelon == other.Echelon;

        public override bool Equals(object obj) => obj is NatoSymbol other && Equals(other);

        public override int GetHashCode() => HashCode.Combine((int)Affiliation, (int)Role, (int)Echelon);

        public override string ToString() => ToCode();

        public static bool operator ==(NatoSymbol a, NatoSymbol b) => a.Equals(b);
        public static bool operator !=(NatoSymbol a, NatoSymbol b) => !a.Equals(b);
    }
}

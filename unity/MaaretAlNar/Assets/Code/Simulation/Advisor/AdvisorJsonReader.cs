using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace MaN.Simulation.Advisor
{
    /// <summary>
    /// محلّل JSON صغير **يكتبه هذا المشروع**، بلا Newtonsoft.
    ///
    /// **لماذا نكتب محلّلًا؟** لأن <c>MaN.Simulation</c> هي التجميعة التي
    /// يجب أن تبقى بلا تبعيات محرر (ADR-027). Newtonsoft متاح في
    /// <c>MaN.Map</c> و<c>MaN.Domain</c> لكن إضافته إلى المحاكاة تنقل
    /// معه تبعية لا لزوم لها — والمحاكاة لا تحتاج إلا قراءة كائنات
    /// محدودة الشكل.
    ///
    /// **الحد المقبول:** يدعم JSON اعتياديًا (كائنات، مصفوفات، نصوص،
    /// أرقام، منطقي، null) بلا تعليقات ولا فواصل زائدة (اللذان لا ينتجهما
    /// أي نموذج لغوي بشكل موثوق أصلًا). لا يحاول أن يكون محلّلًا عامًا
    /// كاملًا — بل **يقرأ عقد المستشار فقط**.
    ///
    /// **الأمان:** لا تنفيذ، لا eval، لا انعكاس. المحلّل يقرأ نصًا ويبني
    /// قيمًا. أعلى خطر ممكن هو استثناء تحليل، وهو مُعالَج ومُغلَّف.
    /// </summary>
    public static class AdvisorJsonReader
    {
        /// <summary>قيمة JSON مُحلَّلة (شجرة).</summary>
        public abstract class Value
        {
            /// <summary>يقرأ ككائن.</summary>
            public virtual JsonObject AsObject() => throw new FormatException("العقدة ليست كائنًا.");

            /// <summary>يقرأ كمصفوفة.</summary>
            public virtual JsonArray AsArray() => throw new FormatException("العقدة ليست مصفوفة.");

            /// <summary>يقرأ كنص.</summary>
            public virtual string AsString() => throw new FormatException("العقدة ليست نصًا.");

            /// <summary>يقرأ كرقم (double).</summary>
            public virtual double AsNumber() => throw new FormatException("العقدة ليست رقمًا.");

            /// <summary>يقرأ كمنطقي.</summary>
            public virtual bool AsBool() => throw new FormatException("العقدة ليست منطقيًا.");

            /// <summary>هل القيمة null؟</summary>
            public virtual bool IsNull => false;
        }

        /// <summary>null.</summary>
        public sealed class JsonNull : Value
        {
            /// <summary>المثيل الوحيد.</summary>
            public static readonly JsonNull Instance = new();

            /// <inheritdoc/>
            public override bool IsNull => true;
        }

        /// <summary>نص.</summary>
        public sealed class JsonString : Value
        {
            /// <summary>القيمة.</summary>
            public readonly string Text;

            /// <summary>ينشئ نصًا.</summary>
            public JsonString(string text) => Text = text;

            /// <inheritdoc/>
            public override string AsString() => Text;
        }

        /// <summary>رقم.</summary>
        public sealed class JsonNumber : Value
        {
            /// <summary>القيمة.</summary>
            public readonly double Number;

            /// <summary>هل هو عدد صحيح؟</summary>
            public readonly bool IsInteger;

            /// <summary>ينشئ رقمًا.</summary>
            public JsonNumber(double number, bool isInteger)
            {
                Number = number;
                IsInteger = isInteger;
            }

            /// <inheritdoc/>
            public override double AsNumber() => Number;
        }

        /// <summary>منطقي.</summary>
        public sealed class JsonBool : Value
        {
            /// <summary>القيمة.</summary>
            public readonly bool Bool;

            /// <summary>ينشئ منطقيًا.</summary>
            public JsonBool(bool value) => Bool = value;

            /// <inheritdoc/>
            public override bool AsBool() => Bool;
        }

        /// <summary>كائن (مفاتيح → قيم).</summary>
        public sealed class JsonObject : Value
        {
            private readonly Dictionary<string, Value> _members =
                new(StringComparer.Ordinal);

            /// <summary>أسماء المفاتيح.</summary>
            public IEnumerable<string> Keys => _members.Keys;

            /// <summary>عدد المفاتيح.</summary>
            public int Count => _members.Count;

            /// <summary>يضيف عضوًا (المفتاح المكرَّر يُستبدل).</summary>
            public void Add(string key, Value value) => _members[key] = value;

            /// <summary>يقرأ عضوًا أو null.</summary>
            public Value Get(string key) =>
                _members.TryGetValue(key, out Value v) ? v : null;

            /// <summary>هل المفتاح موجود؟</summary>
            public bool Has(string key) => _members.ContainsKey(key);

            /// <inheritdoc/>
            public override JsonObject AsObject() => this;
        }

        /// <summary>مصفوفة.</summary>
        public sealed class JsonArray : Value
        {
            /// <summary>العناصر.</summary>
            public readonly List<Value> Items = new();

            /// <summary>عدد العناصر.</summary>
            public int Count => Items.Count;

            /// <summary>يقرأ عنصرًا.</summary>
            public Value this[int index] => Items[index];

            /// <inheritdoc/>
            public override JsonArray AsArray() => this;
        }

        /// <summary>
        /// يحلّل نصًا إلى شجرة JSON.
        /// </summary>
        /// <exception cref="FormatException">عند نص غير صالح.</exception>
        public static Value Parse(string text)
        {
            if (text == null) throw new FormatException("النص null.");

            int index = 0;
            SkipWhitespace(text, ref index);

            if (index >= text.Length)
                throw new FormatException("النص فارغ.");

            Value value = ParseValue(text, ref index);

            SkipWhitespace(text, ref index);

            if (index < text.Length)
                throw new FormatException(
                    $"محتوى زائد بعد القيمة عند الموضع {index}.");

            return value;
        }

        private static Value ParseValue(string text, ref int index)
        {
            SkipWhitespace(text, ref index);

            if (index >= text.Length)
                throw new FormatException("انتهى النص قبل اكتمال قيمة.");

            char c = text[index];

            return c switch
            {
                '{' => ParseObject(text, ref index),
                '[' => ParseArray(text, ref index),
                '"' => new JsonString(ParseString(text, ref index)),
                't' => ParseLiteral(text, ref index, "true", new JsonBool(true)),
                'f' => ParseLiteral(text, ref index, "false", new JsonBool(false)),
                'n' => ParseLiteral(text, ref index, "null", JsonNull.Instance),
                _ when c == '-' || char.IsDigit(c) => ParseNumber(text, ref index),
                _ => throw new FormatException(
                    $"حرف غير متوقع '{c}' عند الموضع {index}.")
            };
        }

        private static Value ParseLiteral(string text, ref int index, string literal, Value value)
        {
            if (index + literal.Length > text.Length ||
                string.CompareOrdinal(text, index, literal, 0, literal.Length) != 0)
            {
                throw new FormatException(
                    $"قيمة حرفية غير صالحة عند الموضع {index} (المتوقع '{literal}').");
            }

            index += literal.Length;
            return value;
        }

        private static JsonObject ParseObject(string text, ref int index)
        {
            index++;   // {

            var obj = new JsonObject();
            SkipWhitespace(text, ref index);

            if (index < text.Length && text[index] == '}')
            {
                index++;
                return obj;
            }

            while (true)
            {
                SkipWhitespace(text, ref index);

                if (index >= text.Length || text[index] != '"')
                    throw new FormatException(
                        $"مفتاح غير نصي عند الموضع {index}.");

                string key = ParseString(text, ref index);

                SkipWhitespace(text, ref index);

                if (index >= text.Length || text[index] != ':')
                    throw new FormatException(
                        $"':' مفقودة بعد المفتاح '{key}' عند الموضع {index}.");

                index++;

                Value value = ParseValue(text, ref index);
                obj.Add(key, value);

                SkipWhitespace(text, ref index);

                if (index >= text.Length)
                    throw new FormatException("انتهى النص داخل كائن.");

                if (text[index] == '}')
                {
                    index++;
                    return obj;
                }

                if (text[index] != ',')
                    throw new FormatException(
                        $"',' أو '}}' متوقعة عند الموضع {index}.");

                index++;
            }
        }

        private static JsonArray ParseArray(string text, ref int index)
        {
            index++;   // [

            var array = new JsonArray();
            SkipWhitespace(text, ref index);

            if (index < text.Length && text[index] == ']')
            {
                index++;
                return array;
            }

            while (true)
            {
                Value value = ParseValue(text, ref index);
                array.Items.Add(value);

                SkipWhitespace(text, ref index);

                if (index >= text.Length)
                    throw new FormatException("انتهى النص داخل مصفوفة.");

                if (text[index] == ']')
                {
                    index++;
                    return array;
                }

                if (text[index] != ',')
                    throw new FormatException(
                        $"',' أو ']' متوقعة عند الموضع {index}.");

                index++;
            }
        }

        private static string ParseString(string text, ref int index)
        {
            index++;   // "

            var builder = new StringBuilder(32);

            while (index < text.Length)
            {
                char c = text[index++];

                if (c == '"') return builder.ToString();

                if (c != '\\')
                {
                    // JSON يمنع محارف التحكم الخام (أقل من 0x20) داخل النصوص
                    // — يجب أن تكون مُهرَّبة (\n لا سطر فعلي). هذا هو الخطأ
                    // الأكثر شيوعًا في ردود النماذج اللغوية، والرفض هنا
                    // يعني أن الرد يُرفض بوضوح بدل أن يُقرأ مختلفًا عما
                    // يقرأه أي محلّل آخر.
                    if (c < ' ')
                    {
                        throw new FormatException(
                            $"محرف تحكم خام (0x{(int)c:X2}) داخل نص عند الموضع {index - 1}.");
                    }

                    builder.Append(c);
                    continue;
                }

                if (index >= text.Length)
                    throw new FormatException("تسلسل هروب غير مكتمل.");

                char escape = text[index++];

                builder.Append(escape switch
                {
                    '"' => '"',
                    '\\' => '\\',
                    '/' => '/',
                    'b' => '\b',
                    'f' => '\f',
                    'n' => '\n',
                    'r' => '\r',
                    't' => '\t',
                    'u' => ParseUnicodeEscape(text, ref index),
                    _ => throw new FormatException($"هروب غير معروف '\\{escape}'.")
                });
            }

            throw new FormatException("نص غير مغلق.");
        }

        private static char ParseUnicodeEscape(string text, ref int index)
        {
            if (index + 4 > text.Length)
                throw new FormatException("تسلسل \\u غير مكتمل.");

            string hex = text.Substring(index, 4);

            if (!ushort.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture,
                    out ushort code))
            {
                throw new FormatException($"تسلسل \\u غير صالح: '{hex}'.");
            }

            index += 4;
            return (char)code;
        }

        private static JsonNumber ParseNumber(string text, ref int index)
        {
            int start = index;
            bool isInteger = true;

            if (index < text.Length && text[index] == '-') index++;

            // JSON يمنع الأصفار البادئة: "01" غير صالح (بينما "0" و"0.5" صالحان).
            // التسامح هنا يعني قبول نصوص لا ينتجها أي منتج JSON — ولا سبب
            // لقبولها. الرفض يجعل سلوكنا مطابقًا لـ json.loads تمامًا.
            if (index < text.Length && text[index] == '0')
            {
                index++;

                if (index < text.Length && char.IsDigit(text[index]))
                    throw new FormatException(
                        $"صفر بادئ غير صالح في رقم عند الموضع {start}.");
            }
            else
            {
                while (index < text.Length && char.IsDigit(text[index])) index++;
            }

            if (index < text.Length && text[index] == '.')
            {
                isInteger = false;
                index++;

                // JSON يطلب رقمًا واحدًا على الأقل بعد النقطة: "2." غير صالح
                // (بينما "2.0" صالح). قبول "2." كان يمرّر نصًا لا يفهمه
                // أي طرف آخر في السلسلة.
                int fractionStart = index;

                while (index < text.Length && char.IsDigit(text[index])) index++;

                if (index == fractionStart)
                    throw new FormatException(
                        $"نقطة عشرية بلا أرقام عند الموضع {start}.");
            }

            if (index < text.Length && (text[index] == 'e' || text[index] == 'E'))
            {
                isInteger = false;
                index++;

                if (index < text.Length && (text[index] == '+' || text[index] == '-'))
                    index++;

                int exponentStart = index;

                while (index < text.Length && char.IsDigit(text[index])) index++;

                if (index == exponentStart)
                    throw new FormatException(
                        $"أس بلا أرقام عند الموضع {start}.");
            }

            // يجب أن يكون هناك رقم واحد على الأقل في الجزء الصحيح.
            if (index == start || (index == start + 1 && text[start] == '-'))
                throw new FormatException($"رقم غير صالح عند الموضع {start}.");

            string numberText = text.Substring(start, index - start);

            if (!double.TryParse(numberText, NumberStyles.Float,
                    CultureInfo.InvariantCulture, out double value))
            {
                throw new FormatException($"رقم غير صالح: '{numberText}'.");
            }

            return new JsonNumber(value, isInteger);
        }

        private static void SkipWhitespace(string text, ref int index)
        {
            while (index < text.Length && char.IsWhiteSpace(text[index])) index++;
        }
    }
}

// CLR2-safe manual UTF-8 JSON protocol. No JavaScriptSerializer/System.Web.
using System;
using System.Collections;
using System.Globalization;
using System.Text;

namespace MagickaFirstPerson
{
    internal static class SemanticProtocol
    {
        internal const int Protocol = 1;
        internal const int MaxMessageBytes = 1024 * 1024;
        private const int MaxContainerDepth = 24;

        private static readonly UTF8Encoding StrictUtf8 = new UTF8Encoding(false, true);

        internal static bool IsHexToken(string token)
        {
            if (token == null || token.Length < 32 || (token.Length & 1) != 0) return false;
            for (int i = 0; i < token.Length; ++i)
            {
                char c = token[i];
                if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') ||
                    (c >= 'A' && c <= 'F'))) return false;
            }
            return true;
        }

        internal static string Number(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value)) return "null";
            return value.ToString("R", CultureInfo.InvariantCulture);
        }

        internal static string Serialize(object value)
        {
            StringBuilder output = new StringBuilder(512);
            WriteValue(output, value, 0);
            return output.ToString();
        }

        private static void WriteValue(StringBuilder output, object value, int depth)
        {
            if (value == null) { output.Append("null"); return; }
            if (value is bool) { output.Append((bool)value ? "true" : "false"); return; }
            if (value is string) { WriteString(output, (string)value); return; }
            if (value is int) { output.Append(((int)value).ToString(CultureInfo.InvariantCulture)); return; }
            if (value is long) { output.Append(((long)value).ToString(CultureInfo.InvariantCulture)); return; }
            if (value is byte) { output.Append(((byte)value).ToString(CultureInfo.InvariantCulture)); return; }
            if (value is float) { output.Append(Number((float)value)); return; }
            if (value is double) { output.Append(Number((double)value)); return; }
            if (value is Enum) { WriteString(output, value.ToString()); return; }
            IDictionary dictionary = value as IDictionary;
            if (dictionary != null)
            {
                if (depth >= MaxContainerDepth) throw new InvalidOperationException("JSON nesting too deep");
                output.Append('{');
                bool first = true;
                foreach (DictionaryEntry item in dictionary)
                {
                    if (item.Key == null) throw new InvalidOperationException("JSON object key is null");
                    if (!first) output.Append(',');
                    first = false;
                    WriteString(output, Convert.ToString(item.Key, CultureInfo.InvariantCulture));
                    output.Append(':');
                    WriteValue(output, item.Value, depth + 1);
                }
                output.Append('}');
                return;
            }
            IEnumerable sequence = value as IEnumerable;
            if (sequence != null && !(value is string))
            {
                if (depth >= MaxContainerDepth) throw new InvalidOperationException("JSON nesting too deep");
                output.Append('[');
                bool first = true;
                foreach (object item in sequence)
                {
                    if (!first) output.Append(',');
                    first = false;
                    WriteValue(output, item, depth + 1);
                }
                output.Append(']');
                return;
            }
            // Native vectors are exposed as dictionaries by the bridge. Refuse
            // accidental ToString() JSON instead of silently changing the API.
            throw new InvalidOperationException("Unsupported JSON value: " + value.GetType().FullName);
        }

        private static void WriteString(StringBuilder output, string value)
        {
            output.Append('"');
            for (int i = 0; i < value.Length; ++i)
            {
                char c = value[i];
                switch (c)
                {
                    case '"': output.Append("\\\""); break;
                    case '\\': output.Append("\\\\"); break;
                    case '\b': output.Append("\\b"); break;
                    case '\f': output.Append("\\f"); break;
                    case '\n': output.Append("\\n"); break;
                    case '\r': output.Append("\\r"); break;
                    case '\t': output.Append("\\t"); break;
                    default:
                        if (c < 0x20 || (c >= 0xd800 && c <= 0xdfff) ||
                            c == 0x2028 || c == 0x2029)
                            output.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else output.Append(c);
                        break;
                }
            }
            output.Append('"');
        }

        internal static object Parse(string text)
        {
            if (text == null) throw new FormatException("JSON is null");
            int index = 0;
            object value = ParseValue(text, ref index, 0);
            SkipSpace(text, ref index);
            if (index != text.Length) throw new FormatException("Trailing JSON data at " + index);
            return value;
        }

        private static object ParseValue(string text, ref int index, int depth)
        {
            SkipSpace(text, ref index);
            if (index >= text.Length) throw new FormatException("Unexpected end of JSON");
            char c = text[index];
            if (c == '{' || c == '[')
            {
                if (depth >= MaxContainerDepth) throw new FormatException("JSON nesting too deep");
                if (c == '{') return ParseObject(text, ref index, depth + 1);
                return ParseArray(text, ref index, depth + 1);
            }
            if (c == '"')
            {
                string s = ParseString(text, ref index);
                return s;
            }
            if (c == 't') { Literal(text, ref index, "true"); return true; }
            if (c == 'f') { Literal(text, ref index, "false"); return false; }
            if (c == 'n') { Literal(text, ref index, "null"); return null; }
            if (c == '-' || (c >= '0' && c <= '9')) return ParseNumber(text, ref index);
            throw new FormatException("Unexpected JSON character at " + index);
        }

        private static Hashtable ParseObject(string text, ref int index, int depth)
        {
            ++index;
            Hashtable result = new Hashtable(StringComparer.Ordinal);
            SkipSpace(text, ref index);
            if (Take(text, ref index, '}')) return result;
            while (true)
            {
                SkipSpace(text, ref index);
                if (index >= text.Length || text[index] != '"')
                    throw new FormatException("Expected JSON object key at " + index);
                string key = ParseString(text, ref index);
                if (result.ContainsKey(key)) throw new FormatException("Duplicate JSON key: " + key);
                SkipSpace(text, ref index);
                if (!Take(text, ref index, ':')) throw new FormatException("Expected ':' at " + index);
                result[key] = ParseValue(text, ref index, depth);
                SkipSpace(text, ref index);
                if (Take(text, ref index, '}')) return result;
                if (!Take(text, ref index, ',')) throw new FormatException("Expected ',' at " + index);
            }
        }

        private static ArrayList ParseArray(string text, ref int index, int depth)
        {
            ++index;
            ArrayList result = new ArrayList();
            SkipSpace(text, ref index);
            if (Take(text, ref index, ']')) return result;
            while (true)
            {
                result.Add(ParseValue(text, ref index, depth));
                SkipSpace(text, ref index);
                if (Take(text, ref index, ']')) return result;
                if (!Take(text, ref index, ',')) throw new FormatException("Expected ',' at " + index);
            }
        }

        private static string ParseString(string text, ref int index)
        {
            ++index; // opening quote
            StringBuilder value = new StringBuilder();
            while (index < text.Length)
            {
                char c = text[index++];
                if (c == '"') return value.ToString();
                if (c < 0x20) throw new FormatException("Unescaped control character in JSON");
                if (c != '\\')
                {
                    if (c >= 0xd800 && c <= 0xdbff)
                    {
                        if (index >= text.Length || text[index] < 0xdc00 || text[index] > 0xdfff)
                            throw new FormatException("Unpaired JSON high surrogate");
                        value.Append(c).Append(text[index++]);
                    }
                    else if (c >= 0xdc00 && c <= 0xdfff)
                        throw new FormatException("Unpaired JSON low surrogate");
                    else value.Append(c);
                    continue;
                }
                if (index >= text.Length) break;
                c = text[index++];
                switch (c)
                {
                    case '"': value.Append('"'); break;
                    case '\\': value.Append('\\'); break;
                    case '/': value.Append('/'); break;
                    case 'b': value.Append('\b'); break;
                    case 'f': value.Append('\f'); break;
                    case 'n': value.Append('\n'); break;
                    case 'r': value.Append('\r'); break;
                    case 't': value.Append('\t'); break;
                    case 'u':
                        if (index + 4 > text.Length) throw new FormatException("Incomplete JSON unicode escape");
                        int code = 0;
                        for (int n = 0; n < 4; ++n)
                        {
                            int digit = Hex(text[index++]);
                            if (digit < 0) throw new FormatException("Invalid JSON unicode escape");
                            code = code * 16 + digit;
                        }
                        // Reject unpaired UTF-16 surrogates; all strings crossing
                        // the pipe must be valid Unicode scalar sequences.
                        if (code >= 0xd800 && code <= 0xdbff)
                        {
                            if (index + 6 > text.Length || text[index] != '\\' || text[index + 1] != 'u')
                                throw new FormatException("Unpaired JSON high surrogate");
                            index += 2;
                            int low = 0;
                            for (int n = 0; n < 4; ++n)
                            {
                                int digit = Hex(text[index++]);
                                if (digit < 0) throw new FormatException("Invalid JSON low surrogate");
                                low = low * 16 + digit;
                            }
                            if (low < 0xdc00 || low > 0xdfff) throw new FormatException("Invalid JSON low surrogate");
                            value.Append(char.ConvertFromUtf32(0x10000 + ((code - 0xd800) << 10) + low - 0xdc00));
                        }
                        else if (code >= 0xdc00 && code <= 0xdfff)
                            throw new FormatException("Unpaired JSON low surrogate");
                        else value.Append((char)code);
                        break;
                    default: throw new FormatException("Invalid JSON escape");
                }
            }
            throw new FormatException("Unterminated JSON string");
        }

        private static int Hex(char c)
        {
            if (c >= '0' && c <= '9') return c - '0';
            if (c >= 'a' && c <= 'f') return c - 'a' + 10;
            if (c >= 'A' && c <= 'F') return c - 'A' + 10;
            return -1;
        }

        private static object ParseNumber(string text, ref int index)
        {
            int start = index;
            if (text[index] == '-') ++index;
            if (index >= text.Length) throw new FormatException("Incomplete number");
            if (text[index] == '0') ++index;
            else
            {
                if (text[index] < '1' || text[index] > '9') throw new FormatException("Invalid number");
                while (index < text.Length && text[index] >= '0' && text[index] <= '9') ++index;
            }
            bool integral = true;
            if (index < text.Length && text[index] == '.')
            {
                integral = false;
                ++index;
                int digits = index;
                while (index < text.Length && text[index] >= '0' && text[index] <= '9') ++index;
                if (index == digits) throw new FormatException("Missing fractional digits");
            }
            if (index < text.Length && (text[index] == 'e' || text[index] == 'E'))
            {
                integral = false;
                ++index;
                if (index < text.Length && (text[index] == '+' || text[index] == '-')) ++index;
                int digits = index;
                while (index < text.Length && text[index] >= '0' && text[index] <= '9') ++index;
                if (index == digits) throw new FormatException("Missing exponent digits");
            }
            string number = text.Substring(start, index - start);
            if (integral)
            {
                try { return long.Parse(number, NumberStyles.Integer, CultureInfo.InvariantCulture); }
                catch (OverflowException) { throw new FormatException("JSON integer is too large"); }
            }
            try { return double.Parse(number, NumberStyles.Float, CultureInfo.InvariantCulture); }
            catch (OverflowException) { throw new FormatException("JSON number is too large"); }
        }

        private static void SkipSpace(string text, ref int index)
        {
            while (index < text.Length && (text[index] == ' ' || text[index] == '\t' ||
                text[index] == '\r' || text[index] == '\n')) ++index;
        }

        private static bool Take(string text, ref int index, char expected)
        {
            if (index < text.Length && text[index] == expected) { ++index; return true; }
            return false;
        }

        private static void Literal(string text, ref int index, string literal)
        {
            if (index + literal.Length > text.Length ||
                string.CompareOrdinal(text, index, literal, 0, literal.Length) != 0)
                throw new FormatException("Invalid JSON literal at " + index);
            index += literal.Length;
        }

        internal static byte[] ResponseBytes(string json)
        {
            byte[] bytes = StrictUtf8.GetBytes(json + "\n");
            if (bytes.Length > MaxMessageBytes) throw new InvalidOperationException("Response exceeds 1 MiB");
            return bytes;
        }
    }
}

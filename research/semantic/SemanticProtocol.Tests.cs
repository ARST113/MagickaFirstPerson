// Offline CLR2 regression harness for src/SemanticProtocol.cs.
// Compile together with SemanticProtocol.cs; do not reference game assemblies.
using System;
using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Text;
using MagickaFirstPerson;

internal static class SemanticProtocolTests
{
    private delegate void TestBody();

    private static int passed;
    private static int failed;
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
    private static readonly UTF8Encoding ExpectedUtf8 = new UTF8Encoding(false, true);

    private static int Main()
    {
        Console.WriteLine("SemanticProtocol CLR2 regression harness");
        Console.WriteLine("CLR=" + Environment.Version + "; IntPtr.Size=" + IntPtr.Size);

        TestRuntimeAndStrictUtf8();
        TestDuplicateKeys();
        TestSurrogates();
        TestFiniteNumbers();
        TestIntegerOverflow();
        TestDepthLimit();
        TestTrailingDataAndSyntax();
        TestControlCharacters();
        TestEscaping();
        TestRoundtripCollections();
        TestResponseBytes();
        TestTokens();

        Console.WriteLine("RESULT: " + passed + " passed, " + failed + " failed");
        if (failed != 0) Environment.ExitCode = 1;
        return failed == 0 ? 0 : 1;
    }

    private static void TestRuntimeAndStrictUtf8()
    {
        Run("runtime is CLR2 x86", delegate
        {
            Check(Environment.Version.Major == 2, "Expected CLR 2, got " + Environment.Version);
            Check(IntPtr.Size == 4, "Expected x86, got pointer size " + IntPtr.Size);
        });

        Run("strict UTF-8 accepts valid scalars and has no BOM", delegate
        {
            UTF8Encoding encoding = GetStrictUtf8();
            string text = "\u00e9\u20ac\ud83d\ude00";
            byte[] expected = new byte[] { 0xc3, 0xa9, 0xe2, 0x82, 0xac, 0xf0, 0x9f, 0x98, 0x80 };
            Equal(BitConverter.ToString(expected), BitConverter.ToString(encoding.GetBytes(text)), "UTF-8 bytes");
            Equal(text, encoding.GetString(expected), "UTF-8 decode");
            Equal(0, encoding.GetPreamble().Length, "UTF-8 preamble length");
        });

        Run("strict UTF-8 rejects malformed byte sequences", delegate
        {
            UTF8Encoding encoding = GetStrictUtf8();
            RejectUtf8(encoding, new byte[] { 0x80 });
            RejectUtf8(encoding, new byte[] { 0xc0, 0xaf });
            RejectUtf8(encoding, new byte[] { 0xe2, 0x82 });
            RejectUtf8(encoding, new byte[] { 0xed, 0xa0, 0x80 });
            RejectUtf8(encoding, new byte[] { 0xf4, 0x90, 0x80, 0x80 });
            RejectUtf8(encoding, new byte[] { 0xff });
        });

        Run("ResponseBytes rejects raw unpaired surrogates", delegate
        {
            Expect<EncoderFallbackException>(delegate { SemanticProtocol.ResponseBytes("\ud800"); },
                "raw high surrogate; input=UTF-16 [D800]");
            Expect<EncoderFallbackException>(delegate { SemanticProtocol.ResponseBytes("\udc00"); },
                "raw low surrogate; input=UTF-16 [DC00]");
        });

        Run("ResponseBytes encodes a valid surrogate pair as four UTF-8 bytes", delegate
        {
            byte[] bytes = SemanticProtocol.ResponseBytes("\ud83d\ude00");
            Equal(BitConverter.ToString(new byte[] { 0xf0, 0x9f, 0x98, 0x80, 0x0a }),
                BitConverter.ToString(bytes), "surrogate pair response");
        });
    }

    private static void TestDuplicateKeys()
    {
        Run("duplicate exact key is rejected", delegate
        {
            RejectParse("{\"a\":1,\"a\":2}", "duplicate exact key");
        });

        Run("duplicate escaped-equivalent key is rejected", delegate
        {
            RejectParse("{\"a\":1,\"\\u0061\":2}", "duplicate escaped key");
            RejectParse("{\"\\u0061\":1,\"a\":2}", "duplicate escaped key reversed");
        });

        Run("duplicate surrogate-equivalent key is rejected", delegate
        {
            RejectParse("{\"\\uD83D\\uDE00\":1,\"\ud83d\ude00\":2}", "duplicate surrogate key");
        });

        Run("nested duplicate key is rejected", delegate
        {
            RejectParse("{\"outer\":{\"x\":1,\"x\":2}}", "nested duplicate key");
        });

        Run("case-distinct keys remain distinct", delegate
        {
            Hashtable value = (Hashtable)SemanticProtocol.Parse("{\"A\":1,\"a\":2}");
            Equal(2, value.Count, "case-distinct key count");
            Equal((long)1, value["A"], "uppercase value");
            Equal((long)2, value["a"], "lowercase value");
        });
    }

    private static void TestSurrogates()
    {
        Run("escaped surrogate pairs decode to scalar values", delegate
        {
            Equal(char.ConvertFromUtf32(0x10000), (string)SemanticProtocol.Parse("\"\\uD800\\uDC00\""), "U+10000");
            Equal(char.ConvertFromUtf32(0x1f600), (string)SemanticProtocol.Parse("\"\\uD83D\\uDE00\""), "U+1F600");
            Equal(char.ConvertFromUtf32(0x10ffff), (string)SemanticProtocol.Parse("\"\\uDBFF\\uDFFF\""), "U+10FFFF");
        });

        Run("raw valid surrogate pair is accepted", delegate
        {
            Equal(char.ConvertFromUtf32(0x1f600), (string)SemanticProtocol.Parse("\"\ud83d\ude00\""), "raw pair");
        });

        Run("non-surrogate boundaries are accepted", delegate
        {
            Equal("\ud7ff", (string)SemanticProtocol.Parse("\"\\uD7FF\""), "D7FF");
            Equal("\ue000", (string)SemanticProtocol.Parse("\"\\uE000\""), "E000");
        });

        Run("escaped unpaired high surrogate is rejected", delegate
        {
            RejectParse("\"\\uD800\"", "unpaired escaped high surrogate");
            RejectParse("\"\\uD800x\"", "high surrogate followed by BMP");
            RejectParse("\"\\uD800\\u0041\"", "high surrogate followed by escaped BMP");
            RejectParse("\"\\uD800\\uD800\"", "two high surrogates");
        });

        Run("escaped unpaired low surrogate is rejected", delegate
        {
            RejectParse("\"\\uDC00\"", "unpaired escaped low surrogate");
            RejectParse("\"\\uDFFF\"", "unpaired escaped low surrogate maximum");
        });

        Run("escaped high surrogate cannot consume a raw low surrogate", delegate
        {
            RejectParse("\"\\uD800\udc00\"", "escaped high plus raw low");
        });

        Run("raw unpaired high surrogate is rejected", delegate
        {
            RejectParse("\"\ud800\"", "raw unpaired high surrogate");
        });

        Run("raw unpaired low surrogate is rejected", delegate
        {
            RejectParse("\"\udc00\"", "raw unpaired low surrogate");
        });

        Run("Serialize escapes both halves of a valid surrogate pair", delegate
        {
            Equal("\"\\ud83d\\ude00\"", SemanticProtocol.Serialize("\ud83d\ude00"), "serialized pair");
            Equal("\ud83d\ude00", (string)SemanticProtocol.Parse(SemanticProtocol.Serialize("\ud83d\ude00")), "pair roundtrip");
        });
    }

    private static void TestFiniteNumbers()
    {
        Run("NaN and infinities serialize as null", delegate
        {
            Equal("null", SemanticProtocol.Number(double.NaN), "Number(NaN)");
            Equal("null", SemanticProtocol.Number(double.PositiveInfinity), "Number(+Infinity)");
            Equal("null", SemanticProtocol.Number(double.NegativeInfinity), "Number(-Infinity)");
            Equal("null", SemanticProtocol.Serialize(double.NaN), "Serialize(NaN)");
            Equal("null", SemanticProtocol.Serialize(float.PositiveInfinity), "Serialize(float +Infinity)");
        });

        Run("representative finite doubles roundtrip exactly", delegate
        {
            CheckFiniteRoundtrip(0.0);
            CheckFiniteRoundtrip(-0.0);
            CheckFiniteRoundtrip(1.25);
            CheckFiniteRoundtrip(-123456.789);
            CheckFiniteRoundtrip(double.Epsilon);
            CheckFiniteRoundtrip(double.MaxValue);
            CheckFiniteRoundtrip(double.MinValue);
        });

        Run("representative finite floats roundtrip exactly", delegate
        {
            CheckFiniteRoundtrip((double)float.Epsilon);
            CheckFiniteRoundtrip((double)float.MaxValue);
            CheckFiniteRoundtrip((double)float.MinValue);
            CheckFiniteRoundtrip(1.5f);
        });

        Run("overflowing JSON fractions and exponents are rejected", delegate
        {
            RejectParse("1e309", "positive exponent overflow");
            RejectParse("-1e309", "negative exponent overflow");
            RejectParse("1E+9999", "large exponent overflow");
        });

        Run("non-finite JSON literals are rejected", delegate
        {
            RejectParse("NaN", "NaN literal");
            RejectParse("Infinity", "Infinity literal");
            RejectParse("-Infinity", "negative Infinity literal");
        });

        Run("number formatting is culture invariant", delegate
        {
            CultureInfo previous = System.Threading.Thread.CurrentThread.CurrentCulture;
            try
            {
                System.Threading.Thread.CurrentThread.CurrentCulture = new CultureInfo("fr-FR");
                Equal("1.25", SemanticProtocol.Number(1.25), "invariant Number");
                Equal("1.25", SemanticProtocol.Serialize(1.25), "invariant Serialize");
                Equal(1.25, (double)SemanticProtocol.Parse("1.25"), "invariant Parse");
            }
            finally
            {
                System.Threading.Thread.CurrentThread.CurrentCulture = previous;
            }
        });
    }

    private static void TestIntegerOverflow()
    {
        Run("Int64 boundaries are accepted", delegate
        {
            Equal((long)0, SemanticProtocol.Parse("0"), "zero");
            Equal((long)0, SemanticProtocol.Parse("-0"), "negative zero");
            Equal(long.MaxValue, SemanticProtocol.Parse("9223372036854775807"), "Int64.MaxValue");
            Equal(long.MinValue, SemanticProtocol.Parse("-9223372036854775808"), "Int64.MinValue");
        });

        Run("positive and negative Int64 overflow are FormatException", delegate
        {
            RejectParse("9223372036854775808", "positive Int64 overflow");
            RejectParse("-9223372036854775809", "negative Int64 overflow");
            RejectParse("18446744073709551615", "UInt64.MaxValue is outside protocol integers");
        });

        Run("very long integer is rejected without leaking OverflowException", delegate
        {
            RejectParse(new string('9', 512), "512-digit integer");
        });

        Run("integer grammar rejects leading zeros and plus sign", delegate
        {
            RejectParse("00", "double zero");
            RejectParse("01", "leading zero");
            RejectParse("-01", "negative leading zero");
            RejectParse("+1", "leading plus");
            RejectParse("-", "minus only");
        });

        Run("integral primitive values use invariant JSON numbers", delegate
        {
            Equal("-2147483648", SemanticProtocol.Serialize(int.MinValue), "Int32.MinValue");
            Equal("9223372036854775807", SemanticProtocol.Serialize(long.MaxValue), "Int64.MaxValue");
            Equal("255", SemanticProtocol.Serialize((byte)255), "Byte.MaxValue");
        });
    }

    private static void TestDepthLimit()
    {
        Run("Parse accepts 24 nested arrays around a scalar", delegate
        {
            object value = SemanticProtocol.Parse(NestedArrayJson(24, "0"));
            for (int i = 0; i < 24; ++i) value = ((IList)value)[0];
            Equal((long)0, value, "24 arrays");
        });

        Run("Parse rejects 25 nested arrays around a scalar", delegate
        {
            RejectParse(NestedArrayJson(25, "0"), "25 arrays around scalar");
        });

        Run("Parse accepts 24 nested objects around a scalar", delegate
        {
            object value = SemanticProtocol.Parse(NestedObjectJson(24, "0"));
            for (int i = 0; i < 24; ++i) value = GetOnlyValue(value);
            Equal((long)0, value, "24 objects");
        });

        Run("Parse rejects 25 nested objects around a scalar", delegate
        {
            RejectParse(NestedObjectJson(25, "0"), "25 objects around scalar");
        });

        Run("Parse depth limit includes an empty innermost array", delegate
        {
            SemanticProtocol.Parse(NestedArrayJson(23, "[]"));
            RejectParse(NestedArrayJson(24, "[]"), "25 total arrays with empty innermost array");
        });

        Run("Parse depth limit includes an empty innermost object", delegate
        {
            SemanticProtocol.Parse(NestedObjectJson(23, "{}"));
            RejectParse(NestedObjectJson(24, "{}"), "25 total objects with empty innermost object");
        });

        Run("Serialize accepts 24 nested ArrayLists around a scalar", delegate
        {
            Equal(NestedArrayJson(24, "0"), SemanticProtocol.Serialize(NestedArrays(24, 0)), "24 ArrayLists");
        });

        Run("Serialize rejects 25 nested ArrayLists around a scalar", delegate
        {
            Expect<InvalidOperationException>(delegate { SemanticProtocol.Serialize(NestedArrays(25, 0)); },
                "25 ArrayLists around scalar");
        });

        Run("Serialize accepts 24 nested Hashtables around a scalar", delegate
        {
            Equal(NestedObjectJson(24, "0"), SemanticProtocol.Serialize(NestedObjects(24, 0)), "24 Hashtables");
        });

        Run("Serialize rejects 25 nested Hashtables around a scalar", delegate
        {
            Expect<InvalidOperationException>(delegate { SemanticProtocol.Serialize(NestedObjects(25, 0)); },
                "25 Hashtables around scalar");
        });

        Run("Serialize depth limit includes an empty innermost ArrayList", delegate
        {
            SemanticProtocol.Serialize(NestedArrays(23, new ArrayList()));
            Expect<InvalidOperationException>(delegate { SemanticProtocol.Serialize(NestedArrays(24, new ArrayList())); },
                "25 total ArrayLists with empty innermost ArrayList");
        });

        Run("Serialize depth limit includes an empty innermost Hashtable", delegate
        {
            SemanticProtocol.Serialize(NestedObjects(23, new Hashtable()));
            Expect<InvalidOperationException>(delegate { SemanticProtocol.Serialize(NestedObjects(24, new Hashtable())); },
                "25 total Hashtables with empty innermost Hashtable");
        });

        Run("cyclic collections stop at the depth guard", delegate
        {
            ArrayList array = new ArrayList();
            array.Add(array);
            Expect<InvalidOperationException>(delegate { SemanticProtocol.Serialize(array); }, "cyclic ArrayList");
            Hashtable map = new Hashtable();
            map["self"] = map;
            Expect<InvalidOperationException>(delegate { SemanticProtocol.Serialize(map); }, "cyclic Hashtable");
        });
    }

    private static void TestTrailingDataAndSyntax()
    {
        Run("leading and trailing JSON whitespace is accepted", delegate
        {
            Hashtable value = (Hashtable)SemanticProtocol.Parse(" \t\r\n {\"a\":1} \r\n\t ");
            Equal((long)1, value["a"], "whitespace wrapped value");
        });

        Run("trailing data is rejected", delegate
        {
            RejectParse("{} {}", "two objects");
            RejectParse("{}x", "object plus identifier");
            RejectParse("true false", "two literals");
            RejectParse("1 2", "two numbers");
            RejectParse("\"a\"\"b\"", "two strings");
            RejectParse("{}\0", "NUL suffix");
            RejectParse("{}\u00a0", "non-JSON whitespace suffix");
            RejectParse("{}\ufeff", "BOM suffix");
        });

        Run("empty input and malformed structure are rejected", delegate
        {
            RejectParse("", "empty input");
            RejectParse(" \t\r\n", "whitespace only");
            RejectParse("[", "unterminated array");
            RejectParse("{\"a\":", "missing object value");
            RejectParse("[1,]", "array trailing comma");
            RejectParse("{\"a\":1,}", "object trailing comma");
            RejectParse("{a:1}", "unquoted key");
            RejectParse("{\"a\" 1}", "missing colon");
            RejectParse("tru", "truncated literal");
            RejectParse("True", "wrong literal case");
            RejectParse("1.", "missing fractional digits");
            RejectParse("1e", "missing exponent digits");
            RejectParse("1e+", "missing signed exponent digits");
        });
    }

    private static void TestControlCharacters()
    {
        Run("all raw U+0000 through U+001F are rejected in strings", delegate
        {
            for (int i = 0; i < 0x20; ++i)
            {
                string input = "\"" + (char)i + "\"";
                RejectParse(input, "raw control U+" + i.ToString("X4", Invariant));
            }
        });

        Run("all escaped U+0000 through U+001F are accepted", delegate
        {
            for (int i = 0; i < 0x20; ++i)
            {
                string input = "\"\\u" + i.ToString("x4", Invariant) + "\"";
                Equal(((char)i).ToString(), (string)SemanticProtocol.Parse(input), "escaped control U+" + i.ToString("X4", Invariant));
            }
        });

        Run("control characters use short or lowercase Unicode escapes", delegate
        {
            Equal("\"\\b\\f\\n\\r\\t\"", SemanticProtocol.Serialize("\b\f\n\r\t"), "short escapes");
            Equal("\"\\u0000\\u001b\\u001f\"", SemanticProtocol.Serialize("\0\u001b\u001f"), "Unicode escapes");
        });

        Run("non-control separators and DEL remain valid characters", delegate
        {
            Equal("\u007f\u0085", (string)SemanticProtocol.Parse("\"\u007f\u0085\""), "raw DEL and NEL");
            Equal("\"\\u2028\\u2029\"", SemanticProtocol.Serialize("\u2028\u2029"), "line separators");
            Equal("\u2028\u2029", (string)SemanticProtocol.Parse("\"\u2028\u2029\""), "raw line separators");
        });
    }

    private static void TestEscaping()
    {
        Run("all standard JSON escapes decode", delegate
        {
            Equal("\"", (string)SemanticProtocol.Parse("\"\\\"\""), "quote");
            Equal("\\", (string)SemanticProtocol.Parse("\"\\\\\""), "backslash");
            Equal("/", (string)SemanticProtocol.Parse("\"\\/\""), "slash");
            Equal("\b", (string)SemanticProtocol.Parse("\"\\b\""), "backspace");
            Equal("\f", (string)SemanticProtocol.Parse("\"\\f\""), "form feed");
            Equal("\n", (string)SemanticProtocol.Parse("\"\\n\""), "newline");
            Equal("\r", (string)SemanticProtocol.Parse("\"\\r\""), "carriage return");
            Equal("\t", (string)SemanticProtocol.Parse("\"\\t\""), "tab");
        });

        Run("Unicode escapes accept uppercase and lowercase hex", delegate
        {
            Equal("A\u00e9", (string)SemanticProtocol.Parse("\"\\u0041\\u00E9\""), "mixed hex case");
            Equal("\"/", (string)SemanticProtocol.Parse("\"\\u0022\\u002f\""), "escaped quote and slash");
            Equal("\\", (string)SemanticProtocol.Parse("\"\\u005c\""), "escaped backslash");
        });

        Run("canonical escaping roundtririps exactly", delegate
        {
            string value = "\"\\/\b\f\n\r\t\0\u001f\u2028\u2029\u00e9\ud83d\ude00";
            string expected = "\"\\\"\\\\/\\b\\f\\n\\r\\t\\u0000\\u001f\\u2028\\u2029\u00e9\\ud83d\\ude00\"";
            Equal(expected, SemanticProtocol.Serialize(value), "canonical JSON string");
            Equal(value, (string)SemanticProtocol.Parse(expected), "canonical string roundtrip");
        });

        Run("invalid and incomplete escapes are rejected", delegate
        {
            RejectParse("\"\\x41\"", "invalid escape x");
            RejectParse("\"\\v\"", "invalid escape v");
            RejectParse("\"\\U0041\"", "uppercase Unicode escape marker");
            RejectParse("\"\\u\"", "empty Unicode escape");
            RejectParse("\"\\u12\"", "two-digit Unicode escape");
            RejectParse("\"\\u123\"", "three-digit Unicode escape");
            RejectParse("\"\\u12G4\"", "non-hex Unicode escape");
            RejectParse("\"\\uZZZZ\"", "non-hex Unicode escape all digits");
            RejectParse("\"abc\\", "trailing backslash");
            RejectParse("\"unterminated", "unterminated string");
        });
    }

    private static void TestRoundtripCollections()
    {
        Run("Hashtable and ArrayList roundtrip structurally", delegate
        {
            Hashtable nested = new Hashtable(StringComparer.Ordinal);
            nested["quote\"\\\n"] = "value";
            nested["unicode"] = "\u2028\ud83d\ude00";
            nested["emptyArray"] = new ArrayList();
            nested["emptyObject"] = new Hashtable();

            ArrayList list = new ArrayList();
            list.Add(null);
            list.Add(true);
            list.Add(false);
            list.Add(int.MinValue);
            list.Add(long.MaxValue);
            list.Add((byte)255);
            list.Add(1.25);
            list.Add(1.5f);
            list.Add("text");
            list.Add(nested);

            Hashtable root = new Hashtable(StringComparer.Ordinal);
            root["array"] = list;
            root["object"] = nested;
            root["null"] = null;
            root["A"] = 1;
            root["a"] = 2;
            root["enum"] = DayOfWeek.Monday;
            root[7] = "numeric key";

            object parsed = SemanticProtocol.Parse(SemanticProtocol.Serialize(root));
            Check(parsed is Hashtable, "root must parse as Hashtable");
            EqualValue(root, parsed, "root");
            object reparsed = SemanticProtocol.Parse(SemanticProtocol.Serialize(parsed));
            EqualValue(parsed, reparsed, "reparsed root");
        });

        Run("empty Hashtable and ArrayList roundtrip", delegate
        {
            Equal("{}", SemanticProtocol.Serialize(new Hashtable()), "empty Hashtable");
            Equal("[]", SemanticProtocol.Serialize(new ArrayList()), "empty ArrayList");
            Check(SemanticProtocol.Parse("{}") is Hashtable, "object type");
            Check(SemanticProtocol.Parse("[]") is ArrayList, "array type");
        });

        Run("unsupported values fail explicitly", delegate
        {
            Expect<InvalidOperationException>(delegate { SemanticProtocol.Serialize(DateTime.MinValue); },
                "DateTime must not silently stringify");
            Expect<InvalidOperationException>(delegate { SemanticProtocol.Serialize(new object()); },
                "object must not silently stringify");
        });
    }

    private static void TestResponseBytes()
    {
        Run("ResponseBytes appends exactly one LF and no BOM", delegate
        {
            byte[] bytes = SemanticProtocol.ResponseBytes("{}");
            Equal(BitConverter.ToString(new byte[] { 0x7b, 0x7d, 0x0a }), BitConverter.ToString(bytes), "LF bytes");
            Equal((byte)0x0a, bytes[bytes.Length - 1], "last byte must be LF");
            for (int i = 0; i < bytes.Length; ++i) Check(bytes[i] != 0x0d, "unexpected CR");
        });

        Run("ResponseBytes preserves UTF-8 and existing content before LF", delegate
        {
            string json = SemanticProtocol.Serialize("\u00e9\u20ac\ud83d\ude00");
            byte[] expected = ExpectedUtf8.GetBytes(json + "\n");
            Equal(BitConverter.ToString(expected), BitConverter.ToString(SemanticProtocol.ResponseBytes(json)), "UTF-8 response");
            byte[] withCrLf = SemanticProtocol.ResponseBytes("{}\r\n");
            Equal(BitConverter.ToString(ExpectedUtf8.GetBytes("{}\r\n\n")), BitConverter.ToString(withCrLf), "existing CRLF plus LF");
        });

        Run("1 MiB constant includes the appended LF", delegate
        {
            Equal(1024 * 1024, SemanticProtocol.MaxMessageBytes, "MaxMessageBytes");
            string exactJson = "\"" + new string('a', SemanticProtocol.MaxMessageBytes - 3) + "\"";
            byte[] bytes = SemanticProtocol.ResponseBytes(exactJson);
            Equal(SemanticProtocol.MaxMessageBytes, bytes.Length, "exact limit length");
            Equal((byte)0x0a, bytes[bytes.Length - 1], "exact limit LF");
        });

        Run("ResponseBytes rejects one byte over 1 MiB", delegate
        {
            string tooLargeJson = "\"" + new string('a', SemanticProtocol.MaxMessageBytes - 2) + "\"";
            Expect<InvalidOperationException>(delegate { SemanticProtocol.ResponseBytes(tooLargeJson); },
                "ASCII JSON chars=" + tooLargeJson.Length + ", bytes with LF=" + (tooLargeJson.Length + 1));
        });

        Run("ResponseBytes limit counts UTF-8 bytes, not UTF-16 chars", delegate
        {
            string tooLargeUtf8 = "\"" + new string('\u00e9', (SemanticProtocol.MaxMessageBytes / 2) + 1) + "\"";
            Expect<InvalidOperationException>(delegate { SemanticProtocol.ResponseBytes(tooLargeUtf8); },
                "UTF-16 chars=" + tooLargeUtf8.Length + ", UTF-8 bytes with LF=" + (2 * ((SemanticProtocol.MaxMessageBytes / 2) + 1) + 3));
        });
    }

    private static void TestTokens()
    {
        Run("valid hex tokens are accepted", delegate
        {
            Check(SemanticProtocol.IsHexToken(new string('0', 32)), "32 zeroes");
            Check(SemanticProtocol.IsHexToken(new string('f', 32)), "32 lowercase f");
            Check(SemanticProtocol.IsHexToken(new string('F', 32)), "32 uppercase F");
            Check(SemanticProtocol.IsHexToken("0123456789abcdefABCDEF0123456789abcdefABCDEF"), "mixed 64-digit token");
            Check(SemanticProtocol.IsHexToken(new string('a', 1024)), "long even token");
        });

        Run("null, short, and odd-length tokens are rejected", delegate
        {
            Check(!SemanticProtocol.IsHexToken(null), "null");
            Check(!SemanticProtocol.IsHexToken(""), "empty");
            Check(!SemanticProtocol.IsHexToken(new string('0', 31)), "31 digits");
            Check(!SemanticProtocol.IsHexToken(new string('0', 33)), "33 digits");
        });

        Run("non-hex token characters are rejected", delegate
        {
            Check(!SemanticProtocol.IsHexToken(new string('0', 31) + "g"), "g");
            Check(!SemanticProtocol.IsHexToken(new string('0', 31) + "G"), "G");
            Check(!SemanticProtocol.IsHexToken(new string('0', 31) + "-"), "minus");
            Check(!SemanticProtocol.IsHexToken(new string('0', 31) + " "), "space");
            Check(!SemanticProtocol.IsHexToken(new string('0', 31) + "\n"), "newline");
            Check(!SemanticProtocol.IsHexToken(new string('0', 31) + "\uff10"), "fullwidth zero");
            Check(!SemanticProtocol.IsHexToken(new string('0', 31) + "\ud800"), "surrogate");
        });
    }

    private static UTF8Encoding GetStrictUtf8()
    {
        FieldInfo field = typeof(SemanticProtocol).GetField("StrictUtf8", BindingFlags.Static | BindingFlags.NonPublic);
        Check(field != null, "SemanticProtocol.StrictUtf8 field is missing");
        UTF8Encoding encoding = field.GetValue(null) as UTF8Encoding;
        Check(encoding != null, "SemanticProtocol.StrictUtf8 is not UTF8Encoding");
        return encoding;
    }

    private static void RejectUtf8(UTF8Encoding encoding, byte[] bytes)
    {
        Expect<DecoderFallbackException>(delegate { encoding.GetString(bytes); },
            "malformed UTF-8 [" + BitConverter.ToString(bytes) + "]");
    }

    private static void CheckFiniteRoundtrip(double value)
    {
        string json = SemanticProtocol.Number(value);
        Check(json != "null", "finite value serialized as null: " + value.ToString("R", Invariant));
        Equal(json, SemanticProtocol.Serialize(value), "Serialize/Number agreement");
        object parsed = SemanticProtocol.Parse(json);
        Check(parsed is double || parsed is long, "finite number parsed as " + (parsed == null ? "null" : parsed.GetType().FullName));
        double actual = Convert.ToDouble(parsed, Invariant);
        Check(!double.IsNaN(actual) && !double.IsInfinity(actual), "parsed number is not finite");
        Check(actual == value, "finite roundtrip mismatch: expected " + value.ToString("R", Invariant) + ", got " + actual.ToString("R", Invariant));
    }

    private static void RejectParse(string json, string reason)
    {
        Expect<FormatException>(delegate { SemanticProtocol.Parse(json); },
            reason + "; input=" + Describe(json));
    }

    private static string NestedArrayJson(int containers, string leaf)
    {
        string value = leaf;
        for (int i = 0; i < containers; ++i) value = "[" + value + "]";
        return value;
    }

    private static string NestedObjectJson(int containers, string leaf)
    {
        string value = leaf;
        for (int i = 0; i < containers; ++i) value = "{\"x\":" + value + "}";
        return value;
    }

    private static object NestedArrays(int containers, object leaf)
    {
        object value = leaf;
        for (int i = 0; i < containers; ++i)
        {
            ArrayList array = new ArrayList();
            array.Add(value);
            value = array;
        }
        return value;
    }

    private static object NestedObjects(int containers, object leaf)
    {
        object value = leaf;
        for (int i = 0; i < containers; ++i)
        {
            Hashtable map = new Hashtable();
            map["x"] = value;
            value = map;
        }
        return value;
    }

    private static object GetOnlyValue(object value)
    {
        IDictionary map = value as IDictionary;
        Check(map != null && map.Count == 1, "expected one-entry object");
        foreach (DictionaryEntry entry in map) return entry.Value;
        throw new Exception("unreachable");
    }

    private static void EqualValue(object expected, object actual, string path)
    {
        if (expected == null || actual == null)
        {
            Check(expected == null && actual == null, path + ": null mismatch");
            return;
        }
        if (expected is Enum)
        {
            Check(actual is string && (string)actual == expected.ToString(), path + ": enum/string mismatch");
            return;
        }
        if (expected is string)
        {
            Check(actual is string && (string)actual == (string)expected, path + ": string mismatch");
            return;
        }
        if (expected is bool)
        {
            Check(actual is bool && (bool)actual == (bool)expected, path + ": bool mismatch");
            return;
        }
        if (IsInteger(expected))
        {
            Check(actual is long && Convert.ToInt64(actual, Invariant) == Convert.ToInt64(expected, Invariant), path + ": integer mismatch");
            return;
        }
        if (expected is float || expected is double)
        {
            double number = Convert.ToDouble(expected, Invariant);
            Check(actual is double || actual is long, path + ": number type mismatch");
            Check(Convert.ToDouble(actual, Invariant) == number, path + ": number mismatch");
            return;
        }
        IDictionary expectedMap = expected as IDictionary;
        if (expectedMap != null)
        {
            IDictionary actualMap = actual as IDictionary;
            Check(actualMap != null, path + ": expected Hashtable-compatible object");
            Equal(expectedMap.Count, actualMap.Count, path + ": object count");
            foreach (DictionaryEntry entry in expectedMap)
            {
                string key = Convert.ToString(entry.Key, Invariant);
                Check(actualMap.Contains(key), path + ": missing key " + key);
                EqualValue(entry.Value, actualMap[key], path + "." + key);
            }
            return;
        }
        IEnumerable expectedSequence = expected as IEnumerable;
        if (expectedSequence != null)
        {
            IList actualList = actual as IList;
            Check(actualList != null, path + ": expected ArrayList-compatible value");
            int index = 0;
            foreach (object item in expectedSequence)
            {
                EqualValue(item, actualList[index], path + "[" + index + "]");
                ++index;
            }
            Equal(index, actualList.Count, path + ": array count");
            return;
        }
        throw new Exception(path + ": unsupported comparison type " + expected.GetType().FullName);
    }

    private static bool IsInteger(object value)
    {
        return value is byte || value is int || value is long;
    }

    private static string Describe(string text)
    {
        StringBuilder result = new StringBuilder("\"");
        foreach (char c in text)
        {
            switch (c)
            {
                case '"': result.Append("\\\""); break;
                case '\\': result.Append("\\\\"); break;
                case '\b': result.Append("\\b"); break;
                case '\f': result.Append("\\f"); break;
                case '\n': result.Append("\\n"); break;
                case '\r': result.Append("\\r"); break;
                case '\t': result.Append("\\t"); break;
                default:
                    if (c < 0x20 || c >= 0x7f)
                        result.Append("\\u").Append(((int)c).ToString("x4", Invariant));
                    else result.Append(c);
                    break;
            }
        }
        result.Append("\"");
        return result.ToString();
    }

    private static void Run(string name, TestBody body)
    {
        try
        {
            body();
            ++passed;
            Console.WriteLine("PASS " + name);
        }
        catch (Exception ex)
        {
            ++failed;
            Console.WriteLine("FAIL " + name + " -- " + ex.GetType().FullName + ": " + ex.Message);
        }
    }

    private static void Expect<T>(TestBody body, string context) where T : Exception
    {
        try
        {
            body();
        }
        catch (Exception ex)
        {
            if (ex is T) return;
            throw new Exception(context + "; expected " + typeof(T).FullName + ", got " + ex.GetType().FullName + ": " + ex.Message, ex);
        }
        throw new Exception(context + "; expected " + typeof(T).FullName + ", but no exception was thrown");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    private static void Equal(object expected, object actual, string context)
    {
        if (!object.Equals(expected, actual))
            throw new Exception(context + "; expected [" + expected + "], got [" + actual + "]");
    }
}

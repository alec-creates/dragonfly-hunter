using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Flat JSON objects, hand-rolled the same way as settings. Session lines stay one object per line,
    /// and <c>build-info.json</c> is the same shape with whitespace. Nested values are skipped, not stored.
    /// </summary>
    internal static class DiagnosticJson
    {
        public const int MaxChars = 64 * 1024;
        private const int MaxKeys = 64;
        private const int MaxString = 8000;
        private const int MaxDepth = 8;

        public sealed class Document
        {
            private readonly Dictionary<string, Value> fields;

            internal Document(Dictionary<string, Value> fields)
            {
                this.fields = fields;
            }

            public bool TryGetString(string key, out string value)
            {
                value = null;
                if (key == null || !fields.TryGetValue(key, out Value found) || found.Kind != Kind.String) return false;
                value = found.Text ?? "";
                return true;
            }

            public bool TryGetBool(string key, out bool value)
            {
                value = false;
                if (key == null || !fields.TryGetValue(key, out Value found) || found.Kind != Kind.Bool) return false;
                value = found.Flag;
                return true;
            }

            public bool TryGetDouble(string key, out double value)
            {
                value = 0d;
                if (key == null || !fields.TryGetValue(key, out Value found) || found.Kind != Kind.Number) return false;
                value = found.Number;
                return true;
            }

            public bool TryGetInt(string key, out int value)
            {
                value = 0;
                if (!TryGetDouble(key, out double number)) return false;
                if (double.IsNaN(number) || double.IsInfinity(number)) return false;
                if (number < int.MinValue || number > int.MaxValue) return false;
                double whole = Math.Truncate(number);
                if (whole != number) return false;
                value = (int)whole;
                return true;
            }
        }

        public static void Begin(StringBuilder builder)
        {
            builder.Length = 0;
            builder.Append('{');
        }

        public static void AddString(StringBuilder builder, string key, string value)
        {
            Comma(builder);
            Key(builder, key);
            Quote(builder, value);
        }

        public static void AddInt(StringBuilder builder, string key, int value)
        {
            Comma(builder);
            Key(builder, key);
            builder.Append(value.ToString(CultureInfo.InvariantCulture));
        }

        public static void AddDouble(StringBuilder builder, string key, double value)
        {
            Comma(builder);
            Key(builder, key);
            builder.Append(value.ToString("G9", CultureInfo.InvariantCulture));
        }

        public static void AddBool(StringBuilder builder, string key, bool value)
        {
            Comma(builder);
            Key(builder, key);
            builder.Append(value ? "true" : "false");
        }

        public static void AddStringArray(StringBuilder builder, string key, IReadOnlyList<string> values)
        {
            Comma(builder);
            Key(builder, key);
            builder.Append('[');
            if (values != null)
            {
                for (int i = 0; i < values.Count; i++)
                {
                    if (i > 0) builder.Append(',');
                    Quote(builder, values[i]);
                }
            }
            builder.Append(']');
        }

        public static string End(StringBuilder builder)
        {
            builder.Append('}');
            return builder.ToString();
        }

        public static bool TryParse(string json, out Document document)
        {
            document = null;
            if (string.IsNullOrEmpty(json) || json.Length > MaxChars) return false;
            var parser = new Parser(json);
            if (!parser.TryParse(out Dictionary<string, Value> fields)) return false;
            document = new Document(fields);
            return true;
        }

        private static void Comma(StringBuilder builder)
        {
            // The previous character is '{' only for the first field. Length is wrong once a builder holds more than one object.
            if (builder.Length == 0 || builder[builder.Length - 1] == '{') return;
            builder.Append(',');
        }

        private static void Key(StringBuilder builder, string key)
        {
            Quote(builder, key ?? "");
            builder.Append(':');
        }

        private static void Quote(StringBuilder builder, string value)
        {
            builder.Append('"');
            if (!string.IsNullOrEmpty(value))
            {
                for (int i = 0; i < value.Length; i++)
                {
                    char c = value[i];
                    switch (c)
                    {
                        case '"': builder.Append("\\\""); break;
                        case '\\': builder.Append("\\\\"); break;
                        case '\n': builder.Append("\\n"); break;
                        case '\r': builder.Append("\\r"); break;
                        case '\t': builder.Append("\\t"); break;
                        default:
                            if (char.IsControl(c))
                            {
                                builder.Append("\\u");
                                builder.Append(((int)c).ToString("X4", CultureInfo.InvariantCulture));
                            }
                            else builder.Append(c);
                            break;
                    }
                }
            }
            builder.Append('"');
        }

        internal enum Kind
        {
            None,
            String,
            Number,
            Bool,
        }

        internal struct Value
        {
            internal Kind Kind;
            internal string Text;
            internal double Number;
            internal bool Flag;
        }

        private sealed class Parser
        {
            private readonly string text;
            private int index;

            public Parser(string text)
            {
                this.text = text;
                if (text.Length > 0 && text[0] == '\uFEFF') index = 1;
            }

            public bool TryParse(out Dictionary<string, Value> fields)
            {
                fields = null;
                Skip();
                if (!Eat('{')) return false;
                var map = new Dictionary<string, Value>(StringComparer.Ordinal);
                Skip();
                if (Eat('}')) return Finish(map, out fields);
                int count = 0;
                while (true)
                {
                    if (++count > MaxKeys) return false;
                    Skip();
                    if (!TryString(out string key)) return false;
                    Skip();
                    if (!Eat(':')) return false;
                    Skip();
                    if (!TryValue(out Value value)) return false;
                    map[key] = value;
                    Skip();
                    if (Eat('}')) return Finish(map, out fields);
                    if (!Eat(',')) return false;
                }
            }

            private bool Finish(Dictionary<string, Value> map, out Dictionary<string, Value> fields)
            {
                Skip();
                if (index != text.Length)
                {
                    fields = null;
                    return false;
                }
                fields = map;
                return true;
            }

            private bool TryValue(out Value value)
            {
                value = default;
                if (index >= text.Length) return false;
                char c = text[index];
                if (c == '"')
                {
                    if (!TryString(out string textValue)) return false;
                    value.Kind = Kind.String;
                    value.Text = textValue;
                    return true;
                }
                if (c == '{') return SkipContainer('{', '}', 0);
                if (c == '[') return SkipContainer('[', ']', 0);
                if (c == 't' || c == 'f')
                {
                    if (!TryBool(out bool flag)) return false;
                    value.Kind = Kind.Bool;
                    value.Flag = flag;
                    return true;
                }
                if (c == 'n') return TryNull();
                if (!TryNumber(out double number)) return false;
                value.Kind = Kind.Number;
                value.Number = number;
                return true;
            }

            private bool SkipContainer(char open, char close, int depth)
            {
                if (depth > MaxDepth) return false;
                if (!Eat(open)) return false;
                Skip();
                if (Eat(close)) return true;
                while (true)
                {
                    if (index >= text.Length) return false;
                    char c = text[index];
                    if (c == '"')
                    {
                        if (!TryString(out _)) return false;
                    }
                    else if (c == '{')
                    {
                        if (!SkipContainer('{', '}', depth + 1)) return false;
                    }
                    else if (c == '[')
                    {
                        if (!SkipContainer('[', ']', depth + 1)) return false;
                    }
                    else if (c == close)
                    {
                        index++;
                        return true;
                    }
                    else index++;
                    Skip();
                }
            }

            private bool TryString(out string value)
            {
                value = null;
                if (!Eat('"')) return false;
                var builder = new StringBuilder();
                while (index < text.Length)
                {
                    char c = text[index++];
                    if (c == '"')
                    {
                        if (builder.Length > MaxString) return false;
                        value = builder.ToString();
                        return true;
                    }
                    if (c == '\\')
                    {
                        if (index >= text.Length) return false;
                        char escaped = text[index++];
                        char decoded;
                        switch (escaped)
                        {
                            case '"':
                            case '\\':
                            case '/':
                                decoded = escaped;
                                break;
                            case 'b': decoded = '\b'; break;
                            case 'f': decoded = '\f'; break;
                            case 'n': decoded = '\n'; break;
                            case 'r': decoded = '\r'; break;
                            case 't': decoded = '\t'; break;
                            case 'u':
                                if (!TryHex(out decoded)) return false;
                                break;
                            default:
                                return false;
                        }
                        if (builder.Length >= MaxString) return false;
                        builder.Append(decoded);
                        continue;
                    }
                    if (char.IsControl(c)) return false;
                    if (builder.Length >= MaxString) return false;
                    builder.Append(c);
                }
                return false;
            }

            private bool TryHex(out char value)
            {
                value = '\0';
                if (index + 4 > text.Length) return false;
                int code = 0;
                for (int i = 0; i < 4; i++)
                {
                    char c = text[index++];
                    int digit;
                    if (c >= '0' && c <= '9') digit = c - '0';
                    else if (c >= 'a' && c <= 'f') digit = c - 'a' + 10;
                    else if (c >= 'A' && c <= 'F') digit = c - 'A' + 10;
                    else return false;
                    code = (code << 4) + digit;
                }
                value = (char)code;
                return true;
            }

            private bool TryBool(out bool value)
            {
                value = false;
                if (Match("true"))
                {
                    value = true;
                    return true;
                }
                return Match("false");
            }

            private bool TryNull() => Match("null");

            private bool TryNumber(out double number)
            {
                number = 0d;
                int start = index;
                if (index < text.Length && text[index] == '-') index++;
                int digits = index;
                while (index < text.Length && text[index] >= '0' && text[index] <= '9') index++;
                if (index == digits) return false;
                if (index < text.Length && text[index] == '.')
                {
                    index++;
                    int fraction = index;
                    while (index < text.Length && text[index] >= '0' && text[index] <= '9') index++;
                    if (index == fraction) return false;
                }
                if (index < text.Length && (text[index] == 'e' || text[index] == 'E'))
                {
                    index++;
                    if (index < text.Length && (text[index] == '+' || text[index] == '-')) index++;
                    int exponent = index;
                    while (index < text.Length && text[index] >= '0' && text[index] <= '9') index++;
                    if (index == exponent) return false;
                }
                string token = text.Substring(start, index - start);
                return double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out number);
            }

            private bool Match(string token)
            {
                if (index + token.Length > text.Length) return false;
                for (int i = 0; i < token.Length; i++)
                {
                    if (text[index + i] != token[i]) return false;
                }
                index += token.Length;
                return true;
            }

            private bool Eat(char expected)
            {
                if (index >= text.Length || text[index] != expected) return false;
                index++;
                return true;
            }

            private void Skip()
            {
                while (index < text.Length)
                {
                    char c = text[index];
                    if (c != ' ' && c != '\t' && c != '\n' && c != '\r') return;
                    index++;
                }
            }
        }
    }
}

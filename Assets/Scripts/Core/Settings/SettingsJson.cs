using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Versioned JSON for <see cref="PlayerSettings"/>. Hand-rolled so this assembly stays off UnityEngine:
    /// JsonUtility would turn a missing music volume into 0 and would drop unknown fields on the next save.
    /// A document that is not an object fails the whole read. One bad field falls back to that field's default.
    /// </summary>
    internal static class SettingsJson
    {
        private const int MaxDepth = 32;
        private const int MaxMembers = 256;
        private const int MaxArrayItems = 1024;
        private const int MaxStringChars = 4096;
        private const int MaxKeyChars = 256;
        private const int MaxNumberChars = 64;

        public static string Write(PlayerSettings settings)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            var builder = new StringBuilder(512);
            builder.Append('{');
            WriteInt(builder, "schemaVersion", settings.SchemaToWrite, true);
            WriteFloat(builder, "masterVolume", settings.MasterVolume);
            WriteFloat(builder, "musicVolume", settings.MusicVolume);
            WriteFloat(builder, "sfxVolume", settings.SfxVolume);
            WriteFloat(builder, "ambienceVolume", settings.AmbienceVolume);
            WriteFloat(builder, "creatureVolume", settings.CreatureVolume);
            WriteFloat(builder, "voiceVolume", settings.VoiceVolume);
            WriteString(builder, "voiceMode", settings.VoiceMode.ToString());
            WriteString(builder, "pushToTalkBinding", settings.PushToTalkBinding);
            WriteFloat(builder, "micInputGain", settings.MicInputGain);
            WriteFloat(builder, "mouseSensitivity", settings.MouseSensitivity);
            WriteFloat(builder, "gamepadSensitivity", settings.GamepadSensitivity);
            WriteBool(builder, "invertY", settings.InvertY);
            WriteFloat(builder, "fieldOfView", settings.FieldOfView);
            WriteFloat(builder, "screenShake", settings.ScreenShake);
            WriteBool(builder, "captionsEnabled", settings.CaptionsEnabled);
            WriteBool(builder, "voiceChatEnabled", settings.VoiceChatEnabled);
            IReadOnlyList<PlayerSettings.UnknownMember> extra = settings.UnknownMembers;
            for (int i = 0; i < extra.Count; i++)
            {
                PlayerSettings.UnknownMember member = extra[i];
                if (string.IsNullOrEmpty(member.Key) || string.IsNullOrEmpty(member.RawJson)) continue;
                builder.Append(",\n  ");
                AppendQuoted(builder, member.Key);
                builder.Append(": ");
                builder.Append(member.RawJson);
            }
            builder.Append("\n}\n");
            return builder.ToString();
        }

        public static bool TryRead(string json, out PlayerSettings settings)
        {
            settings = null;
            if (string.IsNullOrWhiteSpace(json)) return false;
            if (json[0] == '\uFEFF') json = json.Substring(1);
            if (json.Length > PlayerSettings.MaxJsonChars) return false;

            var parser = new Parser(json);
            if (!parser.TryParseDocument(out List<Member> members)) return false;

            PlayerSettings.LoadedValues values = PlayerSettings.LoadedValues.CreateDefault();
            var unknown = new List<PlayerSettings.UnknownMember>();
            int schema = PlayerSettings.SchemaVersion;
            bool sawSchema = false;

            for (int i = 0; i < members.Count; i++)
            {
                Member member = members[i];
                if (TryApplyKnown(member, ref values, ref schema, ref sawSchema)) continue;
                ReplaceUnknown(unknown, member.Key, member.Value.Raw);
            }

            if (!sawSchema || schema < 1) schema = PlayerSettings.SchemaVersion;
            values.Schema = schema;
            values.Unknown = unknown;
            settings = PlayerSettings.CreateLoaded(values);
            return true;
        }

        private static bool TryApplyKnown(Member member, ref PlayerSettings.LoadedValues values, ref int schema, ref bool sawSchema)
        {
            switch (member.Key)
            {
                case "schemaVersion":
                    sawSchema = true;
                    if (member.Value.Kind == ValueKind.Number && TryWholeNumber(member.Value.Number, out int version))
                        schema = version;
                    else
                        schema = PlayerSettings.SchemaVersion;
                    return true;
                case "masterVolume":
                    values.MasterVolume = ReadUnit(member.Value, PlayerSettings.DefaultMasterVolume);
                    return true;
                case "musicVolume":
                    values.MusicVolume = ReadUnit(member.Value, PlayerSettings.DefaultMusicVolume);
                    return true;
                case "sfxVolume":
                    values.SfxVolume = ReadUnit(member.Value, PlayerSettings.DefaultSfxVolume);
                    return true;
                case "ambienceVolume":
                    values.AmbienceVolume = ReadUnit(member.Value, PlayerSettings.DefaultAmbienceVolume);
                    return true;
                case "creatureVolume":
                    values.CreatureVolume = ReadUnit(member.Value, PlayerSettings.DefaultCreatureVolume);
                    return true;
                case "voiceVolume":
                    values.VoiceVolume = ReadUnit(member.Value, PlayerSettings.DefaultVoiceVolume);
                    return true;
                case "voiceMode":
                    values.VoiceMode = ReadVoiceMode(member.Value);
                    return true;
                case "pushToTalkBinding":
                    values.PushToTalkBinding = ReadBinding(member.Value);
                    return true;
                case "micInputGain":
                    values.MicInputGain = ReadRange(member.Value, PlayerSettings.MinMicInputGain, PlayerSettings.MaxMicInputGain, PlayerSettings.DefaultMicInputGain);
                    return true;
                case "mouseSensitivity":
                    values.MouseSensitivity = ReadRange(member.Value, PlayerSettings.MinLookSensitivity, PlayerSettings.MaxLookSensitivity, PlayerSettings.DefaultMouseSensitivity);
                    return true;
                case "gamepadSensitivity":
                    values.GamepadSensitivity = ReadRange(member.Value, PlayerSettings.MinLookSensitivity, PlayerSettings.MaxLookSensitivity, PlayerSettings.DefaultGamepadSensitivity);
                    return true;
                case "invertY":
                    values.InvertY = ReadBool(member.Value, false);
                    return true;
                case "fieldOfView":
                    values.FieldOfView = ReadRange(member.Value, PlayerSettings.MinFieldOfView, PlayerSettings.MaxFieldOfView, PlayerSettings.DefaultFieldOfView);
                    return true;
                case "screenShake":
                    values.ScreenShake = ReadRange(member.Value, PlayerSettings.MinScreenShake, PlayerSettings.MaxScreenShake, PlayerSettings.DefaultScreenShake);
                    return true;
                case "captionsEnabled":
                    values.CaptionsEnabled = ReadBool(member.Value, false);
                    return true;
                case "voiceChatEnabled":
                    values.VoiceChatEnabled = ReadBool(member.Value, true);
                    return true;
                default:
                    return false;
            }
        }

        private static float ReadUnit(Value value, float fallback) =>
            ReadRange(value, PlayerSettings.MinVolume, PlayerSettings.MaxVolume, fallback);

        private static float ReadRange(Value value, float min, float max, float fallback)
        {
            if (value.Kind != ValueKind.Number) return fallback;
            double number = value.Number;
            if (double.IsNaN(number) || double.IsInfinity(number)) return fallback;
            float asFloat = (float)number;
            if (float.IsNaN(asFloat) || float.IsInfinity(asFloat)) return fallback;
            if (asFloat < min) return min;
            if (asFloat > max) return max;
            if (asFloat == 0f) return 0f;
            return asFloat;
        }

        private static bool ReadBool(Value value, bool fallback) =>
            value.Kind == ValueKind.Bool ? value.Bool : fallback;

        private static string ReadBinding(Value value)
        {
            if (value.Kind == ValueKind.String && PlayerSettings.TryNormalizePushToTalkBinding(value.Text, out string normalized))
                return normalized;
            return PlayerSettings.DefaultPushToTalkBinding;
        }

        private static VoiceMode ReadVoiceMode(Value value)
        {
            if (value.Kind == ValueKind.Number && TryWholeNumber(value.Number, out int mode) && Enum.IsDefined(typeof(VoiceMode), mode))
                return (VoiceMode)mode;
            if (value.Kind == ValueKind.String && TryParseVoiceMode(value.Text, out VoiceMode parsed))
                return parsed;
            return VoiceMode.PushToTalk;
        }

        private static bool TryParseVoiceMode(string text, out VoiceMode mode)
        {
            mode = VoiceMode.PushToTalk;
            if (string.IsNullOrEmpty(text)) return false;
            var letters = new StringBuilder(text.Length);
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (char.IsLetter(c)) letters.Append(char.ToLowerInvariant(c));
            }
            string compact = letters.ToString();
            if (compact == "pushtotalk")
            {
                mode = VoiceMode.PushToTalk;
                return true;
            }
            if (compact == "openmic")
            {
                mode = VoiceMode.OpenMic;
                return true;
            }
            return false;
        }

        private static bool TryWholeNumber(double number, out int value)
        {
            value = 0;
            if (double.IsNaN(number) || double.IsInfinity(number)) return false;
            if (number < int.MinValue || number > int.MaxValue) return false;
            int truncated = (int)number;
            if (truncated != number) return false;
            value = truncated;
            return true;
        }

        private static void ReplaceUnknown(List<PlayerSettings.UnknownMember> unknown, string key, string raw)
        {
            if (string.IsNullOrEmpty(key) || string.IsNullOrEmpty(raw)) return;
            for (int i = 0; i < unknown.Count; i++)
            {
                if (unknown[i].Key == key)
                {
                    unknown[i] = new PlayerSettings.UnknownMember(key, raw);
                    return;
                }
            }
            unknown.Add(new PlayerSettings.UnknownMember(key, raw));
        }

        private static void WriteInt(StringBuilder builder, string key, int value, bool first)
        {
            if (!first) builder.Append(',');
            builder.Append("\n  ");
            AppendQuoted(builder, key);
            builder.Append(": ");
            builder.Append(value.ToString(CultureInfo.InvariantCulture));
        }

        private static void WriteFloat(StringBuilder builder, string key, float value)
        {
            builder.Append(",\n  ");
            AppendQuoted(builder, key);
            builder.Append(": ");
            builder.Append(value.ToString("G9", CultureInfo.InvariantCulture));
        }

        private static void WriteBool(StringBuilder builder, string key, bool value)
        {
            builder.Append(",\n  ");
            AppendQuoted(builder, key);
            builder.Append(": ");
            builder.Append(value ? "true" : "false");
        }

        private static void WriteString(StringBuilder builder, string key, string value)
        {
            builder.Append(",\n  ");
            AppendQuoted(builder, key);
            builder.Append(": ");
            AppendQuoted(builder, value ?? "");
        }

        private static void AppendQuoted(StringBuilder builder, string value)
        {
            builder.Append('"');
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                switch (c)
                {
                    case '"': builder.Append("\\\""); break;
                    case '\\': builder.Append("\\\\"); break;
                    case '\b': builder.Append("\\b"); break;
                    case '\f': builder.Append("\\f"); break;
                    case '\n': builder.Append("\\n"); break;
                    case '\r': builder.Append("\\r"); break;
                    case '\t': builder.Append("\\t"); break;
                    default:
                        if (char.IsControl(c))
                            builder.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else
                            builder.Append(c);
                        break;
                }
            }
            builder.Append('"');
        }

        private enum ValueKind
        {
            Null = 0,
            Bool = 1,
            Number = 2,
            String = 3,
            Container = 4,
        }

        private struct Value
        {
            public ValueKind Kind;
            public bool Bool;
            public double Number;
            public string Text;
            public string Raw;
        }

        private struct Member
        {
            public string Key;
            public Value Value;
        }

        private sealed class Parser
        {
            private readonly string text;
            private int index;
            private int depth;

            public Parser(string text)
            {
                this.text = text;
            }

            public bool TryParseDocument(out List<Member> members)
            {
                members = null;
                SkipWs();
                if (!TryParseObject(out members)) return false;
                SkipWs();
                return index == text.Length;
            }

            private bool TryParseObject(out List<Member> members)
            {
                members = null;
                if (!Consume('{')) return false;
                if (depth >= MaxDepth) return false;
                depth++;
                var list = new List<Member>();
                SkipWs();
                if (Consume('}'))
                {
                    depth--;
                    members = list;
                    return true;
                }

                while (index < text.Length)
                {
                    if (list.Count >= MaxMembers)
                    {
                        depth--;
                        return false;
                    }
                    SkipWs();
                    if (!TryParseString(out string key) || key.Length > MaxKeyChars)
                    {
                        depth--;
                        return false;
                    }
                    SkipWs();
                    if (!Consume(':'))
                    {
                        depth--;
                        return false;
                    }
                    SkipWs();
                    if (!TryParseValue(out Value value))
                    {
                        depth--;
                        return false;
                    }
                    list.Add(new Member { Key = key, Value = value });
                    SkipWs();
                    if (Consume('}'))
                    {
                        depth--;
                        members = list;
                        return true;
                    }
                    if (!Consume(','))
                    {
                        depth--;
                        return false;
                    }
                }

                depth--;
                return false;
            }

            private bool TryParseArray()
            {
                if (!Consume('[')) return false;
                if (depth >= MaxDepth) return false;
                depth++;
                int items = 0;
                SkipWs();
                if (Consume(']'))
                {
                    depth--;
                    return true;
                }

                while (index < text.Length)
                {
                    if (items >= MaxArrayItems)
                    {
                        depth--;
                        return false;
                    }
                    SkipWs();
                    if (!TryParseValue(out _))
                    {
                        depth--;
                        return false;
                    }
                    items++;
                    SkipWs();
                    if (Consume(']'))
                    {
                        depth--;
                        return true;
                    }
                    if (!Consume(','))
                    {
                        depth--;
                        return false;
                    }
                }

                depth--;
                return false;
            }

            private bool TryParseValue(out Value value)
            {
                value = default;
                if (index >= text.Length) return false;
                int start = index;
                char c = text[index];
                ValueKind kind;
                bool flag = false;
                double number = 0;
                string textValue = null;

                if (c == '"')
                {
                    if (!TryParseString(out textValue)) return false;
                    kind = ValueKind.String;
                }
                else if (c == '{')
                {
                    if (!TryParseObject(out _)) return false;
                    kind = ValueKind.Container;
                }
                else if (c == '[')
                {
                    if (!TryParseArray()) return false;
                    kind = ValueKind.Container;
                }
                else if (c == 't')
                {
                    if (!ConsumeLiteral("true")) return false;
                    kind = ValueKind.Bool;
                    flag = true;
                }
                else if (c == 'f')
                {
                    if (!ConsumeLiteral("false")) return false;
                    kind = ValueKind.Bool;
                }
                else if (c == 'n')
                {
                    if (!ConsumeLiteral("null")) return false;
                    kind = ValueKind.Null;
                }
                else if (c == '-' || (c >= '0' && c <= '9'))
                {
                    if (!TryParseNumber(out number)) return false;
                    kind = ValueKind.Number;
                }
                else
                {
                    return false;
                }

                value = new Value
                {
                    Kind = kind,
                    Bool = flag,
                    Number = number,
                    Text = textValue,
                    Raw = text.Substring(start, index - start),
                };
                return true;
            }

            private bool TryParseString(out string result)
            {
                result = null;
                if (!Consume('"')) return false;
                var builder = new StringBuilder();
                while (index < text.Length)
                {
                    char c = text[index++];
                    if (c == '"')
                    {
                        if (builder.Length > MaxStringChars) return false;
                        result = builder.ToString();
                        return true;
                    }
                    if (c == '\\')
                    {
                        if (index >= text.Length) return false;
                        char escaped = text[index++];
                        switch (escaped)
                        {
                            case '"':
                            case '\\':
                            case '/':
                                builder.Append(escaped);
                                break;
                            case 'b': builder.Append('\b'); break;
                            case 'f': builder.Append('\f'); break;
                            case 'n': builder.Append('\n'); break;
                            case 'r': builder.Append('\r'); break;
                            case 't': builder.Append('\t'); break;
                            case 'u':
                                if (!TryHex4(out char decoded)) return false;
                                builder.Append(decoded);
                                break;
                            default:
                                return false;
                        }
                    }
                    else if (c < 0x20)
                    {
                        return false;
                    }
                    else
                    {
                        builder.Append(c);
                    }
                    if (builder.Length > MaxStringChars) return false;
                }
                return false;
            }

            private bool TryHex4(out char decoded)
            {
                decoded = '\0';
                if (index + 4 > text.Length) return false;
                int code = 0;
                for (int i = 0; i < 4; i++)
                {
                    char c = text[index++];
                    int nibble;
                    if (c >= '0' && c <= '9') nibble = c - '0';
                    else if (c >= 'a' && c <= 'f') nibble = c - 'a' + 10;
                    else if (c >= 'A' && c <= 'F') nibble = c - 'A' + 10;
                    else return false;
                    code = (code << 4) + nibble;
                }
                decoded = (char)code;
                return true;
            }

            private bool TryParseNumber(out double number)
            {
                number = 0;
                int start = index;
                if (Peek('-')) index++;
                if (index >= text.Length || !IsDigit(text[index])) return false;
                if (text[index] == '0')
                {
                    index++;
                }
                else
                {
                    while (index < text.Length && IsDigit(text[index])) index++;
                }
                if (index < text.Length && text[index] == '.')
                {
                    index++;
                    int fractionStart = index;
                    while (index < text.Length && IsDigit(text[index])) index++;
                    if (index == fractionStart) return false;
                }
                if (index < text.Length && (text[index] == 'e' || text[index] == 'E'))
                {
                    index++;
                    if (index < text.Length && (text[index] == '+' || text[index] == '-')) index++;
                    int exponentStart = index;
                    while (index < text.Length && IsDigit(text[index])) index++;
                    if (index == exponentStart) return false;
                }
                if (index - start > MaxNumberChars) return false;
                string token = text.Substring(start, index - start);
                return double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out number);
            }

            private bool ConsumeLiteral(string literal)
            {
                if (index + literal.Length > text.Length) return false;
                for (int i = 0; i < literal.Length; i++)
                {
                    if (text[index + i] != literal[i]) return false;
                }
                int end = index + literal.Length;
                if (end < text.Length)
                {
                    char next = text[end];
                    if (IsDigit(next) || (next >= 'a' && next <= 'z') || (next >= 'A' && next <= 'Z') || next == '_')
                        return false;
                }
                index = end;
                return true;
            }

            private void SkipWs()
            {
                while (index < text.Length)
                {
                    char c = text[index];
                    if (c != ' ' && c != '\n' && c != '\r' && c != '\t') return;
                    index++;
                }
            }

            private bool Consume(char expected)
            {
                if (index < text.Length && text[index] == expected)
                {
                    index++;
                    return true;
                }
                return false;
            }

            private bool Peek(char expected) => index < text.Length && text[index] == expected;

            private static bool IsDigit(char c) => c >= '0' && c <= '9';
        }
    }
}

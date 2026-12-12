using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace SilksongDeathCounter
{
    /// <summary>
    /// Self-contained JSON reader/writer for the slot data files.
    ///
    /// Unity's JsonUtility cannot be used here: for types defined in a plugin
    /// assembly loaded at runtime it silently drops nested custom classes, so
    /// the per-boss list never reached the disk (only the totals did). This
    /// small writer/reader has no dependency on Unity's serializer or on the
    /// game's bundled libraries and keeps the documented, hand-editable
    /// format.
    /// </summary>
    internal static class SlotJson
    {
        // ------------------------------------------------------------------ writing

        public static string Write(int version, SlotDeathData data, Func<DateTime, string> formatDate)
        {
            var sb = new StringBuilder(1024);
            sb.Append("{\n");
            sb.Append("    \"version\": ").Append(version.ToString(CultureInfo.InvariantCulture)).Append(",\n");
            sb.Append("    \"saveSlot\": ").Append(data.SaveSlot.ToString(CultureInfo.InvariantCulture)).Append(",\n");
            sb.Append("    \"totalDeaths\": ").Append(data.TotalDeaths.ToString(CultureInfo.InvariantCulture)).Append(",\n");
            sb.Append("    \"lastUpdated\": ").Append(Quote(formatDate(data.LastUpdated))).Append(",\n");
            sb.Append("    \"bosses\": [");

            bool first = true;
            foreach (var info in data.BossDeaths.Values)
            {
                sb.Append(first ? "\n" : ",\n");
                first = false;
                sb.Append("        {\n");
                sb.Append("            \"bossKey\": ").Append(Quote(info.BossKey)).Append(",\n");
                sb.Append("            \"modKey\": ").Append(Quote(info.ModKey)).Append(",\n");
                sb.Append("            \"deaths\": ").Append(info.DeathsCount.ToString(CultureInfo.InvariantCulture)).Append(",\n");
                sb.Append("            \"firstDeath\": ").Append(Quote(formatDate(info.FirstDeath))).Append(",\n");
                sb.Append("            \"lastDeath\": ").Append(Quote(formatDate(info.LastDeath))).Append(",\n");
                sb.Append("            \"defeated\": ").Append(info.Defeated ? "true" : "false").Append('\n');
                sb.Append("        }");
            }

            sb.Append(first ? "]\n" : "\n    ]\n");
            sb.Append("}\n");
            return sb.ToString();
        }

        private static string Quote(string value)
        {
            if (value == null) return "\"\"";
            var sb = new StringBuilder(value.Length + 2);
            sb.Append('"');
            foreach (char c in value)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20)
                            sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else
                            sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
            return sb.ToString();
        }

        // ------------------------------------------------------------------ reading

        /// <summary>
        /// Parses any JSON document into Dictionary&lt;string, object&gt; /
        /// List&lt;object&gt; / string / double / bool / null.
        /// Throws <see cref="FormatException"/> on malformed input.
        /// </summary>
        public static object Parse(string json)
        {
            if (json == null) throw new FormatException("No JSON text.");
            var parser = new Parser(json);
            object value = parser.ParseValue();
            parser.SkipWhitespace();
            if (!parser.AtEnd)
                throw new FormatException($"Unexpected data after JSON value at position {parser.Position}.");
            return value;
        }

        public static string GetString(Dictionary<string, object> obj, string key) =>
            obj.TryGetValue(key, out var v) && v is string s ? s : null;

        public static int GetInt(Dictionary<string, object> obj, string key, int fallback = 0)
        {
            if (!obj.TryGetValue(key, out var v)) return fallback;
            if (v is double d && !double.IsNaN(d) && !double.IsInfinity(d))
            {
                if (d >= int.MaxValue) return int.MaxValue;
                if (d <= int.MinValue) return int.MinValue;
                return (int)Math.Round(d);
            }
            if (v is string s && int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
                return parsed;
            return fallback;
        }

        public static bool GetBool(Dictionary<string, object> obj, string key) =>
            obj.TryGetValue(key, out var v) && v is bool b && b;

        private sealed class Parser
        {
            private readonly string _s;
            private int _i;

            public Parser(string s)
            {
                _s = s;
                // Tolerate a UTF-8 byte order mark left by text editors.
                if (_s.Length > 0 && _s[0] == '﻿') _i = 1;
            }

            public int Position => _i;
            public bool AtEnd => _i >= _s.Length;

            public void SkipWhitespace()
            {
                while (_i < _s.Length && char.IsWhiteSpace(_s[_i])) _i++;
            }

            public object ParseValue()
            {
                SkipWhitespace();
                if (AtEnd) throw new FormatException("Unexpected end of JSON.");

                char c = _s[_i];
                switch (c)
                {
                    case '{': return ParseObject();
                    case '[': return ParseArray();
                    case '"': return ParseString();
                    case 't': ExpectWord("true"); return true;
                    case 'f': ExpectWord("false"); return false;
                    case 'n': ExpectWord("null"); return null;
                    default:
                        if (c == '-' || (c >= '0' && c <= '9')) return ParseNumber();
                        throw new FormatException($"Unexpected character '{c}' at position {_i}.");
                }
            }

            private Dictionary<string, object> ParseObject()
            {
                var obj = new Dictionary<string, object>(StringComparer.Ordinal);
                _i++; // {
                SkipWhitespace();
                if (!AtEnd && _s[_i] == '}') { _i++; return obj; }

                while (true)
                {
                    SkipWhitespace();
                    if (AtEnd || _s[_i] != '"') throw new FormatException($"Expected a property name at position {_i}.");
                    string key = ParseString();
                    SkipWhitespace();
                    if (AtEnd || _s[_i] != ':') throw new FormatException($"Expected ':' at position {_i}.");
                    _i++;
                    obj[key] = ParseValue();
                    SkipWhitespace();
                    if (AtEnd) throw new FormatException("Unterminated object.");
                    if (_s[_i] == ',') { _i++; continue; }
                    if (_s[_i] == '}') { _i++; return obj; }
                    throw new FormatException($"Expected ',' or '}}' at position {_i}.");
                }
            }

            private List<object> ParseArray()
            {
                var list = new List<object>();
                _i++; // [
                SkipWhitespace();
                if (!AtEnd && _s[_i] == ']') { _i++; return list; }

                while (true)
                {
                    list.Add(ParseValue());
                    SkipWhitespace();
                    if (AtEnd) throw new FormatException("Unterminated array.");
                    if (_s[_i] == ',') { _i++; continue; }
                    if (_s[_i] == ']') { _i++; return list; }
                    throw new FormatException($"Expected ',' or ']' at position {_i}.");
                }
            }

            private string ParseString()
            {
                _i++; // opening quote
                var sb = new StringBuilder();
                while (true)
                {
                    if (AtEnd) throw new FormatException("Unterminated string.");
                    char c = _s[_i++];
                    if (c == '"') return sb.ToString();
                    if (c != '\\') { sb.Append(c); continue; }

                    if (AtEnd) throw new FormatException("Unterminated escape sequence.");
                    char e = _s[_i++];
                    switch (e)
                    {
                        case '"': sb.Append('"'); break;
                        case '\\': sb.Append('\\'); break;
                        case '/': sb.Append('/'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'u':
                            if (_i + 4 > _s.Length ||
                                !int.TryParse(_s.Substring(_i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int code))
                                throw new FormatException($"Invalid \\u escape at position {_i}.");
                            sb.Append((char)code);
                            _i += 4;
                            break;
                        default:
                            throw new FormatException($"Invalid escape '\\{e}' at position {_i - 1}.");
                    }
                }
            }

            private double ParseNumber()
            {
                int start = _i;
                if (_s[_i] == '-') _i++;
                while (_i < _s.Length && "0123456789+-.eE".IndexOf(_s[_i]) >= 0) _i++;
                string token = _s.Substring(start, _i - start);
                if (!double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out double value))
                    throw new FormatException($"Invalid number '{token}' at position {start}.");
                return value;
            }

            private void ExpectWord(string word)
            {
                if (string.CompareOrdinal(_s, _i, word, 0, word.Length) != 0)
                    throw new FormatException($"Expected '{word}' at position {_i}.");
                _i += word.Length;
            }
        }
    }
}

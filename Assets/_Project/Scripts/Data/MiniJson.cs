using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace AlDana
{
    /// <summary>
    /// Small JSON reader and writer shared by the importers, the tests and the runtime data files.
    /// Objects become Dictionary&lt;string, object&gt;, arrays List&lt;object&gt;, numbers double.
    /// </summary>
    public static class MiniJson
    {
        public static object Parse(string json)
        {
            if (json == null) throw new ArgumentNullException(nameof(json));
            var p = new Parser(json);
            p.SkipWs();
            var v = p.ReadValue();
            p.SkipWs();
            if (!p.End) throw p.Error("unexpected characters after the JSON value");
            return v;
        }

        public static Dictionary<string, object> ParseObject(string json)
        {
            var o = Parse(json) as Dictionary<string, object>;
            if (o == null) throw new FormatException("JSON root is not an object");
            return o;
        }

        sealed class Parser
        {
            readonly string s;
            int i;

            public Parser(string text)
            {
                s = text;
                i = text.Length > 0 && text[0] == '﻿' ? 1 : 0;
            }

            public bool End => i >= s.Length;

            public FormatException Error(string msg)
            {
                int line = 1, col = 1;
                for (int k = 0; k < i && k < s.Length; k++)
                {
                    if (s[k] == '\n') { line++; col = 1; } else col++;
                }
                return new FormatException($"JSON error at line {line}, column {col}: {msg}");
            }

            public void SkipWs()
            {
                while (i < s.Length)
                {
                    char c = s[i];
                    if (c == ' ' || c == '\t' || c == '\n' || c == '\r') i++;
                    else break;
                }
            }

            public object ReadValue()
            {
                if (End) throw Error("unexpected end of text");
                char c = s[i];
                switch (c)
                {
                    case '{': return ReadObject();
                    case '[': return ReadArray();
                    case '"': return ReadString();
                    case 't': Expect("true"); return true;
                    case 'f': Expect("false"); return false;
                    case 'n': Expect("null"); return null;
                }
                if (c == '-' || (c >= '0' && c <= '9')) return ReadNumber();
                throw Error($"unexpected character '{c}'");
            }

            void Expect(string word)
            {
                if (string.CompareOrdinal(s, i, word, 0, word.Length) != 0) throw Error($"expected '{word}'");
                i += word.Length;
            }

            Dictionary<string, object> ReadObject()
            {
                var o = new Dictionary<string, object>();
                i++; // {
                SkipWs();
                if (!End && s[i] == '}') { i++; return o; }
                while (true)
                {
                    SkipWs();
                    if (End || s[i] != '"') throw Error("expected a property name");
                    string key = ReadString();
                    SkipWs();
                    if (End || s[i] != ':') throw Error("expected ':'");
                    i++;
                    SkipWs();
                    o[key] = ReadValue();
                    SkipWs();
                    if (End) throw Error("unexpected end inside an object");
                    if (s[i] == ',') { i++; continue; }
                    if (s[i] == '}') { i++; return o; }
                    throw Error("expected ',' or '}'");
                }
            }

            List<object> ReadArray()
            {
                var a = new List<object>();
                i++; // [
                SkipWs();
                if (!End && s[i] == ']') { i++; return a; }
                while (true)
                {
                    SkipWs();
                    a.Add(ReadValue());
                    SkipWs();
                    if (End) throw Error("unexpected end inside an array");
                    if (s[i] == ',') { i++; continue; }
                    if (s[i] == ']') { i++; return a; }
                    throw Error("expected ',' or ']'");
                }
            }

            string ReadString()
            {
                var sb = new StringBuilder();
                i++; // opening quote
                while (true)
                {
                    if (End) throw Error("unterminated string");
                    char c = s[i++];
                    if (c == '"') return sb.ToString();
                    if (c != '\\') { sb.Append(c); continue; }
                    if (End) throw Error("unterminated escape");
                    char e = s[i++];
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
                            if (i + 4 > s.Length) throw Error("bad unicode escape");
                            sb.Append((char)int.Parse(s.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                            i += 4;
                            break;
                        default: throw Error($"bad escape '\\{e}'");
                    }
                }
            }

            object ReadNumber()
            {
                int start = i;
                if (s[i] == '-') i++;
                while (i < s.Length && "0123456789+-.eE".IndexOf(s[i]) >= 0) i++;
                string t = s.Substring(start, i - start);
                if (!double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out double d))
                    throw Error($"bad number '{t}'");
                return d;
            }
        }

        // ------------------------------------------------------------------ writer
        public static string Serialize(object value, bool pretty = false)
        {
            var sb = new StringBuilder();
            Write(sb, value, pretty, 0);
            return sb.ToString();
        }

        static void Write(StringBuilder sb, object v, bool pretty, int depth)
        {
            switch (v)
            {
                case null: sb.Append("null"); return;
                case string str: WriteString(sb, str); return;
                case bool b: sb.Append(b ? "true" : "false"); return;
                case IDictionary dict:
                {
                    sb.Append('{');
                    bool first = true;
                    foreach (DictionaryEntry kv in dict)
                    {
                        if (!first) sb.Append(',');
                        first = false;
                        if (pretty) { sb.Append('\n').Append(' ', (depth + 1) * 2); }
                        WriteString(sb, kv.Key.ToString());
                        sb.Append(pretty ? ": " : ":");
                        Write(sb, kv.Value, pretty, depth + 1);
                    }
                    if (pretty && !first) sb.Append('\n').Append(' ', depth * 2);
                    sb.Append('}');
                    return;
                }
                case IEnumerable list:
                {
                    sb.Append('[');
                    bool first = true;
                    foreach (var item in list)
                    {
                        if (!first) sb.Append(pretty ? ", " : ",");
                        first = false;
                        Write(sb, item, pretty, depth + 1);
                    }
                    sb.Append(']');
                    return;
                }
                case float f: sb.Append(f.ToString("R", CultureInfo.InvariantCulture)); return;
                case double d: sb.Append(d.ToString("R", CultureInfo.InvariantCulture)); return;
                case IFormattable num: sb.Append(num.ToString(null, CultureInfo.InvariantCulture)); return;
                default: WriteString(sb, v.ToString()); return;
            }
        }

        static void WriteString(StringBuilder sb, string str)
        {
            sb.Append('"');
            foreach (char c in str)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }
    }

    /// <summary>Typed lookups on parsed JSON objects. Missing keys return the given default.</summary>
    public static class JsonExt
    {
        public static Dictionary<string, object> Obj(this Dictionary<string, object> o, string key)
            => o != null && o.TryGetValue(key, out var v) ? v as Dictionary<string, object> : null;

        public static List<object> Arr(this Dictionary<string, object> o, string key)
            => o != null && o.TryGetValue(key, out var v) ? v as List<object> : null;

        public static bool Has(this Dictionary<string, object> o, string key) => o != null && o.ContainsKey(key);

        public static double Num(this Dictionary<string, object> o, string key, double def = double.NaN)
        {
            if (o == null || !o.TryGetValue(key, out var v) || v == null) return def;
            if (v is double d) return d;
            if (v is bool b) return b ? 1 : 0;
            if (v is string s && double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double p)) return p;
            return def;
        }

        public static float F(this Dictionary<string, object> o, string key, float def = 0f)
        {
            double d = o.Num(key);
            return double.IsNaN(d) ? def : (float)d;
        }

        public static int I(this Dictionary<string, object> o, string key, int def = 0)
        {
            double d = o.Num(key);
            return double.IsNaN(d) ? def : (int)Math.Round(d);
        }

        public static string Str(this Dictionary<string, object> o, string key, string def = null)
            => o != null && o.TryGetValue(key, out var v) && v != null ? (v as string ?? Convert.ToString(v, CultureInfo.InvariantCulture)) : def;

        public static bool Bool(this Dictionary<string, object> o, string key, bool def = false)
            => o != null && o.TryGetValue(key, out var v) && v is bool b ? b : def;

        /// <summary>Required number: throws when the key is missing, so importers never fall back to an invented value.</summary>
        public static float Req(this Dictionary<string, object> o, string key, string context)
        {
            double d = o.Num(key);
            if (double.IsNaN(d)) throw new FormatException($"{context}: missing number '{key}'");
            return (float)d;
        }

        public static float[] Floats(this List<object> a)
        {
            if (a == null) return new float[0];
            var r = new float[a.Count];
            for (int k = 0; k < a.Count; k++) r[k] = a[k] is double d ? (float)d : 0f;
            return r;
        }

        public static int[] Ints(this List<object> a)
        {
            if (a == null) return new int[0];
            var r = new int[a.Count];
            for (int k = 0; k < a.Count; k++) r[k] = a[k] is double d ? (int)Math.Round(d) : 0;
            return r;
        }
    }
}

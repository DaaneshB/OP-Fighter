using System;
using System.Collections.Generic;
using System.Text;

namespace OPFighter.Core.Data
{
    public enum JsonKind : byte { Null, Bool, Int, String, Array, Object }

    /// <summary>
    /// A small JSON reader for character and move data. Numbers must be whole (the simulation has
    /// no floating point), so a value like 1.5 is a load error rather than a silent rounding.
    /// No dependencies, so it runs the same in Unity, WebGL and the dotnet tests.
    /// </summary>
    public sealed class JsonValue
    {
        public JsonKind Kind;
        public bool Bool;
        public long Int;
        public string String;
        public List<JsonValue> Items;
        public List<KeyValuePair<string, JsonValue>> Fields;

        public JsonValue this[string key] => Get(key) ?? throw new FormatException($"Missing field '{key}'");
        public JsonValue this[int index] => Items[index];
        public int Count => Kind == JsonKind.Array ? Items.Count : Kind == JsonKind.Object ? Fields.Count : 0;

        public JsonValue Get(string key)
        {
            if (Kind != JsonKind.Object) return null;
            foreach (var f in Fields) if (f.Key == key) return f.Value;
            return null;
        }

        public bool Has(string key) => Get(key) != null;

        public int AsInt()
        {
            if (Kind != JsonKind.Int) throw new FormatException($"Expected a whole number, got {Kind}");
            if (Int < int.MinValue || Int > int.MaxValue) throw new FormatException("Number out of range");
            return (int)Int;
        }

        public string AsString() => Kind == JsonKind.String ? String : throw new FormatException($"Expected a string, got {Kind}");
        public bool AsBool() => Kind == JsonKind.Bool ? Bool : throw new FormatException($"Expected true or false, got {Kind}");

        public int IntOr(string key, int fallback) { var v = Get(key); return v == null ? fallback : v.AsInt(); }
        public string StringOr(string key, string fallback) { var v = Get(key); return v == null ? fallback : v.AsString(); }
    }

    public static class Json
    {
        public static JsonValue Parse(string text)
        {
            int i = 0;
            var v = ParseValue(text, ref i);
            SkipWhitespace(text, ref i);
            if (i != text.Length) throw Error(text, i, "Unexpected text after the end");
            return v;
        }

        private static JsonValue ParseValue(string s, ref int i)
        {
            SkipWhitespace(s, ref i);
            if (i >= s.Length) throw Error(s, i, "Unexpected end of input");
            char c = s[i];
            if (c == '{') return ParseObject(s, ref i);
            if (c == '[') return ParseArray(s, ref i);
            if (c == '"') return new JsonValue { Kind = JsonKind.String, String = ParseString(s, ref i) };
            if (c == '-' || (c >= '0' && c <= '9')) return ParseNumber(s, ref i);
            if (Match(s, ref i, "true")) return new JsonValue { Kind = JsonKind.Bool, Bool = true };
            if (Match(s, ref i, "false")) return new JsonValue { Kind = JsonKind.Bool, Bool = false };
            if (Match(s, ref i, "null")) return new JsonValue { Kind = JsonKind.Null };
            throw Error(s, i, $"Unexpected character '{c}'");
        }

        private static JsonValue ParseObject(string s, ref int i)
        {
            var v = new JsonValue { Kind = JsonKind.Object, Fields = new List<KeyValuePair<string, JsonValue>>() };
            i++; // {
            SkipWhitespace(s, ref i);
            if (i < s.Length && s[i] == '}') { i++; return v; }
            while (true)
            {
                SkipWhitespace(s, ref i);
                if (i >= s.Length || s[i] != '"') throw Error(s, i, "Expected a field name");
                string key = ParseString(s, ref i);
                SkipWhitespace(s, ref i);
                if (i >= s.Length || s[i] != ':') throw Error(s, i, "Expected ':'");
                i++;
                if (v.Get(key) != null) throw Error(s, i, $"Duplicate field '{key}'");
                v.Fields.Add(new KeyValuePair<string, JsonValue>(key, ParseValue(s, ref i)));
                SkipWhitespace(s, ref i);
                if (i < s.Length && s[i] == ',') { i++; continue; }
                if (i < s.Length && s[i] == '}') { i++; return v; }
                throw Error(s, i, "Expected ',' or '}'");
            }
        }

        private static JsonValue ParseArray(string s, ref int i)
        {
            var v = new JsonValue { Kind = JsonKind.Array, Items = new List<JsonValue>() };
            i++; // [
            SkipWhitespace(s, ref i);
            if (i < s.Length && s[i] == ']') { i++; return v; }
            while (true)
            {
                v.Items.Add(ParseValue(s, ref i));
                SkipWhitespace(s, ref i);
                if (i < s.Length && s[i] == ',') { i++; continue; }
                if (i < s.Length && s[i] == ']') { i++; return v; }
                throw Error(s, i, "Expected ',' or ']'");
            }
        }

        private static string ParseString(string s, ref int i)
        {
            var sb = new StringBuilder();
            i++; // opening quote
            while (i < s.Length)
            {
                char c = s[i++];
                if (c == '"') return sb.ToString();
                if (c != '\\') { sb.Append(c); continue; }
                if (i >= s.Length) break;
                char e = s[i++];
                switch (e)
                {
                    case '"': sb.Append('"'); break;
                    case '\\': sb.Append('\\'); break;
                    case '/': sb.Append('/'); break;
                    case 'n': sb.Append('\n'); break;
                    case 't': sb.Append('\t'); break;
                    case 'r': sb.Append('\r'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'u':
                        if (i + 4 > s.Length) throw Error(s, i, "Bad \\u escape");
                        sb.Append((char)Convert.ToInt32(s.Substring(i, 4), 16));
                        i += 4;
                        break;
                    default: throw Error(s, i, $"Bad escape '\\{e}'");
                }
            }
            throw Error(s, i, "Unterminated string");
        }

        private static JsonValue ParseNumber(string s, ref int i)
        {
            int start = i;
            if (s[i] == '-') i++;
            while (i < s.Length && s[i] >= '0' && s[i] <= '9') i++;
            if (i < s.Length && (s[i] == '.' || s[i] == 'e' || s[i] == 'E'))
                throw Error(s, start, "Only whole numbers are allowed (the game uses no fractions)");
            string digits = s.Substring(start, i - start);
            if (digits == "-" || digits.Length == 0) throw Error(s, start, "Bad number");
            return new JsonValue { Kind = JsonKind.Int, Int = long.Parse(digits, System.Globalization.CultureInfo.InvariantCulture) };
        }

        private static bool Match(string s, ref int i, string word)
        {
            if (string.CompareOrdinal(s, i, word, 0, word.Length) != 0) return false;
            i += word.Length;
            return true;
        }

        private static void SkipWhitespace(string s, ref int i)
        {
            while (i < s.Length && (s[i] == ' ' || s[i] == '\t' || s[i] == '\n' || s[i] == '\r')) i++;
        }

        private static FormatException Error(string s, int i, string message)
        {
            int line = 1, col = 1;
            for (int k = 0; k < i && k < s.Length; k++)
            {
                if (s[k] == '\n') { line++; col = 1; } else col++;
            }
            return new FormatException($"JSON error at line {line}, column {col}: {message}");
        }
    }
}

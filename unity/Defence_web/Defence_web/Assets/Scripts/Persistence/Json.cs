using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace DefenceWeb.Persistence
{
    /// <summary>
    /// 작은 JSON 파서·작성기. 결과는 Dictionary&lt;string, object&gt;, List&lt;object&gt;, double, string, bool, null.
    /// 외부 패키지 없이 웹 저장 JSON을 그대로 읽고 쓰기 위해 사용한다.
    /// </summary>
    public static class Json
    {
        public sealed class ParseException : Exception
        {
            public ParseException(string message) : base(message) { }
        }

        public static object Parse(string text)
        {
            if (text == null) throw new ParseException("빈 JSON");
            int i = 0;
            object value = ReadValue(text, ref i);
            SkipSpace(text, ref i);
            if (i != text.Length) throw new ParseException("JSON 끝에 남은 문자");
            return value;
        }

        private static void SkipSpace(string s, ref int i)
        {
            while (i < s.Length && (s[i] == ' ' || s[i] == '\t' || s[i] == '\n' || s[i] == '\r')) i++;
        }

        private static object ReadValue(string s, ref int i)
        {
            SkipSpace(s, ref i);
            if (i >= s.Length) throw new ParseException("JSON이 끝났습니다");
            char c = s[i];
            if (c == '{') return ReadObject(s, ref i);
            if (c == '[') return ReadArray(s, ref i);
            if (c == '"') return ReadString(s, ref i);
            if (Match(s, ref i, "true")) return true;
            if (Match(s, ref i, "false")) return false;
            if (Match(s, ref i, "null")) return null;
            return ReadNumber(s, ref i);
        }

        private static bool Match(string s, ref int i, string word)
        {
            if (string.CompareOrdinal(s, i, word, 0, word.Length) != 0) return false;
            i += word.Length;
            return true;
        }

        private static Dictionary<string, object> ReadObject(string s, ref int i)
        {
            var result = new Dictionary<string, object>();
            i++;
            SkipSpace(s, ref i);
            if (i < s.Length && s[i] == '}') { i++; return result; }
            while (true)
            {
                SkipSpace(s, ref i);
                if (i >= s.Length || s[i] != '"') throw new ParseException("객체 키가 필요합니다");
                string key = ReadString(s, ref i);
                SkipSpace(s, ref i);
                if (i >= s.Length || s[i] != ':') throw new ParseException("':'가 필요합니다");
                i++;
                result[key] = ReadValue(s, ref i);
                SkipSpace(s, ref i);
                if (i < s.Length && s[i] == ',') { i++; continue; }
                if (i < s.Length && s[i] == '}') { i++; return result; }
                throw new ParseException("객체가 닫히지 않았습니다");
            }
        }

        private static List<object> ReadArray(string s, ref int i)
        {
            var result = new List<object>();
            i++;
            SkipSpace(s, ref i);
            if (i < s.Length && s[i] == ']') { i++; return result; }
            while (true)
            {
                result.Add(ReadValue(s, ref i));
                SkipSpace(s, ref i);
                if (i < s.Length && s[i] == ',') { i++; continue; }
                if (i < s.Length && s[i] == ']') { i++; return result; }
                throw new ParseException("배열이 닫히지 않았습니다");
            }
        }

        private static string ReadString(string s, ref int i)
        {
            var sb = new StringBuilder();
            i++;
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
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case 'u':
                        if (i + 4 > s.Length) throw new ParseException("잘못된 \\u 이스케이프");
                        sb.Append((char)int.Parse(s.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                        i += 4;
                        break;
                    default: throw new ParseException("잘못된 이스케이프");
                }
            }
            throw new ParseException("문자열이 닫히지 않았습니다");
        }

        private static double ReadNumber(string s, ref int i)
        {
            int start = i;
            if (i < s.Length && s[i] == '-') i++;
            while (i < s.Length && (char.IsDigit(s[i]) || s[i] == '.' || s[i] == 'e' || s[i] == 'E' || s[i] == '+' || s[i] == '-')) i++;
            if (i == start) throw new ParseException("알 수 없는 값");
            if (!double.TryParse(s.Substring(start, i - start), NumberStyles.Float, CultureInfo.InvariantCulture, out double value))
                throw new ParseException("잘못된 숫자");
            return value;
        }

        /// <summary>JSON 작성기. 숫자는 JS JSON.stringify처럼 정수는 소수점 없이 쓴다.</summary>
        public sealed class Writer
        {
            private readonly StringBuilder _sb = new StringBuilder();
            private readonly Stack<bool> _first = new Stack<bool>();

            public Writer BeginObject() { Separator(); _sb.Append('{'); _first.Push(true); return this; }
            public Writer EndObject() { _sb.Append('}'); _first.Pop(); return this; }
            public Writer BeginArray() { Separator(); _sb.Append('['); _first.Push(true); return this; }
            public Writer EndArray() { _sb.Append(']'); _first.Pop(); return this; }

            public Writer Key(string key)
            {
                Separator();
                WriteString(key);
                _sb.Append(':');
                _pendingValueAfterKey = true;
                return this;
            }

            private bool _pendingValueAfterKey;

            private void Separator()
            {
                if (_pendingValueAfterKey) { _pendingValueAfterKey = false; return; }
                if (_first.Count == 0) return;
                if (_first.Peek()) { _first.Pop(); _first.Push(false); }
                else _sb.Append(',');
            }

            public Writer Value(double v) { Separator(); _sb.Append(Number(v)); return this; }
            public Writer Value(bool v) { Separator(); _sb.Append(v ? "true" : "false"); return this; }
            public Writer Value(string v) { Separator(); if (v == null) _sb.Append("null"); else WriteString(v); return this; }
            public Writer Null() { Separator(); _sb.Append("null"); return this; }

            private void WriteString(string v)
            {
                _sb.Append('"');
                foreach (char c in v)
                {
                    switch (c)
                    {
                        case '"': _sb.Append("\\\""); break;
                        case '\\': _sb.Append("\\\\"); break;
                        case '\n': _sb.Append("\\n"); break;
                        case '\r': _sb.Append("\\r"); break;
                        case '\t': _sb.Append("\\t"); break;
                        default:
                            if (c < 0x20) _sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                            else _sb.Append(c);
                            break;
                    }
                }
                _sb.Append('"');
            }

            public override string ToString() => _sb.ToString();
        }

        public static string Number(double v)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) return "null";
            if (Math.Floor(v) == v && Math.Abs(v) < 1e15) return ((long)v).ToString(CultureInfo.InvariantCulture);
            return v.ToString("R", CultureInfo.InvariantCulture);
        }
    }
}

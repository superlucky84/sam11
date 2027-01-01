using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Sam11.Core
{
    /// <summary>데이터 파일을 읽는 작은 JSON 해석기. 외부 라이브러리를 쓰지 않으려고 직접 둔다.</summary>
    public sealed class JsonValue
    {
        private readonly object _value;
        private readonly string _path;

        private JsonValue(object value, string path)
        {
            _value = value;
            _path = path;
        }

        public static JsonValue Parse(string text) => new JsonValue(new Reader(text).ReadDocument(), "$");

        public bool IsNull => _value == null;
        public string AsString => Get<string>("문자열");
        public bool AsBool => Get<bool>("참거짓");
        public double AsDouble => Get<double>("숫자");

        public int AsInt
        {
            get
            {
                double number = AsDouble;
                if (number != Math.Floor(number)) throw new FormatException($"{_path}: 정수가 아니다 ({number})");
                return checked((int)number);
            }
        }

        public JsonValue this[string key] =>
            Find(key) ?? throw new FormatException($"{_path}: '{key}' 항목이 없다");

        /// <summary>없으면 null</summary>
        public JsonValue Find(string key) =>
            Get<Dictionary<string, object>>("객체").TryGetValue(key, out object value)
                ? new JsonValue(value, $"{_path}.{key}")
                : null;

        public IEnumerable<JsonValue> Items
        {
            get
            {
                List<object> list = Get<List<object>>("배열");
                for (int i = 0; i < list.Count; i++) yield return new JsonValue(list[i], $"{_path}[{i}]");
            }
        }

        private T Get<T>(string expected) =>
            _value is T typed ? typed : throw new FormatException($"{_path}: {expected}이(가) 아니다");

        private sealed class Reader
        {
            private readonly string _text;
            private int _pos;

            public Reader(string text) => _text = text;

            public object ReadDocument()
            {
                if (_text.Length > 0 && _text[0] == '\uFEFF') _pos = 1;
                object value = ReadValue();
                SkipSpace();
                if (_pos != _text.Length) throw Error("끝에 남은 글자가 있다");
                return value;
            }

            private object ReadValue()
            {
                switch (Peek())
                {
                    case '{': return ReadObject();
                    case '[': return ReadArray();
                    case '"': return ReadString();
                    case 't': return ReadWord("true", true);
                    case 'f': return ReadWord("false", false);
                    case 'n': return ReadWord("null", null);
                    default: return ReadNumber();
                }
            }

            private Dictionary<string, object> ReadObject()
            {
                var result = new Dictionary<string, object>();
                _pos++;
                if (Peek() == '}')
                {
                    _pos++;
                    return result;
                }
                while (true)
                {
                    if (Peek() != '"') throw Error("항목 이름이 필요하다");
                    string key = ReadString();
                    Expect(':');
                    if (!result.TryAdd(key, ReadValue())) throw Error($"'{key}' 항목이 두 번 나온다");
                    if (Peek() == '}')
                    {
                        _pos++;
                        return result;
                    }
                    Expect(',');
                }
            }

            private List<object> ReadArray()
            {
                var result = new List<object>();
                _pos++;
                if (Peek() == ']')
                {
                    _pos++;
                    return result;
                }
                while (true)
                {
                    result.Add(ReadValue());
                    if (Peek() == ']')
                    {
                        _pos++;
                        return result;
                    }
                    Expect(',');
                }
            }

            private string ReadString()
            {
                var builder = new StringBuilder();
                _pos++;
                while (true)
                {
                    if (_pos >= _text.Length) throw Error("문자열이 끝나지 않았다");
                    char c = _text[_pos++];
                    if (c == '"') return builder.ToString();
                    if (c != '\\')
                    {
                        builder.Append(c);
                        continue;
                    }
                    if (_pos >= _text.Length) throw Error("문자열이 끝나지 않았다");
                    char escape = _text[_pos++];
                    switch (escape)
                    {
                        case 'n': builder.Append('\n'); break;
                        case 't': builder.Append('\t'); break;
                        case 'r': builder.Append('\r'); break;
                        case 'b': builder.Append('\b'); break;
                        case 'f': builder.Append('\f'); break;
                        case '"':
                        case '\\':
                        case '/': builder.Append(escape); break;
                        case 'u':
                            if (_pos + 4 > _text.Length || !ushort.TryParse(_text.Substring(_pos, 4),
                                    NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out ushort code))
                                throw Error("잘못된 유니코드 표기");
                            builder.Append((char)code);
                            _pos += 4;
                            break;
                        default: throw Error($"모르는 표기 \\{escape}");
                    }
                }
            }

            private object ReadWord(string word, object value)
            {
                if (string.CompareOrdinal(_text, _pos, word, 0, word.Length) != 0) throw Error("모르는 값");
                _pos += word.Length;
                return value;
            }

            private object ReadNumber()
            {
                int start = _pos;
                while (_pos < _text.Length && "+-.0123456789eE".IndexOf(_text[_pos]) >= 0) _pos++;
                if (!double.TryParse(_text.Substring(start, _pos - start), NumberStyles.Float,
                        CultureInfo.InvariantCulture, out double number))
                    throw Error("모르는 값");
                return number;
            }

            private char Peek()
            {
                SkipSpace();
                if (_pos >= _text.Length) throw Error("내용이 중간에 끝났다");
                return _text[_pos];
            }

            private void Expect(char c)
            {
                if (Peek() != c) throw Error($"'{c}'이(가) 필요하다");
                _pos++;
            }

            private void SkipSpace()
            {
                while (_pos < _text.Length && " \t\r\n".IndexOf(_text[_pos]) >= 0) _pos++;
            }

            private FormatException Error(string message)
            {
                int line = 1;
                for (int i = 0; i < _pos && i < _text.Length; i++)
                    if (_text[i] == '\n') line++;
                return new FormatException($"JSON {line}번째 줄: {message}");
            }
        }
    }
}

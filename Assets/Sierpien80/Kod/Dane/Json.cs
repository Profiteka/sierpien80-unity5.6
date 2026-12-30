using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Sierpien80
{
    /// <summary>Odczyt plików JSON z treścią scen. Brak pola nie jest błędem: takie pole ma <see cref="Exists"/> równe false.</summary>
    public sealed class Json : IEnumerable<Json>
    {
        private static readonly Json Missing = new Json(null, false);

        private readonly object value;

        private Json(object value, bool exists)
        {
            this.value = value;
            Exists = exists;
        }

        public bool Exists { get; }

        public string Text => (string)value;

        public float Number => (float)(double)value;

        public int Count => value is List<Json> list ? list.Count : 0;

        public Json this[string key] => value is Dictionary<string, Json> map && map.TryGetValue(key, out Json found) ? found : Missing;

        public Json this[int index] => ((List<Json>)value)[index];

        public IEnumerable<string> Keys => value is Dictionary<string, Json> map ? map.Keys : (IEnumerable<string>)Array.Empty<string>();

        public string TextOr(string other) => Exists && value != null ? Text : other;

        public float NumberOr(float other) => Exists && value != null ? Number : other;

        public float[] Numbers()
        {
            var numbers = new float[Count];
            for (int i = 0; i < numbers.Length; i++)
            {
                numbers[i] = this[i].Number;
            }
            return numbers;
        }

        public IEnumerator<Json> GetEnumerator() => (value as List<Json> ?? new List<Json>()).GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

        public static Json Parse(string text)
        {
            int at = 0;
            return new Json(ReadValue(text, ref at), true);
        }

        private static object ReadValue(string text, ref int at)
        {
            SkipSpace(text, ref at);
            switch (text[at])
            {
                case '{':
                    return ReadMap(text, ref at);
                case '[':
                    return ReadList(text, ref at);
                case '"':
                    return ReadText(text, ref at);
                case 't':
                    at += 4;
                    return true;
                case 'f':
                    at += 5;
                    return false;
                case 'n':
                    at += 4;
                    return null;
                default:
                    int start = at;
                    while (at < text.Length && "+-.eE0123456789".IndexOf(text[at]) >= 0)
                    {
                        at++;
                    }
                    return double.Parse(text.Substring(start, at - start), CultureInfo.InvariantCulture);
            }
        }

        private static Dictionary<string, Json> ReadMap(string text, ref int at)
        {
            var map = new Dictionary<string, Json>();
            at++;
            SkipSpace(text, ref at);
            while (text[at] != '}')
            {
                string key = ReadText(text, ref at);
                SkipSpace(text, ref at);
                at++;
                map[key] = new Json(ReadValue(text, ref at), true);
                SkipSpace(text, ref at);
                if (text[at] == ',')
                {
                    at++;
                    SkipSpace(text, ref at);
                }
            }
            at++;
            return map;
        }

        private static List<Json> ReadList(string text, ref int at)
        {
            var list = new List<Json>();
            at++;
            SkipSpace(text, ref at);
            while (text[at] != ']')
            {
                list.Add(new Json(ReadValue(text, ref at), true));
                SkipSpace(text, ref at);
                if (text[at] == ',')
                {
                    at++;
                    SkipSpace(text, ref at);
                }
            }
            at++;
            return list;
        }

        private static string ReadText(string text, ref int at)
        {
            var result = new StringBuilder();
            at++;
            while (text[at] != '"')
            {
                if (text[at] != '\\')
                {
                    result.Append(text[at++]);
                    continue;
                }
                char escaped = text[at + 1];
                at += 2;
                switch (escaped)
                {
                    case 'n':
                        result.Append('\n');
                        break;
                    case 't':
                        result.Append('\t');
                        break;
                    case 'u':
                        result.Append((char)int.Parse(text.Substring(at, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                        at += 4;
                        break;
                    default:
                        result.Append(escaped);
                        break;
                }
            }
            at++;
            return result.ToString();
        }

        private static void SkipSpace(string text, ref int at)
        {
            while (at < text.Length && char.IsWhiteSpace(text[at]))
            {
                at++;
            }
        }
    }
}

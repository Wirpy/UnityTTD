using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace UnityTTD.Core
{
    /// <summary>
    /// Writes and reads JSON. Core has no access to Unity's JSON tools, and those cannot read
    /// into named values anyway.
    /// </summary>
    internal static class SaveText
    {
        private const int DeepestNesting = 64;

        public static string Write(SaveNode node)
        {
            var text = new StringBuilder();
            Write(text, node.Values);
            return text.ToString();
        }

        public static SaveNode Read(string text)
        {
            int at = 0;
            var value = Read(text, ref at, 0);
            SkipSpace(text, ref at);
            if (at != text.Length || !(value is Dictionary<string, object> values)) throw new FormatException("Not a saved game.");
            return new SaveNode(values);
        }

        private static void Write(StringBuilder text, object value)
        {
            switch (value)
            {
                case null:
                    text.Append("null");
                    break;
                case bool flag:
                    text.Append(flag ? "true" : "false");
                    break;
                case long whole:
                    text.Append(whole.ToString(CultureInfo.InvariantCulture));
                    break;
                case double number:
                    // 17 digits give back exactly the same number. A point marks it as not whole.
                    var digits = number.ToString("G17", CultureInfo.InvariantCulture);
                    text.Append(digits);
                    if (digits.IndexOfAny(new[] { '.', 'E', 'N', 'I' }) < 0) text.Append(".0");
                    break;
                case string words:
                    WriteString(text, words);
                    break;
                case Dictionary<string, object> values:
                    text.Append('{');
                    bool first = true;
                    foreach (var pair in values)
                    {
                        if (!first) text.Append(',');
                        first = false;
                        WriteString(text, pair.Key);
                        text.Append(':');
                        Write(text, pair.Value);
                    }
                    text.Append('}');
                    break;
                case List<object> items:
                    text.Append('[');
                    for (int i = 0; i < items.Count; i++)
                    {
                        if (i > 0) text.Append(',');
                        Write(text, items[i]);
                    }
                    text.Append(']');
                    break;
                default:
                    throw new InvalidOperationException($"Cannot save a {value.GetType().Name}.");
            }
        }

        private static void WriteString(StringBuilder text, string words)
        {
            text.Append('"');
            foreach (char c in words)
            {
                if (c == '"' || c == '\\') text.Append('\\').Append(c);
                else if (c < ' ') text.Append("\\u").Append(((int)c).ToString("x4"));
                else text.Append(c);
            }
            text.Append('"');
        }

        private static void SkipSpace(string text, ref int at)
        {
            while (at < text.Length && char.IsWhiteSpace(text[at])) at++;
        }

        private static char Next(string text, ref int at)
        {
            SkipSpace(text, ref at);
            if (at >= text.Length) throw new FormatException("The saved game is cut short.");
            return text[at];
        }

        private static void Expect(string text, ref int at, char wanted)
        {
            if (Next(text, ref at) != wanted) throw new FormatException("The saved game is damaged.");
            at++;
        }

        private static object Read(string text, ref int at, int depth)
        {
            if (depth > DeepestNesting) throw new FormatException("The saved game is damaged.");
            char c = Next(text, ref at);
            if (c == '"') return ReadString(text, ref at);
            if (c == '{')
            {
                at++;
                var values = new Dictionary<string, object>();
                while (Next(text, ref at) != '}')
                {
                    if (values.Count > 0) Expect(text, ref at, ',');
                    if (Next(text, ref at) != '"') throw new FormatException("The saved game is damaged.");
                    var name = ReadString(text, ref at);
                    Expect(text, ref at, ':');
                    values[name] = Read(text, ref at, depth + 1);
                }
                at++;
                return values;
            }
            if (c == '[')
            {
                at++;
                var items = new List<object>();
                while (Next(text, ref at) != ']')
                {
                    if (items.Count > 0) Expect(text, ref at, ',');
                    items.Add(Read(text, ref at, depth + 1));
                }
                at++;
                return items;
            }

            int start = at;
            while (at < text.Length && ",]} \t\r\n".IndexOf(text[at]) < 0) at++;
            var word = text.Substring(start, at - start);
            if (word == "null") return null;
            if (word == "true") return true;
            if (word == "false") return false;
            if (word.IndexOfAny(new[] { '.', 'E', 'e', 'N', 'I' }) < 0) return long.Parse(word, CultureInfo.InvariantCulture);
            return double.Parse(word, NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        private static string ReadString(string text, ref int at)
        {
            at++;
            var words = new StringBuilder();
            while (at < text.Length)
            {
                char c = text[at++];
                if (c == '"') return words.ToString();
                if (c == '\\' && at < text.Length)
                {
                    c = text[at++];
                    if (c == 'u' && at + 4 <= text.Length)
                    {
                        c = (char)int.Parse(text.Substring(at, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                        at += 4;
                    }
                    else if (c == 'n') c = '\n';
                    else if (c == 't') c = '\t';
                    else if (c == 'r') c = '\r';
                }
                words.Append(c);
            }
            throw new FormatException("The saved game is cut short.");
        }
    }
}

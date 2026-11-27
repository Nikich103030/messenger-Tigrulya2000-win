using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Tigrulya2000
{
    internal sealed class Json
    {
        private readonly string text;
        private int position;

        private Json(string value)
        {
            text = value;
        }

        public static object Parse(string value)
        {
            Json parser = new Json(value);
            object result = parser.ReadValue(0);
            parser.SkipWhitespace();
            if (parser.position != parser.text.Length)
                throw new FormatException("Лишние данные после JSON.");
            return result;
        }

        public static string Stringify(object value)
        {
            StringBuilder result = new StringBuilder();
            WriteValue(result, value);
            return result.ToString();
        }

        private object ReadValue(int depth)
        {
            if (depth > 64) throw new FormatException("Слишком большая глубина JSON.");
            SkipWhitespace();
            if (position >= text.Length)
                throw new FormatException("Неожиданный конец JSON.");

            char ch = text[position];
            if (ch == '{') return ReadObject(depth);
            if (ch == '[') return ReadArray(depth);
            if (ch == '"') return ReadString();
            if (ch == 't') { ReadLiteral("true"); return true; }
            if (ch == 'f') { ReadLiteral("false"); return false; }
            if (ch == 'n') { ReadLiteral("null"); return null; }
            if (ch == '-' || (ch >= '0' && ch <= '9')) return ReadNumber();
            throw new FormatException("Некорректный JSON.");
        }

        private Dictionary<string, object> ReadObject(int depth)
        {
            Dictionary<string, object> result = new Dictionary<string, object>();
            position++;
            SkipWhitespace();
            if (Take('}')) return result;

            while (true)
            {
                SkipWhitespace();
                if (position >= text.Length || text[position] != '"')
                    throw new FormatException("Ожидалось имя свойства JSON.");
                string key = ReadString();
                SkipWhitespace();
                if (!Take(':')) throw new FormatException("Ожидалось двоеточие в JSON.");
                result[key] = ReadValue(depth + 1);
                SkipWhitespace();
                if (Take('}')) return result;
                if (!Take(',')) throw new FormatException("Ожидалась запятая в JSON.");
            }
        }

        private ArrayList ReadArray(int depth)
        {
            ArrayList result = new ArrayList();
            position++;
            SkipWhitespace();
            if (Take(']')) return result;

            while (true)
            {
                result.Add(ReadValue(depth + 1));
                SkipWhitespace();
                if (Take(']')) return result;
                if (!Take(',')) throw new FormatException("Ожидалась запятая в JSON.");
            }
        }

        private string ReadString()
        {
            StringBuilder result = new StringBuilder();
            position++;
            while (position < text.Length)
            {
                char ch = text[position++];
                if (ch == '"') return result.ToString();
                if (ch != '\\')
                {
                    if (ch < 32) throw new FormatException("Управляющий символ в строке JSON.");
                    result.Append(ch);
                    continue;
                }

                if (position >= text.Length) throw new FormatException("Некорректная escape-последовательность.");
                ch = text[position++];
                switch (ch)
                {
                    case '"': result.Append('"'); break;
                    case '\\': result.Append('\\'); break;
                    case '/': result.Append('/'); break;
                    case 'b': result.Append('\b'); break;
                    case 'f': result.Append('\f'); break;
                    case 'n': result.Append('\n'); break;
                    case 'r': result.Append('\r'); break;
                    case 't': result.Append('\t'); break;
                    case 'u':
                        if (position + 4 > text.Length) throw new FormatException("Некорректный Unicode в JSON.");
                        result.Append((char)Int32.Parse(text.Substring(position, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                        position += 4;
                        break;
                    default: throw new FormatException("Неизвестная escape-последовательность JSON.");
                }
            }
            throw new FormatException("Незакрытая строка JSON.");
        }

        private object ReadNumber()
        {
            int start = position;
            if (text[position] == '-') position++;
            while (position < text.Length && Char.IsDigit(text[position])) position++;
            if (position < text.Length && text[position] == '.')
            {
                position++;
                while (position < text.Length && Char.IsDigit(text[position])) position++;
            }
            if (position < text.Length && (text[position] == 'e' || text[position] == 'E'))
            {
                position++;
                if (position < text.Length && (text[position] == '+' || text[position] == '-')) position++;
                while (position < text.Length && Char.IsDigit(text[position])) position++;
            }
            string number = text.Substring(start, position - start);
            long integer;
            if (Int64.TryParse(number, NumberStyles.Integer, CultureInfo.InvariantCulture, out integer))
                return integer;
            return Double.Parse(number, NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        private void ReadLiteral(string literal)
        {
            if (position + literal.Length > text.Length ||
                String.CompareOrdinal(text, position, literal, 0, literal.Length) != 0)
                throw new FormatException("Некорректное значение JSON.");
            position += literal.Length;
        }

        private void SkipWhitespace()
        {
            while (position < text.Length && (text[position] == ' ' || text[position] == '\t' ||
                text[position] == '\r' || text[position] == '\n')) position++;
        }

        private bool Take(char expected)
        {
            if (position < text.Length && text[position] == expected)
            {
                position++;
                return true;
            }
            return false;
        }

        private static void WriteValue(StringBuilder output, object value)
        {
            if (value == null) { output.Append("null"); return; }
            string stringValue = value as string;
            if (stringValue != null) { WriteString(output, stringValue); return; }
            if (value is bool) { output.Append((bool)value ? "true" : "false"); return; }

            IDictionary<string, object> dictionary = value as IDictionary<string, object>;
            if (dictionary != null)
            {
                output.Append('{');
                bool first = true;
                foreach (KeyValuePair<string, object> entry in dictionary)
                {
                    if (!first) output.Append(',');
                    first = false;
                    WriteString(output, entry.Key);
                    output.Append(':');
                    WriteValue(output, entry.Value);
                }
                output.Append('}');
                return;
            }

            IEnumerable enumerable = value as IEnumerable;
            if (enumerable != null)
            {
                output.Append('[');
                bool first = true;
                foreach (object item in enumerable)
                {
                    if (!first) output.Append(',');
                    first = false;
                    WriteValue(output, item);
                }
                output.Append(']');
                return;
            }

            if (value is IFormattable)
                output.Append(((IFormattable)value).ToString(null, CultureInfo.InvariantCulture));
            else
                output.Append(Convert.ToString(value, CultureInfo.InvariantCulture));
        }

        private static void WriteString(StringBuilder output, string value)
        {
            output.Append('"');
            for (int i = 0; i < value.Length; i++)
            {
                char ch = value[i];
                switch (ch)
                {
                    case '"': output.Append("\\\""); break;
                    case '\\': output.Append("\\\\"); break;
                    case '\b': output.Append("\\b"); break;
                    case '\f': output.Append("\\f"); break;
                    case '\n': output.Append("\\n"); break;
                    case '\r': output.Append("\\r"); break;
                    case '\t': output.Append("\\t"); break;
                    default:
                        if (ch < 32) output.Append("\\u").Append(((int)ch).ToString("x4", CultureInfo.InvariantCulture));
                        else output.Append(ch);
                        break;
                }
            }
            output.Append('"');
        }
    }
}

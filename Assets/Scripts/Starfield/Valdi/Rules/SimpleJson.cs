using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Perception.Starfield.Valdi
{
    /// <summary>Small dependency-free JSON reader for the original data file, not Unity serialization.</summary>
    internal sealed class SimpleJson
    {
        private readonly string source;
        private int offset;
        private SimpleJson(string json) { source = json ?? throw new ArgumentNullException("json"); }

        public static object Parse(string json)
        {
            var reader = new SimpleJson(json);
            // A UTF-8 BOM may be preserved by a text loader.
            if (reader.source.Length > 0 && reader.source[0] == '\uFEFF') reader.offset++;
            object value = reader.ReadValue();
            reader.SkipSpace();
            if (reader.offset != reader.source.Length) throw reader.Error("Unexpected trailing content");
            return value;
        }

        private object ReadValue()
        {
            SkipSpace();
            if (offset >= source.Length) throw Error("Expected a JSON value");
            char c = source[offset];
            if (c == '"') return ReadString();
            if (c == '{') return ReadObject();
            if (c == '[') return ReadArray();
            if (c == 't') { Literal("true"); return true; }
            if (c == 'f') { Literal("false"); return false; }
            if (c == 'n') { Literal("null"); return null; }
            if (c == '-' || (c >= '0' && c <= '9')) return ReadNumber();
            throw Error("Unexpected JSON token");
        }

        private Dictionary<string, object> ReadObject()
        {
            offset++;
            var result = new Dictionary<string, object>(StringComparer.Ordinal);
            SkipSpace();
            if (Consume('}')) return result;
            while (true)
            {
                SkipSpace();
                if (offset >= source.Length || source[offset] != '"') throw Error("Expected an object key");
                string key = ReadString();
                SkipSpace();
                Require(':');
                result[key] = ReadValue();
                SkipSpace();
                if (Consume('}')) return result;
                Require(',');
            }
        }

        private List<object> ReadArray()
        {
            offset++;
            var result = new List<object>();
            SkipSpace();
            if (Consume(']')) return result;
            while (true)
            {
                result.Add(ReadValue());
                SkipSpace();
                if (Consume(']')) return result;
                Require(',');
            }
        }

        private string ReadString()
        {
            Require('"');
            var builder = new StringBuilder();
            while (offset < source.Length)
            {
                char c = source[offset++];
                if (c == '"') return builder.ToString();
                if (c < 0x20) throw Error("Unescaped control character in string");
                if (c != '\\') { builder.Append(c); continue; }
                if (offset >= source.Length) throw Error("Incomplete string escape");
                switch (source[offset++])
                {
                    case '"': builder.Append('"'); break;
                    case '\\': builder.Append('\\'); break;
                    case '/': builder.Append('/'); break;
                    case 'b': builder.Append('\b'); break;
                    case 'f': builder.Append('\f'); break;
                    case 'n': builder.Append('\n'); break;
                    case 'r': builder.Append('\r'); break;
                    case 't': builder.Append('\t'); break;
                    case 'u':
                        if (offset + 4 > source.Length) throw Error("Incomplete Unicode escape");
                        int code;
                        if (!int.TryParse(source.Substring(offset, 4), NumberStyles.HexNumber,
                            CultureInfo.InvariantCulture, out code)) throw Error("Invalid Unicode escape");
                        builder.Append((char)code); offset += 4; break;
                    default: throw Error("Invalid string escape");
                }
            }
            throw Error("Unterminated JSON string");
        }

        private double ReadNumber()
        {
            int start = offset;
            Consume('-');
            if (!Consume('0')) ReadDigits();
            if (Consume('.')) ReadDigits();
            if (Consume('e') || Consume('E'))
            {
                if (!Consume('+')) Consume('-');
                ReadDigits();
            }
            double value;
            if (!double.TryParse(source.Substring(start, offset - start), NumberStyles.Float,
                CultureInfo.InvariantCulture, out value) || double.IsInfinity(value) || double.IsNaN(value))
                throw Error("Invalid JSON number");
            return value;
        }

        private void ReadDigits()
        {
            int start = offset;
            while (offset < source.Length && source[offset] >= '0' && source[offset] <= '9') offset++;
            if (start == offset) throw Error("Expected decimal digits");
        }
        private void Literal(string text)
        {
            if (offset + text.Length > source.Length || source.Substring(offset, text.Length) != text)
                throw Error("Invalid JSON literal");
            offset += text.Length;
        }
        private void SkipSpace()
        { while (offset < source.Length && (source[offset] == ' ' || source[offset] == '\n' || source[offset] == '\r' || source[offset] == '\t')) offset++; }
        private bool Consume(char c)
        { if (offset < source.Length && source[offset] == c) { offset++; return true; } return false; }
        private void Require(char c)
        { if (!Consume(c)) throw Error("Expected '" + c + "'"); }
        private FormatException Error(string message)
        { return new FormatException(message + " at JSON offset " + offset + "."); }
    }
}

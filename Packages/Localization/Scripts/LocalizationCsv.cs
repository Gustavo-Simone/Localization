using System.Collections.Generic;
using System.Text;

namespace LocalizationSystem
{
    /// <summary>
    /// RFC 4180 reader shared by the runtime loader and the editor tools. A record only ends on a
    /// line break outside quotes, so multi-line cells (dialogue text) stay in one record.
    /// </summary>
    public static class LocalizationCsv
    {
        private static readonly char[] QuotedCharacters = { ',', '"', '\r', '\n' };

        /// <param name="text">Whole CSV document. A leading byte-order mark is ignored.</param>
        /// <param name="trimFields">Removes leading and trailing white space from every field.</param>
        public static List<string[]> Parse(string text, bool trimFields = true)
        {
            var records = new List<string[]>();
            if (string.IsNullOrEmpty(text)) return records;

            var record = new List<string>(64);
            var field = new StringBuilder(256);
            bool inQuotes = false;
            int length = text.Length;

            for (int i = text[0] == '﻿' ? 1 : 0; i < length; i++)
            {
                char c = text[i];
                if (inQuotes)
                {
                    if (c == '"')
                    {
                        // Two quotes in a row inside a quoted field are one literal quote.
                        if (i + 1 < length && text[i + 1] == '"') { field.Append('"'); i++; }
                        else inQuotes = false;
                    }
                    else if (c == '\r')
                    {
                        // Line breaks inside a cell are always reported as \n.
                        if (i + 1 < length && text[i + 1] == '\n') i++;
                        field.Append('\n');
                    }
                    else field.Append(c);
                }
                else if (c == '"') inQuotes = true;
                else if (c == ',') record.Add(Take(field, trimFields));
                else if (c == '\r' || c == '\n')
                {
                    if (c == '\r' && i + 1 < length && text[i + 1] == '\n') i++;
                    record.Add(Take(field, trimFields));
                    Flush(records, record);
                }
                else field.Append(c);
            }

            // Last record of a file that does not end with a line break.
            if (field.Length > 0 || record.Count > 0)
            {
                record.Add(Take(field, trimFields));
                Flush(records, record);
            }
            return records;
        }

        /// <summary>
        /// Writes records the way Google Sheets exports them, so a table that is read (untrimmed) and
        /// written back is the same file: a field is quoted only when it holds a comma, a quote or a
        /// line break, records are separated by CRLF and the last one has no line break.
        /// </summary>
        public static string Write(IEnumerable<string[]> records)
        {
            var text = new StringBuilder(1 << 16);
            bool first = true;
            foreach (string[] record in records)
            {
                if (!first) text.Append("\r\n");
                first = false;
                for (int i = 0; i < record.Length; i++)
                {
                    if (i > 0) text.Append(',');
                    string field = record[i] ?? string.Empty;
                    if (field.IndexOfAny(QuotedCharacters) < 0) text.Append(field);
                    else text.Append('"').Append(field.Replace("\"", "\"\"")).Append('"');
                }
            }
            return text.ToString();
        }

        private static string Take(StringBuilder field, bool trim)
        {
            string value = field.ToString();
            field.Length = 0;
            return trim ? value.Trim() : value;
        }

        private static void Flush(List<string[]> records, List<string> record)
        {
            // A blank line is a single empty field: skip it.
            if (!(record.Count == 1 && record[0].Length == 0)) records.Add(record.ToArray());
            record.Clear();
        }
    }
}

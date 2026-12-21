using System;
using System.Collections.Generic;

namespace LocalizationSystem.Editor
{
    /// <summary>
    /// A parsed localization CSV: where the ID, base text and language columns are, and the rows by ID.
    /// Layout: [HEADER],[ID],[BASE],[EN],[PT],... The first [ID] column is the key; a later [ID]
    /// column is the Indonesian language.
    /// </summary>
    public sealed class LocalizationTable
    {
        /// <summary>
        /// Every record of the file, header first, with the cells exactly as written in the file (read them
        /// with <see cref="Cell"/>, which trims). Record index + 1 is the spreadsheet row number.
        /// </summary>
        public List<string[]> Records { get; private set; }
        public string[] Header => Records[0];
        /// <summary>Column with the group label ([SHOP], [Quest]...), or -1.</summary>
        public int CategoryColumn { get; private set; } = -1;
        public int IdColumn { get; private set; } = -1;
        public int BaseColumn { get; private set; } = -1;
        /// <summary>Column index and language code ("EN", "PT"...) of every translation column.</summary>
        public List<KeyValuePair<int, string>> Languages { get; } = new List<KeyValuePair<int, string>>();
        /// <summary>Row of every ID. When an ID is repeated the last row is kept, as the game does.</summary>
        public Dictionary<string, string[]> Rows { get; } = new Dictionary<string, string[]>(StringComparer.Ordinal);
        /// <summary>IDs in file order, without repeats.</summary>
        public List<string> Ids { get; } = new List<string>();
        public List<string> DuplicateIds { get; } = new List<string>();

        private LocalizationTable() { }

        public static bool TryParse(string csv, out LocalizationTable table, out string error)
        {
            table = null;
            error = null;
            // Cells stay as written so the table can be saved again without touching the rest of the file.
            List<string[]> records = LocalizationCsv.Parse(csv, false);
            records.RemoveAll(record => record.Length == 1 && record[0].Trim().Length == 0);
            if (records.Count == 0)
            {
                error = "The file is empty.";
                return false;
            }

            var result = new LocalizationTable { Records = records };
            string[] header = records[0];
            for (int i = 0; i < header.Length; i++)
            {
                string name = HeaderName(header[i]);
                if (result.IdColumn < 0 && name == "ID") result.IdColumn = i;
                else if (result.BaseColumn < 0 && name == "BASE") result.BaseColumn = i;
            }
            if (result.IdColumn < 0 || result.BaseColumn < 0)
            {
                error = "The first row must contain the [ID] and [BASE] columns.";
                return false;
            }

            int firstLanguage = Math.Max(result.IdColumn, result.BaseColumn) + 1;
            if (Math.Min(result.IdColumn, result.BaseColumn) > 0) result.CategoryColumn = 0;
            for (int i = firstLanguage; i < header.Length; i++)
            {
                string name = HeaderName(header[i]);
                if (IsLanguageCode(name)) result.Languages.Add(new KeyValuePair<int, string>(i, name));
            }
            if (result.Languages.Count == 0)
            {
                error = "No language columns ([EN], [PT]...) were found after [BASE].";
                return false;
            }

            for (int r = 1; r < records.Count; r++)
            {
                string id = Cell(records[r], result.IdColumn);
                if (id.Length == 0) continue;
                if (!result.Rows.ContainsKey(id)) result.Ids.Add(id);
                else if (!result.DuplicateIds.Contains(id)) result.DuplicateIds.Add(id);
                result.Rows[id] = records[r];
            }

            table = result;
            return true;
        }

        public bool Contains(string id) => !string.IsNullOrEmpty(id) && Rows.ContainsKey(id);

        /// <summary>Base text of a row, or null when the table has no such ID.</summary>
        public string BaseText(string id)
        {
            return Rows.TryGetValue(id ?? string.Empty, out string[] row) ? Cell(row, BaseColumn) : null;
        }

        /// <summary>Text shown in editor previews: the EN cell, or the base text.</summary>
        public string Preview(string id)
        {
            if (!Rows.TryGetValue(id ?? string.Empty, out string[] row)) return null;
            foreach (KeyValuePair<int, string> language in Languages)
            {
                if (language.Value != "EN") continue;
                string english = Cell(row, language.Key);
                if (!LocalizationText.IsUnusable(Cell(row, BaseColumn), english)) return english;
                break;
            }
            return Cell(row, BaseColumn);
        }

        /// <summary>
        /// Replaces every cell the spreadsheet could not give ("Loading..." or an error such as #VALUE!)
        /// with the translation <paramref name="previous"/> has for the same ID and language, when the
        /// base text of the row is still the same. A cell with nothing to keep becomes empty, which
        /// shows English in game. <paramref name="previous"/> may be null.
        /// </summary>
        public void KeepPreviousTranslations(LocalizationTable previous, out int kept, out int emptied)
        {
            kept = 0;
            emptied = 0;
            var previousColumns = new Dictionary<string, int>(StringComparer.Ordinal);
            if (previous != null)
                foreach (KeyValuePair<int, string> language in previous.Languages)
                    previousColumns[language.Value] = language.Key;

            for (int r = 1; r < Records.Count; r++)
            {
                string[] row = Records[r];
                string id = Cell(row, IdColumn);
                if (id.Length == 0) continue;
                string baseText = Cell(row, BaseColumn);
                string[] before = null;
                bool sameBase = previous != null && previous.Rows.TryGetValue(id, out before) &&
                                Cell(before, previous.BaseColumn) == baseText;

                foreach (KeyValuePair<int, string> language in Languages)
                {
                    if (language.Key >= row.Length) continue;
                    string cell = row[language.Key];
                    bool unfinished = LocalizationText.IsSheetError(cell) ||
                                      (LocalizationText.IsLoading(cell) && !LocalizationText.IsLoading(baseText));
                    if (!unfinished) continue;

                    string keep = string.Empty;
                    if (sameBase && previousColumns.TryGetValue(language.Value, out int column) && column < before.Length)
                    {
                        string old = before[column] ?? string.Empty;
                        if (!LocalizationText.IsUnusable(baseText, old)) keep = old;
                    }
                    row[language.Key] = keep;
                    if (keep.Length > 0) kept++;
                    else emptied++;
                }
            }
        }

        /// <summary>A cell without the white space around it, or "" when the row has no such column.</summary>
        public static string Cell(string[] row, int column)
        {
            return row != null && column >= 0 && column < row.Length ? (row[column] ?? string.Empty).Trim() : string.Empty;
        }

        /// <summary>"[pt]" becomes "PT".</summary>
        public static string HeaderName(string header)
        {
            return (header ?? string.Empty).Trim().Trim('[', ']').Trim().ToUpperInvariant();
        }

        private static bool IsLanguageCode(string name)
        {
            if (name.Length < 2 || name.Length > 3) return false;
            for (int i = 0; i < name.Length; i++)
                if (name[i] < 'A' || name[i] > 'Z') return false;
            return true;
        }
    }
}

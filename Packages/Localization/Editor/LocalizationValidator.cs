using System.Collections.Generic;
using System.Text;

namespace LocalizationSystem.Editor
{
    /// <summary>What is wrong with a localization table, counted per kind with a few examples.</summary>
    public sealed class LocalizationValidation
    {
        private const int MaxSamples = 12;

        /// <summary>Cells the spreadsheet had not finished translating ("Loading...").</summary>
        public int LoadingCells;
        /// <summary>Cells holding a spreadsheet error (#VALUE!, #ERROR!...).</summary>
        public int ErrorCells;
        public int EmptyCells;
        /// <summary>Translations whose {0} placeholders differ from the base text beyond repair. They fall back to English in game.</summary>
        public int PlaceholderMismatches;
        /// <summary>Translations whose rich-text tags differ from the base text. Foreign tags are removed in game.</summary>
        public int TagChanges;
        public int DuplicateIds;
        /// <summary>Base texts a spreadsheet may reinterpret (leading = + - ') or a translator may reflow (line breaks, tags).</summary>
        public int RiskyBaseTexts;

        public readonly List<string> LoadingSamples = new List<string>();
        public readonly List<string> ErrorSamples = new List<string>();
        public readonly List<string> EmptySamples = new List<string>();
        public readonly List<string> PlaceholderSamples = new List<string>();
        public readonly List<string> TagSamples = new List<string>();
        public readonly List<string> DuplicateSamples = new List<string>();
        public readonly List<string> RiskySamples = new List<string>();

        /// <summary>Cells that must not ship: the table was exported before the sheet finished calculating.</summary>
        public bool HasUnfinishedCells => LoadingCells > 0 || ErrorCells > 0;
        public bool IsClean => !HasUnfinishedCells && EmptyCells == 0 && PlaceholderMismatches == 0 && DuplicateIds == 0;

        internal static void Add(List<string> samples, string sample)
        {
            if (samples.Count < MaxSamples) samples.Add(sample);
        }

        public string Summary()
        {
            var text = new StringBuilder();
            Line(text, LoadingCells, "cell(s) still 'Loading...'", LoadingSamples);
            Line(text, ErrorCells, "cell(s) with a spreadsheet error", ErrorSamples);
            Line(text, EmptyCells, "empty cell(s) (shown in English)", EmptySamples);
            Line(text, PlaceholderMismatches, "translation(s) with wrong {0} placeholders (shown in English)", PlaceholderSamples);
            Line(text, TagChanges, "translation(s) with changed rich-text tags", TagSamples);
            Line(text, DuplicateIds, "duplicated ID(s) (the last row wins)", DuplicateSamples);
            Line(text, RiskyBaseTexts, "base text(s) that translate unreliably", RiskySamples);
            return text.Length == 0 ? "No issues." : text.ToString().TrimEnd();
        }

        private static void Line(StringBuilder text, int count, string label, List<string> samples)
        {
            if (count == 0) return;
            text.Append(count).Append(' ').Append(label);
            if (samples.Count > 0)
            {
                text.Append(": ").Append(string.Join(", ", samples));
                if (count > samples.Count) text.Append(", ...");
            }
            text.Append('\n');
        }
    }

    public static class LocalizationValidator
    {
        public static LocalizationValidation Validate(LocalizationTable table)
        {
            var result = new LocalizationValidation();
            if (table == null) return result;

            result.DuplicateIds = table.DuplicateIds.Count;
            foreach (string id in table.DuplicateIds) LocalizationValidation.Add(result.DuplicateSamples, id);

            for (int r = 1; r < table.Records.Count; r++)
            {
                string[] row = table.Records[r];
                string id = LocalizationTable.Cell(row, table.IdColumn);
                if (id.Length == 0) continue;
                string baseText = LocalizationTable.Cell(row, table.BaseColumn);
                int sheetRow = r + 1;

                if (baseText.Length == 0)
                {
                    result.EmptyCells++;
                    LocalizationValidation.Add(result.EmptySamples, $"row {sheetRow} {id} [BASE]");
                    continue;
                }

                string risk = BaseTextRisk(baseText);
                if (risk != null)
                {
                    result.RiskyBaseTexts++;
                    LocalizationValidation.Add(result.RiskySamples, $"{id} ({risk})");
                }

                bool hasPlaceholder = baseText.IndexOf('{') >= 0;
                List<string> baseTags = baseText.IndexOf('<') >= 0 ? LocalizationText.Tags(baseText) : null;

                foreach (KeyValuePair<int, string> language in table.Languages)
                {
                    string cell = LocalizationTable.Cell(row, language.Key);
                    string where = $"row {sheetRow} {id} [{language.Value}]";
                    if (cell.Length == 0)
                    {
                        result.EmptyCells++;
                        LocalizationValidation.Add(result.EmptySamples, where);
                    }
                    else if (LocalizationText.IsLoading(cell) && !LocalizationText.IsLoading(baseText))
                    {
                        result.LoadingCells++;
                        LocalizationValidation.Add(result.LoadingSamples, where);
                    }
                    else if (LocalizationText.IsSheetError(cell))
                    {
                        result.ErrorCells++;
                        LocalizationValidation.Add(result.ErrorSamples, where);
                    }
                    else
                    {
                        // Only cells the game cannot use: placeholders the loader repairs are not a problem.
                        if (hasPlaceholder && LocalizationText.RepairPlaceholders(baseText, cell) == null)
                        {
                            result.PlaceholderMismatches++;
                            LocalizationValidation.Add(result.PlaceholderSamples, where);
                        }
                        if (baseTags != null && !SameTags(baseTags, LocalizationText.Tags(cell)))
                        {
                            result.TagChanges++;
                            LocalizationValidation.Add(result.TagSamples, where);
                        }
                    }
                }
            }
            return result;
        }

        /// <summary>Why a base text is fragile in a machine-translated sheet, or null when it is fine.</summary>
        public static string BaseTextRisk(string baseText)
        {
            if (string.IsNullOrEmpty(baseText)) return null;
            char first = baseText[0];
            if (first == '=' || first == '+' || first == '-' || first == '\'') return "starts with " + first;
            if (baseText.IndexOf('\n') >= 0) return "line break";
            if (LocalizationText.Tags(baseText).Count > 0) return "rich-text tag";
            return null;
        }

        private static bool SameTags(List<string> expected, List<string> actual)
        {
            if (expected.Count != actual.Count) return false;
            for (int i = 0; i < expected.Count; i++)
                if (expected[i] != actual[i]) return false;
            return true;
        }
    }
}

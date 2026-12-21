using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace LocalizationSystem
{
    /// <summary>
    /// Text hygiene for machine-translated tables (=GOOGLETRANSLATE). Translators drop or rewrite
    /// format placeholders and rich-text tags; these helpers detect cells that cannot be shown and
    /// repair the ones that can, so a broken cell falls back to English instead of reaching the player.
    /// </summary>
    public static class LocalizationText
    {
        /// <summary>What Google Sheets exports for a formula cell that has not finished calculating.</summary>
        public const string LoadingPlaceholder = "Loading...";

        private static readonly string[] SheetErrors =
            { "#N/A", "#REF!", "#VALUE!", "#ERROR!", "#NAME?", "#DIV/0!", "#NUM!", "#NULL!" };

        // {0} or {1:N0}; tolerant of the inner spaces and non-ASCII digits translators introduce.
        private static readonly Regex Placeholder =
            new Regex(@"\{\s*(\d+)\s*(:[^{}]*)?\}", RegexOptions.CultureInvariant);

        // <b>, </color>, <color=#FFD32A>, <sprite name="x">, and translated tags such as <kleur=groen>.
        // Not "a < b" or "<3": a tag starts with a letter or '#', optionally after '/'.
        private static readonly Regex Tag =
            new Regex(@"</?[\p{L}#][^<>]*>", RegexOptions.CultureInvariant);

        /// <summary>True when the cell is still being calculated by the spreadsheet.</summary>
        public static bool IsLoading(string cell)
        {
            return cell != null && cell.Trim() == LoadingPlaceholder;
        }

        /// <summary>True when the cell holds a spreadsheet error such as #VALUE! or raw formula text.</summary>
        public static bool IsSheetError(string cell)
        {
            if (string.IsNullOrEmpty(cell)) return false;
            string value = cell.Trim();
            if (value.Length == 0) return false;
            if (value[0] == '#')
            {
                for (int i = 0; i < SheetErrors.Length; i++)
                    if (string.Equals(value, SheetErrors[i], StringComparison.OrdinalIgnoreCase)) return true;
                return false;
            }
            return value.IndexOf("GOOGLETRANSLATE", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>
        /// True when a translation cell cannot be shown: blank, still loading, or a spreadsheet error.
        /// A row whose own source text is "Loading..." is not treated as loading.
        /// </summary>
        public static bool IsUnusable(string baseText, string cell)
        {
            if (string.IsNullOrWhiteSpace(cell)) return true;
            if (IsSheetError(cell)) return true;
            return IsLoading(cell) && !IsLoading(baseText);
        }

        /// <summary>
        /// Returns the translation ready to display, or null when it must not be used and the caller
        /// should fall back to English. Placeholders are rewritten to the exact form of the source
        /// text; tags that are not in the source text (translated or invented tags) are removed.
        /// </summary>
        public static string Sanitize(string baseText, string translation)
        {
            if (IsUnusable(baseText, translation)) return null;
            if (string.IsNullOrEmpty(baseText)) return translation;

            bool hasPlaceholder = baseText.IndexOf('{') >= 0;
            bool hasTag = baseText.IndexOf('<') >= 0;
            if (!hasPlaceholder && !hasTag) return translation;

            string result = translation;
            if (hasPlaceholder)
            {
                result = RepairPlaceholders(baseText, result);
                if (result == null) return null;
            }
            if (hasTag) result = RemoveForeignTags(baseText, result);
            return result;
        }

        /// <summary>Distinct placeholder indexes used by a text, in ascending order.</summary>
        public static List<int> PlaceholderIndexes(string text)
        {
            var indexes = new List<int>();
            if (string.IsNullOrEmpty(text)) return indexes;
            string normalized = NormalizeBraces(text);
            if (normalized.IndexOf('{') < 0) return indexes;
            foreach (Match match in Placeholder.Matches(normalized))
            {
                int index = ToInt(match.Groups[1].Value);
                if (index >= 0 && !indexes.Contains(index)) indexes.Add(index);
            }
            indexes.Sort();
            return indexes;
        }

        /// <summary>True when both texts use the same set of {n} placeholders.</summary>
        public static bool SamePlaceholders(string baseText, string translation)
        {
            List<int> expected = PlaceholderIndexes(baseText);
            List<int> actual = PlaceholderIndexes(translation);
            if (expected.Count != actual.Count) return false;
            for (int i = 0; i < expected.Count; i++)
                if (expected[i] != actual[i]) return false;
            return true;
        }

        /// <summary>
        /// Rewrites every placeholder of <paramref name="translation"/> in the canonical form used by
        /// <paramref name="baseText"/>: "{ 0 }" or a placeholder written with non-ASCII digits becomes
        /// "{0}", and the base format (":N0") is kept. A translation that kept only the digit of a
        /// single "{0}" ("DAY {0}" translated as "0日目") gets its placeholder back. Returns null when
        /// the translation lost or gained a placeholder.
        /// </summary>
        public static string RepairPlaceholders(string baseText, string translation)
        {
            if (translation == null) return null;
            var canonical = new Dictionary<int, string>();
            foreach (Match match in Placeholder.Matches(baseText))
            {
                int index = ToInt(match.Groups[1].Value);
                if (index >= 0 && !canonical.ContainsKey(index))
                    canonical[index] = "{" + index + match.Groups[2].Value + "}";
            }

            var seen = new HashSet<int>();
            bool unknown = false;
            string result = Placeholder.Replace(NormalizeBraces(translation), match =>
            {
                int index = ToInt(match.Groups[1].Value);
                if (!canonical.TryGetValue(index, out string form))
                {
                    unknown = true;
                    return match.Value;
                }
                seen.Add(index);
                return form;
            });
            if (unknown) return null;
            if (seen.Count == canonical.Count) return result;
            if (seen.Count == 0 && canonical.Count == 1 && canonical.TryGetValue(0, out string only))
                return RestoreBareZero(baseText, translation, only);
            return null;
        }

        // Machine translation often keeps only the digit of "{0}": "{0} PLAYERS" comes back as "0 pemain".
        // When the source has a single {0} and no other digit, a lone 0 in the translation can only be
        // that placeholder. Anything less certain returns null and the caller falls back to English.
        private static string RestoreBareZero(string baseText, string translation, string placeholder)
        {
            string source = Placeholder.Replace(NormalizeBraces(baseText), string.Empty);
            for (int i = 0; i < source.Length; i++)
                if (char.IsDigit(source[i])) return null;

            int at = -1;
            for (int i = 0; i < translation.Length; i++)
            {
                if (!char.IsDigit(translation[i])) continue;
                bool alone = (i == 0 || !char.IsDigit(translation[i - 1])) &&
                             (i + 1 == translation.Length || !char.IsDigit(translation[i + 1]));
                if (at >= 0 || !alone || char.GetNumericValue(translation[i]) != 0) return null;
                at = i;
            }
            if (at < 0) return null;
            // "0%" is a value the translator wrote out, not a slot for any text.
            if (at + 1 < translation.Length)
            {
                char next = translation[at + 1];
                if (next == '%' || next == '\uFF05' || next == '\u066A') return null;
            }
            return translation.Substring(0, at) + placeholder + translation.Substring(at + 1);
        }

        /// <summary>Removes tag-like tokens that do not appear verbatim in the source text.</summary>
        public static string RemoveForeignTags(string baseText, string translation)
        {
            if (string.IsNullOrEmpty(translation) || translation.IndexOf('<') < 0) return translation;
            var allowed = new HashSet<string>(StringComparer.Ordinal);
            foreach (Match match in Tag.Matches(baseText)) allowed.Add(match.Value);

            bool removed = false;
            string result = Tag.Replace(translation, match =>
            {
                if (allowed.Contains(match.Value)) return match.Value;
                removed = true;
                return string.Empty;
            });
            if (!removed) return translation;
            while (result.IndexOf("  ", StringComparison.Ordinal) >= 0) result = result.Replace("  ", " ");
            return result.Trim();
        }

        /// <summary>Rich-text tags of a text, in order of appearance.</summary>
        public static List<string> Tags(string text)
        {
            var tags = new List<string>();
            if (string.IsNullOrEmpty(text) || text.IndexOf('<') < 0) return tags;
            foreach (Match match in Tag.Matches(text)) tags.Add(match.Value);
            return tags;
        }

        /// <summary>string.Format that reports failure instead of throwing. <paramref name="result"/> is the template on failure.</summary>
        public static bool TryFormat(string template, object[] args, out string result)
        {
            result = template;
            if (args == null || args.Length == 0 || string.IsNullOrEmpty(template)) return true;
            try
            {
                result = string.Format(template, args);
                return true;
            }
            catch (FormatException)
            {
                return false;
            }
        }

        // Full-width braces (CJK output) to ASCII.
        private static string NormalizeBraces(string text)
        {
            if (text.IndexOf('｛') < 0 && text.IndexOf('｝') < 0) return text;
            return text.Replace('｛', '{').Replace('｝', '}');
        }

        // Unicode decimal digits (Arabic-Indic, Devanagari, Bengali...) to an int. -1 when out of range.
        private static int ToInt(string digits)
        {
            int value = 0;
            for (int i = 0; i < digits.Length; i++)
            {
                double digit = char.GetNumericValue(digits[i]);
                if (digit < 0 || digit > 9 || value > 9999) return -1;
                value = value * 10 + (int)digit;
            }
            return value;
        }
    }
}

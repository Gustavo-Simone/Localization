using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace LocalizationSystem.Editor
{
    /// <summary>One localization ID the project uses, with the English text found for it.</summary>
    public sealed class LocalizationKeyUsage
    {
        public string Id;
        /// <summary>English text: the second argument of Loc.T / Loc.F, a provider's text, or the label authored in a prefab.</summary>
        public string Text = "";
        public string Category = "";
        /// <summary>Up to a few files where the ID was found.</summary>
        public readonly List<string> Sources = new List<string>();
        /// <summary>Different English texts written for the same ID in code or data.</summary>
        public readonly List<string> ConflictingTexts = new List<string>();

        /// <summary>Group for the first sheet column: the explicit category, or the part of the ID before the first underscore.</summary>
        public string SheetCategory
        {
            get
            {
                if (!string.IsNullOrWhiteSpace(Category)) return Category.Trim();
                int underscore = string.IsNullOrEmpty(Id) ? -1 : Id.IndexOf('_');
                return underscore > 0 ? Id.Substring(0, underscore) : "General";
            }
        }
    }

    public sealed class LocalizationScanResult
    {
        public readonly List<LocalizationKeyUsage> Keys = new List<LocalizationKeyUsage>();
        /// <summary>Scripts with at least one Loc.T / Loc.F call.</summary>
        public int SourceFiles;
        /// <summary>Prefabs and scenes with at least one LocalizedText.</summary>
        public int AssetFiles;
        /// <summary>Data assets that listed their keys through ILocalizationKeyProvider.</summary>
        public int ProviderAssets;

        private readonly Dictionary<string, LocalizationKeyUsage> byId =
            new Dictionary<string, LocalizationKeyUsage>(StringComparer.Ordinal);

        /// <param name="authoritative">
        /// True for texts written as the English source (code, data). False for a label read from a
        /// prefab or scene, which is only a suggestion and never reported as a conflict.
        /// </param>
        public void Add(string id, string text, string category, string source, bool authoritative)
        {
            if (string.IsNullOrWhiteSpace(id)) return;
            id = id.Trim();
            text = text ?? "";
            if (!byId.TryGetValue(id, out LocalizationKeyUsage usage))
            {
                usage = new LocalizationKeyUsage { Id = id, Category = category ?? "" };
                byId[id] = usage;
                Keys.Add(usage);
                suggestions[id] = !authoritative;
                usage.Text = text;
            }
            else if (text.Length > 0)
            {
                if (usage.Text.Length == 0 || authoritative && suggestions[id])
                {
                    // An authoritative text replaces a suggestion read from a prefab.
                    usage.Text = text;
                    suggestions[id] = !authoritative;
                }
                else if (authoritative && text != usage.Text && !usage.ConflictingTexts.Contains(text))
                {
                    usage.ConflictingTexts.Add(text);
                }
            }
            if (usage.Category.Length == 0 && !string.IsNullOrEmpty(category)) usage.Category = category;
            if (!string.IsNullOrEmpty(source) && usage.Sources.Count < 6 && !usage.Sources.Contains(source))
                usage.Sources.Add(source);
        }

        private readonly Dictionary<string, bool> suggestions = new Dictionary<string, bool>(StringComparer.Ordinal);

        /// <summary>
        /// Keys the project uses that the table has no row for, grouped by category as new sheet rows
        /// should be. Inside a category the order in which they were found is kept.
        /// </summary>
        public List<LocalizationKeyUsage> Pending(LocalizationTable table)
        {
            var pending = new List<LocalizationKeyUsage>();
            foreach (LocalizationKeyUsage key in Keys)
                if (table == null || !table.Contains(key.Id)) pending.Add(key);
            return pending.OrderBy(key => key.SheetCategory, StringComparer.OrdinalIgnoreCase).ToList();
        }

        /// <summary>Keys written with more than one English text.</summary>
        public List<LocalizationKeyUsage> Conflicts()
        {
            var conflicts = new List<LocalizationKeyUsage>();
            foreach (LocalizationKeyUsage key in Keys)
                if (key.ConflictingTexts.Count > 0) conflicts.Add(key);
            return conflicts;
        }

        /// <summary>Keys whose English text in code or data differs from the base text of their table row.</summary>
        public List<LocalizationKeyUsage> OutOfDate(LocalizationTable table)
        {
            var changed = new List<LocalizationKeyUsage>();
            if (table == null) return changed;
            foreach (LocalizationKeyUsage key in Keys)
            {
                if (key.Text.Length == 0 || suggestions[key.Id]) continue;
                string baseText = table.BaseText(key.Id);
                if (baseText != null && baseText != key.Text) changed.Add(key);
            }
            return changed;
        }
    }

    /// <summary>
    /// Lists the localization IDs a project uses so missing sheet rows can be generated instead of
    /// collected by hand. Sources: Loc.T / Loc.F / Loc.Key calls in C#, LocalizedText components in prefabs and
    /// scenes, and ScriptableObjects that implement <see cref="ILocalizationKeyProvider"/>.
    /// </summary>
    public static class LocalizationKeyScanner
    {
        private static readonly Regex LocCall = new Regex(@"\bLoc\s*\.\s*(?:T|F|Key)\s*\(", RegexOptions.CultureInvariant);
        private const string DocumentMarker = "\n--- !u!";

        /// <param name="progress">Called with a label and 0..1; return true to cancel.</param>
        public static LocalizationScanResult Scan(LocalizationSyncSettings settings, Func<string, float, bool> progress = null)
        {
            var result = new LocalizationScanResult();
            string[] folders = Folders(settings);

            var sources = new List<string>();
            var assets = new List<string>();
            foreach (string folder in folders)
            {
                sources.AddRange(Directory.GetFiles(folder, "*.cs", SearchOption.AllDirectories));
                assets.AddRange(Directory.GetFiles(folder, "*.prefab", SearchOption.AllDirectories));
                if (!settings || settings.scanScenes)
                    assets.AddRange(Directory.GetFiles(folder, "*.unity", SearchOption.AllDirectories));
            }

            for (int i = 0; i < sources.Count; i++)
            {
                if (progress != null && i % 200 == 0 && progress("Scripts", 0.4f * i / sources.Count)) return result;
                string text = File.ReadAllText(sources[i]);
                if (text.IndexOf("Loc", StringComparison.Ordinal) < 0) continue;
                if (ScanSource(text, Relative(sources[i]), result) > 0) result.SourceFiles++;
            }

            string scriptGuid = LocalizedTextGuid();
            for (int i = 0; i < assets.Count; i++)
            {
                if (progress != null && i % 50 == 0 && progress("Prefabs and scenes", 0.4f + 0.5f * i / assets.Count)) return result;
                if (ScanAssetText(File.ReadAllText(assets[i]), scriptGuid, Relative(assets[i]), result)) result.AssetFiles++;
            }

            ResolveNestedPrefabLabels(result);
            progress?.Invoke("Data assets", 0.92f);
            ScanProviders(folders, result);
            return result;
        }

        /// <summary>
        /// A LocalizedText added to an object of a nested prefab has its label in that nested prefab,
        /// not in the file that was scanned. For those keys the label is read from the loaded asset.
        /// </summary>
        private static void ResolveNestedPrefabLabels(LocalizationScanResult result)
        {
            var missing = new Dictionary<string, List<LocalizationKeyUsage>>();
            foreach (LocalizationKeyUsage key in result.Keys)
            {
                if (key.Text.Length > 0) continue;
                foreach (string source in key.Sources)
                {
                    if (!source.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase)) continue;
                    if (!missing.TryGetValue(source, out List<LocalizationKeyUsage> keys)) missing[source] = keys = new List<LocalizationKeyUsage>();
                    keys.Add(key);
                }
            }
            foreach (KeyValuePair<string, List<LocalizationKeyUsage>> pair in missing)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(pair.Key);
                if (!prefab) continue;
                foreach (LocalizedText localized in prefab.GetComponentsInChildren<LocalizedText>(true))
                {
                    foreach (LocalizationKeyUsage key in pair.Value)
                    {
                        if (key.Text.Length > 0 || localized.LocalizationID != key.Id) continue;
                        var label = localized.GetComponent<TMPro.TMP_Text>();
                        var legacy = localized.GetComponent<UnityEngine.UI.Text>();
                        string text = label ? label.text : legacy ? legacy.text : "";
                        if (!string.IsNullOrEmpty(text)) result.Add(key.Id, text, null, null, false);
                    }
                }
            }
        }

        /// <summary>Finds Loc.T("Id", "English"), Loc.F("Id", "English {0}", ...) and Loc.Key("Id", "English") calls whose two first arguments are string literals.</summary>
        /// <returns>How many such calls the text has.</returns>
        public static int ScanSource(string text, string source, LocalizationScanResult result)
        {
            int found = 0;
            int at = 0;
            while (at < text.Length)
            {
                Match call = LocCall.Match(text, at);
                if (!call.Success) break;
                at = call.Index + call.Length;
                if (InLineComment(text, call.Index)) continue;

                int position = at;
                if (!ReadLiteral(text, ref position, out string id)) continue;
                SkipSpace(text, ref position);
                if (position >= text.Length || text[position] != ',') continue;
                position++;
                if (!ReadLiteral(text, ref position, out string english)) continue;
                // "first part " + "second part"
                while (true)
                {
                    int next = position;
                    SkipSpace(text, ref next);
                    if (next >= text.Length || text[next] != '+') break;
                    next++;
                    if (!ReadLiteral(text, ref next, out string more))
                    {
                        english = null; // the English text is not fully known here
                        break;
                    }
                    english += more;
                    position = next;
                }
                if (english == null) continue;
                result.Add(id, english, null, source, true);
                found++;
            }
            return found;
        }

        /// <summary>
        /// Reads LocalizedText components from the YAML of a prefab or scene: the ID and, as a
        /// suggestion for the English text, the label authored on the same GameObject.
        /// </summary>
        public static bool ScanAssetText(string yaml, string localizedTextGuid, string source, LocalizationScanResult result)
        {
            bool hasComponent = !string.IsNullOrEmpty(localizedTextGuid) &&
                                yaml.IndexOf(localizedTextGuid, StringComparison.Ordinal) >= 0;
            bool hasOverride = yaml.IndexOf("propertyPath: localizationID", StringComparison.Ordinal) >= 0;
            if (!hasComponent && !hasOverride) return false;

            if (hasComponent)
            {
                // GameObject fileID -> localization ID, then the text component of the same GameObject.
                var ids = new Dictionary<string, string>();
                ForEachDocument(yaml, (start, end) =>
                {
                    if (IndexIn(yaml, localizedTextGuid, start, end) < 0) return;
                    string id = Scalar(yaml, "localizationID:", start, end);
                    string owner = GameObjectId(yaml, start, end);
                    if (!string.IsNullOrEmpty(id) && owner != null) ids[owner] = id;
                });
                var labels = new Dictionary<string, string>();
                if (ids.Count > 0)
                {
                    ForEachDocument(yaml, (start, end) =>
                    {
                        string owner = GameObjectId(yaml, start, end);
                        if (owner == null || !ids.ContainsKey(owner) || labels.ContainsKey(owner)) return;
                        string label = Scalar(yaml, "m_text:", start, end) ?? Scalar(yaml, "m_Text:", start, end);
                        if (label != null) labels[owner] = label;
                    });
                }
                foreach (KeyValuePair<string, string> pair in ids)
                    result.Add(pair.Value, labels.TryGetValue(pair.Key, out string label) ? label : "", null, source, false);
            }

            if (hasOverride)
            {
                // A prefab instance that changes the ID of a nested LocalizedText.
                int at = 0;
                const string marker = "propertyPath: localizationID";
                while ((at = yaml.IndexOf(marker, at, StringComparison.Ordinal)) >= 0)
                {
                    at += marker.Length;
                    int limit = Math.Min(yaml.Length, at + 400);
                    string id = Scalar(yaml, "value:", at, limit);
                    if (!string.IsNullOrEmpty(id)) result.Add(id, "", null, source, false);
                }
            }
            return true;
        }

        /// <summary>
        /// Rows for the keys the sheet is missing, as tab-separated text that pastes into a spreadsheet:
        /// category, ID, base text and one translation formula per language column.
        /// </summary>
        /// <param name="firstRow">Sheet row of the first new row. Only used by formulas with the {ROW} token.</param>
        public static string BuildSheetRows(IList<LocalizationKeyUsage> keys, LocalizationTable table, string formula,
            int firstRow, bool includeFormulas)
        {
            var text = new StringBuilder();
            int columns = table.Header.Length;
            string baseLetter = ColumnLetter(table.BaseColumn);
            if (string.IsNullOrWhiteSpace(formula)) includeFormulas = false;

            for (int k = 0; k < keys.Count; k++)
            {
                var cells = new string[columns];
                if (table.CategoryColumn >= 0) cells[table.CategoryColumn] = PlainCell("[" + keys[k].SheetCategory + "]");
                cells[table.IdColumn] = PlainCell(keys[k].Id);
                cells[table.BaseColumn] = PlainCell(keys[k].Text);
                int last = Math.Max(table.IdColumn, table.BaseColumn);
                if (includeFormulas)
                {
                    string row = (firstRow + k).ToString(CultureInfo.InvariantCulture);
                    foreach (KeyValuePair<int, string> language in table.Languages)
                    {
                        cells[language.Key] = formula.Trim()
                            .Replace("{BASE_COLUMN}", baseLetter)
                            .Replace("{COLUMN}", ColumnLetter(language.Key))
                            .Replace("{ROW}", row);
                        last = Math.Max(last, language.Key);
                    }
                }
                for (int c = 0; c <= last; c++)
                {
                    if (c > 0) text.Append('\t');
                    text.Append(cells[c]);
                }
                text.Append('\n');
            }
            return text.ToString();
        }

        /// <summary>0 is "A", 25 is "Z", 26 is "AA".</summary>
        public static string ColumnLetter(int index)
        {
            string letters = "";
            for (int n = index + 1; n > 0; n = (n - 1) / 26)
                letters = (char)('A' + (n - 1) % 26) + letters;
            return letters;
        }

        /// <summary>A text cell that a spreadsheet will not reinterpret when pasted.</summary>
        public static string PlainCell(string value)
        {
            if (string.IsNullOrEmpty(value)) return "";
            // A leading apostrophe makes the spreadsheet keep the cell as text instead of parsing a formula.
            char first = value[0];
            if (first == '=' || first == '+' || first == '-' || first == '\'') value = "'" + value;
            if (value.IndexOf('\t') >= 0 || value.IndexOf('\n') >= 0 || value.IndexOf('\r') >= 0 || value.IndexOf('"') >= 0)
                value = "\"" + value.Replace("\"", "\"\"") + "\"";
            return value;
        }

        private static void ScanProviders(string[] folders, LocalizationScanResult result)
        {
            var seen = new HashSet<string>();
            var keys = new List<LocalizationKey>();
            foreach (Type type in TypeCache.GetTypesDerivedFrom<ILocalizationKeyProvider>())
            {
                if (type.IsAbstract || !typeof(ScriptableObject).IsAssignableFrom(type)) continue;
                foreach (string guid in AssetDatabase.FindAssets("t:" + type.Name, folders))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (!seen.Add(path)) continue;
                    foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
                    {
                        if (!(asset is ILocalizationKeyProvider provider)) continue;
                        keys.Clear();
                        try
                        {
                            provider.CollectLocalizationKeys(keys);
                        }
                        catch (Exception exception)
                        {
                            Debug.LogWarning($"[Localization] {path} failed to list its keys: {exception.Message}", asset);
                            continue;
                        }
                        foreach (LocalizationKey key in keys) result.Add(key.Id, key.Text, key.Category, path, true);
                        result.ProviderAssets++;
                    }
                }
            }
        }

        private static string[] Folders(LocalizationSyncSettings settings)
        {
            var folders = new List<string>();
            if (settings && settings.scanFolders != null)
                foreach (string folder in settings.scanFolders)
                    if (!string.IsNullOrWhiteSpace(folder) && Directory.Exists(folder)) folders.Add(folder.Trim().TrimEnd('/'));
            if (folders.Count == 0) folders.Add("Assets");
            return folders.ToArray();
        }

        private static string LocalizedTextGuid()
        {
            foreach (string guid in AssetDatabase.FindAssets(nameof(LocalizedText) + " t:MonoScript"))
            {
                var script = AssetDatabase.LoadAssetAtPath<MonoScript>(AssetDatabase.GUIDToAssetPath(guid));
                if (script && script.GetClass() == typeof(LocalizedText)) return guid;
            }
            return "";
        }

        private static string Relative(string path) => path.Replace('\\', '/');

        // ----- C# literals -----

        private static bool InLineComment(string text, int index)
        {
            int lineStart = text.LastIndexOf('\n', Math.Max(0, index - 1)) + 1;
            return text.IndexOf("//", lineStart, index - lineStart, StringComparison.Ordinal) >= 0;
        }

        private static void SkipSpace(string text, ref int position)
        {
            while (position < text.Length && char.IsWhiteSpace(text[position])) position++;
        }

        /// <summary>Reads a "regular" or @"verbatim" string literal. Interpolated strings and expressions are not literals.</summary>
        private static bool ReadLiteral(string text, ref int position, out string value)
        {
            value = null;
            SkipSpace(text, ref position);
            if (position >= text.Length) return false;
            bool verbatim = text[position] == '@';
            if (verbatim) position++;
            if (position >= text.Length || text[position] != '"') return false;
            position++;

            var result = new StringBuilder();
            while (position < text.Length)
            {
                char c = text[position++];
                if (verbatim)
                {
                    if (c != '"') { result.Append(c); continue; }
                    if (position < text.Length && text[position] == '"') { result.Append('"'); position++; continue; }
                    value = result.ToString();
                    return true;
                }
                if (c == '"')
                {
                    value = result.ToString();
                    return true;
                }
                if (c == '\n') return false; // unterminated
                if (c != '\\') { result.Append(c); continue; }
                if (position >= text.Length) return false;
                char escape = text[position++];
                switch (escape)
                {
                    case 'n': result.Append('\n'); break;
                    case 't': result.Append('\t'); break;
                    case 'r': result.Append('\r'); break;
                    case '0': result.Append('\0'); break;
                    case 'a': result.Append('\a'); break;
                    case 'b': result.Append('\b'); break;
                    case 'f': result.Append('\f'); break;
                    case 'v': result.Append('\v'); break;
                    case 'u': if (!ReadHex(text, ref position, 4, 4, result)) return false; break;
                    case 'x': if (!ReadHex(text, ref position, 1, 4, result)) return false; break;
                    case 'U': if (!ReadHex(text, ref position, 8, 8, result)) return false; break;
                    default: result.Append(escape); break; // \\ \" \'
                }
            }
            return false;
        }

        private static bool ReadHex(string text, ref int position, int minimum, int maximum, StringBuilder result)
        {
            int start = position;
            while (position < text.Length && position - start < maximum && Uri.IsHexDigit(text[position])) position++;
            if (position - start < minimum) return false;
            int code = int.Parse(text.Substring(start, position - start), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            result.Append(char.ConvertFromUtf32(code));
            return true;
        }

        // ----- Unity YAML -----

        private static void ForEachDocument(string yaml, Action<int, int> visit)
        {
            int start = yaml.IndexOf("--- !u!", StringComparison.Ordinal);
            while (start >= 0)
            {
                int next = yaml.IndexOf(DocumentMarker, start + 1, StringComparison.Ordinal);
                int end = next < 0 ? yaml.Length : next + 1;
                visit(start, end);
                start = next < 0 ? -1 : next + 1;
            }
        }

        private static int IndexIn(string text, string token, int start, int end)
        {
            return text.IndexOf(token, start, end - start, StringComparison.Ordinal);
        }

        private static string GameObjectId(string yaml, int start, int end)
        {
            const string marker = "m_GameObject: {fileID: ";
            int at = IndexIn(yaml, marker, start, end);
            if (at < 0) return null;
            at += marker.Length;
            int close = yaml.IndexOfAny(new[] { '}', ',', '\n' }, at);
            return close < 0 ? null : yaml.Substring(at, close - at).Trim();
        }

        /// <summary>Value of the first "key:" inside [start, end): plain, 'single' or "double" quoted, possibly folded over lines.</summary>
        private static string Scalar(string yaml, string key, int start, int end)
        {
            int at = start;
            while (true)
            {
                at = IndexIn(yaml, key, at, end);
                if (at < 0) return null;
                int lineStart = yaml.LastIndexOf('\n', at) + 1;
                bool ownLine = true;
                for (int i = lineStart; i < at; i++)
                    if (yaml[i] != ' ' && yaml[i] != '-') { ownLine = false; break; }
                if (ownLine) break;
                at += key.Length; // part of another key name (e.g. "m_isRichText:")
            }

            int keyIndent = at - (yaml.LastIndexOf('\n', at) + 1);
            int valueStart = at + key.Length;
            int lineEnd = yaml.IndexOf('\n', valueStart);
            if (lineEnd < 0 || lineEnd > end) lineEnd = end;
            var lines = new List<string> { yaml.Substring(valueStart, lineEnd - valueStart).Trim() };

            // Continuation lines of a folded scalar are indented deeper than the key.
            int cursor = lineEnd + 1;
            while (cursor < end)
            {
                int nextEnd = yaml.IndexOf('\n', cursor);
                if (nextEnd < 0 || nextEnd > end) nextEnd = end;
                string line = yaml.Substring(cursor, nextEnd - cursor).TrimEnd('\r');
                if (line.Trim().Length > 0 && line.Length - line.TrimStart(' ').Length <= keyIndent) break;
                lines.Add(line.Trim());
                cursor = nextEnd + 1;
            }
            while (lines.Count > 1 && lines[lines.Count - 1].Length == 0) lines.RemoveAt(lines.Count - 1);
            return Unquote(Fold(lines));
        }

        // YAML line folding: one line break is a space, an empty line is a line break.
        private static string Fold(List<string> lines)
        {
            var text = new StringBuilder(lines[0]);
            int blanks = 0;
            for (int i = 1; i < lines.Count; i++)
            {
                if (lines[i].Length == 0) { blanks++; continue; }
                if (blanks > 0) text.Append('\n', blanks);
                else text.Append(' ');
                text.Append(lines[i]);
                blanks = 0;
            }
            return text.ToString();
        }

        private static string Unquote(string value)
        {
            if (value.Length >= 2 && value[0] == '\'' && value[value.Length - 1] == '\'')
                return value.Substring(1, value.Length - 2).Replace("''", "'");
            if (value.Length < 2 || value[0] != '"' || value[value.Length - 1] != '"') return value;

            var text = new StringBuilder();
            string body = value.Substring(1, value.Length - 2);
            for (int i = 0; i < body.Length; i++)
            {
                char c = body[i];
                if (c != '\\' || i + 1 >= body.Length) { text.Append(c); continue; }
                char escape = body[++i];
                switch (escape)
                {
                    case 'n': text.Append('\n'); break;
                    case 't': text.Append('\t'); break;
                    case 'r': break;
                    case 'u':
                    case 'x':
                    case 'U':
                        int digits = escape == 'u' ? 4 : escape == 'x' ? 2 : 8;
                        if (i + digits < body.Length &&
                            int.TryParse(body.Substring(i + 1, digits), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int code))
                        {
                            text.Append(char.ConvertFromUtf32(code));
                            i += digits;
                        }
                        break;
                    default: text.Append(escape); break;
                }
            }
            return text.ToString();
        }
    }
}

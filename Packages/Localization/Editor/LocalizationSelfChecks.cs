using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace LocalizationSystem.Editor
{
    /// <summary>
    /// Deterministic checks of the table reader, the translation hygiene rules and the key scanner.
    /// No network, scene or project asset is used, so they can run in any project and in batch mode:
    /// Unity -batchmode -quit -executeMethod LocalizationSystem.Editor.LocalizationSelfChecks.RunAndExit
    /// </summary>
    public static class LocalizationSelfChecks
    {
        private const string Guid = "0123456789abcdef0123456789abcdef";
        // Not written as a literal in the calls below, so the key scan does not report it as a project key.
        private const string MissingKey = "Self_Check_Missing_Key";

        [MenuItem("Tools/Localization/Run Self Checks", priority = 40)]
        public static void RunFromMenu() => Debug.Log(Run());

        public static void RunAndExit()
        {
            try
            {
                Debug.Log(Run());
                EditorApplication.Exit(0);
            }
            catch (Exception exception)
            {
                Debug.LogError(exception.Message);
                EditorApplication.Exit(1);
            }
        }

        /// <summary>Returns "PASS: n ..." or throws on the first failed check.</summary>
        public static string Run()
        {
            int passed = 0;
            void Require(bool condition, string what)
            {
                if (!condition) throw new InvalidOperationException("Localization self check failed: " + what);
                passed++;
            }

            // ----- CSV reader -----
            List<string[]> csv = LocalizationCsv.Parse("\uFEFFa, b ,\"c,1\"\r\n\"multi\r\nline\",\"say \"\"hi\"\"\",\n\nlast,row,x");
            Require(csv.Count == 3, "blank lines are skipped and the last line needs no line break");
            Require(csv[0].Length == 3 && csv[0][0] == "a" && csv[0][1] == "b" && csv[0][2] == "c,1", "BOM, trimming and quoted commas");
            Require(csv[1][0] == "multi\nline", "line breaks inside a cell are kept as \\n");
            Require(csv[1][1] == "say \"hi\"" && csv[1].Length == 3 && csv[1][2] == "", "escaped quotes and a trailing empty field");
            Require(LocalizationCsv.Parse(" a ", false)[0][0] == " a ", "untrimmed mode keeps white space");
            Require(LocalizationCsv.Parse("").Count == 0 && LocalizationCsv.Parse(null).Count == 0, "empty input");
            const string exported = "[ID],[BASE]\r\nA, padded \r\nB,\"x, \"\"y\"\"\nz\"\r\nC,";
            Require(LocalizationCsv.Write(LocalizationCsv.Parse(exported, false)) == exported, "a table read untrimmed and written back is the same file");

            // ----- table layout -----
            const string sheet =
                "[HEADER],[ID],[BASE],[EN],[PT],[ID],[KO]\n" +
                "[SHOP],Shop_Title,SHOP,SHOP,LOJA,TOKO,상점\n" +
                "[SHOP],Day,DAY {0} OF {1},DAY {0} OF {1},DIA {0} DE {1},HARI {0},{1}의 {0}일\n" +
                "[SHOP],Shop_Title,SHOP,SHOP,DE NOVO,LAGI,다시\n" +
                "[SHOP],Busy,Hello,Hello,Loading...,#VALUE!,\n";
            Require(LocalizationTable.TryParse(sheet, out LocalizationTable table, out string tableError), "table parses: " + tableError);
            Require(table.CategoryColumn == 0 && table.IdColumn == 1 && table.BaseColumn == 2, "the first [ID] column is the key");
            Require(table.Languages.Count == 4 && table.Languages[2].Value == "ID" && table.Languages[2].Key == 5, "a later [ID] column is Indonesian");
            Require(table.Ids.Count == 3 && table.DuplicateIds.Count == 1 && LocalizationTable.Cell(table.Rows["Shop_Title"], 4) == "DE NOVO",
                "duplicate IDs are reported and the last row is used, as in game");
            Require(LocalizationTable.TryParse("[ID],[BASE],[EN]\n Key , Text , Text ", out LocalizationTable padded, out _) &&
                    padded.BaseText("Key") == "Text" && padded.Records[1][1] == " Text ", "cells are trimmed when read and kept as written");
            Require(table.Preview("Day") == "DAY {0} OF {1}" && table.BaseText("Missing") == null, "previews and missing keys");
            Require(!LocalizationTable.TryParse("a,b,c\n1,2,3", out _, out _), "a file without [ID]/[BASE] is rejected");
            Require(!LocalizationTable.TryParse("[HEADER],[ID],[BASE]\nx,y,z", out _, out _), "a table without language columns is rejected");

            LocalizationValidation validation = LocalizationValidator.Validate(table);
            Require(validation.LoadingCells == 1 && validation.ErrorCells == 1 && validation.EmptyCells == 1, "loading, error and empty cells are counted");
            Require(validation.PlaceholderMismatches == 1 && validation.DuplicateIds == 1, "placeholder mismatch (HARI {0}) and duplicate ID are counted");
            Require(validation.HasUnfinishedCells && !validation.IsClean, "an unfinished table is not clean");
            Require(LocalizationValidator.BaseTextRisk("+15% FOREVER") != null && LocalizationValidator.BaseTextRisk("a\nb") != null &&
                    LocalizationValidator.BaseTextRisk("<b>x</b>") != null && LocalizationValidator.BaseTextRisk("JOIN RACE") == null, "fragile base texts are flagged");

            // ----- unfinished cells keep the previous translation -----
            Require(LocalizationTable.TryParse(
                "[HEADER],[ID],[BASE],[EN],[PT],[KO]\n" +
                "x,Keep,Hello,Loading...,Loading...,#VALUE!\n" +
                "x,Changed,Bye now,Loading...,Tchau agora,Loading...\n" +
                "x,New,Fresh,Fresh,Loading...,\n" +
                "x,Wait,Loading...,Loading...,Carregando...,Loading...", out LocalizationTable unfinished, out _), "unfinished table parses");
            Require(LocalizationTable.TryParse(
                "[HEADER],[ID],[BASE],[KO],[PT],[EN]\n" +
                "x,Keep,Hello,안녕,\" Ola, tudo \",Loading...\n" +
                "x,Changed,Bye,안녕히,Tchau,Bye", out LocalizationTable project, out _), "project table parses");
            unfinished.KeepPreviousTranslations(project, out int kept, out int emptied);
            Require(kept == 2 && emptied == 4, $"cells kept and emptied are counted, got {kept} and {emptied}");
            Require(unfinished.Records[1][3] == "" && unfinished.Records[1][4] == " Ola, tudo " && unfinished.Records[1][5] == "안녕",
                "a cell keeps the previous translation of its language, wherever that column was; an unfinished previous cell is not kept");
            Require(unfinished.Records[2][3] == "" && unfinished.Records[2][4] == "Tchau agora" && unfinished.Records[2][5] == "",
                "a row whose base text changed keeps nothing");
            Require(unfinished.Records[3][4] == "" && unfinished.Records[4][3] == "Loading..." && unfinished.Records[4][5] == "Loading...",
                "a new key is emptied and a row whose own text is 'Loading...' is left alone");
            LocalizationValidation merged = LocalizationValidator.Validate(unfinished);
            Require(merged.LoadingCells == 0 && merged.ErrorCells == 0, "no unfinished cell is left to write");
            Require(LocalizationCsv.Write(unfinished.Records).Contains("x,Keep,Hello,,\" Ola, tudo \",안녕\r\n"), "the merged table is written as CSV");
            unfinished.KeepPreviousTranslations(null, out kept, out emptied);
            Require(kept == 0 && emptied == 0, "nothing is left to replace on a second pass");

            // ----- translation hygiene -----
            Require(LocalizationText.IsLoading(" Loading... ") && !LocalizationText.IsLoading("Loading"), "loading placeholder");
            Require(LocalizationText.IsSheetError("#VALUE!") && LocalizationText.IsSheetError("#n/a") &&
                    LocalizationText.IsSheetError("=GOOGLETRANSLATE(C2)") && !LocalizationText.IsSheetError("#1 player"), "sheet errors");
            Require(LocalizationText.IsUnusable("Hi", "") && LocalizationText.IsUnusable("Hi", "Loading...") &&
                    !LocalizationText.IsUnusable("Loading...", "Loading..."), "a row whose text is 'Loading...' is not unfinished");
            Require(LocalizationText.Sanitize("JOIN", "ENTRAR") == "ENTRAR" && LocalizationText.Sanitize("JOIN", "#ERROR!") == null, "plain cells");
            Require(LocalizationText.Sanitize("DAY {0} OF {1}", "DIA { 0 } DE {1}") == "DIA {0} DE {1}", "spaces inside placeholders are repaired");
            Require(LocalizationText.Sanitize("DAY {0} OF {1}", "\u0627\u0644\u064A\u0648\u0645 {\u0660} \u0645\u0646 {\u0661}") == "\u0627\u0644\u064A\u0648\u0645 {0} \u0645\u0646 {1}", "non-ASCII digits are repaired");
            Require(LocalizationText.Sanitize("DAY {0}", "\u7B2C\uFF5B0\uFF5D\u5929") == "\u7B2C{0}\u5929", "full-width braces are repaired");
            Require(LocalizationText.Sanitize("{0:N0} COINS", "{0} MOEDAS") == "{0:N0} MOEDAS", "the base number format is kept");
            Require(LocalizationText.Sanitize("DAY {0} OF {1}", "DIA {0}") == null && LocalizationText.Sanitize("DAY {0}", "DIA {0} {1}") == null &&
                    LocalizationText.Sanitize("DAY {0}", "DIA") == null, "lost or invented placeholders reject the translation");
            Require(LocalizationText.SamePlaceholders("{1} {0}", "{0} {1} {0}") && !LocalizationText.SamePlaceholders("{0}", "{1}"), "placeholder sets");
            Require(LocalizationText.Sanitize("DAY {0} RESULTS", "0\u65E5\u76EE\u306E\u7D50\u679C") == "{0}\u65E5\u76EE\u306E\u7D50\u679C" &&
                    LocalizationText.Sanitize("{0:N0} equipment", "peralatan 0") == "peralatan {0:N0}" &&
                    LocalizationText.Sanitize("{0} DAYS", "\u0E50 \u0E27\u0E31\u0E19") == "{0} \u0E27\u0E31\u0E19",
                "a translation that kept only the digit of {0} gets the placeholder back");
            Require(LocalizationText.Sanitize("{0} chance", "0% chance") == null && LocalizationText.Sanitize("TOP 10: {0}", "TOP 10: 0") == null &&
                    LocalizationText.Sanitize("{0} of {1}", "0 de 1") == null && LocalizationText.Sanitize("{0} COINS", "10 MOEDAS") == null &&
                    LocalizationText.Sanitize("{0} COINS", "0 MOEDAS 0") == null && LocalizationText.Sanitize("{1} COINS", "0 MOEDAS") == null,
                "a digit that may not be the placeholder is not turned into one");
            Require(LocalizationText.Sanitize("GET<color=green>+5", "KRY<kleur=groen>+5") == "KRY+5", "a translated tag is removed");
            Require(LocalizationText.Sanitize("SKIP <color=red>ADS</color>", "PULAR <color=red>ANUNCIOS</color>") == "PULAR <color=red>ANUNCIOS</color>", "original tags are kept");
            Require(LocalizationText.Sanitize("I <3 U <b>x</b>", "EU <3 VC <b>x</b>") == "EU <3 VC <b>x</b>", "'<3' is not a tag");
            Require(LocalizationText.TryFormat("{0}-{1}", new object[] { 1, 2 }, out string formatted) && formatted == "1-2", "formatting");
            Require(!LocalizationText.TryFormat("{0}-{3}", new object[] { 1 }, out formatted) && formatted == "{0}-{3}", "a bad template does not throw");

            // ----- Loc -----
            Require(Loc.TwoLines("SACRED COCONUTS") == "SACRED\nCOCONUTS" && Loc.TwoLines("ONE") == "ONE" && Loc.TwoLines("A B C D E") == "A B\nC D E", "two-line labels break near the middle");
            LocalizedMessage untranslated = new LocalizedMessage(null, "Debug only");
            Require(untranslated.Text == "Debug only" && untranslated.ToString() == "Debug only" && default(LocalizedMessage).Text == "" &&
                    default(LocalizedMessage).IsEmpty && new LocalizedMessage("A", "x") == new LocalizedMessage("A", "x") && new LocalizedMessage("A", "x") != new LocalizedMessage("B", "x"),
                "messages without an ID read as their English text, and messages compare by ID and text");
            if (!Application.isPlaying || !LocalizationManager.IsInitialized)
            {
                Require(Loc.Key(MissingKey, "Later").Text == "Later", "a deferred message shows the English text for a missing key");
                Require(Loc.T(MissingKey, "Fallback") == "Fallback", "a missing key shows the English text");
                Require(Loc.F(MissingKey, "{0} of {1}", 2, 5) == "2 of 5", "a missing key formats the English text");
            }

            // ----- key scanner: C# -----
            var scan = new LocalizationScanResult();
            LocalizationKeyScanner.ScanSource(
                "label.text = Loc.T(\"Shop_Title\", \"SHOP\");\n" +
                "x = Loc.F ( \"Event_Day\" ,\n    \"DAY {0} \" + \"OF {1}\", a, b);\n" +
                "// Loc.T(\"Commented_Out\", \"NO\")\n" +
                "y = Loc.T(id, \"dynamic id\"); z = Loc.T(\"Interp_Text\", $\"{n} left\");\n" +
                "w = Loc.T(@\"Verbatim_Key\", \"line\\n \\\"quoted\\\" \\u00D7\");\n" +
                "v = Loc.T(\"Shop_Title\", \"STORE\"); u = Loc.TwoLines(\"x\"); MyLoc.T(\"Other_Class\", \"x\");\n" +
                "t = Loc.T(\"Half_Known\", \"a\" + suffix);\n" +
                "status = Loc.Key(\"Status_Ready\", \"Ready.\");",
                "Test.cs", scan);
            Require(scan.Keys.Count == 4 && scan.Keys[3].Id == "Status_Ready" && scan.Keys[3].Text == "Ready.", "Loc.Key messages are found, got " + scan.Keys.Count);
            Require(scan.Keys[0].Id == "Shop_Title" && scan.Keys[0].Text == "SHOP" && scan.Keys[0].SheetCategory == "Shop", "Loc.T literal and category");
            Require(scan.Keys[1].Id == "Event_Day" && scan.Keys[1].Text == "DAY {0} OF {1}", "Loc.F with concatenated literals");
            Require(scan.Keys[2].Id == "Verbatim_Key" && scan.Keys[2].Text == "line\n \"quoted\" \u00D7", "verbatim ID and escapes");
            Require(scan.Conflicts().Count == 1 && scan.Conflicts()[0].ConflictingTexts[0] == "STORE", "two English texts for one ID are a conflict");
            Require(scan.Pending(table).Count == 3 && scan.Pending(table)[0].Id == "Event_Day", "keys missing from the table are pending");
            Require(scan.OutOfDate(table).Count == 0, "matching base text is up to date");

            // ----- key scanner: Unity YAML -----
            string yaml =
                "%YAML 1.1\n--- !u!1 &100\nGameObject:\n  m_Name: Label\n" +
                "--- !u!114 &200\nMonoBehaviour:\n  m_GameObject: {fileID: 100}\n  m_Script: {fileID: 11500000, guid: aaaa, type: 3}\n" +
                "  m_text: \"PLAY\\n NOW\"\n  m_isRightToLeft: 0\n" +
                "--- !u!114 &300\nMonoBehaviour:\n  m_GameObject: {fileID: 100}\n  m_Script: {fileID: 11500000, guid: " + Guid + ", type: 3}\n" +
                "  localizationID: Menu_Play Now\n" +
                "--- !u!1001 &400\nPrefabInstance:\n  m_Modification:\n    m_Modifications:\n    - target: {fileID: 1, guid: bbbb, type: 3}\n" +
                "      propertyPath: localizationID\n      value: Menu_Override\n      objectReference: {fileID: 0}\n";
            var assets = new LocalizationScanResult();
            Require(LocalizationKeyScanner.ScanAssetText(yaml, Guid, "Menu.prefab", assets), "a prefab with LocalizedText is scanned");
            Require(assets.Keys.Count == 2 && assets.Keys[0].Id == "Menu_Play Now" && assets.Keys[0].Text == "PLAY\n NOW", "ID with its authored label");
            Require(assets.Keys[1].Id == "Menu_Override" && assets.Keys[1].Text == "", "an overridden ID is found");
            Require(!LocalizationKeyScanner.ScanAssetText("--- !u!1 &1\nGameObject:\n  m_Name: X\n", Guid, "Other.prefab", assets), "a prefab without localized text is skipped");
            assets.Add("Menu_Play Now", "PLAY NOW", null, "Code.cs", true);
            Require(assets.Keys[0].Text == "PLAY NOW" && assets.Conflicts().Count == 0, "code text replaces a prefab label without a conflict");

            // ----- sheet rows -----
            Require(LocalizationKeyScanner.ColumnLetter(0) == "A" && LocalizationKeyScanner.ColumnLetter(25) == "Z" &&
                    LocalizationKeyScanner.ColumnLetter(26) == "AA" && LocalizationKeyScanner.ColumnLetter(49) == "AX", "column letters");
            Require(LocalizationKeyScanner.PlainCell("+15%") == "'+15%" && LocalizationKeyScanner.PlainCell("=x") == "'=x" &&
                    LocalizationKeyScanner.PlainCell("a \"b\"") == "\"a \"\"b\"\"\"" && LocalizationKeyScanner.PlainCell("JOIN") == "JOIN", "cells that a spreadsheet would reinterpret are protected");
            var newKeys = new LocalizationScanResult();
            newKeys.Add("Event_Day", "DAY {0} OF {1}", null, "Test.cs", true);
            newKeys.Add("Bonus_Forever", "+15% FOREVER", "Shop", "Test.cs", true);
            string rows = LocalizationKeyScanner.BuildSheetRows(newKeys.Pending(table), table,
                "=T({BASE_COLUMN}{ROW};{COLUMN}$1)", 6, true);
            string[] lines = rows.TrimEnd('\n').Split('\n');
            string[] first = lines[0].Split('\t');
            Require(lines.Length == 2 && first.Length == 7, "one row per pending key, one cell per sheet column");
            Require(first[0] == "[Event]" && first[1] == "Event_Day" && first[2] == "DAY {0} OF {1}", "category, ID and base text");
            Require(first[3] == "=T(C6;D$1)" && first[6] == "=T(C6;G$1)" && lines[1].Split('\t')[4] == "=T(C7;E$1)", "formula tokens per cell");
            Require(lines[1].StartsWith("[Shop]\tBonus_Forever\t'+15% FOREVER\t"), "explicit category and a protected base text");
            string plain = LocalizationKeyScanner.BuildSheetRows(newKeys.Pending(table), table, "=X()", 6, false);
            Require(plain.Split('\n')[0].Split('\t').Length == 3, "without formulas only the first three columns are written");
            Require(LocalizationSyncSettings.DefaultTranslationFormula.Contains("{BASE_COLUMN}") &&
                    !LocalizationSyncSettings.DefaultTranslationFormula.Contains(","), "the default formula is locale independent");

            // ----- sheet links -----
            const string id = "1AbCdEfGhIjKlMnOpQrStUvWxYz0123456789-_AbCd";
            Require(LocalizationSheetSync.BuildExportUrl($"https://docs.google.com/spreadsheets/d/{id}/edit?usp=sharing") ==
                    $"https://docs.google.com/spreadsheets/d/{id}/export?format=csv", "a link without a tab exports the first tab");
            Require(LocalizationSheetSync.BuildExportUrl($"https://docs.google.com/spreadsheets/d/{id}/edit?gid=42#gid=42") ==
                    $"https://docs.google.com/spreadsheets/d/{id}/export?format=csv&gid=42", "a link with a tab exports that tab");
            Require(LocalizationSheetSync.BuildExportUrl(id).EndsWith(id + "/export?format=csv") &&
                    LocalizationSheetSync.BuildExportUrl("not a link") == "" && LocalizationSheetSync.BuildExportUrl("") == "", "bare IDs and invalid links");

            return $"PASS: {passed} localization self checks.";
        }
    }
}

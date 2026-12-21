using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace LocalizationSystem.Editor
{
    /// <summary>
    /// One window for the whole sheet round trip: pull the sheet into the CSV asset, check the table,
    /// and list the keys the project uses that the sheet does not have yet, ready to paste as new rows.
    /// </summary>
    public class GoogleSheetSyncWindow : EditorWindow
    {
        private const int MaxListedKeys = 40;

        private LocalizationSyncSettings settings;
        private SerializedObject serialized;
        private Vector2 scroll;
        private bool showAdvanced;
        private string status = "";
        private MessageType statusType = MessageType.None;
        private string newCsvPath = "Assets/Localization/Localization.csv";

        private LocalizationScanResult scan;
        private List<LocalizationKeyUsage> pending;
        private int firstNewRow;
        private bool includeFormulas = true;

        [MenuItem("Tools/Localization/Sync from Google Sheet...", priority = 0)]
        public static void Open()
        {
            var window = GetWindow<GoogleSheetSyncWindow>("Localization Sync");
            window.minSize = new Vector2(520, 420);
            window.Show();
        }

        [MenuItem("Tools/Localization/Sync Now", priority = 1)]
        public static async void SyncNow()
        {
            LocalizationSyncReport report = await LocalizationSheetSync.SyncAsync(LocalizationSyncSettings.Find());
            Log(report);
        }

        private void OnEnable()
        {
            settings = LocalizationSyncSettings.Find();
            LocalizationSheetSync.StatusChanged += Repaint;
        }

        private void OnDisable()
        {
            LocalizationSheetSync.StatusChanged -= Repaint;
        }

        private void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("Google Sheet", EditorStyles.boldLabel);

            if (!settings)
            {
                EditorGUILayout.HelpBox("This project has no localization sync settings yet.", MessageType.Info);
                if (GUILayout.Button("Create Settings", GUILayout.Height(26)))
                    settings = LocalizationSyncSettings.GetOrCreate();
                EditorGUILayout.EndScrollView();
                return;
            }

            if (serialized == null || serialized.targetObject != settings) serialized = new SerializedObject(settings);
            serialized.Update();
            EditorGUILayout.PropertyField(serialized.FindProperty(nameof(LocalizationSyncSettings.sheetUrl)), new GUIContent("Sheet link"));
            EditorGUILayout.PropertyField(serialized.FindProperty(nameof(LocalizationSyncSettings.csvAsset)), new GUIContent("CSV asset"));
            if (!settings.csvAsset)
                newCsvPath = EditorGUILayout.TextField(new GUIContent("Create CSV at", "No CSV asset is assigned: the first sync creates this file."), newCsvPath);

            showAdvanced = EditorGUILayout.Foldout(showAdvanced, "Options", true);
            if (showAdvanced)
            {
                EditorGUI.indentLevel++;
                EditorGUILayout.PropertyField(serialized.FindProperty(nameof(LocalizationSyncSettings.maxWaitSeconds)));
                EditorGUILayout.PropertyField(serialized.FindProperty(nameof(LocalizationSyncSettings.secondsBetweenDownloads)));
                EditorGUILayout.PropertyField(serialized.FindProperty(nameof(LocalizationSyncSettings.ifStillLoading)));
                EditorGUILayout.PropertyField(serialized.FindProperty(nameof(LocalizationSyncSettings.translationFormula)));
                EditorGUILayout.PropertyField(serialized.FindProperty(nameof(LocalizationSyncSettings.scanFolders)), true);
                EditorGUILayout.PropertyField(serialized.FindProperty(nameof(LocalizationSyncSettings.scanScenes)));
                EditorGUI.indentLevel--;
            }
            serialized.ApplyModifiedProperties();

            EditorGUILayout.Space(6);
            EditorGUILayout.HelpBox(
                "The sheet must be shared as 'Anyone with the link can view'. No Google sign-in is used.",
                MessageType.None);

            using (new EditorGUI.DisabledScope(LocalizationSheetSync.IsRunning || string.IsNullOrWhiteSpace(settings.sheetUrl)))
            {
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button(LocalizationSheetSync.IsRunning ? "Syncing..." : "Sync Now", GUILayout.Height(30)))
                    RunSync(false);
                if (GUILayout.Button(new GUIContent("Check Sheet", "Download and validate the sheet without changing the CSV."),
                        GUILayout.Height(30), GUILayout.Width(110)))
                    RunSync(true);
                if (GUILayout.Button("Open Sheet", GUILayout.Height(30), GUILayout.Width(100)))
                    Application.OpenURL(settings.sheetUrl);
                EditorGUILayout.EndHorizontal();
            }

            if (LocalizationSheetSync.IsRunning)
            {
                EditorGUILayout.Space(4);
                EditorGUILayout.HelpBox(LocalizationSheetSync.Status, MessageType.Info);
                if (LocalizationSheetSync.IsWaiting &&
                    GUILayout.Button(new GUIContent("Stop Waiting and Use What Is Ready",
                        "Cells that are not ready keep the translation the project already has."), GUILayout.Height(24)))
                    LocalizationSheetSync.StopWaiting();
            }
            else if (!string.IsNullOrEmpty(status))
            {
                EditorGUILayout.Space(4);
                EditorGUILayout.HelpBox(status, statusType);
            }

            DrawKeys();
            EditorGUILayout.EndScrollView();
        }

        private void DrawKeys()
        {
            EditorGUILayout.Space(12);
            EditorGUILayout.LabelField("Keys used by the project", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Finds every localization ID in code (Loc.T / Loc.F), in LocalizedText components and in data assets, " +
                "and lists the ones the sheet has no row for.",
                MessageType.None);

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Scan Project", GUILayout.Height(26))) RunScan();
            if (GUILayout.Button(new GUIContent("Validate CSV", "Check the imported table for unfinished, empty or broken cells."),
                    GUILayout.Height(26), GUILayout.Width(110)))
                ValidateCsv();
            EditorGUILayout.EndHorizontal();

            if (scan == null) return;

            EditorGUILayout.LabelField($"{scan.Keys.Count} keys found in {scan.SourceFiles} scripts, {scan.AssetFiles} prefabs/scenes and {scan.ProviderAssets} data assets.");
            List<LocalizationKeyUsage> conflicts = scan.Conflicts();
            if (conflicts.Count > 0)
            {
                var lines = new List<string>();
                foreach (LocalizationKeyUsage key in conflicts.GetRange(0, Mathf.Min(conflicts.Count, 8)))
                    lines.Add($"{key.Id}: \"{key.Text}\" / \"{key.ConflictingTexts[0]}\"");
                EditorGUILayout.HelpBox($"{conflicts.Count} ID(s) are written with different English texts:\n" + string.Join("\n", lines), MessageType.Warning);
            }

            if (pending == null || pending.Count == 0)
            {
                EditorGUILayout.HelpBox("The sheet has a row for every key the project uses.", MessageType.Info);
                return;
            }

            EditorGUILayout.HelpBox(
                $"{pending.Count} key(s) are missing from the sheet. They are shown in English until their rows are added.\n" +
                $"1. Copy the rows.  2. Paste them into the first empty row of the sheet (cell A{firstNewRow}).  " +
                "3. Sync Now: it waits while the sheet translates the new rows.",
                MessageType.Warning);

            includeFormulas = EditorGUILayout.ToggleLeft(
                new GUIContent("Include the translation formula in every language column",
                    "Off: only the category, ID and base text are copied; fill the formulas down from the row above."),
                includeFormulas);

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button($"Copy {pending.Count} Rows for the Sheet", GUILayout.Height(28)))
            {
                EditorGUIUtility.systemCopyBuffer = BuildRows();
                ShowStatus($"{pending.Count} rows copied. Paste them into cell A{firstNewRow} of the sheet.", MessageType.Info);
            }
            if (GUILayout.Button("Save Rows...", GUILayout.Height(28), GUILayout.Width(110)))
            {
                string path = EditorUtility.SaveFilePanel("Save new sheet rows", "", "localization-new-rows.tsv", "tsv");
                if (!string.IsNullOrEmpty(path)) File.WriteAllText(path, BuildRows());
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            for (int i = 0; i < pending.Count && i < MaxListedKeys; i++)
            {
                LocalizationKeyUsage key = pending[i];
                string text = key.Text.Length == 0 ? "(no English text found)" : "\"" + key.Text.Replace('\n', ' ') + "\"";
                EditorGUILayout.LabelField(new GUIContent($"{key.Id}  —  {text}", string.Join("\n", key.Sources)), EditorStyles.miniLabel);
            }
            if (pending.Count > MaxListedKeys)
                EditorGUILayout.LabelField($"... and {pending.Count - MaxListedKeys} more", EditorStyles.centeredGreyMiniLabel);
            EditorGUILayout.EndVertical();
        }

        private async void RunSync(bool dryRun)
        {
            ShowStatus("Downloading the sheet...", MessageType.Info);
            string path = settings.csvAsset ? null : newCsvPath;
            LocalizationSyncReport report = await LocalizationSheetSync.SyncAsync(settings, dryRun, path);
            if (report.Written && !settings.csvAsset)
            {
                settings.csvAsset = AssetDatabase.LoadAssetAtPath<TextAsset>(report.CsvPath);
                EditorUtility.SetDirty(settings);
                AssetDatabase.SaveAssets();
            }
            Log(report);
            ShowStatus(report.ToString(), report.Success ? MessageType.Info : MessageType.Warning);
            if (report.Written && scan != null) RefreshPending();
        }

        private void RunScan()
        {
            try
            {
                scan = LocalizationKeyScanner.Scan(settings,
                    (label, progress) => EditorUtility.DisplayCancelableProgressBar("Scanning localization keys", label, progress));
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
            RefreshPending();
        }

        private void RefreshPending()
        {
            LocalizationEditorUtility.ClearCache();
            LocalizationTable table = LocalizationEditorUtility.GetActiveTable();
            pending = scan.Pending(table);
            firstNewRow = table != null ? table.Records.Count + 1 : 2;
        }

        private string BuildRows()
        {
            LocalizationTable table = LocalizationEditorUtility.GetActiveTable();
            if (table == null) return "";
            return LocalizationKeyScanner.BuildSheetRows(pending, table, settings.translationFormula, firstNewRow, includeFormulas);
        }

        private void ValidateCsv()
        {
            LocalizationEditorUtility.ClearCache();
            LocalizationTable table = LocalizationEditorUtility.GetActiveTable();
            if (table == null)
            {
                ShowStatus("No valid CSV asset is assigned.", MessageType.Warning);
                return;
            }
            LocalizationValidation validation = LocalizationValidator.Validate(table);
            ShowStatus($"{table.Ids.Count} keys, {table.Languages.Count} languages.\n{validation.Summary()}",
                validation.IsClean ? MessageType.Info : MessageType.Warning);
        }

        private void ShowStatus(string message, MessageType type)
        {
            status = message;
            statusType = type;
            Repaint();
        }

        private static void Log(LocalizationSyncReport report)
        {
            if (report.Success) Debug.Log("[Localization Sync] " + report);
            else Debug.LogWarning("[Localization Sync] " + report);
        }
    }
}

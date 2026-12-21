using System.IO;
using UnityEditor;
using UnityEngine;

namespace LocalizationSystem.Editor
{
    /// <summary>What a sync does with cells that still say "Loading..." when the wait for the sheet is over.</summary>
    public enum LocalizationLoadingPolicy
    {
        /// <summary>The finished cells are imported; a cell that is not ready keeps the translation the project already has, or stays empty.</summary>
        KeepPreviousTranslations,
        /// <summary>Nothing is imported and the current CSV is kept.</summary>
        DoNotImport,
    }

    /// <summary>
    /// Project settings of the Google Sheet sync: which sheet feeds which CSV asset, and how new rows
    /// are written. One asset per project; the tools find it by type wherever it is saved.
    /// </summary>
    public sealed class LocalizationSyncSettings : ScriptableObject
    {
        public const string DefaultAssetPath = "Assets/Editor/LocalizationSyncSettings.asset";

        /// <summary>
        /// Works in any row of any locale: the row's own base cell is translated into the language
        /// code read from the column header ("[PT]" gives "PT").
        /// </summary>
        public const string DefaultTranslationFormula =
            "=GOOGLETRANSLATE(INDIRECT(\"{BASE_COLUMN}\"&ROW()); \"EN\"; MID(INDIRECT(ADDRESS(1;COLUMN())); 2; 2))";

        [Tooltip("Link of the Google Sheet (or just its ID). It must be shared as 'Anyone with the link can view'. " +
                 "A '#gid=' in the link selects the tab; without it the first tab is used.")]
        public string sheetUrl = "";

        [Tooltip("CSV asset that the LocalizationManager loads. Sync replaces this file with the sheet.")]
        public TextAsset csvAsset;

        [Header("Download")]
        [Tooltip("A download can catch the sheet while Google is recalculating its translation formulas: cells that " +
                 "are not ready are exported as 'Loading...', and a large table needs minutes to finish. Sync " +
                 "downloads the sheet again until every cell is ready, for at most this many seconds. It stops " +
                 "earlier when the sheet makes no progress.")]
        [Min(0f)] public float maxWaitSeconds = 1800f;

        [Min(5f)] public float secondsBetweenDownloads = 15f;

        [Tooltip("What to do with cells that still say 'Loading...' when the wait is over.\n" +
                 "Keep Previous Translations: the finished cells are imported; a cell that is not ready keeps the " +
                 "translation the project already has, or stays empty and shows English.\n" +
                 "Do Not Import: the current CSV is kept.")]
        public LocalizationLoadingPolicy ifStillLoading = LocalizationLoadingPolicy.KeepPreviousTranslations;

        [Header("New rows")]
        [Tooltip("Formula written in every language column of a new row. Tokens: {BASE_COLUMN} = letter of the " +
                 "[BASE] column, {COLUMN} = letter of the cell's own column, {ROW} = row number of the cell. " +
                 "Use ';' between arguments: it is accepted in every spreadsheet locale.")]
        [TextArea(2, 4)] public string translationFormula = DefaultTranslationFormula;

        [Header("Key scan")]
        [Tooltip("Project folders searched for Loc.T / Loc.F calls, LocalizedText components and key provider assets.")]
        public string[] scanFolders = { "Assets" };

        [Tooltip("Scenes are large text files; turn this off to scan only code, prefabs and assets.")]
        public bool scanScenes = true;

        public string CsvPath => csvAsset ? AssetDatabase.GetAssetPath(csvAsset) : "";

        /// <summary>The project's settings asset, or null when none was created yet.</summary>
        public static LocalizationSyncSettings Find()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:" + nameof(LocalizationSyncSettings)))
            {
                var settings = AssetDatabase.LoadAssetAtPath<LocalizationSyncSettings>(AssetDatabase.GUIDToAssetPath(guid));
                if (settings) return settings;
            }
            return null;
        }

        /// <summary>The project's settings asset; creates it at <paramref name="path"/> when missing.</summary>
        public static LocalizationSyncSettings GetOrCreate(string path = DefaultAssetPath)
        {
            LocalizationSyncSettings settings = Find();
            if (settings) return settings;

            string folder = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(folder) && !Directory.Exists(folder))
            {
                Directory.CreateDirectory(folder);
                AssetDatabase.Refresh();
            }
            settings = CreateInstance<LocalizationSyncSettings>();
            // Start from the CSV of the manager in the open scene, when there is one.
            var manager = FindAnyObjectByType<LocalizationManager>(FindObjectsInactive.Include);
            if (manager) settings.csvAsset = manager.LocalizationCSV;
            AssetDatabase.CreateAsset(settings, path);
            AssetDatabase.SaveAssets();
            return settings;
        }
    }
}

using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace LocalizationSystem.Editor
{
    /// <summary>Editor-side access to the project's localization table (inspector autocomplete, previews).</summary>
    public static class LocalizationEditorUtility
    {
        private static LocalizationSyncSettings settings;
        private static LocalizationTable cachedTable;
        private static TextAsset cachedAsset;
        private static Hash128 cachedHash;
        private static readonly List<string> cachedKeys = new List<string>();
        private static readonly Dictionary<string, string> cachedPreviews =
            new Dictionary<string, string>(StringComparer.Ordinal);

        static LocalizationEditorUtility()
        {
            LocalizationSheetSync.Synced += _ => ClearCache();
        }

        /// <summary>The project's sync settings (cached), or null when none exists yet.</summary>
        public static LocalizationSyncSettings Settings
        {
            get
            {
                if (!settings) settings = LocalizationSyncSettings.Find();
                return settings;
            }
        }

        /// <summary>The CSV the game loads: the one in the sync settings, else the one of a manager in the open scene.</summary>
        public static TextAsset GetActiveCSV()
        {
            LocalizationSyncSettings current = Settings;
            if (current && current.csvAsset) return current.csvAsset;
            var manager = UnityEngine.Object.FindAnyObjectByType<LocalizationManager>(FindObjectsInactive.Include);
            return manager ? manager.LocalizationCSV : null;
        }

        /// <summary>The parsed active CSV, or null when there is none or it is not a valid table.</summary>
        public static LocalizationTable GetActiveTable()
        {
            TextAsset csv = GetActiveCSV();
            if (!csv)
            {
                ClearCache();
                return null;
            }
            // The import hash changes whenever the file does; reading the text on every repaint would not scale.
            Hash128 hash = AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(csv));
            if (csv == cachedAsset && hash == cachedHash) return cachedTable;

            ClearCache();
            cachedAsset = csv;
            cachedHash = hash;
            if (!LocalizationTable.TryParse(csv.text, out cachedTable, out _)) return null;
            foreach (string id in cachedTable.Ids)
            {
                cachedKeys.Add(id);
                cachedPreviews[id] = cachedTable.Preview(id) ?? "";
            }
            return cachedTable;
        }

        /// <summary>Every ID of the active table in sheet order, with its English text.</summary>
        public static List<string> GetAvailableKeys(out Dictionary<string, string> previews)
        {
            GetActiveTable();
            previews = cachedPreviews;
            return cachedKeys;
        }

        public static void ClearCache()
        {
            cachedTable = null;
            cachedAsset = null;
            cachedKeys.Clear();
            cachedPreviews.Clear();
        }

        public static string ExtractSheetId(string urlOrId, out string gid) => LocalizationSheetSync.ExtractSheetId(urlOrId, out gid);

        public static string BuildExportUrl(string urlOrId) => LocalizationSheetSync.BuildExportUrl(urlOrId);

        /// <summary>Downloads a sheet into a CSV path without using the settings asset.</summary>
        public static async void SyncGoogleSheet(string sheetUrl, string targetPath, Action<bool, string> onComplete)
        {
            var temporary = ScriptableObject.CreateInstance<LocalizationSyncSettings>();
            try
            {
                temporary.sheetUrl = sheetUrl;
                LocalizationSyncReport report = await LocalizationSheetSync.SyncAsync(temporary, false, targetPath);
                onComplete?.Invoke(report.Success, report.ToString());
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                onComplete?.Invoke(false, exception.Message);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(temporary);
            }
        }
    }
}

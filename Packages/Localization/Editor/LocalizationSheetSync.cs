using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.Networking;

namespace LocalizationSystem.Editor
{
    /// <summary>Outcome of one sync: what the sheet contains and what changed in the project CSV.</summary>
    public sealed class LocalizationSyncReport
    {
        /// <summary>The download was a valid table that is safe to use.</summary>
        public bool Success;
        /// <summary>The CSV asset was replaced (false for a check, a refused import or an unchanged file).</summary>
        public bool Written;
        public string Message = "";
        public string CsvPath = "";
        public int Rows;
        public int Languages;
        /// <summary>How many times the sheet was downloaded.</summary>
        public int Downloads;
        /// <summary>Seconds from the first download to the last one.</summary>
        public int SecondsWaited;
        public readonly List<string> AddedKeys = new List<string>();
        public readonly List<string> RemovedKeys = new List<string>();
        /// <summary>Keys whose base (English) text changed in the sheet.</summary>
        public readonly List<string> ChangedBaseKeys = new List<string>();
        /// <summary>Rows where only translations changed (machine translation is not stable between exports).</summary>
        public int TranslationOnlyChanges;
        /// <summary>Cells the sheet could not give ("Loading..." or a spreadsheet error) that kept the translation the project already had.</summary>
        public int KeptCells;
        /// <summary>Cells the sheet could not give and the project had no translation for: empty, shown in English.</summary>
        public int EmptiedCells;
        /// <summary>The sheet as it was downloaded, before the cells it could not give were replaced.</summary>
        public LocalizationValidation Validation;

        public override string ToString()
        {
            var text = new StringBuilder(Message);
            if (Rows > 0)
            {
                text.Append($"\n{Rows} rows, {Languages} languages");
                if (Downloads > 1) text.Append($", {Downloads} downloads in {SecondsWaited} s");
                text.Append($".\nAdded keys: {AddedKeys.Count}{Sample(AddedKeys)}");
                text.Append($"\nRemoved keys: {RemovedKeys.Count}{Sample(RemovedKeys)}");
                text.Append($"\nBase text changed: {ChangedBaseKeys.Count}{Sample(ChangedBaseKeys)}");
                text.Append($"\nRows with only translation changes: {TranslationOnlyChanges}");
            }
            if (Validation != null) text.Append("\nSheet: ").Append(Validation.Summary());
            return text.ToString();
        }

        private static string Sample(List<string> keys)
        {
            if (keys.Count == 0) return "";
            int shown = Math.Min(keys.Count, 10);
            return " (" + string.Join(", ", keys.GetRange(0, shown)) + (keys.Count > shown ? ", ..." : "") + ")";
        }
    }

    /// <summary>
    /// Brings the published content of a Google Sheet into the project CSV. No Google account or API
    /// key is used: the sheet only has to be shared as "Anyone with the link can view".
    ///
    /// A download can catch the sheet while Google is recalculating its translation formulas: every
    /// cell that is not ready is exported as "Loading...", and a large table needs minutes to finish.
    /// The sync therefore downloads the sheet again until it is complete, and a cell that still is
    /// not ready keeps the translation the project already has. A login page, the wrong tab or an
    /// unfinished sheet never overwrites a good table.
    /// </summary>
    public static class LocalizationSheetSync
    {
        // Downloads in a row without one more finished cell before the wait is given up.
        private const int StalledDownloads = 5;
        private const double MinSecondsBetweenDownloads = 5;

        /// <summary>Raised after the CSV asset was replaced.</summary>
        public static event Action<LocalizationSyncReport> Synced;
        /// <summary>Raised when <see cref="Status"/> or <see cref="IsWaiting"/> changes.</summary>
        public static event Action StatusChanged;

        public static bool IsRunning { get; private set; }
        /// <summary>True while the sync is waiting for the sheet to finish translating.</summary>
        public static bool IsWaiting { get; private set; }
        /// <summary>What the running sync is doing, for display.</summary>
        public static string Status { get; private set; } = "";

        private static bool stopWaiting;

        /// <summary>Ends the wait for the sheet. The sync goes on with the cells that are ready.</summary>
        public static void StopWaiting() => stopWaiting = true;

        /// <summary>Spreadsheet ID from a link or a bare ID. <paramref name="gid"/> is the tab, or null when the link names none.</summary>
        public static string ExtractSheetId(string urlOrId, out string gid)
        {
            gid = null;
            if (string.IsNullOrWhiteSpace(urlOrId)) return "";
            Match tab = Regex.Match(urlOrId, @"[?&#]gid=([0-9]+)");
            if (tab.Success) gid = tab.Groups[1].Value;
            Match id = Regex.Match(urlOrId, @"/d/([a-zA-Z0-9_-]+)");
            if (id.Success) return id.Groups[1].Value;
            string bare = urlOrId.Trim();
            return Regex.IsMatch(bare, @"^[a-zA-Z0-9_-]{20,}$") ? bare : "";
        }

        /// <summary>CSV export address of a sheet, or "" when the link is not a Google Sheet link or ID.</summary>
        public static string BuildExportUrl(string urlOrId)
        {
            string sheetId = ExtractSheetId(urlOrId, out string gid);
            if (string.IsNullOrEmpty(sheetId)) return "";
            string url = $"https://docs.google.com/spreadsheets/d/{sheetId}/export?format=csv";
            // Without a gid Google exports the first tab, whatever its internal ID is.
            return gid == null ? url : url + "&gid=" + gid;
        }

        /// <summary>
        /// Downloads and validates the sheet and, unless <paramref name="dryRun"/>, writes the CSV asset.
        /// A dry run downloads once and reports the state of the sheet; a sync waits for the sheet to
        /// finish translating, up to the time set in the settings.
        /// </summary>
        /// <param name="csvPath">Project path to write instead of the settings' CSV asset (first download of a new table).</param>
        public static async Task<LocalizationSyncReport> SyncAsync(LocalizationSyncSettings settings,
            bool dryRun = false, string csvPath = null)
        {
            var report = new LocalizationSyncReport();
            if (IsRunning) return Fail(report, "A sync is already running.");
            if (!settings) return Fail(report, "No localization sync settings asset. Open Tools > Localization > Sync from Google Sheet...");
            string url = BuildExportUrl(settings.sheetUrl);
            if (url.Length == 0) return Fail(report, "The Google Sheet link is empty or not a spreadsheet link.");
            report.CsvPath = string.IsNullOrWhiteSpace(csvPath) ? settings.CsvPath : csvPath.Trim();
            if (report.CsvPath.Length == 0) return Fail(report, "Assign the CSV asset that the LocalizationManager loads.");

            IsRunning = true;
            stopWaiting = false;
            int progress = UnityEditor.Progress.Start("Localization sync", "Downloading the sheet");
            try
            {
                SetStatus("Downloading the sheet...", false);
                string csv = null;
                LocalizationTable table = null;
                double waitSeconds = dryRun ? 0 : Math.Max(0, settings.maxWaitSeconds);
                double interval = Math.Max(MinSecondsBetweenDownloads, settings.secondsBetweenDownloads);
                double started = EditorApplication.timeSinceStartup;
                int lowest = int.MaxValue;
                int stalled = 0;

                while (true)
                {
                    (string text, string error) = await Download(url);
                    report.Downloads++;
                    LocalizationTable downloaded = null;
                    if (error == null && !LocalizationTable.TryParse(text, out downloaded, out string parseError))
                        error = "The download is not a localization table. " + parseError;
                    if (error != null)
                    {
                        if (table == null) return Fail(report, error);
                        break; // A failed download during the wait does not discard the table already downloaded.
                    }

                    LocalizationValidation validation = LocalizationValidator.Validate(downloaded);
                    if (validation.LoadingCells < lowest)
                    {
                        // Keep the most complete download.
                        csv = text;
                        table = downloaded;
                        report.Validation = validation;
                        lowest = validation.LoadingCells;
                        stalled = 0;
                    }
                    else stalled++;
                    if (lowest == 0) break;

                    double elapsed = EditorApplication.timeSinceStartup - started;
                    if (stopWaiting || stalled >= StalledDownloads || elapsed + interval > waitSeconds) break;

                    int cells = Math.Max(1, (table.Records.Count - 1) * table.Languages.Count);
                    if (!IsWaiting)
                        Debug.Log($"[Localization Sync] The sheet is still translating {lowest} cell(s). Downloading it again every " +
                                  $"{interval:0} s for up to {waitSeconds:0} s. The sync window shows the progress and can stop the wait.");
                    SetStatus($"The sheet is still translating: {lowest} of {cells} cells are not ready " +
                              $"(waited {elapsed:0} of at most {waitSeconds:0} s).", true);
                    UnityEditor.Progress.Report(progress, 1f - lowest / (float)cells, $"{lowest} cells are not translated yet");

                    double resume = EditorApplication.timeSinceStartup + interval;
                    while (!stopWaiting && EditorApplication.timeSinceStartup < resume) await Task.Delay(200);
                    if (stopWaiting) break;
                }

                report.SecondsWaited = (int)Math.Round(EditorApplication.timeSinceStartup - started);
                SetStatus("Comparing the sheet with the project table...", false);

                string fullPath = Path.GetFullPath(report.CsvPath);
                string previous = File.Exists(fullPath) ? File.ReadAllText(fullPath) : "";
                LocalizationTable old = null;
                if (previous.Length > 0) LocalizationTable.TryParse(previous, out old, out _);

                // Cells the sheet cannot give right now keep the translation the project already has,
                // so "Loading..." and spreadsheet errors are never written into the project table.
                int loading = report.Validation.LoadingCells;
                int unfinished = loading + report.Validation.ErrorCells;
                if (unfinished > 0)
                {
                    table.KeepPreviousTranslations(old, out report.KeptCells, out report.EmptiedCells);
                    csv = LocalizationCsv.Write(table.Records);
                }

                report.Rows = table.Ids.Count;
                report.Languages = table.Languages.Count;
                if (old != null) Compare(old, table, report);
                else report.AddedKeys.AddRange(table.Ids);

                if (old != null && table.Ids.Count < old.Ids.Count / 2)
                    return Fail(report, $"The sheet has {table.Ids.Count} keys but the project has {old.Ids.Count}. " +
                                        "This looks like the wrong sheet or tab, so nothing was imported.");

                if (loading > 0 && settings.ifStillLoading == LocalizationLoadingPolicy.DoNotImport)
                    return Fail(report, $"The sheet is still translating: {loading} cell(s) say 'Loading...'. Nothing was imported. " +
                                        "Sync again in a few minutes.");

                report.Success = true;
                if (dryRun)
                {
                    report.Message = "Check only: the sheet is a valid table. The CSV asset was not changed." +
                                     (unfinished == 0 ? "" :
                                         $" {unfinished} cell(s) are not ready: a sync now would keep {report.KeptCells} " +
                                         $"translation(s) the project already has and leave {report.EmptiedCells} cell(s) empty.");
                    return report;
                }

                string notReady = unfinished == 0 ? "" :
                    $" {unfinished} cell(s) were not ready in the sheet: {report.KeptCells} keep the translation the project " +
                    $"already had, {report.EmptiedCells} are empty and show English. Sync again in a few minutes to get them.";
                if (SameContent(previous, csv))
                {
                    report.Message = "The CSV asset is already up to date." + notReady;
                    return report;
                }

                string directory = Path.GetDirectoryName(fullPath);
                if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
                File.WriteAllText(fullPath, csv, new UTF8Encoding(false));
                AssetDatabase.ImportAsset(report.CsvPath, ImportAssetOptions.ForceUpdate);
                report.Written = true;
                report.Message = $"Imported the sheet into {report.CsvPath}." + notReady;

                // A manager that is already running picks the new table up at once.
                if (Application.isPlaying)
                {
                    LocalizationManager manager = LocalizationManager.Instance;
                    if (manager && AssetDatabase.GetAssetPath(manager.LocalizationCSV) == report.CsvPath) manager.Initialize();
                }
                Synced?.Invoke(report);
                return report;
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                return Fail(report, "Sync failed: " + exception.Message);
            }
            finally
            {
                IsRunning = false;
                UnityEditor.Progress.Finish(progress, report.Success ? UnityEditor.Progress.Status.Succeeded : UnityEditor.Progress.Status.Failed);
                SetStatus("", false);
            }
        }

        private static void SetStatus(string status, bool waiting)
        {
            Status = status;
            IsWaiting = waiting;
            StatusChanged?.Invoke();
        }

        private static LocalizationSyncReport Fail(LocalizationSyncReport report, string message)
        {
            report.Success = false;
            report.Message = message;
            return report;
        }

        private static async Task<(string text, string error)> Download(string url)
        {
            using (UnityWebRequest request = UnityWebRequest.Get(url))
            {
                request.timeout = 60;
                request.SetRequestHeader("Cache-Control", "no-cache");
                UnityWebRequestAsyncOperation operation = request.SendWebRequest();
                while (!operation.isDone) await Task.Yield();

                if (request.result != UnityWebRequest.Result.Success)
                {
                    long code = request.responseCode;
                    if (code == 401 || code == 403 || code == 404)
                        return (null, $"Google refused the download (HTTP {code}). Share the sheet as 'Anyone with the link can view' and check the link.");
                    return (null, $"Download failed (HTTP {code}): {request.error}");
                }

                string text = request.downloadHandler.text;
                if (string.IsNullOrWhiteSpace(text)) return (null, "The download is empty.");
                string start = text.TrimStart();
                if (start.StartsWith("<!DOCTYPE", StringComparison.OrdinalIgnoreCase) ||
                    start.StartsWith("<html", StringComparison.OrdinalIgnoreCase))
                    return (null, "Google returned a web page instead of the table. Share the sheet as 'Anyone with the link can view'.");
                return (text, null);
            }
        }

        private static void Compare(LocalizationTable old, LocalizationTable current, LocalizationSyncReport report)
        {
            foreach (string id in current.Ids)
            {
                if (!old.Rows.TryGetValue(id, out string[] before))
                {
                    report.AddedKeys.Add(id);
                    continue;
                }
                string[] after = current.Rows[id];
                if (LocalizationTable.Cell(before, old.BaseColumn) != LocalizationTable.Cell(after, current.BaseColumn))
                    report.ChangedBaseKeys.Add(id);
                else if (!SameRow(before, after))
                    report.TranslationOnlyChanges++;
            }
            foreach (string id in old.Ids)
                if (!current.Rows.ContainsKey(id)) report.RemovedKeys.Add(id);
        }

        private static bool SameRow(string[] a, string[] b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
                if (a[i] != b[i]) return false;
            return true;
        }

        // Line-ending differences (git checkouts rewrite them) are not a change.
        private static bool SameContent(string a, string b)
        {
            return a.Replace("\r\n", "\n").TrimEnd() == b.Replace("\r\n", "\n").TrimEnd();
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UnityEngine.Networking;

namespace Localization.Editor
{
    public static class LocalizationEditorUtility
    {
        public const string DefaultGoogleSheetUrl = "https://docs.google.com/spreadsheets/d/1btSFEzsGtIo0DuB84bUVHRrYSqQX_-0YleDijoFUl3Q/edit?gid=0#gid=0";
        public const string DefaultTargetCsvPath = "Assets/Data/LocalizationDemo.csv";

        private static List<string> cachedKeys = new List<string>();
        private static Dictionary<string, string> cachedPreviews = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static TextAsset lastCsvAsset;
        private static int lastCsvHash;

        public static TextAsset GetActiveCSV()
        {
            var manager = UnityEngine.Object.FindAnyObjectByType<LocalizationManager>();
            if (manager != null && manager.LocalizationCSV != null)
            {
                return manager.LocalizationCSV;
            }

            var asset = AssetDatabase.LoadAssetAtPath<TextAsset>(DefaultTargetCsvPath);
            if (asset != null) return asset;

            var guids = AssetDatabase.FindAssets("LocalizationDemo t:TextAsset");
            if (guids.Length > 0)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[0]);
                return AssetDatabase.LoadAssetAtPath<TextAsset>(path);
            }
            return null;
        }

        public static List<string> GetAvailableKeys(out Dictionary<string, string> previews)
        {
            var csv = GetActiveCSV();
            if (csv == null)
            {
                previews = cachedPreviews;
                return cachedKeys;
            }

            int currentHash = csv.text.GetHashCode();
            if (csv == lastCsvAsset && currentHash == lastCsvHash && cachedKeys.Count > 0)
            {
                previews = cachedPreviews;
                return cachedKeys;
            }

            cachedKeys.Clear();
            cachedPreviews.Clear();
            lastCsvAsset = csv;
            lastCsvHash = currentHash;

            var records = ParseCsv(csv.text);
            if (records.Count > 0)
            {
                var headers = records[0];
                int idCol = -1;
                int enCol = -1;
                int baseCol = -1;

                for (int i = 0; i < headers.Count; i++)
                {
                    string h = headers[i].Trim().ToUpperInvariant();
                    if (h == "[ID]" || h == "ID") idCol = i;
                    else if (h == "[EN]" || h == "EN") enCol = i;
                    else if (h == "[BASE]" || h == "BASE") baseCol = i;
                }

                if (idCol >= 0)
                {
                    for (int r = 1; r < records.Count; r++)
                    {
                        var row = records[r];
                        if (row.Count <= idCol) continue;
                        string id = row[idCol].Trim();
                        if (string.IsNullOrEmpty(id)) continue;

                        if (!cachedPreviews.ContainsKey(id))
                        {
                            cachedKeys.Add(id);
                            string preview = "";
                            if (enCol >= 0 && enCol < row.Count && !string.IsNullOrWhiteSpace(row[enCol]))
                                preview = row[enCol].Trim();
                            else if (baseCol >= 0 && baseCol < row.Count && !string.IsNullOrWhiteSpace(row[baseCol]))
                                preview = row[baseCol].Trim();
                            cachedPreviews[id] = preview;
                        }
                    }
                }
            }

            previews = cachedPreviews;
            return cachedKeys;
        }

        public static string ExtractSheetId(string urlOrId, out string gid)
        {
            gid = "0";
            if (string.IsNullOrWhiteSpace(urlOrId)) return "";

            var gidMatch = Regex.Match(urlOrId, @"[?&#]gid=([0-9]+)");
            if (gidMatch.Success)
            {
                gid = gidMatch.Groups[1].Value;
            }

            var match = Regex.Match(urlOrId, @"/d/([a-zA-Z0-9-_]+)");
            if (match.Success)
            {
                return match.Groups[1].Value;
            }

            return urlOrId.Trim();
        }

        public static string BuildExportUrl(string urlOrId)
        {
            string sheetId = ExtractSheetId(urlOrId, out string gid);
            if (string.IsNullOrEmpty(sheetId)) return "";
            return $"https://docs.google.com/spreadsheets/d/{sheetId}/export?format=csv&gid={gid}";
        }

        public static void SyncGoogleSheet(string sheetUrl, string targetPath, Action<bool, string> onComplete)
        {
            string exportUrl = BuildExportUrl(sheetUrl);
            if (string.IsNullOrEmpty(exportUrl))
            {
                onComplete?.Invoke(false, "Invalid Google Sheet URL or ID.");
                return;
            }

            Debug.Log($"[Localization Sync] Initiating Google Sheets CSV download from: {exportUrl}");
            var request = UnityWebRequest.Get(exportUrl);
            var op = request.SendWebRequest();

            EditorApplication.CallbackFunction poll = null;
            poll = () =>
            {
                if (!op.isDone) return;
                EditorApplication.update -= poll;

                try
                {
                    if (request.result != UnityWebRequest.Result.Success)
                    {
                        long code = request.responseCode;
                        string msg = request.error;
                        if (code == 401 || code == 403)
                        {
                            msg = "HTTP 401/403 (Unauthorized). Ensure the Google Sheet is set to 'Anyone with the link can view' (File > Share > General access). No login required.";
                        }
                        Debug.LogError($"[Localization Sync] Download failed (Code {code}): {msg}");
                        onComplete?.Invoke(false, msg);
                        return;
                    }

                    string text = request.downloadHandler.text;
                    if (string.IsNullOrWhiteSpace(text) || !text.Contains(","))
                    {
                        Debug.LogWarning("[Localization Sync] Downloaded data is empty or does not appear to be valid CSV.");
                        onComplete?.Invoke(false, "Downloaded data is empty or invalid CSV.");
                        return;
                    }

                    Debug.Log($"[Localization Sync] Downloaded {text.Length} characters of CSV data. Saving to: {targetPath}");

                    string fullPath = Path.GetFullPath(targetPath);
                    string dir = Path.GetDirectoryName(fullPath);
                    if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    {
                        Directory.CreateDirectory(dir);
                    }

                    File.WriteAllText(fullPath, text, System.Text.Encoding.UTF8);
                    AssetDatabase.ImportAsset(targetPath, ImportAssetOptions.ForceUpdate);
                    AssetDatabase.Refresh();

                    cachedKeys.Clear();
                    cachedPreviews.Clear();
                    lastCsvAsset = null;

                    var records = ParseCsv(text);
                    int keyCount = records.Count > 1 ? records.Count - 1 : 0;
                    Debug.Log($"[Localization Sync] Successfully saved {targetPath}. Total entries indexed: {keyCount}.");

                    var manager = UnityEngine.Object.FindAnyObjectByType<LocalizationManager>();
                    if (manager != null)
                    {
                        var updatedAsset = AssetDatabase.LoadAssetAtPath<TextAsset>(targetPath);
                        if (updatedAsset != null)
                        {
                            manager.Initialize(updatedAsset, manager.GetCurrentLanguage());
                            Debug.Log($"[Localization Sync] Live LocalizationManager updated in scene.");
                        }
                    }

                    onComplete?.Invoke(true, $"Successfully downloaded & synchronized {targetPath}!");
                }
                catch (Exception ex)
                {
                    Debug.LogError($"[Localization Sync] Error while saving CSV: {ex.Message}");
                    onComplete?.Invoke(false, "Error saving synced CSV: " + ex.Message);
                }
                finally
                {
                    request.Dispose();
                }
            };

            EditorApplication.update += poll;
        }

        private static List<List<string>> ParseCsv(string text)
        {
            var records = new List<List<string>>();
            if (string.IsNullOrEmpty(text)) return records;

            var currentRecord = new List<string>();
            var currentField = new System.Text.StringBuilder();
            bool inQuotes = false;
            int length = text.Length;

            for (int i = 0; i < length; i++)
            {
                char c = text[i];
                if (inQuotes)
                {
                    if (c == '"')
                    {
                        if (i + 1 < length && text[i + 1] == '"')
                        {
                            currentField.Append('"');
                            i++;
                        }
                        else
                        {
                            inQuotes = false;
                        }
                    }
                    else
                    {
                        currentField.Append(c);
                    }
                }
                else
                {
                    if (c == '"')
                    {
                        inQuotes = true;
                    }
                    else if (c == ',')
                    {
                        currentRecord.Add(currentField.ToString());
                        currentField.Clear();
                    }
                    else if (c == '\r')
                    {
                        if (i + 1 < length && text[i + 1] == '\n') i++;
                        currentRecord.Add(currentField.ToString());
                        currentField.Clear();
                        records.Add(currentRecord);
                        currentRecord = new List<string>();
                    }
                    else if (c == '\n')
                    {
                        currentRecord.Add(currentField.ToString());
                        currentField.Clear();
                        records.Add(currentRecord);
                        currentRecord = new List<string>();
                    }
                    else
                    {
                        currentField.Append(c);
                    }
                }
            }

            if (currentField.Length > 0 || currentRecord.Count > 0)
            {
                currentRecord.Add(currentField.ToString());
                records.Add(currentRecord);
            }

            return records;
        }
    }
}

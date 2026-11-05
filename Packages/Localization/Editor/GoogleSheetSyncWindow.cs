using UnityEditor;
using UnityEngine;

namespace Localization.Editor
{
    public class GoogleSheetSyncWindow : EditorWindow
    {
        private string sheetUrl = LocalizationEditorUtility.DefaultGoogleSheetUrl;
        private string targetCsvPath = LocalizationEditorUtility.DefaultTargetCsvPath;
        private string statusMessage = "";
        private MessageType statusType = MessageType.None;
        private bool isSyncing = false;

        [MenuItem("Tools/Localization/Sync from Google Sheet...")]
        public static void Open()
        {
            var window = GetWindow<GoogleSheetSyncWindow>("Google Sheet Sync");
            window.minSize = new Vector2(480, 260);
            window.Show();
        }

        private void OnGUI()
        {
            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("Google Sheets Localization Sync", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Sync translations directly from Google Sheets without logging in!\n" +
                "Requirements: The Google Sheet must be shared with 'Anyone with the link can view' (File > Share > General access).",
                MessageType.Info);

            EditorGUILayout.Space(8);
            sheetUrl = EditorGUILayout.TextField("Google Sheet URL", sheetUrl);
            targetCsvPath = EditorGUILayout.TextField("Target CSV Asset", targetCsvPath);

            EditorGUILayout.Space(10);

            EditorGUI.BeginDisabledGroup(isSyncing || string.IsNullOrWhiteSpace(sheetUrl));
            if (GUILayout.Button(isSyncing ? "Syncing..." : "Download & Sync CSV", GUILayout.Height(32)))
            {
                isSyncing = true;
                statusMessage = "Downloading CSV export from Google Sheets...";
                statusType = MessageType.Info;
                Repaint();

                LocalizationEditorUtility.SyncGoogleSheet(sheetUrl, targetCsvPath, (success, message) =>
                {
                    isSyncing = false;
                    statusMessage = message;
                    statusType = success ? MessageType.Info : MessageType.Warning;
                    Repaint();
                });
            }
            EditorGUI.EndDisabledGroup();

            if (!string.IsNullOrEmpty(statusMessage))
            {
                EditorGUILayout.Space(8);
                EditorGUILayout.HelpBox(statusMessage, statusType);
            }

            EditorGUILayout.Space(10);
            if (GUILayout.Button("Open Google Sheet in Browser", EditorStyles.miniButton))
            {
                Application.OpenURL(sheetUrl);
            }
        }
    }
}

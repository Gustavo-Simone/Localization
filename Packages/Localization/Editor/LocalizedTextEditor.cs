using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace LocalizationSystem.Editor
{
    [CustomEditor(typeof(LocalizedText))]
    [CanEditMultipleObjects]
    public class LocalizedTextEditor : UnityEditor.Editor
    {
        private const int MaxShownKeys = 15;

        private SerializedProperty idProp;
        private SerializedProperty formatArgsProp;
        private string searchFilter = "";
        private bool showKeySelector;

        private void OnEnable()
        {
            idProp = serializedObject.FindProperty("localizationID");
            formatArgsProp = serializedObject.FindProperty("formatArgs");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            List<string> availableKeys = LocalizationEditorUtility.GetAvailableKeys(out Dictionary<string, string> previews);
            string currentId = idProp.stringValue ?? "";

            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("Localization Binding", EditorStyles.boldLabel);

            // 1. ID field with the key picker button
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.PropertyField(idProp, new GUIContent("Localization ID"));
            if (availableKeys.Count > 0 &&
                GUILayout.Button(showKeySelector ? "Close" : "Select...", EditorStyles.miniButton, GUILayout.Width(70)))
            {
                showKeySelector = !showKeySelector;
            }
            EditorGUILayout.EndHorizontal();

            // 2. Searchable key list: matches the ID or its English text
            if (showKeySelector && availableKeys.Count > 0)
            {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                EditorGUILayout.LabelField("Select from table keys (" + availableKeys.Count + "):", EditorStyles.miniBoldLabel);
                searchFilter = EditorGUILayout.TextField("Filter", searchFilter);

                int displayed = 0;
                foreach (string key in availableKeys)
                {
                    string preview = previews.TryGetValue(key, out string value) ? value : "";
                    if (!string.IsNullOrEmpty(searchFilter) &&
                        key.IndexOf(searchFilter, System.StringComparison.OrdinalIgnoreCase) < 0 &&
                        preview.IndexOf(searchFilter, System.StringComparison.OrdinalIgnoreCase) < 0)
                        continue;

                    string label = string.IsNullOrEmpty(preview) ? key : $"{key}  —  \"{OneLine(preview)}\"";
                    if (GUILayout.Button(label, EditorStyles.label))
                    {
                        idProp.stringValue = key;
                        currentId = key;
                        showKeySelector = false;
                        GUI.FocusControl(null);
                        break;
                    }
                    if (++displayed >= MaxShownKeys)
                    {
                        EditorGUILayout.LabelField("... type in the filter to narrow the list", EditorStyles.centeredGreyMiniLabel);
                        break;
                    }
                }
                EditorGUILayout.EndVertical();
            }

            // 3. Validation
            bool known = previews.ContainsKey(currentId);
            if (string.IsNullOrWhiteSpace(currentId))
            {
                EditorGUILayout.HelpBox("Select or enter a Localization ID.", MessageType.Info);
            }
            else if (known)
            {
                EditorGUILayout.HelpBox($"✓ Key exists in the table\nEnglish: \"{previews[currentId]}\"", MessageType.None);
            }
            else if (availableKeys.Count == 0)
            {
                EditorGUILayout.HelpBox("No localization table found. Assign the CSV in Tools > Localization > Sync from Google Sheet.", MessageType.Info);
            }
            else
            {
                EditorGUILayout.HelpBox(
                    $"Key \"{currentId}\" is not in the table yet. The text authored on this object is shown until its row " +
                    "is added to the sheet (Tools > Localization > Sync from Google Sheet lists the missing rows).",
                    MessageType.Warning);
            }

            EditorGUILayout.Space(4);

            // 4. Format arguments
            if (formatArgsProp != null)
                EditorGUILayout.PropertyField(formatArgsProp, new GUIContent("Format Args ({0}, {1}...)"), true);

            // 5. Preview of the English text
            if (known)
            {
                string resolvedPreview = previews[currentId];
                if (formatArgsProp != null && formatArgsProp.isArray && formatArgsProp.arraySize > 0)
                {
                    var args = new object[formatArgsProp.arraySize];
                    for (int i = 0; i < formatArgsProp.arraySize; i++)
                        args[i] = formatArgsProp.GetArrayElementAtIndex(i).stringValue;
                    if (!LocalizationText.TryFormat(resolvedPreview, args, out resolvedPreview))
                        resolvedPreview += " (invalid format args)";
                }

                EditorGUILayout.Space(2);
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                EditorGUILayout.LabelField("Preview:", EditorStyles.miniBoldLabel);
                EditorGUILayout.SelectableLabel(resolvedPreview, EditorStyles.wordWrappedLabel, GUILayout.MinHeight(24));
                EditorGUILayout.EndVertical();

                if (!Application.isPlaying && targets.Length == 1 &&
                    GUILayout.Button("Write English text into the label (Edit Mode)", EditorStyles.miniButton))
                {
                    var component = (LocalizedText)target;
                    var tmp = component.GetComponent<TMP_Text>();
                    var legacy = component.GetComponent<Text>();
                    if (tmp != null)
                    {
                        Undo.RecordObject(tmp, "Preview Localized Text");
                        tmp.text = resolvedPreview;
                        EditorUtility.SetDirty(tmp);
                    }
                    else if (legacy != null)
                    {
                        Undo.RecordObject(legacy, "Preview Localized Text");
                        legacy.text = resolvedPreview;
                        EditorUtility.SetDirty(legacy);
                    }
                }
            }

            serializedObject.ApplyModifiedProperties();
        }

        private static string OneLine(string text)
        {
            text = text.Replace('\n', ' ');
            return text.Length > 60 ? text.Substring(0, 60) + "..." : text;
        }
    }
}

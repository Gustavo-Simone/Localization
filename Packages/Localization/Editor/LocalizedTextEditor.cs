using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Localization.Editor
{
    [CustomEditor(typeof(LocalizedText))]
    [CanEditMultipleObjects]
    public class LocalizedTextEditor : UnityEditor.Editor
    {
        private SerializedProperty idProp;
        private SerializedProperty formatArgsProp;
        private string searchFilter = "";
        private bool showKeySelector = false;

        private void OnEnable()
        {
            idProp = serializedObject.FindProperty("localizationID");
            formatArgsProp = serializedObject.FindProperty("formatArgs");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            var availableKeys = LocalizationEditorUtility.GetAvailableKeys(out var previews);
            string currentId = idProp.stringValue ?? "";

            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("Localization Binding", EditorStyles.boldLabel);

            // 1. ID Field with Dropdown Button
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.PropertyField(idProp, new GUIContent("Localization ID"));
            if (availableKeys.Count > 0)
            {
                if (GUILayout.Button(showKeySelector ? "Close" : "Select...", EditorStyles.miniButton, GUILayout.Width(70)))
                {
                    showKeySelector = !showKeySelector;
                }
            }
            EditorGUILayout.EndHorizontal();

            // 2. Searchable Key Selector Popup
            if (showKeySelector && availableKeys.Count > 0)
            {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                EditorGUILayout.LabelField("Select from Table Keys (" + availableKeys.Count + "):", EditorStyles.miniBoldLabel);
                searchFilter = EditorGUILayout.TextField("Filter", searchFilter);

                int displayed = 0;
                foreach (var key in availableKeys)
                {
                    if (!string.IsNullOrEmpty(searchFilter) &&
                        key.IndexOf(searchFilter, System.StringComparison.OrdinalIgnoreCase) < 0)
                        continue;

                    string preview = previews.TryGetValue(key, out var p) ? p : "";
                    string label = string.IsNullOrEmpty(preview) ? key : $"{key}  —  \"{preview}\"";

                    if (GUILayout.Button(label, EditorStyles.label))
                    {
                        idProp.stringValue = key;
                        showKeySelector = false;
                        GUI.FocusControl(null);
                        break;
                    }
                    if (++displayed >= 15)
                    {
                        EditorGUILayout.LabelField("... type in filter to search more", EditorStyles.centeredGreyMiniLabel);
                        break;
                    }
                }
                EditorGUILayout.EndVertical();
            }

            // 3. Validation Badge
            if (string.IsNullOrWhiteSpace(currentId))
            {
                EditorGUILayout.HelpBox("Please select or enter a Localization ID.", MessageType.Info);
            }
            else if (previews.ContainsKey(currentId))
            {
                string rawTranslation = previews[currentId];
                EditorGUILayout.HelpBox($"✓ Key exists in table\nBase/EN: \"{rawTranslation}\"", MessageType.None);
            }
            else
            {
                EditorGUILayout.HelpBox($"⚠ Key \"{currentId}\" not found in active table. It will fallback to \"[{currentId}]\".", MessageType.Warning);
            }

            EditorGUILayout.Space(4);

            // 4. Format Arguments
            EditorGUILayout.PropertyField(formatArgsProp, new GUIContent("Format Args ({0}, {1}...)"), true);

            // 5. Live Preview
            if (!string.IsNullOrWhiteSpace(currentId))
            {
                string previewBase = previews.TryGetValue(currentId, out var p) ? p : $"[{currentId}]";
                string resolvedPreview = previewBase;

                if (formatArgsProp.isArray && formatArgsProp.arraySize > 0)
                {
                    var args = new object[formatArgsProp.arraySize];
                    for (int i = 0; i < formatArgsProp.arraySize; i++)
                    {
                        args[i] = formatArgsProp.GetArrayElementAtIndex(i).stringValue;
                    }
                    try
                    {
                        resolvedPreview = string.Format(previewBase, args);
                    }
                    catch
                    {
                        resolvedPreview = previewBase + " (invalid format args)";
                    }
                }

                EditorGUILayout.Space(2);
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                EditorGUILayout.LabelField("Live Preview:", EditorStyles.miniBoldLabel);
                EditorGUILayout.SelectableLabel(resolvedPreview, EditorStyles.wordWrappedLabel, GUILayout.MinHeight(24));
                EditorGUILayout.EndVertical();

                // Apply in Edit Mode button
                if (!Application.isPlaying && targets.Length == 1)
                {
                    if (GUILayout.Button("Preview in Scene View (Edit Mode)", EditorStyles.miniButton))
                    {
                        var comp = (LocalizedText)target;
                        var tmp = comp.GetComponent<TMP_Text>();
                        var text = comp.GetComponent<Text>();
                        if (tmp != null)
                        {
                            Undo.RecordObject(tmp, "Preview Localized Text");
                            tmp.text = resolvedPreview;
                            EditorUtility.SetDirty(tmp);
                        }
                        else if (text != null)
                        {
                            Undo.RecordObject(text, "Preview Localized Text");
                            text.text = resolvedPreview;
                            EditorUtility.SetDirty(text);
                        }
                    }
                }
            }

            serializedObject.ApplyModifiedProperties();
        }
    }
}

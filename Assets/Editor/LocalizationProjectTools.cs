using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Language = LocalizationManager.GameLanguage;

[InitializeOnLoad]
public static class LocalizationProjectTools
{
    private const string DemoPath = "Assets/Scenes/LocalizationDemo.unity";
    private const string CheckKey = "LocalizationProjectTools.Check";
    private const string ResultPath = "Logs/localization-validation.txt";
    private static int ticks;
    private static bool failed;
    private static double readyAt;

    static LocalizationProjectTools()
    {
        if (SessionState.GetBool(CheckKey, false))
        {
            AttachChecks();
        }

        EditorApplication.delayCall += RefreshOpenDemoSceneIfNeeded;
    }

    private static void RefreshOpenDemoSceneIfNeeded()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var activeScene = EditorSceneManager.GetActiveScene();
        if (activeScene.path == DemoPath && UnityEngine.Object.FindAnyObjectByType<LocalizationManager>() == null)
        {
            EditorSceneManager.OpenScene(DemoPath);
        }
    }

    private static void AttachChecks()
    {
        Application.logMessageReceived -= ObserveLog;
        Application.logMessageReceived += ObserveLog;
        EditorApplication.playModeStateChanged -= OnPlayModeChanged;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
        EditorApplication.update -= CheckPlayMode;
        EditorApplication.update += CheckPlayMode;
    }

    [MenuItem("Tools/Localization/Open Demo Scene")]
    public static void OpenDemo()
    {
        EditorSceneManager.OpenScene(DemoPath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(DemoPath, true) };
        EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(DemoPath);
        if (!Application.isBatchMode)
            EditorApplication.ExecuteMenuItem("Window/General/Game");
    }

    // Called with -batchmode -executeMethod LocalizationProjectTools.Validate.
    public static void Validate()
    {
        Directory.CreateDirectory("Logs");
        File.WriteAllText(ResultPath, "Running Unity " + Application.unityVersion + Environment.NewLine);
        // Pure logic first: table reader, translation hygiene and key scanner.
        File.AppendAllText(ResultPath, "OK: " + LocalizationSystem.Editor.LocalizationSelfChecks.Run() + Environment.NewLine);
        OpenDemo();
        if (UnityEngine.Object.FindAnyObjectByType<LocalizationManager>() == null)
            throw new InvalidOperationException("Demo scene is missing LocalizationManager.");
        if (UnityEngine.Object.FindAnyObjectByType<LanguageDropdown>() == null)
            throw new InvalidOperationException("Demo scene is missing LanguageDropdown component.");
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        SessionState.SetBool(CheckKey, true);
        SessionState.SetBool("LocalizationProjectTools.Failed", false);
        failed = false;
        ticks = 0;
        AttachChecks();
        readyAt = EditorApplication.timeSinceStartup + 5;
        EditorApplication.update += StartWhenReady;
    }

    private static void StartWhenReady()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.timeSinceStartup < readyAt) return;
        EditorApplication.update -= StartWhenReady;
        EditorApplication.EnterPlaymode();
    }

    private static void ObserveLog(string condition, string trace, LogType type)
    {
        if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
        {
            failed = true;
            SessionState.SetBool("LocalizationProjectTools.Failed", true);
            File.AppendAllText(ResultPath, "ERROR: " + condition + Environment.NewLine);
        }
    }

    private static void CheckPlayMode()
    {
        if (!EditorApplication.isPlaying || ++ticks < 10) return;
        EditorApplication.update -= CheckPlayMode;
        try
        {
            var manager = LocalizationManager.Instance;
            Require(manager != null && LocalizationManager.IsInitialized, "LocalizationManager initialized automatically.");

            var langDropdown = UnityEngine.Object.FindAnyObjectByType<LanguageDropdown>();
            Require(langDropdown != null, "LanguageDropdown component is present.");
            var dropdown = langDropdown.GetComponent<Dropdown>();
            Require(dropdown != null, "Pre-built UI Dropdown is attached to LanguageDropdown.");
            Require(dropdown.options.Count == 47 && dropdown.options.Count == manager.GetAvailableLanguages().Count, "All 47 languages are listed.");
            dropdown.Show();
            Require(dropdown.transform.Find("Dropdown List") != null, "Dropdown opens with a valid template.");
            dropdown.Hide();

            var localizedBindings = UnityEngine.Object.FindObjectsByType<LocalizedText>();
            var welcomeBinding = localizedBindings.Single(lb => lb.LocalizationID == "welcome");
            var welcome = welcomeBinding.GetComponent<Text>();
            var sampleCountBinding = localizedBindings.Single(lb => lb.LocalizationID == "sample.count");
            var sampleCount = sampleCountBinding.GetComponent<Text>();
            var currentBinding = localizedBindings.Single(lb => lb.LocalizationID == "current");
            var currentLabel = currentBinding.GetComponent<Text>();

            foreach (var language in manager.GetAvailableLanguages())
            {
                int index = dropdown.options.FindIndex(option => option.text.EndsWith("(" + language + ")"));
                Require(index >= 0, "Dropdown includes " + language + ".");
                dropdown.value = index;
                Require(manager.GetCurrentLanguage() == language, "Dropdown selects " + language + " directly.");
                foreach (var entry in manager.GetEntriesByCategory("demo"))
                    Require(manager.HasTranslation(entry.ID, language), "Sample translation exists: " + language + "/" + entry.ID + ".");
                Require(welcome.text == manager.GetLocalizedText("welcome", language), "LocalizedText updated for " + language + ".");
                Require(sampleCount.text == manager.GetLocalizedText("sample.count", 7), "Global formatted text updated for " + language + ".");
                Require(currentLabel.text == manager.GetLocalizedText("current", language), "Current language label updated for " + language + ".");
            }

            // The sheet is machine translated and its wording changes between exports,
            // so the expected Portuguese text is read from the table instead of being written here.
            manager.SetLanguage(Language.PT);
            string portuguese = manager.GetLocalizedText("welcome", Language.PT);
            Require(portuguese != "Welcome!" && welcome.text == portuguese, "Portuguese sample displayed.");
            Require(dropdown.captionText.text.Contains("(PT)"), "Dropdown synchronizes with an external language change.");
            var english = manager.GetLocalizedText("welcome", Language.EN);
            Require(english == "Welcome!" && manager.GetCurrentLanguage() == Language.PT, "Explicit lookup leaves current language unchanged.");

            welcomeBinding.enabled = false;
            manager.SetLanguage(Language.EN);
            Require(welcome.text == portuguese, "Disabled binding unsubscribes.");
            welcomeBinding.enabled = true;
            Require(welcome.text == "Welcome!", "Re-enabled binding refreshes.");
            Require(LocalizationManager.Get("sample.count", 7) == "Example value: 7", "Static lookup formats arguments.");
            Require(manager.GetEntriesByCategory("demo").Count == 6, "CSV categories retained.");
            var quoted = manager.GetLocalizedText("csv.quoted");
            Require(quoted.Contains(",") && quoted.Contains("\"") && quoted.Contains("\n"), "CSV parser retains commas, escaped quotes and embedded newlines.");

            var originalCsv = manager.LocalizationCSV;
            var fallbackCSV = new TextAsset("[HEADER],[ID],[BASE],[EN],[PT]\ndemo,fallback,Base {0},English {0},\ndemo,baseonly,Base {0},,\n");
            manager.Initialize(fallbackCSV, Language.PT);
            Require(manager.GetLocalizedText("fallback", 7) == "English 7", "Blank translation uses formatted English fallback.");
            Require(manager.GetLocalizedText("baseonly", 7) == "Base 7", "Blank English uses formatted base fallback.");
            Require(!manager.HasTranslation("welcome"), "Reinitialization clears previous entries.");
            Require(manager.GetLocalizedText(null) == "[]", "Null key is safe.");
            manager.Initialize(originalCsv, Language.EN);
            UnityEngine.Object.Destroy(fallbackCSV);
            Require(welcome.text == "Welcome!" && dropdown.captionText.text.Contains("(EN)"), "Reinitialization restores demo bindings.");
            failed |= SessionState.GetBool("LocalizationProjectTools.Failed", false);
            File.AppendAllText(ResultPath, failed ? "FAIL" : "PASS - LocalizationManager, all 47 dropdown languages, pre-built LocalizedText bindings, global formatting, CSV parser, fallbacks and lifecycle.");
        }
        catch (Exception ex)
        {
            failed = true;
            File.AppendAllText(ResultPath, "FAIL: " + ex + Environment.NewLine);
        }
        SessionState.SetBool("LocalizationProjectTools.Failed", failed);
        EditorApplication.ExitPlaymode();
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
        File.AppendAllText(ResultPath, "OK: " + message + Environment.NewLine);
    }

    private static void OnPlayModeChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(CheckKey, false))
        {
            SessionState.SetBool(CheckKey, false);
            EditorApplication.update -= CheckPlayMode;
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            Application.logMessageReceived -= ObserveLog;
            if (Application.isBatchMode)
            {
                EditorApplication.Exit(SessionState.GetBool("LocalizationProjectTools.Failed", false) ? 1 : 0);
            }
        }
    }

    public static void ExitWithCode()
    {
        EditorApplication.Exit(SessionState.GetBool("LocalizationProjectTools.Failed", false) ? 1 : 0);
    }
}

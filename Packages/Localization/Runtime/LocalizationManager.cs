using LocalizationSystem;
using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

public class LocalizationManager : MonoBehaviour
{
    public static LocalizationManager Instance
    {
        get
        {
            if (_instance == null)
            {
                _instance = FindAnyObjectByType<LocalizationManager>();
            }
            return _instance;
        }
    }
    private static LocalizationManager _instance;
    public enum GameLanguage
    {
        EN,     // English
        PT,     // Portuguese
        ID,     // Indonesian
        KO,     // Korean
        TR,     // Turkish
        BN,     // Bengali
        AZ,     // Azerbaijani
        PL,     // Polish
        FR,     // French
        FA,     // Persian
        HI,     // Hindi
        AR,     // Arabic
        VI,     // Vietnamese
        ZH,     // Chinese
        IT,     // Italian
        TH,     // Thai
        DE,     // German
        ES,     // Spanish
        RU,     // Russian
        JA,     // Japanese
        AF,     // Afrikaans
        SQ,     // Albanian
        BS,     // Bosnian
        CA,     // Catalan
        DA,     // Danish
        SK,     // Slovak
        SL,     // Slovenian
        ET,     // Estonian
        FI,     // Finnish
        RO,     // Romanian
        SV,     // Swedish
        CS,     // Czech
        UZ,     // Uzbek
        ZU,     // Zulu
        NL,     // Dutch
        HU,     // Hungarian
        LT,     // Lithuanian
        MS,     // Malay
        BE,     // Belarusian
        BG,     // Bulgarian
        KK,     // Kazakh
        MK,     // Macedonian
        MN,     // Mongolian
        SR,     // Serbian
        UK,     // Ukrainian
        IW,     // Hebrew
        MR      // Marathi
    }

    [System.Serializable]
    public class LocalizationEntry
    {
        public string Category;  // SHOP, DIALOGUE, etc.
        public string ID;        // NoAdsPack_Title, etc.
        public string Base;      // Base text (English)
        public Dictionary<GameLanguage, string> Translations = new Dictionary<GameLanguage, string>();
    }

    [Header("Settings")]
    [SerializeField] private GameLanguage defaultLanguage = GameLanguage.EN;
    [SerializeField] private bool autoDetectLanguage = true;
    [SerializeField] private bool saveLanguagePreference = true;
    [SerializeField] private List<LanguageSettings> languageSettings = new List<LanguageSettings>();

    [Header("Localization Data")]
    [SerializeField] private TextAsset localizationCSV;
    [SerializeField] private LanguageSettings currentLanguageSettings;

    [Header("Events")]
    [SerializeField] private UnityEvent onInitialize;
    [SerializeField] private UnityEvent onEndInitialization;

    private GameLanguage currentLanguage;

    // Main data storage - key: ID, value: LocalizationEntry
    private Dictionary<string, LocalizationEntry> localizationData = new Dictionary<string, LocalizationEntry>();

    // Language names for UI display
    private Dictionary<GameLanguage, string> languageDisplayNames = new Dictionary<GameLanguage, string>();

    // Event for when language changes
    public Action OnLanguageChanged;
    public static bool IsInitialized = false;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        _instance = null;
        IsInitialized = false;
    }

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(this);
            return;
        }
        _instance = this;
        DontDestroyOnLoad(gameObject);
        // Initialization remains explicit, as in the IIS startup flow.
    }

    private void OnDestroy()
    {
        if (_instance != this) return;
        _instance = null;
        IsInitialized = false;
        OnLanguageChanged = null;
    }

    public void Initialize(TextAsset csv, GameLanguage initialLanguage = GameLanguage.EN,
        bool detectDeviceLanguage = false, bool rememberLanguage = false)
    {
        localizationCSV = csv;
        defaultLanguage = initialLanguage;
        autoDetectLanguage = detectDeviceLanguage;
        saveLanguagePreference = rememberLanguage;
        Initialize();
    }

    public void Initialize()
    {
        if (_instance != null && _instance != this) return;
        _instance = this;
        IsInitialized = false;
        onInitialize?.Invoke();
        InitializeLanguageDisplayNames();
        LoadLanguagePreference();
        LoadLocalizationData();
        SetDeafultLanguageSettings();
        IsInitialized = localizationData.Count > 0;
        if (!IsInitialized) return;
        OnLanguageChanged?.Invoke();
        onEndInitialization?.Invoke();
    }

    private void InitializeLanguageDisplayNames()
    {
        languageDisplayNames = new Dictionary<GameLanguage, string>
        {
            { GameLanguage.EN, "English" },
            { GameLanguage.PT, "Portuguese" },
            { GameLanguage.ID, "Indonesian" },
            { GameLanguage.KO, "Korean" },
            { GameLanguage.TR, "Turkish" },
            { GameLanguage.BN, "Bengali" },
            { GameLanguage.AZ, "Azerbaijani" },
            { GameLanguage.PL, "Polish" },
            { GameLanguage.FR, "French" },
            { GameLanguage.FA, "Persian" },
            { GameLanguage.HI, "Hindi" },
            { GameLanguage.AR, "Arabic" },
            { GameLanguage.VI, "Vietnamese" },
            { GameLanguage.ZH, "Chinese" },
            { GameLanguage.IT, "Italian" },
            { GameLanguage.TH, "Thai" },
            { GameLanguage.DE, "German" },
            { GameLanguage.ES, "Spanish" },
            { GameLanguage.RU, "Russian" },
            { GameLanguage.JA, "Japanese" },
            { GameLanguage.AF, "Afrikaans" },
            { GameLanguage.SQ, "Albanian" },
            { GameLanguage.BS, "Bosnian" },
            { GameLanguage.CA, "Catalan" },
            { GameLanguage.DA, "Danish" },
            { GameLanguage.SK, "Slovak" },
            { GameLanguage.SL, "Slovenian" },
            { GameLanguage.ET, "Estonian" },
            { GameLanguage.FI, "Finnish" },
            { GameLanguage.RO, "Romanian" },
            { GameLanguage.SV, "Swedish" },
            { GameLanguage.CS, "Czech" },
            { GameLanguage.UZ, "Uzbek" },
            { GameLanguage.ZU, "Zulu" },
            { GameLanguage.NL, "Dutch" },
            { GameLanguage.HU, "Hungarian" },
            { GameLanguage.LT, "Lithuanian" },
            { GameLanguage.MS, "Malay" },
            { GameLanguage.BE, "Belarusian" },
            { GameLanguage.BG, "Bulgarian" },
            { GameLanguage.KK, "Kazakh" },
            { GameLanguage.MK, "Macedonian" },
            { GameLanguage.MN, "Mongolian" },
            { GameLanguage.SR, "Serbian" },
            { GameLanguage.UK, "Ukrainian" },
            { GameLanguage.IW, "Hebrew" },
            { GameLanguage.MR, "Marathi" },
        };
    }

    private void SetDeafultLanguageSettings()
    {
        currentLanguageSettings = languageSettings?.Find(x => x != null && x.Language == currentLanguage);
    }
    private void LoadLanguagePreference()
    {
        if (saveLanguagePreference && PlayerPrefs.HasKey("GameLanguage"))
        {
            string savedLang = PlayerPrefs.GetString("GameLanguage");
            if (Enum.TryParse(savedLang, out GameLanguage savedLanguage) &&
                Enum.IsDefined(typeof(GameLanguage), savedLanguage))
            {
                currentLanguage = savedLanguage;
                return;
            }
        }

        if (autoDetectLanguage)
        {
            var deviceLanguage = ConvertSystemToGameLanguage(Application.systemLanguage);
            SetCorrectLanguage(Application.isEditor ? defaultLanguage : deviceLanguage);
        }
        else
        {
            SetCorrectLanguage(defaultLanguage);
        }
    }
    private void SetCorrectLanguage(GameLanguage language)
    {
        // Some IIS languages have no Unity SystemLanguage value. Keep direct selections intact.
        currentLanguage = Enum.IsDefined(typeof(GameLanguage), language) ? language : GameLanguage.EN;
    }
    private SystemLanguage ConvertGameToSystemLanguage(GameLanguage language)
    {
        SystemLanguage systemLang = SystemLanguage.English;
        switch (language)
        {
            case GameLanguage.AF: systemLang = SystemLanguage.Afrikaans; break;
            case GameLanguage.AR: systemLang = SystemLanguage.Arabic; break;
            //case GameLanguage.AZ: systemLang = SystemLanguage.Azebarjani; break;

            //case GameLanguage.BN: systemLang = SystemLanguage.Bengali; break;
            //case GameLanguage.BS: systemLang = SystemLanguage.Bosnian; break;
            case GameLanguage.BE: systemLang = SystemLanguage.Belarusian; break;
            case GameLanguage.BG: systemLang = SystemLanguage.Bulgarian; break;

            case GameLanguage.CA: systemLang = SystemLanguage.Catalan; break;
            case GameLanguage.CS: systemLang = SystemLanguage.Czech; break;

            case GameLanguage.DA: systemLang = SystemLanguage.Danish; break;
            case GameLanguage.DE: systemLang = SystemLanguage.German; break;

            //case GameLanguage.EL: systemLang = SystemLanguage.Greek; break;
            case GameLanguage.EN: systemLang = SystemLanguage.English; break;
            case GameLanguage.ES: systemLang = SystemLanguage.Spanish; break;
            case GameLanguage.ET: systemLang = SystemLanguage.Estonian; break;

            //case GameLanguage.FA: systemLang = SystemLanguage.Persian; break; // Persian missing in Unity's SystemLanguage
            case GameLanguage.FI: systemLang = SystemLanguage.Finnish; break;
            case GameLanguage.FR: systemLang = SystemLanguage.French; break;

            case GameLanguage.HI: systemLang = SystemLanguage.Hindi; break;
            case GameLanguage.HU: systemLang = SystemLanguage.Hungarian; break;

            case GameLanguage.ID: systemLang = SystemLanguage.Indonesian; break;
            //case GameLanguage.IS: systemLang = SystemLanguage.Icelandic; break;
            case GameLanguage.IT: systemLang = SystemLanguage.Italian; break;
            case GameLanguage.IW: systemLang = SystemLanguage.Hebrew; break;

            case GameLanguage.JA: systemLang = SystemLanguage.Japanese; break; // TODO: fix font for Japanese

            case GameLanguage.KO: systemLang = SystemLanguage.Korean; break; // TODO: fix font for Korean
            //case GameLanguage.KK: systemLang = SystemLanguage.Kazakh; break;

            case GameLanguage.LT: systemLang = SystemLanguage.Lithuanian; break;
            //case GameLanguage.LV: systemLang = SystemLanguage.Latvian; break;

            //case GameLanguage.MS: systemLang = SystemLanguage.Malay; break;
            //case GameLanguage.MN: systemLang = SystemLanguage.Mongolian; break;
            //case GameLanguage.MK: systemLang = SystemLanguage.Macedonian; break;
            //case GameLanguage.MR: systemLang = SystemLanguage.Marachi; break;

            case GameLanguage.NL: systemLang = SystemLanguage.Dutch; break;
            //case GameLanguage.NO: systemLang = SystemLanguage.Norwegian; break;

            case GameLanguage.PL: systemLang = SystemLanguage.Polish; break;
            case GameLanguage.PT: systemLang = SystemLanguage.Portuguese; break;

            case GameLanguage.RO: systemLang = SystemLanguage.Romanian; break;
            case GameLanguage.RU: systemLang = SystemLanguage.Russian; break; // TODO: fix font size for Russian

            //case GameLanguage.SQ: systemLang = SystemLanguage.Albanian; break;
            case GameLanguage.SK: systemLang = SystemLanguage.Slovak; break;
            case GameLanguage.SL: systemLang = SystemLanguage.Slovenian; break;
            case GameLanguage.SV: systemLang = SystemLanguage.Swedish; break;
            case GameLanguage.SR: systemLang = SystemLanguage.SerboCroatian; break;

            case GameLanguage.TH: systemLang = SystemLanguage.Thai; break;
            case GameLanguage.TR: systemLang = SystemLanguage.Turkish; break;
            //case GameLanguage.TL: systemLang = SystemLanguage.English; break;

            case GameLanguage.UK: systemLang = SystemLanguage.Ukrainian; break;
            //case GameLanguage.UR: systemLang = SystemLanguage.English; break;
            //case GameLanguage.UZ: systemLang = SystemLanguage.Uzbeck; break;

            case GameLanguage.VI: systemLang = SystemLanguage.Vietnamese; break;

            //case GameLanguage.ZU: systemLang = SystemLanguage.Zulu; break;
            case GameLanguage.ZH: systemLang = SystemLanguage.Chinese; break;

            default: systemLang = SystemLanguage.English; break;
        }
        return systemLang;
    }
    private GameLanguage ConvertSystemToGameLanguage(SystemLanguage language)
    {
        var currentLanguage = GameLanguage.EN;
        switch (language)
        {
            case SystemLanguage.Afrikaans: currentLanguage = GameLanguage.AF; break;
            case SystemLanguage.Arabic: currentLanguage = GameLanguage.AR; break;

            case SystemLanguage.Belarusian: currentLanguage = GameLanguage.BE; break;
            case SystemLanguage.Bulgarian: currentLanguage = GameLanguage.BG; break;

            case SystemLanguage.Catalan: currentLanguage = GameLanguage.CA; break;
            case SystemLanguage.Chinese:
            case SystemLanguage.ChineseSimplified:
            case SystemLanguage.ChineseTraditional: currentLanguage = GameLanguage.ZH; break; // fonte

            case SystemLanguage.Czech: currentLanguage = GameLanguage.CS; break;

            case SystemLanguage.Danish: currentLanguage = GameLanguage.DA; break;
            case SystemLanguage.Dutch: currentLanguage = GameLanguage.NL; break;

            case SystemLanguage.English: currentLanguage = GameLanguage.EN; break;
            case SystemLanguage.Estonian: currentLanguage = GameLanguage.ET; break;

            case SystemLanguage.Finnish: currentLanguage = GameLanguage.FI; break;
            case SystemLanguage.French: currentLanguage = GameLanguage.FR; break;

            case SystemLanguage.German: currentLanguage = GameLanguage.DE; break;
            //case SystemLanguage.Greek: currentLanguage = GameLanguage.EL; break;

            case SystemLanguage.Hungarian: currentLanguage = GameLanguage.HU; break;

            //case SystemLanguage.Icelandic: currentLanguage = GameLanguage.IS; break;
            case SystemLanguage.Indonesian: currentLanguage = GameLanguage.ID; break;
            case SystemLanguage.Italian: currentLanguage = GameLanguage.IT; break;
            case SystemLanguage.Hebrew: currentLanguage = GameLanguage.IW; break;
            case SystemLanguage.Hindi: currentLanguage = GameLanguage.HI; break;

            case SystemLanguage.Japanese: currentLanguage = GameLanguage.JA; break; // TODO: fix font for Japanese
            case SystemLanguage.Korean: currentLanguage = GameLanguage.KO; break;  // Todo: fix font for Korean

            //case SystemLanguage.Latvian: currentLanguage = GameLanguage.LV; break;
            case SystemLanguage.Lithuanian: currentLanguage = GameLanguage.LT; break;

            //case SystemLanguage.Norwegian: currentLanguage = GameLanguage.NO; break;

            case SystemLanguage.Polish: currentLanguage = GameLanguage.PL; break;
            case SystemLanguage.Portuguese: currentLanguage = GameLanguage.PT; break;

            case SystemLanguage.Romanian: currentLanguage = GameLanguage.RO; break;
            case SystemLanguage.Russian: currentLanguage = GameLanguage.RU; break; // TODO: fix font size for Russian

            case SystemLanguage.Slovak: currentLanguage = GameLanguage.SK; break;
            case SystemLanguage.Slovenian: currentLanguage = GameLanguage.SL; break;
            case SystemLanguage.Spanish: currentLanguage = GameLanguage.ES; break;
            case SystemLanguage.Swedish: currentLanguage = GameLanguage.SV; break;
            case SystemLanguage.SerboCroatian: currentLanguage = GameLanguage.SR; break;

            case SystemLanguage.Thai: currentLanguage = GameLanguage.TH; break;
            case SystemLanguage.Turkish: currentLanguage = GameLanguage.TR; break;

            case SystemLanguage.Ukrainian: currentLanguage = GameLanguage.UK; break;
            case SystemLanguage.Vietnamese: currentLanguage = GameLanguage.VI; break;

            default:
                currentLanguage = GameLanguage.EN;
                break;
        }
        return currentLanguage;
    }
    private void LoadLocalizationData()
    {
        localizationData.Clear();
        if (localizationCSV == null)
        {
            Debug.LogError("No localization CSV file assigned!");
            return;
        }

        // Parse the whole file into records, respecting quoted fields that span
        // multiple lines (dialogue text often contains line breaks). A naive
        // Split('\n') would break those rows apart and they'd be skipped below.
        List<string[]> records = ParseCSV(localizationCSV.text);
        if (records.Count < 2)
        {
            Debug.LogError("CSV file is empty or invalid!");
            return;
        }

        // Parse header row to get language columns
        string[] headers = records[0];
        Dictionary<int, GameLanguage> columnLanguageMap = new Dictionary<int, GameLanguage>();

        // Map column indices to languages (skip first 3 columns: [HEADER], [ID], [BASE])
        for (int i = 3; i < headers.Length; i++)
        {
            if (Enum.TryParse(headers[i].Replace("[", "").Replace("]", "").Trim(), true, out GameLanguage lang) &&
                Enum.IsDefined(typeof(GameLanguage), lang))
            {
                columnLanguageMap[i] = lang;
            }
        }

        // Parse data rows
        for (int row = 1; row < records.Count; row++)
        {
            string[] columns = records[row];
            if (columns.Length < 3 || string.IsNullOrEmpty(columns[1])) continue; // Category, ID, base text

            LocalizationEntry entry = new LocalizationEntry
            {
                Category = columns[0].Replace("[", "").Replace("]", ""),
                ID = columns[1],
                Base = columns[2]
            };

            // Add translations
            foreach (var kvp in columnLanguageMap)
            {
                int colIndex = kvp.Key;
                GameLanguage lang = kvp.Value;

                if (colIndex < columns.Length)
                {
                    string translation = columns[colIndex];
                    if (string.IsNullOrWhiteSpace(translation)) continue;
                    // Remove Excel formula if present (for initial setup)
                    if (translation.Contains("GOOGLETRANSLATE"))
                    {
                        // Extract the actual translation text after the formula
                        // This depends on your Excel export format
                        entry.Translations[lang] = entry.Base; // Fallback to base
                    }
                    else
                    {
                        entry.Translations[lang] = translation;
                    }
                }
            }

            // Add English translation from base if not already added
            if (!entry.Translations.ContainsKey(GameLanguage.EN))
            {
                entry.Translations[GameLanguage.EN] = entry.Base;
            }

            localizationData[entry.ID] = entry;
        }

        //DebugAllEntries();
        Debug.Log($"Loaded {localizationData.Count} localization entries");
    }

    public void DebugAllEntries()
    {
        Debug.Log($"=== LOCALIZATION DEBUG - {localizationData.Count} entries ===");

        foreach (var entry in localizationData.Values)
        {
            Debug.Log($"ID: {entry.ID}");
            Debug.Log($"  Category: {entry.Category}");
            Debug.Log($"  Base Text: {entry.Base}");

            // Show some translations
            Debug.Log($"  Translations:");
            foreach (var lang in entry.Translations.Keys)
            {
                string translation = entry.Translations[lang];
                // Show first 50 chars to avoid huge logs
                string preview = translation.Length > 50 ?
                    translation.Substring(0, 50) + "..." :
                    translation;

                Debug.Log($"    {lang}: {preview}");
            }

            Debug.Log("---");
        }

        Debug.Log($"=== END DEBUG ===");
    }
    // Parses an entire CSV document into records, correctly handling quoted
    // fields that contain commas and/or newlines. Unlike a per-line parser, a
    // record only ends on a newline encountered OUTSIDE of quotes, so a
    // multi-line dialogue cell stays in a single record.
    private List<string[]> ParseCSV(string text)
    {
        // Normalize line endings so embedded newlines are consistent.
        text = text.Replace("\r\n", "\n").Replace("\r", "\n");

        List<string[]> records = new List<string[]>();
        List<string> currentRecord = new List<string>();
        string currentField = "";
        bool inQuotes = false;

        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];

            if (c == '"')
            {
                // Two quotes in a row inside a quoted field = an escaped quote.
                if (inQuotes && i + 1 < text.Length && text[i + 1] == '"')
                {
                    currentField += '"';
                    i++; // Skip the second quote
                }
                else
                {
                    inQuotes = !inQuotes;
                }
            }
            else if (c == ',' && !inQuotes)
            {
                currentRecord.Add(currentField.Trim());
                currentField = "";
            }
            else if (c == '\n' && !inQuotes)
            {
                currentRecord.Add(currentField.Trim());
                currentField = "";

                // Skip blank lines (a single empty field).
                if (!(currentRecord.Count == 1 && currentRecord[0].Length == 0))
                    records.Add(currentRecord.ToArray());

                currentRecord = new List<string>();
            }
            else
            {
                currentField += c;
            }
        }

        // Flush any trailing field/record (file not ending in a newline).
        if (currentField.Length > 0 || currentRecord.Count > 0)
        {
            currentRecord.Add(currentField.Trim());
            if (!(currentRecord.Count == 1 && currentRecord[0].Length == 0))
                records.Add(currentRecord.ToArray());
        }

        return records;
    }

    // Main method to get localized text
    public string GetLocalizedText(string id, params object[] args)
    {
        return GetLocalizedText(id, currentLanguage, args);
    }

    // Get localized text for a specific language without changing the active language.
    public string GetLocalizedText(string id, GameLanguage language, params object[] args)
    {
        if (string.IsNullOrEmpty(id) || !localizationData.TryGetValue(id, out LocalizationEntry entry))
        {
            return $"[{id}]";
        }

        // Keep the IIS translation -> English -> base fallback chain. Format arguments
        // also apply to the fallback text, and blank CSV cells count as missing.
        if (!entry.Translations.TryGetValue(language, out string translation) ||
            string.IsNullOrWhiteSpace(translation))
        {
            if (!entry.Translations.TryGetValue(GameLanguage.EN, out translation) ||
                string.IsNullOrWhiteSpace(translation))
            {
                translation = entry.Base ?? $"[{id}]";
            }
        }

        if (args != null && args.Length > 0)
        {
            try
            {
                return string.Format(translation, args);
            }
            catch (FormatException)
            {
                Debug.LogWarning($"Format error in translation for ID: {id}");
            }
        }
        return translation;
    }
    // Change current language
    public void SetLanguage(GameLanguage newLanguage)
    {
        SetCorrectLanguage(newLanguage);
        SetDeafultLanguageSettings();
        if (saveLanguagePreference)
        {
            PlayerPrefs.SetString("GameLanguage", currentLanguage.ToString());
            PlayerPrefs.Save();
        }
        OnLanguageChanged?.Invoke();
        Debug.Log($"Language changed to: {currentLanguage}");
    }
    // Get current language
    public GameLanguage GetCurrentLanguage()
    {
        return currentLanguage;
    }
    // Get all available languages
    public List<GameLanguage> GetAvailableLanguages()
    {
        return Enum.GetValues(typeof(GameLanguage)).Cast<GameLanguage>().ToList();
    }
    // Get display name for a language
    public string GetLanguageDisplayName(GameLanguage language)
    {
        if (languageDisplayNames.Count == 0) InitializeLanguageDisplayNames();
        if (languageDisplayNames.TryGetValue(language, out string displayName))
        {
            return displayName;
        }
        return language.ToString();
    }
    // Check if a specific translation exists
    public bool HasTranslation(string id, GameLanguage language = GameLanguage.EN)
    {
        if (string.IsNullOrEmpty(id) || !localizationData.ContainsKey(id)) return false;

        if (language == GameLanguage.EN)
            return !string.IsNullOrEmpty(localizationData[id].Base);

        return localizationData[id].Translations.ContainsKey(language) &&
               !string.IsNullOrEmpty(localizationData[id].Translations[language]);
    }
    // Get all entries in a category
    public List<LocalizationEntry> GetEntriesByCategory(string category)
    {
        return localizationData.Values
            .Where(entry => entry.Category == category)
            .ToList();
    }

    public void ChangeFromText(TextMeshProUGUI text, TMP_FontAsset fontBaseRef)
    {
        if (text == null) return;
        TMP_FontAsset nextFont = fontBaseRef;
        if (currentLanguageSettings != null)
        {
            LanguageSettings.FontType fontType = currentLanguageSettings.FontTypes?.Find(
                x => x != null && x.fontReference == fontBaseRef);
            if (fontType != null && fontType.Font != null)
                nextFont = fontType.Font;
            else if (currentLanguageSettings.DefaultFont != null)
                nextFont = currentLanguageSettings.DefaultFont;
        }
        // Returning to an unmapped language restores the text's original font.
        if (nextFont != null) text.font = nextFont;
    }
    // Utility method for quick access (static shortcut)
    public static string Get(string id, params object[] args)
    {
        if (Instance == null)
        {
            Debug.LogError("LocalizationManager instance not found!");
            return $"[{id}]";
        }
        return Instance.GetLocalizedText(id, args);
    }

#if UNITY_EDITOR
    [ContextMenu("Check Localization CSV")]
    private void CheckLocalizationCSV()
    {
        if (localizationCSV == null)
        {
            Debug.LogError("[LocalizationCheck] No CSV assigned in 'localizationCSV'.");
            return;
        }

        string csvPath = UnityEditor.AssetDatabase.GetAssetPath(localizationCSV);
        List<string[]> records = ParseCSV(localizationCSV.text);

        List<string> emptyCells = new List<string>();
        List<string> loadingCells = new List<string>();

        string[] headers = records.Count > 0 ? records[0] : new string[0];

        for (int row = 1; row < records.Count; row++)
        {
            string[] columns = records[row];
            if (columns.Length < 4) continue;

            string id = columns[1];

            for (int col = 2; col < columns.Length; col++)
            {
                string header = col < headers.Length ? headers[col] : $"col {col}";
                string cell = columns[col];

                if (string.IsNullOrWhiteSpace(cell))
                    emptyCells.Add($"row {row + 1} [{id}] {header}");
                else if (cell.Contains("Loading..."))
                    loadingCells.Add($"row {row + 1} [{id}] {header}");
            }
        }

        int total = emptyCells.Count + loadingCells.Count;
        if (total == 0)
        {
            Debug.Log($"[LocalizationCheck] All clear — no empty or 'Loading...' cells in '{csvPath}'. ({records.Count} records scanned)");
            return;
        }

        int previewCount = Mathf.Min(15, total);
        List<string> all = new List<string>();
        all.AddRange(loadingCells);
        all.AddRange(emptyCells);
        string preview = string.Join("\n  - ", all.GetRange(0, previewCount));

        Debug.LogError(
            $"[LocalizationCheck] FAILED in '{csvPath}'. " +
            $"{loadingCells.Count} 'Loading...' placeholder(s), {emptyCells.Count} empty cell(s).\n" +
            $"First {previewCount}:\n  - {preview}");
    }
#endif
}

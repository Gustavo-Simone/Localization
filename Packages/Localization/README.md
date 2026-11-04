# Localization

Unity localization package extracted from the IIS implementation. It provides CSV translation loading, global formatted text lookup, 47 selectable languages, change notifications, saved language preferences, and optional TextMeshPro font mapping.

## Installation

Requires **Unity 6000.6** and **Unity UI 2.6.0** (includes TextMeshPro). The demo project targets **6000.6.3f1**.

1. In the repository root, open `localization-1.1.0.tgz` and click **Download raw file** (or **Raw**). Keep the downloaded `.tgz` file compressed.
2. In your target Unity project, open **Window > Package Manager** (under **Window > Package Management** in Unity 6).
3. Click **+ > Install package from tarball** and select the downloaded file.
4. Select **Localization**, open its **Samples** tab, and import **Localization Test Scene**.
5. Open `Assets/Samples/Localization/1.1.0/Localization Test Scene/Localization Test Scene.unity`, press **Play**, and select a language in the dropdown.

For the sample, set **Active Input Handling** to **Input Manager (Old)** or **Both** in Player settings.

Alternatively, copy this package into `Packages/Localization` and add the following manifest dependency:

```json
"com.localization": "file:Localization"
```

The package identifier is `com.localization`, its display name is `Localization`, and its runtime assembly is `Localization`. If your application uses an assembly definition, add a reference to `Localization`.

### Optional Git installation

Once the repository is available on GitHub, use **+ > Install package from git URL** in Package Manager with:

```text
https://github.com/Gustavo-Simone/Localization.git?path=/Packages/Localization#main
```

Git on your computer must authenticate with a GitHub account that has access to this private repository. Downloading and installing the tarball avoids needing Git authentication in Unity.

## CSV format

Create a UTF-8 `.csv` file with category, ID, and English base text as the first three columns. Remaining column headings are language enum codes, optionally in brackets. For example:

```csv
[CATEGORY],[ID],[BASE],[EN],[PT],[ES]
MENU,menu.play,Play,Play,Jogar,Jugar
DEMO,greeting,Hello {0}!,Hello {0}!,Olá {0}!,¡Hola {0}!
```

IDs are case sensitive and must be unique. Categories group entries and can be queried through `GetEntriesByCategory`. Quote cells containing commas, quotes, or line breaks; escape a quote inside a quoted cell by doubling it. The parser supports multiline quoted cells.

The supported codes are:

```text
EN PT ID KO TR BN AZ PL FR FA HI AR VI ZH IT TH DE ES RU JA
AF SQ BS CA DA SK SL ET FI RO SV CS UZ ZU NL HU LT MS BE BG
KK MK MN SR UK IW MR
```

`IW` retains IIS's original Hebrew enum name, and `PT` is the original Portuguese code. All 47 enum values are selectable directly, including languages without a matching Unity `SystemLanguage` value. `GetAvailableLanguages()` returns the enum list; it does not filter languages according to CSV coverage.

Missing or blank translations fall back to English, then base text. A missing ID returns `[id]`. Formatting arguments also apply to fallback text. This package reads translations you supply; it does not translate text automatically.

## Initialize a manager

Add a single `LocalizationManager` to a root GameObject in your startup scene. Assign its CSV and preferences in the Inspector, then call `Initialize()` from your startup flow. Initialization is explicit. The manager persists across scene changes.

Alternatively, configure and initialize it from a script:

```csharp
using UnityEngine;

public sealed class StartLocalization : MonoBehaviour
{
    [SerializeField] private LocalizationManager manager;
    [SerializeField] private TextAsset translations;

    private void Start()
    {
        manager.Initialize(
            translations,
            LocalizationManager.GameLanguage.EN,
            detectDeviceLanguage: false,
            rememberLanguage: false);
    }
}
```

The overload defaults to English with device detection and preference persistence disabled. Enabling `rememberLanguage` uses the `GameLanguage` PlayerPrefs key. A saved valid preference takes priority over the initial language. With device detection enabled, the Editor uses the configured initial language and a player uses the supported mapping from `Application.systemLanguage`. Unsupported device language mappings fall back to English.

## Global lookup and language selection

After initialization:

```csharp
string playLabel = LocalizationManager.Get("menu.play");
string greeting = LocalizationManager.Get("greeting", "Alex");

LocalizationManager manager = LocalizationManager.Instance;
manager.SetLanguage(LocalizationManager.GameLanguage.PT);

var currentLanguage = manager.GetCurrentLanguage();
var allLanguages = manager.GetAvailableLanguages();
string displayName = manager.GetLanguageDisplayName(currentLanguage);

// Query another language without changing the active language.
string spanish = manager.GetLocalizedText(
    "greeting", LocalizationManager.GameLanguage.ES, "Alex");
```

Use `HasTranslation(id, language)` to check translation availability and `GetEntriesByCategory(category)` to retrieve grouped entries. Custom UI can subscribe to `manager.OnLanguageChanged`; unsubscribe when that UI is disabled or destroyed. `LocalizationManager.IsInitialized` becomes true after a CSV with usable entries is loaded.

## Bind UI text and fonts

Add `LocalizedText` beside a `UnityEngine.UI.Text` or `TextMeshProUGUI` component, then set **Localization ID** in the Inspector. It waits for initialization, updates on language changes, and releases its subscription when disabled. To change its ID at runtime, call `SetLocalizationID("menu.play")`.

For per-language TMP fonts:

1. Create a **Scriptable Objects > LanguageSettings** asset for each needed language.
2. Set its **Language**, **Default Font**, and optional **Font Types** mappings from an original font to a replacement.
3. Add those assets to the manager's **Language Settings** list.
4. Add `LocalizationSystem.LocalizationTextFontController` beside each affected `TextMeshProUGUI` component.

The font controller refreshes on language changes and restores the original font when no replacement is configured. `LanguageSettings` and the font controller retain the `LocalizationSystem` namespace; the runtime assembly itself is `Localization`.

No fonts are bundled. Supply font assets with appropriate glyph coverage for your application. Arabic, Hebrew, Indic scripts, and other complex writing systems can also require shaping, bidirectional text support, and UI layout changes. The package's font mapping feature does not perform these operations.

## Demo sample

Import **Localization Test Scene** from the package's Samples tab, open its scene, and press Play. It creates placeholder UI, binds labels with the actual `LocalizedText` component, demonstrates formatted global lookup, and provides a dropdown containing all 47 languages.

The sample CSV is `LocalizationDemo.csv` alongside the sample scene. Its UI keys are `title`, `description`, `welcome`, `current`, `choose`, and `sample.count`; the last uses the `{0}` formatting placeholder. The category for these keys is `demo`. The CSV also includes a quoted multiline parser example.

The sample uses `StandaloneInputModule`. Set **Active Input Handling** to **Input Manager (Old)** or **Both** in the consuming project. Its CSV contains newly authored generic translations for demonstration; review translations and provide suitable fonts before production use. No IIS game art, fonts, prefabs, scenes, or translation content is included.

The repository README includes [English and Portuguese demo screenshots](https://github.com/Gustavo-Simone/Localization/blob/main/README.md#demo-screenshots); the link requires repository access once published.

## Source and standalone changes

The four runtime classes were extracted from IIS's `LocalizationSystem` source directory. They retain the original CSV model, public manager API, language enum, preferences, device language conversion, and font mapping structure.

The standalone adaptation removes Odin inspector and game debugger dependencies, replaces the CSV inspector button with a built-in context menu, and adds the explicit CSV initialization overload. It also corrects manager cleanup, reinitialization, UI subscription lifetime, blank translation fallback, fallback formatting, and font updates during language changes. Direct selection of every enum value is preserved. These changes mean the package is derived from the actual IIS implementation but is not byte-for-byte identical.

Version 1.1.0 replaces the previous standalone dictionary implementation. Its former `LocaleTable`, `LocalizationBootstrap`, `LocalizedTMPText`, and static `Localization.RegisterLocale` APIs have been removed; migrate callers to the CSV and manager APIs above.

# Localization System for Unity

A production-ready, data-driven localization architecture for Unity engineered with **SOLID principles**, supporting **47 languages**, event-driven UI text and font bindings (`LocalizedText`, `LocalizationTextFontController`, `LanguageDropdown`), $O(1)$ parametric lookups (`LocalizationManager.Get`), RFC 4180 multiline CSV/Excel parsing, multi-tier fallback resolution, persistent language preferences, and full support for **TextMesh Pro** (`TextMeshProUGUI`, `TMP_Text`, `TMP_Dropdown`) and legacy Unity UI.

---

## Architecture Overview

The system is designed with a **data-driven, decoupled architecture** that isolates localization data, core management logic, and UI view components. The package operates completely autonomously through its components—**no glue or demo scripts required**.

```mermaid
flowchart TD
    subgraph Data Layer
        CSV["LocalizationDemo.csv / .xlsx<br/>(RFC 4180 Table)"]
        SO["LanguageSettings<br/>(ScriptableObject Font Maps)"]
    end

    subgraph Core Runtime
        LM["LocalizationManager<br/>(Singleton / Facade)"]
        Cache["Dictionary&lt;string, LocalizationEntry&gt;<br/>(In-Memory O(1) Cache)"]
    end

    subgraph Event Bus
        EV["Action OnLanguageChanged<br/>(Observer Event)"]
    end

    subgraph Autonomous View Layer
        LT["LocalizedText<br/>(TextMesh Pro / UI.Text)"]
        LD["LanguageDropdown<br/>(TMP_Dropdown / UI.Dropdown)"]
        FC["LocalizationTextFontController<br/>(TMP Typography Swap)"]
        Custom["Custom Gameplay UI / Scripts"]
    end

    CSV -->|Parsed into memory| LM
    SO -->|Font references| LM
    LM -->|Populates| Cache
    LM -->|Fires on language change| EV
    EV -->|Notifies| LT
    EV -->|Notifies| LD
    EV -->|Notifies| FC
    EV -->|Notifies| Custom
    LT -->|Fetches localized text & format args| LM
    LD -->|Queries available languages & sets active| LM
    FC -->|Requests active font asset| LM
```

### Architectural Patterns

1. **Facade Pattern (`LocalizationManager.Get`)**: Provides a unified, high-level API over the internal CSV parsing engine, in-memory dictionary lookup, argument formatting, and multi-tier fallback resolution. Callers interact with a single static entry point without needing knowledge of internal data structures.
2. **Observer Pattern (`OnLanguageChanged`)**: `LocalizationManager` exposes an event-driven lifecycle via `public Action OnLanguageChanged`. UI components (`LocalizedText`, `LanguageDropdown`, `LocalizationTextFontController`) subscribe to this event and update reactively, eliminating per-frame polling and tightly coupled references.
3. **Singleton / Service Locator Pattern (`LocalizationManager.Instance`)**: Ensures a single persistent authority managing localization state across scene transitions (`DontDestroyOnLoad`), while supporting safe lazy initialization on awake or first access.
4. **Data-Driven Decoupling**: String tables and typographic font rules live entirely in external assets (CSV/Excel files and ScriptableObjects), allowing writers and translators to iterate without recompiling code or altering scenes.
5. **Zero-Code Autonomous UI**: Components like `LocalizedText` and `LanguageDropdown` manage their own lifecycle, caching, and subscriptions directly in the Inspector. No controller or demo script is necessary to run the localization system.

---

## SOLID Principles Applied

| Principle | Implementation Details |
| :--- | :--- |
| **Single Responsibility (SRP)** | - `LocalizationManager`: Exclusively responsible for loading translation records, maintaining the dictionary cache, fallback resolution, and language state.<br/>- `LocalizedText`: Exclusively acts as a view adapter binding UI text components (`TMP_Text` / `Text`) to localized strings by ID, formatting parameters when provided.<br/>- `LanguageDropdown`: Exclusively manages UI dropdown population and language switching, binding to either `TMP_Dropdown` or `Dropdown`.<br/>- `LocalizationTextFontController`: Exclusively manages runtime font asset swapping for complex scripts.<br/>- `LanguageSettings`: A pure data container (`ScriptableObject`) holding font asset mappings per language. |
| **Open-Closed (OCP)** | Open for extension, closed for modification. Adding new languages or thousands of new translation keys requires **zero code changes**—simply add new rows or columns to the translation table. Adding custom font mappings for new alphabets is handled via ScriptableObject assets in the Inspector. |
| **Liskov Substitution (LSP)** | `LocalizedText` treats `TMPro.TextMeshProUGUI`, `TMPro.TMP_Text`, and `UnityEngine.UI.Text` uniformly via component abstraction, ensuring substitution without modifying caller logic. Similarly, `LanguageDropdown` seamlessly supports both `TMP_Dropdown` and legacy `Dropdown`. |
| **Interface Segregation (ISP)** | View components consume only the specific interfaces they require (subscribing to `OnLanguageChanged` and issuing `Get(id)` queries), completely segregated from raw file loaders, record parsers, or editor verification utilities. |
| **Dependency Inversion (DIP)** | UI and gameplay systems depend on the high-level localization abstraction rather than hardcoded string tables, raw file I/O, or low-level spreadsheet parser implementations. |

---

## Class Hierarchy

```mermaid
classDiagram
    class LocalizationManager {
        +static LocalizationManager Instance
        +static bool IsInitialized
        +Action OnLanguageChanged
        +Initialize(TextAsset csv, GameLanguage defaultLang) void
        +SetLanguage(GameLanguage newLang) void
        +SetLanguage(int languageIndex) void
        +GetCurrentLanguage() GameLanguage
        +GetAvailableLanguages() List~GameLanguage~
        +GetLanguageDisplayName(GameLanguage lang) string
        +GetLocalizedText(string id, object[] args) string
        +static Get(string id, object[] args) string
        +HasTranslation(string id, GameLanguage lang) bool
        +GetEntriesByCategory(string category) List~LocalizationEntry~
        +ChangeFromText(TextMeshProUGUI text, TMP_FontAsset fontBase) void
    }

    class LocalizationEntry {
        +string Category
        +string ID
        +string Base
        +Dictionary~GameLanguage, string~ Translations
    }

    class LocalizedText {
        -string localizationID
        -string[] formatArgs
        -TMP_Text tmpTextComponent
        -Text textComponent
        +string LocalizationID
        +string[] FormatArgs
        +UpdateText() void
        +SetLocalizationID(string newID, params object[] newFormatArgs) void
        +SetFormatArgs(params object[] newFormatArgs) void
    }

    class LanguageDropdown {
        -TMP_Dropdown tmpDropdown
        -Dropdown uiDropdown
        -List~GameLanguage~ availableLanguages
        +TMP_Dropdown TMPDropdown
        +Dropdown UIDropdown
        +TrySetup() bool
        +SyncCurrentValue() void
    }

    class LocalizationTextFontController {
        -TMP_FontAsset fontAsset
        -TextMeshProUGUI text
        +CheckAndChangeFont() void
    }

    class LanguageSettings {
        +GameLanguage Language
        +TMP_FontAsset DefaultFont
        +List~FontType~ FontTypes
    }

    LocalizationManager "1" *-- "many" LocalizationEntry : caches
    LocalizationManager "1" o-- "many" LanguageSettings : references
    LocalizedText ..> LocalizationManager : observes & queries
    LanguageDropdown ..> LocalizationManager : observes & controls
    LocalizationTextFontController ..> LocalizationManager : observes & queries
```

---

## Localization ID System

Every text string in the project is addressed by a unique **Localization ID**.

### 1. Key Naming and Namespacing
IDs are case-sensitive and support hierarchical namespacing using dot-notation (`category.section.item`) to avoid key collisions in large projects:
- `menu.button.play`
- `hud.player.health`
- `dialogue.chapter1.npc_greeting`
- `sample.count`

### 2. $O(1)$ Hash Table Lookups
At initialization, the translation table is indexed into a hash map:
$$\text{Memory Complexity: } O(N \times L) \quad \vert \quad \text{Lookup Complexity: } O(1)$$
where $N$ is the number of keys and $L$ is the number of loaded languages.

### 3. Parametric String Formatting
IDs can reference templates with positional arguments (`{0}`, `{1}`, etc.):
```csharp
// CSV entry: demo, sample.count, Example value: {0}, Example value: {0}, Valor de exemplo: {0}
string output = LocalizationManager.Get("sample.count", 7);
// Resolves to: "Example value: 7" in EN or "Valor de exemplo: 7" in PT
```

Parametric arguments can also be set directly in the Unity Inspector on the `LocalizedText` component via the `formatArgs` serialized array, or programmatically via `SetFormatArgs(...)`:
```csharp
localizedText.SetFormatArgs(score, livesRemaining);
```

### 4. Multi-Tier Fallback Resolution
If a key is partially translated across languages, the engine resolves missing entries through a deterministic fallback chain:

$$\text{Active Language} \longrightarrow \text{English (EN)} \longrightarrow \text{Base Text} \longrightarrow \text{"[id]"}$$

- **Empty / Whitespace cell**: Treated as untranslated, falls back to English (`EN`).
- **Missing English cell**: Falls back to `BASE` text.
- **Unregistered ID**: Returns `"[id]"` surrounded by brackets so missing translations are immediately obvious during testing without throwing runtime exceptions.

---

## Translation Table Specification

Translation tables are provided as RFC 4180-compliant UTF-8 `.csv` files or `.xlsx` workbooks (sample included at [`Assets/Data/LocalizationDemo.csv`](Assets/Data/LocalizationDemo.csv) and [`Assets/Data/LocalizationDemo.xlsx`](Assets/Data/LocalizationDemo.xlsx)).

### Live Google Sheets Table

For collaborative workflows, you can view and edit the live translation table directly on Google Sheets:

🔗 **[Open Live Google Sheet (Localization System Table)](https://docs.google.com/spreadsheets/d/1btSFEzsGtIo0DuB84bUVHRrYSqQX_-0YleDijoFUl3Q/edit?gid=0#gid=0)**

- **Pre-filled with Project IDs**: The spreadsheet is populated with the project's active IDs (`title`, `description`, `welcome`, `current`, `choose`, `sample.count`, `csv.quoted`) across all 47 supported languages.
- **Live Collaborative Editing**: Translators and team members can modify existing translations or add new keys online via the link.
- **Workflow & Syncing**: To apply edits from the Google Sheet into the Unity project, choose **File > Download > Comma Separated Values (.csv)**, save it over `Assets/Data/LocalizationDemo.csv`, and Unity will reload the entries upon startup or via `LocalizationManager.Instance.Initialize(...)`.

| Column Header | Field Name | Description |
| :--- | :--- | :--- |
| **Column 1** | `[HEADER]` or `[CATEGORY]` | Logical category grouping (e.g., `MENU`, `DEMO`, `DIALOGUE`). Queryable via `GetEntriesByCategory()`. |
| **Column 2** | `[ID]` | Unique, case-sensitive string identifier matching `LocalizedText` or `LocalizationManager.Get("id")`. |
| **Column 3** | `[BASE]` | Base text (English fallback baseline). |
| **Column 4+** | `[EN]`, `[PT]`, `[ES]`, `[JA]`, ... | Translation strings matching the 47 `GameLanguage` enum values. |

### Sample Table Structure

```csv
[HEADER],[ID],[BASE],[EN],[PT],[ES],[JA]
demo,title,LOCALIZATION DEMO,LOCALIZATION DEMO,DEMONSTRAÇÃO DE LOCALIZAÇÃO,DEMOSTRACIÓN DE LOCALIZACIÓN,ローカライズのデモ
demo,welcome,Welcome!,Welcome!,Boas-vindas!,¡Bienvenido!,ようこそ！
demo,sample.count,Example value: {0},Example value: {0},Valor de exemplo: {0},Valor de ejemplo: {0},値の例：{0}
dialogue,npc_multiline,"Hello traveler,
Welcome to town!","Hello traveler,
Welcome to town!","Olá viajante,
Bem-vindo à cidade!","Hola viajero,
¡Bienvenido al pueblo!","旅人よ、
町へようこそ！"
```

### Multiline and Quote Handling (RFC 4180)
The built-in parser correctly handles complex narrative text:
- **Multiline cells**: Dialogue lines containing embedded carriage returns and line feeds (`\r\n`, `\n`) stay intact within a single record.
- **Quoted cells with commas**: Commas inside quotes are treated as content, not column separators.
- **Escaped quotes**: Double quotes inside quoted fields (`""`) resolve to a single literal quotation mark.

---

## Code API Usage

### 1. Global Parametric Lookups

```csharp
// Simple string lookup
string title = LocalizationManager.Get("title");

// Parametric formatted string
string levelNotice = LocalizationManager.Get("hud.level_up", playerLevel, characterName);

// Query a specific language without altering the active language
string spanishText = LocalizationManager.Instance.GetLocalizedText("welcome", LocalizationManager.GameLanguage.ES);

// Check translation availability
bool hasJapanese = LocalizationManager.Instance.HasTranslation("title", LocalizationManager.GameLanguage.JA);

// Category querying
List<LocalizationManager.LocalizationEntry> menuEntries = 
    LocalizationManager.Instance.GetEntriesByCategory("menu");
```

### 2. Language Switching

```csharp
// Switch language via GameLanguage enum
LocalizationManager.Instance.SetLanguage(LocalizationManager.GameLanguage.PT);

// Switch language by dropdown index
LocalizationManager.Instance.SetLanguage(dropdownIndex);
```

### 3. Event Subscription

```csharp
private void OnEnable()
{
    if (LocalizationManager.Instance != null)
        LocalizationManager.Instance.OnLanguageChanged += HandleLanguageChanged;
}

private void OnDisable()
{
    if (LocalizationManager.Instance != null)
        LocalizationManager.Instance.OnLanguageChanged -= HandleLanguageChanged;
}

private void HandleLanguageChanged()
{
    // Custom UI / dynamic text refresh
}
```

---

## UI Binding in the Inspector

### Automatic Text Binding (`LocalizedText`)
1. Attach [`LocalizedText`](Packages/Localization/Runtime/LocalizedText.cs) beside any `TMPro.TextMeshProUGUI`, `TMPro.TMP_Text`, or `UnityEngine.UI.Text` component.
2. Enter the **Localization ID** in the Inspector (e.g., `title`, `welcome`, `sample.count`).
3. (Optional) Provide format arguments in `Format Args` if the string uses templates like `{0}`.
4. The component auto-binds on awake/start, handles language switch events, and safely unbinds when disabled.

To alter the ID dynamically at runtime from code:
```csharp
localizedText.SetLocalizationID("dialogue.ending_speech");
// or with arguments:
localizedText.SetLocalizationID("sample.count", 42);
```

### Autonomous Dropdown (`LanguageDropdown`)
1. Attach [`LanguageDropdown`](Packages/Localization/Runtime/LanguageDropdown.cs) to any GameObject with a `TMPro.TMP_Dropdown` or `UnityEngine.UI.Dropdown`.
2. The component automatically populates all 47 available languages with their native display names, selects the current language, and switches the system language when changed by the user.

### Typographic Font Swapping (`LocalizationTextFontController`)
Different writing systems (CJK, Arabic, Cyrillic) often require distinct typography:
1. Create a `LanguageSettings` asset via **Assets > Create > Scriptable Objects > LanguageSettings**.
2. Specify the target **Language**, **Default Font**, and font replacement mappings in the asset.
3. Assign the asset to `LocalizationManager`'s **Language Settings** list.
4. Add [`LocalizationTextFontController`](Packages/Localization/Runtime/LocalizationTextFontController.cs) beside `TextMeshProUGUI` components.

---

## Pre-Built Demo Scene

The project includes a ready-to-run demo scene: [`Assets/Scenes/LocalizationDemo.unity`](Assets/Scenes/LocalizationDemo.unity). The entire scene is pre-built in YAML with zero procedural runtime scripts.

1. Open this repository in **Unity 6000.6.3f1**.
2. Open `Assets/Scenes/LocalizationDemo.unity` (or choose **Tools > Localization > Open Demo Scene**).
3. Press **Play** and interact with the language dropdown.

### Pre-Built Scene Hierarchy
- **`Main Camera`** & **`EventSystem`**: Configured with standard input handling.
- **`Localization Manager`**: Configured with [`Assets/Data/LocalizationDemo.csv`](Assets/Data/LocalizationDemo.csv) and auto-initialization enabled.
- **`Canvas`**:
  - **`Title`**, **`Description`**, **`Welcome`**, **`Choose Language`**: Standalone UI text elements driven by `LocalizedText` components bound to IDs `title`, `description`, `welcome`, and `choose`.
  - **`Current Language`**: Bound directly via `LocalizedText` with ID `current`.
  - **`Sample Count`**: Bound directly via `LocalizedText` with ID `sample.count` and format parameter `7`.
  - **`Language Dropdown`**: Driven autonomously by `LanguageDropdown` (populating all 47 languages and reacting to user selections).

### Clean Demo Screenshots

English:

![Unity localization demo in English](Docs/Images/demo-english.jpg)

Portuguese:

![Unity localization demo in Portuguese](Docs/Images/demo-portuguese.jpg)

---

## Package Installation

### Option 1: UnityPackage Download (.unitypackage)
The recommended, one-click installation for any Unity project:
1. Download [**`Localization.unitypackage`**](Localization.unitypackage).
2. In Unity, select **Assets > Import Package > Custom Package...** (or double-click `Localization.unitypackage`).
3. Ensure all files under `Assets/Localization` are selected and click **Import**.
4. Open `Assets/Localization/Scenes/LocalizationDemo.unity` to immediately run the demo scene.

### Option 2: Tarball Installation via UPM (.tgz)
1. Download [`localization-1.1.0.tgz`](localization-1.1.0.tgz).
2. In Unity, open **Window > Package Manager**.
3. Click **+ > Install package from tarball...** and select `localization-1.1.0.tgz`.
4. (Optional) Under **Samples**, click **Import** next to **Localization Test Scene**.

### Option 3: Embedded Package (.zip)
1. Extract [`Localization-Package.zip`](Localization-Package.zip) into your project's `Packages/` directory.
2. In `Packages/manifest.json`, add:
```json
"com.localization": "file:Localization"
```

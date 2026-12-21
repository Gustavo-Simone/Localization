# Localization System

[![Unity 6000.6+](https://img.shields.io/badge/Unity-6000.6+-black.svg?style=flat&logo=unity)](https://unity.com/)
[![Supported Languages](https://img.shields.io/badge/Languages-47_Supported-blue.svg)](#supported-languages)
[![License: MIT](https://img.shields.io/badge/License-MIT-green.svg)](LICENSE)
[![TextMesh Pro](https://img.shields.io/badge/UI-TextMesh_Pro_%26_uGUI-orange.svg)](https://docs.unity3d.com/Packages/com.unity.ugui@2.0/manual/index.html)

A lightweight, data-driven localization architecture for Unity engineered with **SOLID principles**. Designed for game developers and studios who want a clean, zero-boilerplate translation pipeline supporting **47 languages**, 1-click Google Sheets syncing without account login that validates the table before importing it, a project scan that lists the rows the sheet is still missing, TextMesh Pro bindings with **Inspector autocomplete**, and multi-tier fail-safe fallbacks.

Version **1.2.0**. See the [changelog](Packages/Localization/CHANGELOG.md).

<p align="center">
  <img src="Docs/Images/demo-gameplay.gif" alt="Live runtime language switching across 47 languages" width="760">
  <br/><em>Live runtime language switching and 47-language dropdown in Unity 6.</em>
</p>

| Runtime Demo Scene | 47-Language Selector Dropdown |
| :---: | :---: |
| ![Demo Scene](Docs/Images/demo-scene.png) | ![Language Dropdown](Docs/Images/demo-dropdown.png) |

---

## 🛠 What It Does & How It Works

### 1. What It Does
- **Automates Game Localization**: Binds in-game UI labels directly to unique Localization IDs without writing custom glue code for every screen.
- **Supports 47 Languages**: Provides a built-in language enum, native display names, device language detection, and player preference saving.
- **Works with TextMesh Pro & uGUI**: Works interchangeably on `TextMeshProUGUI`, 3D `TMP_Text`, and legacy `UI.Text`.
- **Finds the Keys the Sheet Is Missing**: Scans code, prefabs, scenes and data assets for localization IDs and builds the new sheet rows, translation formulas included, ready to paste.
- **Never Imports a Half-Translated Table**: The download is validated before it replaces the CSV.

### 2. How It Works (Technical Overview)
- **Google Sheets as Live CMS**: Your team manages translations in Google Sheets. You can even use `=GOOGLETRANSLATE(text, "en", "pt")` formulas—Google calculates them on the cloud, and Unity exports the final translated strings.
- **Zero-Auth HTTP Export**: Unity requests `https://docs.google.com/spreadsheets/d/{id}/export?format=csv` directly. As long as the sheet is shared with *"Anyone with the link can view"*, no Google logins, API tokens, or OAuth credentials are required.
- **In-Memory Hash Map Cache**: At startup, `LocalizationManager` parses the RFC 4180 CSV table into a dictionary (`Dictionary<string, LocalizationEntry>`) for instant $O(1)$ memory lookups during gameplay.
- **Reactive Event Bus**: Changing language fires the `OnLanguageChanged` action. All `LocalizedText` and `LanguageDropdown` components update reactively—**zero per-frame polling**.
- **Deterministic Fallback Cascade**: If a cell is blank or missing, the engine gracefully cascades:
  `Active Language ➔ English (EN) ➔ Base Text ➔ [id]`
  Your game will never throw null exceptions or crash due to missing strings. With `Loc.T("id", "English text")` the last step is the English text written at the call site, so a key that is not in the sheet yet never reaches the player as `[id]`.
- **Machine-Translation Hygiene**: When the table is loaded, placeholders such as `{ 0 }` (or written with full-width braces or non-ASCII digits) are rewritten to `{0}`; a translation that kept only the digit of a single `{0}` (`DAY {0}` translated as `0日目`) gets the placeholder back; a translation that lost or gained a placeholder is dropped in favor of English; rich-text tags that are not in the base text (a translated `<kleur=groen>`) are removed; `Loading...`, spreadsheet errors and empty cells count as missing.

---

## 🏗 Architecture Overview

```mermaid
flowchart TD
    subgraph Live CMS & Storage
        GS["Google Sheets<br/>(Live Online Table / GOOGLETRANSLATE)"]
        CSV["LocalizationDemo.csv<br/>(RFC 4180 Standard)"]
    end

    subgraph Core Engine
        LM["LocalizationManager<br/>(Singleton / Facade)"]
        Cache["In-Memory Dictionary Cache<br/>(O(1) Instant Lookups)"]
    end

    subgraph Reactive Event Bus
        EV["OnLanguageChanged Action<br/>(Observer Pattern)"]
    end

    subgraph UI View Layer
        LT["LocalizedText Component<br/>(TextMesh Pro & UI.Text)"]
        LD["LanguageDropdown Component<br/>(TMP & UI Dropdowns)"]
        FC["LocalizationTextFontController<br/>(Typography Swap)"]
    end

    subgraph Project Keys
        KS["Key Scan<br/>(Loc.T / Loc.F, LocalizedText, data assets)"]
    end

    GS -->|1-Click Editor Sync, validated| CSV
    KS -->|Rows the sheet is missing| GS
    CSV -->|Parsed on Awake| LM
    LM -->|Populates| Cache
    LM -->|Fires on language change| EV
    EV -->|Notifies| LT
    EV -->|Notifies| LD
    EV -->|Notifies| FC
    LT -->|Fetches string & format args| LM
    LD -->|Sets active language| LM
```

### SOLID Principles in Practice

| Principle | How It's Applied |
| :--- | :--- |
| **Single Responsibility (SRP)** | `LocalizationManager` handles data loading and lookups; `LocalizedText` adapts text to UI; `LanguageDropdown` controls selection; `LanguageSettings` stores font assets. |
| **Open-Closed (OCP)** | Adding new languages or hundreds of translation keys requires **zero code changes**—just add rows or columns to the spreadsheet. |
| **Liskov Substitution (LSP)** | `LocalizedText` seamlessly handles `TextMeshProUGUI`, 3D `TMP_Text`, and legacy `UI.Text` without changing any component logic. |
| **Interface Segregation (ISP)** | UI components subscribe only to the change event and query keys, completely decoupled from file parsers or network sync tools. |
| **Dependency Inversion (DIP)** | Gameplay scripts and UI rely on the high-level `LocalizationManager.Get` abstraction rather than hardcoded string files. |

---

## 🚀 Quick Start Guide

### 1. In the Inspector (Zero Code)
1. Add [`LocalizedText`](Packages/Localization/Scripts/LocalizedText.cs) to any GameObject with `TextMeshProUGUI` or `Text`.
2. Click **Select...** in the Inspector to search and pick a **Localization ID** from your table.
3. (Optional) Provide format arguments in `Format Args` if the string contains templates like `{0}`.
4. Add [`LanguageDropdown`](Packages/Localization/Scripts/LanguageDropdown.cs) to any `TMP_Dropdown` or `UI.Dropdown` to automatically populate languages and handle user selection.

### 2. In Code
```csharp
// English text at the call site: shown until the sheet has a row for the ID
title.text = Loc.T("Shop_Title", "SHOP");
day.text = Loc.F("Event_Day", "DAY {0} OF {1}", day, total);

// A text chosen now and shown later (a status kept by a service): translated when read
LocalizedMessage status = Loc.Key("Net_Offline", "You are offline.");
label.text = status.Text;

// Simple string lookup by ID ("[id]" when the table has no such row)
string greeting = LocalizationManager.Get("welcome");

// Formatted string with positional arguments ({0})
string scoreDisplay = LocalizationManager.Get("sample.count", currentScore);

// Switch language at runtime
LocalizationManager.Instance.SetLanguage(LocalizationManager.GameLanguage.PT);

// Listen to language changes
LocalizationManager.Instance.OnLanguageChanged += () => {
    Debug.Log("Language switched to: " + LocalizationManager.Instance.GetCurrentLanguage());
};
```

---

## 📊 Google Sheets Sync & Translation Formulas

Translations can be edited live on Google Sheets and synced into Unity with 1 click:

🔗 **[Open Live Google Sheet (Localization System Table)](https://docs.google.com/spreadsheets/d/1btSFEzsGtIo0DuB84bUVHRrYSqQX_-0YleDijoFUl3Q/edit?gid=0#gid=0)**

<p align="center">
  <img src="Docs/Images/google-sheet-sync.png" alt="Google Sheets Localization Sync in Unity" width="700">
  <br/><em>The sync window of version 1.1. Version 1.2 adds the settings asset, the sync report and the project key scan.</em>
</p>

### 1-Click Sync Tool (No Login Required)
1. Ensure your Google Sheet is shared with **"Anyone with the link can view"** (File > Share > General access).
2. In Unity, go to **Tools > Localization > Sync from Google Sheet...** and click **Create Settings**. Paste the sheet link and assign the CSV asset your `LocalizationManager` loads. Both are saved in a `LocalizationSyncSettings` asset.
3. Click **Sync Now**. Unity downloads the evaluated table, validates it, waits if the sheet is still translating, replaces the CSV asset and logs a report. From then on **Tools > Localization > Sync Now** does it in one click.

### What the Sync Checks Before Importing

| Situation | What happens |
| :--- | :--- |
| Google returns a sign-in page (sheet not shared) | Nothing is imported; the message says how to share the sheet. |
| The download has no `[ID]` and `[BASE]` columns | Nothing is imported. |
| The sheet has fewer than half of the project's keys (wrong sheet or tab) | Nothing is imported. |
| Cells still say `Loading...` | The sheet is downloaded again every 15 seconds until every cell is ready (30 minutes at most; the window shows the progress and can stop the wait). A cell that is still not ready keeps the translation the project already has, or stays empty and shows English. |
| Cells hold `#VALUE!`, `#ERROR!`... | Reported. The cell keeps the translation the project already has, or stays empty and shows English. |
| Cells are empty | Imported and reported. The game shows English for those cells. |
| A translation lost or changed a `{0}` placeholder | Imported and reported. The game shows English for that cell. |

The report lists added keys, removed keys, keys whose English text changed, and how many rows only changed translations (machine translation is not stable between exports). **Check Sheet** downloads the sheet once and produces the report without changing the CSV; **Validate CSV** checks the imported file.

**Why the sync waits.** A download can catch the sheet while Google is recalculating its `GOOGLETRANSLATE` formulas: every cell that is not ready yet is exported as `Loading...`. A large table needs minutes to finish: a sheet with 35,000 translated cells took about six minutes, roughly 100 cells per second. Rows that were just added are slower, about 15 cells per second, so 300 new rows in 47 languages took about 15 minutes. The sync follows the count and imports as soon as the sheet is complete. `Loading...` and spreadsheet errors are never written to the project CSV. *If Still Loading* in the options chooses what happens when the wait ends first: keep the previous translation of those cells (default) or import nothing.

### New Keys: From the Project to the Sheet
1. Write new texts with their English text: `Loc.T("Shop_Title", "SHOP")` in code, or a `LocalizedText` with a new ID on a label. They show in English until the sheet has their rows.
2. In the sync window click **Scan Project**. It lists every ID used by `Loc.T` / `Loc.F` / `Loc.Key` calls, by `LocalizedText` components in prefabs and scenes, and by ScriptableObjects that implement `ILocalizationKeyProvider`, that the sheet has no row for. It also reports IDs written with two different English texts.
3. Click **Copy N Rows for the Sheet** and paste into the first empty row of the sheet (the window names the cell). Each row has its category, ID, base text and a translation formula in every language column.
4. Click **Sync Now**. It waits while the sheet translates the new rows.

IDs built from data are listed by the asset itself:
```csharp
public class ItemData : ScriptableObject, ILocalizationKeyProvider
{
    public string LocalizationId, displayName;
    public string Name => Loc.T(LocalizationId, displayName);

    public void CollectLocalizationKeys(List<LocalizationKey> keys)
    {
        keys.Add(new LocalizationKey(LocalizationId, displayName, "Item"));
    }
}
```

### Real-Time Auto-Translation via `=GOOGLETRANSLATE`
All 46 language columns in the table are pre-configured with Google Translate formulas:
```excel
=GOOGLETRANSLATE($D2, "en", "pt")
=GOOGLETRANSLATE($D2, "en", "es")
=GOOGLETRANSLATE($D2, "en", "ja")
```
- **Live Updating**: Whenever you type or edit text in the **Base** (`[BASE]`) or **English** (`[EN]`) column, Google Cloud translates it across all 46 languages automatically.
- **Computed on Export**: When Unity requests the CSV, Google exports the evaluated translated strings rather than the formula text.

Rows copied from the sync window use a formula that works in any row and any spreadsheet locale. It translates the row's own base cell into the language code read from the column header (`[PT]` gives `PT`):
```excel
=GOOGLETRANSLATE(INDIRECT("C"&ROW()); "EN"; MID(INDIRECT(ADDRESS(1;COLUMN())); 2; 2))
```
The formula is a field of the settings asset (tokens: `{BASE_COLUMN}`, `{COLUMN}`, `{ROW}`).

**Writing base texts for machine translation**: keep line breaks and rich-text tags out of a translatable text (compose lines and colors in code, see `Loc.TwoLines`), and avoid a leading `=`, `+`, `-` or `'`. **Scan Project** and **Validate CSV** flag these.

---

## 🎮 Pre-Built Demo Scene

A complete, pre-built test scene is included at:
[`Assets/Scenes/LocalizationDemo.unity`](Assets/Scenes/LocalizationDemo.unity)

1. Open the project in **Unity 6000.6.3f1**.
2. Open `Assets/Scenes/LocalizationDemo.unity` (or select **Tools > Localization > Open Demo Scene**).
3. Press **Play** and use the dropdown to switch between all 47 supported languages.

**Checks**
- **Tools > Localization > Run Self Checks** runs the table reader, text hygiene and key scanner checks (no network, no scene).
- `Unity -batchmode -projectPath . -executeMethod LocalizationProjectTools.Validate` runs the self checks and the demo scene checks, exits with code 0 on success and writes `Logs/localization-validation.txt`.

---

## 📦 Installation Options

### Option 1: UnityPackage Download (.unitypackage)
1. Download [**`LocalizationSystem.unitypackage`**](LocalizationSystem.unitypackage).
2. In Unity, go to **Assets > Import Package > Custom Package...** (or double-click the file).
3. Click **Import**.

A Unity package does not install dependencies: the project needs the **Unity UI** package (`com.unity.ugui` 2.x, which includes TextMesh Pro). Projects created from Unity's templates already have it. Options 2 and 3 add it automatically.

### Option 2: Tarball via Unity Package Manager (.tgz)
1. Download [`localization-1.2.0.tgz`](localization-1.2.0.tgz).
2. In Unity, open **Window > Package Manager**.
3. Click **+ > Install package from tarball...** and select the file.

### Option 3: Embedded Package (.zip)
1. Extract [`Localization-Package.zip`](Localization-Package.zip) into your project's `Packages/Localization` directory.
2. Add `"com.localization": "file:Localization"` to your `Packages/manifest.json`.

The three download files are built from `Packages/Localization` with `python Tools/build_packages.py`.



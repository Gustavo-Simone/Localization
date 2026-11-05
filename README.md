# Localization System

[![Unity 6000.6+](https://img.shields.io/badge/Unity-6000.6+-black.svg?style=flat&logo=unity)](https://unity.com/)
[![Supported Languages](https://img.shields.io/badge/Languages-47_Supported-blue.svg)](#supported-languages)
[![License: MIT](https://img.shields.io/badge/License-MIT-green.svg)](LICENSE)
[![TextMesh Pro](https://img.shields.io/badge/UI-TextMesh_Pro_%26_uGUI-orange.svg)](https://docs.unity3d.com/Packages/com.unity.ugui@2.0/manual/index.html)

A lightweight, data-driven localization architecture for Unity engineered with **SOLID principles**. Designed for game developers and studios who want a clean, zero-boilerplate translation pipeline supporting **47 languages**, 1-click Google Sheets syncing without account login, TextMesh Pro bindings with **Inspector autocomplete**, and multi-tier fail-safe fallbacks.

---

## 🛠 What It Does & How It Works

### 1. What It Does
- **Automates Game Localization**: Binds in-game UI labels directly to unique Localization IDs without writing custom glue code for every screen.
- **Supports 47 Languages**: Provides a built-in language enum, native display names, device language detection, and player preference saving.
- **Works with TextMesh Pro & uGUI**: Works interchangeably on `TextMeshProUGUI`, 3D `TMP_Text`, and legacy `UI.Text`.

### 2. How It Works (Technical Overview)
- **Google Sheets as Live CMS**: Your team manages translations in Google Sheets. You can even use `=GOOGLETRANSLATE(text, "en", "pt")` formulas—Google calculates them on the cloud, and Unity exports the final translated strings.
- **Zero-Auth HTTP Export**: Unity requests `https://docs.google.com/spreadsheets/d/{id}/export?format=csv` directly. As long as the sheet is shared with *"Anyone with the link can view"*, no Google logins, API tokens, or OAuth credentials are required.
- **In-Memory Hash Map Cache**: At startup, `LocalizationManager` parses the RFC 4180 CSV table into a dictionary (`Dictionary<string, LocalizationEntry>`) for instant $O(1)$ memory lookups during gameplay.
- **Reactive Event Bus**: Changing language fires the `OnLanguageChanged` action. All `LocalizedText` and `LanguageDropdown` components update reactively—**zero per-frame polling**.
- **Deterministic Fallback Cascade**: If a cell is blank or missing, the engine gracefully cascades:
  `Active Language ➔ English (EN) ➔ Base Text ➔ [id]`
  Your game will never throw null exceptions or crash due to missing strings.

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

    GS -->|1-Click Editor Sync| CSV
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
// Simple string lookup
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
</p>

### 1-Click Sync Tool (No Login Required)
1. Ensure your Google Sheet is shared with **"Anyone with the link can view"** (File > Share > General access).
2. In Unity, go to **Tools > Localization > Sync from Google Sheet...**.
3. Click **Download & Sync CSV**. Unity automatically downloads the evaluated table, updates `Assets/Data/LocalizationDemo.csv`, and refreshes the scene with confirmation in the console.

### Real-Time Auto-Translation via `=GOOGLETRANSLATE`
All 46 language columns in the table are pre-configured with Google Translate formulas:
```excel
=GOOGLETRANSLATE($D2, "en", "pt")
=GOOGLETRANSLATE($D2, "en", "es")
=GOOGLETRANSLATE($D2, "en", "ja")
```
- **Live Updating**: Whenever you type or edit text in the **Base** (`[BASE]`) or **English** (`[EN]`) column, Google Cloud translates it across all 46 languages automatically.
- **Computed on Export**: When Unity requests the CSV, Google exports the evaluated translated strings rather than the formula text.

---

## 🎮 Pre-Built Demo Scene

A complete, pre-built test scene is included at:
[`Assets/Scenes/LocalizationDemo.unity`](Assets/Scenes/LocalizationDemo.unity)

1. Open the project in **Unity 6000.6.3f1**.
2. Open `Assets/Scenes/LocalizationDemo.unity` (or select **Tools > Localization > Open Demo Scene**).
3. Press **Play** and use the dropdown to switch between all 47 supported languages.

---

## 📦 Installation Options

### Option 1: UnityPackage Download (.unitypackage)
1. Download [**`LocalizationSystem.unitypackage`**](LocalizationSystem.unitypackage).
2. In Unity, go to **Assets > Import Package > Custom Package...** (or double-click the file).
3. Click **Import**.

### Option 2: Tarball via Unity Package Manager (.tgz)
1. Download [`localization-1.1.0.tgz`](localization-1.1.0.tgz).
2. In Unity, open **Window > Package Manager**.
3. Click **+ > Install package from tarball...** and select the file.

### Option 3: Embedded Package (.zip)
1. Extract [`Localization-Package.zip`](Localization-Package.zip) into your project's `Packages/Localization` directory.
2. Add `"com.localization": "file:Localization"` to your `Packages/manifest.json`.



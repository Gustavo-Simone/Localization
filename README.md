# Localization System

[![Unity 6000.6+](https://img.shields.io/badge/Unity-6000.6+-black.svg?style=flat&logo=unity)](https://unity.com/)
[![Supported Languages](https://img.shields.io/badge/Languages-47_Supported-blue.svg)](#supported-languages)
[![License: MIT](https://img.shields.io/badge/License-MIT-green.svg)](LICENSE)
[![TextMesh Pro](https://img.shields.io/badge/UI-TextMesh_Pro_%26_uGUI-orange.svg)](https://docs.unity3d.com/Packages/com.unity.ugui@2.0/manual/index.html)

A lightweight, data-driven localization architecture for Unity engineered with **SOLID principles**. Designed for game developers and studios who want a clean, zero-bloat translation pipeline supporting **47 languages**, Google Sheets syncing without account login, TextMesh Pro bindings with **Inspector autocomplete**, and multi-tier fail-safe fallbacks.

---

## ✨ Key Features

- 🎯 **Zero-Code UI Binding**: Drop `LocalizedText` onto any TextMesh Pro (`TextMeshProUGUI`, `TMP_Text`) or legacy `UI.Text` component. Select an ID from the dropdown, and you're done.
- 🔍 **Inspector Autocomplete & Live Preview**: Search and select keys directly in the Unity Inspector with live translation previews in Edit Mode before hitting Play.
- 🌐 **47 Pre-Configured Languages**: Complete enum with native language names, device language auto-detection, and persistent player preferences.
- 🔽 **Autonomous Language Dropdown**: Add `LanguageDropdown` to a `TMP_Dropdown` or `UI.Dropdown` to instantly populate all languages and handle switching without any glue scripts.
- 📊 **Google Sheets & Excel Sync**: Edit translations online via Google Sheets and sync directly into Unity with one click—**no API keys, logins, or OAuth needed**.
- 🛡 **Fail-Safe Fallbacks**: If a translation is missing, it cascades cleanly: `Active Language ➔ English ➔ Base Text ➔ [id]` so your game never throws null exceptions or crashes.
- ⚡ **Parametric Formatting**: Pass arguments like scores, timers, or player names into templates like `"Example value: {0}"` via code or Inspector.
- 📦 **1-Click Installation**: Available as a `.unitypackage` download or via Unity Package Manager (UPM).

---

## 🏗 Architecture Overview

The system isolates translation data, core lookup logic, and UI views using a decoupled, event-driven design:

```mermaid
flowchart TD
    subgraph Data Layer
        CSV["Google Sheet / CSV / Excel<br/>(RFC 4180 Table)"]
        SO["LanguageSettings<br/>(Font Mapping Assets)"]
    end

    subgraph Core System
        LM["LocalizationManager<br/>(Singleton / Facade)"]
        Cache["In-Memory Dictionary<br/>(O(1) Instant Lookups)"]
    end

    subgraph Event Bus
        EV["OnLanguageChanged<br/>(Reactive Event)"]
    end

    subgraph UI Views
        LT["LocalizedText<br/>(TextMesh Pro & Text)"]
        LD["LanguageDropdown<br/>(TMP & UI Dropdowns)"]
        FC["LocalizationTextFontController<br/>(Typography Swap)"]
    end

    CSV -->|Loaded on startup| LM
    SO -->|Font rules| LM
    LM -->|Populates| Cache
    LM -->|Fires on switch| EV
    EV -->|Notifies| LT
    EV -->|Notifies| LD
    EV -->|Notifies| FC
    LT -->|Fetches text & args| LM
    LD -->|Changes active language| LM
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

### 1. In the Inspector (No Coding Required)
1. Add [`LocalizedText`](Packages/Localization/Scripts/LocalizedText.cs) to any GameObject with `TextMeshProUGUI` or `Text`.
2. Click **Select...** in the Inspector to search and pick a **Localization ID** from your table.
3. (Optional) Provide format arguments in `Format Args` if the string contains `{0}`, `{1}`, etc.
4. Add [`LanguageDropdown`](Packages/Localization/Scripts/LanguageDropdown.cs) to any `TMP_Dropdown` or `UI.Dropdown` to automatically populate languages and handle user selection.

### 2. In Code
```csharp
// Simple text lookup
string greeting = LocalizationManager.Get("welcome");

// Parametric text with formatted arguments
string scoreDisplay = LocalizationManager.Get("sample.count", currentScore);

// Switch language at runtime
LocalizationManager.Instance.SetLanguage(LocalizationManager.GameLanguage.PT);

// Listen to language changes
LocalizationManager.Instance.OnLanguageChanged += () => {
    Debug.Log("Language switched to: " + LocalizationManager.Instance.GetCurrentLanguage());
};
```

---

## 📊 Translation Table & Google Sheets Sync

Translations are managed via standard RFC 4180 CSV tables (or Excel `.xlsx` workbooks).

🔗 **[Open Live Google Sheet (Localization System Table)](https://docs.google.com/spreadsheets/d/1btSFEzsGtIo0DuB84bUVHRrYSqQX_-0YleDijoFUl3Q/edit?gid=0#gid=0)**

### 1-Click Sync from Google Sheets (No Login Required)
1. Ensure your Google Sheet is set to **"Anyone with the link can view"** (File > Share > General access).
2. In Unity, go to **Tools > Localization > Sync from Google Sheet...**.
3. Click **Download & Sync CSV**. Unity automatically downloads the sheet, updates `Assets/Data/LocalizationDemo.csv`, and refreshes all bindings.

### Table Schema
```csv
[HEADER],[ID],[BASE],[EN],[PT],[ES],[JA]...
demo,title,LOCALIZATION DEMO,LOCALIZATION DEMO,DEMONSTRAÇÃO DE LOCALIZAÇÃO,DEMOSTRACIÓN DE LOCALIZACIÓN,ローカライズのデモ
demo,welcome,Welcome!,Welcome!,Boas-vindas!,¡Bienvenido!,ようこそ！
demo,sample.count,Example value: {0},Example value: {0},Valor de exemplo: {0},Valor de ejemplo: {0},値の例：{0}
```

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
The simplest way to add the system to any existing Unity project:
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

---

## 🧪 Automated Testing

The package includes automated tests for the **Unity Test Framework (UTF)**.
Open **Window > General > Test Runner** and click **Run All** under **EditMode** to verify CSV parsing, quote handling, fallback resolution, and parameter formatting.

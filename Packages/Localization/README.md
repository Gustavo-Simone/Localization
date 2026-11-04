# Localization System for Unity (Package)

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

---

## SOLID Principles Applied

- **Single Responsibility (SRP)**: Each component has one job. `LocalizationManager` manages data, `LocalizedText` binds text to UI, `LanguageDropdown` handles dropdown switching, `LocalizationTextFontController` swaps typography.
- **Open-Closed (OCP)**: Adding new languages or keys requires zero code changes—simply add rows/columns to the CSV or Excel table.
- **Liskov Substitution (LSP)**: `LocalizedText` supports `TextMeshProUGUI`, `TMP_Text`, and `Text` interchangeably. `LanguageDropdown` supports `TMP_Dropdown` and `Dropdown` interchangeably.
- **Interface Segregation (ISP)**: UI components only consume the specific methods and events they need.
- **Dependency Inversion (DIP)**: Gameplay and UI rely on high-level localization abstractions rather than raw file parsing.

---

## Quick Start

### 1. In the Inspector
- Add `LocalizedText` to any TextMesh Pro (`TextMeshProUGUI`) or legacy `Text` element.
- Enter the `localizationID` (e.g. `welcome`, `sample.count`).
- (Optional) Provide format arguments in `formatArgs`.
- Add `LanguageDropdown` to any `TMP_Dropdown` or `Dropdown` to enable autonomous language selection.

### 2. In Code
```csharp
// Simple lookup
string greeting = LocalizationManager.Get("welcome");

// Parametric formatting
string scoreText = LocalizationManager.Get("sample.count", 7);

// Switch language
LocalizationManager.Instance.SetLanguage(LocalizationManager.GameLanguage.PT);
```

### 3. Translation Table
Tables follow RFC 4180 standard with headers:
`[HEADER],[ID],[BASE],[EN],[PT],[ES],[JA]...`

Live collaborative Google Sheets table:
[Open Live Google Sheet (Localization System Table)](https://docs.google.com/spreadsheets/d/1btSFEzsGtIo0DuB84bUVHRrYSqQX_-0YleDijoFUl3Q/edit?gid=0#gid=0)

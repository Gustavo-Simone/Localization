# Localization System (Package)

A lightweight, data-driven localization package for Unity engineered with **SOLID principles**. Supports **47 languages**, Google Sheets syncing without account login, TextMesh Pro bindings with **Inspector autocomplete**, and multi-tier fail-safe fallbacks.

---

## 🛠 What It Does & How It Works

- **Google Sheets as Live CMS**: Edit translations online using standard text or `=GOOGLETRANSLATE` formulas.
- **Zero-Auth Sync**: Unity requests the public CSV export URL without API keys, logins, or OAuth.
- **In-Memory Dictionary Cache**: Instant $O(1)$ lookup complexity during gameplay.
- **Reactive Event Bus**: `OnLanguageChanged` action notifies UI components reactively without per-frame polling.
- **Fail-Safe Fallbacks**: Cascades `Active Language -> English -> Base Text -> [id]`. `Loc.T("id", "English text")` ends in the English text written at the call site instead of `[id]`.
- **Validated Sync**: A sign-in page or the wrong tab never replaces the CSV. While the sheet is still translating (`Loading...`) the sync waits for it, and a cell that is not ready keeps the translation the project already has.
- **Key Scan**: Lists the IDs the project uses that the sheet has no row for and builds the rows to paste.

---

## 🚀 Quick Start

### In Inspector
1. Add `LocalizedText` to any `TextMeshProUGUI` or `Text` component.
2. Click **Select...** to pick an ID from your table with live preview.
3. Add `LanguageDropdown` to any dropdown to populate all 47 languages.

### In Code
```csharp
title.text = Loc.T("Shop_Title", "SHOP");                       // English shown until the sheet has the row
day.text = Loc.F("Event_Day", "DAY {0} OF {1}", day, total);
string greeting = LocalizationManager.Get("welcome");
string score = LocalizationManager.Get("sample.count", 100);
LocalizationManager.Instance.SetLanguage(LocalizationManager.GameLanguage.PT);
```

### Google Sheet Sync & Auto-Translation
- Open **Tools > Localization > Sync from Google Sheet...**, create the settings asset, paste the sheet link, assign the CSV asset and press **Sync Now**. Afterwards **Tools > Localization > Sync Now** syncs in one click.
- **Scan Project** lists the keys the sheet is missing; **Copy N Rows for the Sheet** puts them on the clipboard with their translation formulas.
- All language columns support `=GOOGLETRANSLATE($D2, "en", "pt")` formulas, which automatically evaluate upon export into Unity.

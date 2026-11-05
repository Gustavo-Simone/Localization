# Localization System (Package)

A lightweight, data-driven localization package for Unity engineered with **SOLID principles**. Supports **47 languages**, Google Sheets syncing without account login, TextMesh Pro bindings with **Inspector autocomplete**, and multi-tier fail-safe fallbacks.

---

## 🛠 What It Does & How It Works

- **Google Sheets as Live CMS**: Edit translations online using standard text or `=GOOGLETRANSLATE` formulas.
- **Zero-Auth Sync**: Unity requests the public CSV export URL without API keys, logins, or OAuth.
- **In-Memory Dictionary Cache**: Instant $O(1)$ lookup complexity during gameplay.
- **Reactive Event Bus**: `OnLanguageChanged` action notifies UI components reactively without per-frame polling.
- **Fail-Safe Fallbacks**: Cascades `Active Language -> English -> Base Text -> [id]`.

---

## 🚀 Quick Start

### In Inspector
1. Add `LocalizedText` to any `TextMeshProUGUI` or `Text` component.
2. Click **Select...** to pick an ID from your table with live preview.
3. Add `LanguageDropdown` to any dropdown to populate all 47 languages.

### In Code
```csharp
string greeting = LocalizationManager.Get("welcome");
string score = LocalizationManager.Get("sample.count", 100);
LocalizationManager.Instance.SetLanguage(LocalizationManager.GameLanguage.PT);
```

### Google Sheet Sync & Auto-Translation
- Open **Tools > Localization > Sync from Google Sheet...** to download the latest translations without logging in.
- All language columns support `=GOOGLETRANSLATE($D2, "en", "pt")` formulas, which automatically evaluate upon export into Unity.

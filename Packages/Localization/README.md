# Localization System (Package)

A lightweight, data-driven localization package for Unity engineered with **SOLID principles**. Supports **47 languages**, Google Sheets syncing without account login, TextMesh Pro bindings with **Inspector autocomplete**, and multi-tier fail-safe fallbacks.

---

## ✨ Features

- **Zero-Code UI Binding**: Attach `LocalizedText` to any TextMesh Pro (`TextMeshProUGUI`, `TMP_Text`) or legacy `UI.Text`.
- **Inspector Autocomplete & Live Preview**: Filter and pick keys directly in the Unity Inspector with live previews in Edit Mode.
- **Autonomous Language Dropdown**: Add `LanguageDropdown` to a `TMP_Dropdown` or `UI.Dropdown` to populate all 47 languages and handle switching automatically.
- **Google Sheets & Excel Sync**: Edit translations online and sync directly into Unity without logging in.
- **Deterministic Fallbacks**: Missing keys cascade cleanly (`Active Language -> English -> Base Text -> [id]`).
- **Parametric Formatting**: Inject variables into localized templates (`"Score: {0}"`).

---

## 🚀 Quick Usage

### In Inspector
1. Add `LocalizedText` to your text element.
2. Click **Select...** to choose an ID from your table.
3. Add `LanguageDropdown` to your dropdown component.

### In Code
```csharp
string greeting = LocalizationManager.Get("welcome");
string score = LocalizationManager.Get("sample.count", 100);
LocalizationManager.Instance.SetLanguage(LocalizationManager.GameLanguage.PT);
```

### Google Sheet Sync
Go to **Tools > Localization > Sync from Google Sheet...** to download the latest translations without logging into any Google account.

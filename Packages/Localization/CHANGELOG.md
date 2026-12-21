# Changelog

## 1.2.0

### Added
- `LocalizationSyncSettings` asset: the sheet link, the CSV asset and the sync options are saved per project. **Tools > Localization > Sync Now** syncs in one click.
- Sync validation. The download is checked before it replaces the CSV: sign-in pages, files that are not a localization table and sheets with fewer than half of the project's keys are refused.
- The sync waits for a sheet that is still translating. It downloads the sheet again until no cell says `Loading...` (30 minutes at most, with the progress in the window and in Unity's background tasks, and a button to stop the wait). A cell that is still not ready, or holds a spreadsheet error, keeps the translation the project already has, so `Loading...` and errors are never written to the CSV. *If Still Loading* can be set to *Do Not Import* instead.
- Sync report: added keys, removed keys, keys whose English text changed, rows that only changed translations, and a validation summary. **Check Sheet** produces it without changing the CSV; **Validate CSV** checks the imported file.
- **Scan Project**: lists the IDs the project uses that the sheet has no row for, from `Loc.T` / `Loc.F` / `Loc.Key` calls, `LocalizedText` components in prefabs and scenes, and ScriptableObjects that implement `ILocalizationKeyProvider`. **Copy N Rows for the Sheet** puts the rows on the clipboard with a translation formula in every language column.
- `Loc.T(id, english)`, `Loc.F(id, englishFormat, args)`, `Loc.Key(id, english)` and `Loc.TwoLines(text)`.
- `LocalizationManager.TryGet`, `HasKey` and `Keys`.
- `LocalizationTextFontController.Ensure` and `EnsureAll` for labels created or filled from code. The controller now works on any `TMP_Text`, including world-space labels.
- `LocalizationSelfChecks`: deterministic checks of the table reader, text hygiene and key scanner (**Tools > Localization > Run Self Checks**, also run by the demo validation).
- `Tools/build_packages.py` builds the tarball, the zip and the Unity packages from the package folder.

### Changed
- Translations are cleaned when the table is loaded: placeholders written as `{ 0 }`, with full-width braces or with non-ASCII digits are rewritten to `{0}`; a translation that kept only the digit of a single `{0}` (`DAY {0}` translated as `0日目`) gets the placeholder back; a translation that lost or gained a placeholder is dropped; rich-text tags that are not in the base text are removed; `Loading...`, spreadsheet errors and empty cells count as missing. Missing cells fall back to English, then to the base text.
- A formatted lookup whose translation cannot be formatted uses the English text instead of returning the raw template.
- `LocalizedText` keeps the text authored on the object while the table has no row for its ID, instead of showing `[id]`.
- The CSV is parsed by one shared reader (`LocalizationCsv`) that builds fields with a `StringBuilder`.
- The sync writes the CSV without a byte-order mark.
- A sheet link without `gid` exports the first tab instead of assuming `gid=0`.
- Editor classes moved to the `LocalizationSystem.Editor` namespace.

### Fixed
- The `LocalizedText` inspector listed Indonesian translations as IDs when the sheet had both an `[ID]` key column and an `[ID]` language column. The first `[ID]` column is the key.
- The inspector re-read and re-hashed the whole CSV on every repaint.

## 1.1.0

- Google Sheet sync window, `LocalizedText` inspector with ID picker and preview, `LanguageDropdown`.

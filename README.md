# Localization

A standalone Unity project and reusable package containing the localization implementation extracted from IIS, a demo scene, and generic sample translations. The project folder, package folder, and runtime assembly are named **Localization**.

## Open the demo

1. Add this folder to Unity Hub and open it with **Unity 6000.6.3f1**.
2. Open `Assets/Scenes/LocalizationDemo.unity`, or choose **Tools > Localization > Open Demo Scene**.
3. Press Play and use the language dropdown.

The dropdown offers all **47 languages** in the original `LocalizationManager.GameLanguage` enum. The scene demonstrates the actual `LocalizedText` component, the global `LocalizationManager.Get` API with formatting arguments, and language changes through `LocalizationManager.SetLanguage`. The UI uses standard Unity components and placeholder shapes.

The fresh sample CSV is `Assets/Data/LocalizationDemo.csv`. Its generic translations are demonstration text, not reviewed production translations. No IIS game art, fonts, prefabs, scenes, or translation content is included. For production, supply fonts covering your languages and shaping/layout support for complex scripts and right-to-left text.

## Demo screenshots

English:

![Unity localization demo with English text and the language dropdown](Docs/Images/demo-english.jpg)

Portuguese:

![The same Unity localization demo after switching to Portuguese](Docs/Images/demo-portuguese.jpg)

## Relation to IIS

The runtime is derived from the actual IIS `LocalizationManager`, `LocalizedText`, `LanguageSettings`, and `LocalizationTextFontController` source files. It retains the CSV format, 47 language enum values, global lookup API, language preferences, device language mapping, and font mapping system.

The extracted code includes changes required for standalone use: Odin inspector and game debugger dependencies were removed; a CSV initialization overload was added; initialization, UI subscriptions, missing translation fallback, formatting, and font updates were corrected. It is an adapted extraction rather than a byte-for-byte copy. The original IIS project is not modified.

`LocalizationManager` and `LocalizedText` keep their original global class names. The two font classes keep the original `LocalizationSystem` namespace for compatibility. The runtime assembly is `Localization`.

## Download and install the package in another project

Requires **Unity 6000.6** and **Unity UI 2.6.0**, which includes TextMeshPro and is declared as a dependency.

1. Open [localization-1.1.0.tgz](localization-1.1.0.tgz) in this repository and click **Download raw file** (or **Raw**) to save the `.tgz` file. Keep it compressed.
2. Open your target Unity project and choose **Window > Package Manager** (under **Window > Package Management** in Unity 6).
3. Click **+ > Install package from tarball**, then select the downloaded `localization-1.1.0.tgz` file.
4. Select **Localization** in Package Manager, open **Samples**, and click **Import** beside **Localization Test Scene**.
5. Open the imported `Localization Test Scene.unity` under `Assets/Samples/Localization/1.1.0/Localization Test Scene`.
6. Press **Play**, open the language dropdown, and select a language to update the demo text.

The sample uses `StandaloneInputModule`. Set **Active Input Handling** to **Input Manager (Old)** or **Both** in the target project's Player settings. The standalone project already has this setting.

The [Localization-Package.zip](Localization-Package.zip) download contains the package source. Editable source is also available in `Packages/Localization`. To embed it manually, copy that directory to your target project's `Packages/Localization` directory and add this entry to `Packages/manifest.json`:

```json
"com.localization": "file:Localization"
```

See the [package README](Packages/Localization/README.md) for CSV authoring, initialization, UI binding, and API examples.

### Optional: install through Git

Once this repository is available on GitHub, choose **+ > Install package from git URL** in Package Manager and enter:

```text
https://github.com/Gustavo-Simone/Localization.git?path=/Packages/Localization#main
```

For this private repository, Git on your computer must authenticate with a GitHub account that has repository access. The tarball installation above works from the downloaded file without Git authentication.

## Upgrading from the earlier standalone package

Version 1.1.0 replaces the earlier dictionary implementation with the actual IIS-derived runtime. Replace `Localization.RegisterLocale`, `LocaleTable`, `LocalizationBootstrap`, and `LocalizedTMPText` usage with a CSV, `LocalizationManager`, and `LocalizedText`, following the package README. The earlier standalone APIs are not included in this version.

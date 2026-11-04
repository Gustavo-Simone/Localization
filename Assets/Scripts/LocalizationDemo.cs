using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Localization.Samples
{
    /// <summary>Fresh placeholder UI using the extracted IIS localization runtime.</summary>
    public sealed class LocalizationDemo : MonoBehaviour
    {
        [SerializeField] private TextAsset localizationCSV;
        private readonly List<LocalizationManager.GameLanguage> languages = new List<LocalizationManager.GameLanguage>();
        private Font font;
        private bool ownsFont;
        private bool ownsManager;
        private Text currentLabel;
        private Text formattedLabel;

        public LocalizationManager Manager { get; private set; }
        public Dropdown LanguageDropdown { get; private set; }
        public TextAsset DemoCSV => localizationCSV;

        private void Awake()
        {
            Manager = LocalizationManager.Instance;
            if (Manager == null)
            {
                Manager = new GameObject("Localization Manager").AddComponent<LocalizationManager>();
                ownsManager = true;
            }
            // Keep the demonstration deterministic and leave saved user preferences alone.
            Manager.Initialize(localizationCSV, LocalizationManager.GameLanguage.EN, false, false);
            languages.AddRange(Manager.GetAvailableLanguages());

            // Use installed fonts when available; no font or other art asset is bundled.
            var installed = new HashSet<string>(Font.GetOSInstalledFontNames());
            var available = new List<string>();
            foreach (var name in new[] { "Segoe UI", "Arial", "Nirmala UI", "Yu Gothic UI",
                "Malgun Gothic", "Microsoft YaHei UI", "Leelawadee UI", "Arial Unicode MS" })
                if (installed.Contains(name)) available.Add(name);
            if (available.Count > 0)
            {
                font = Font.CreateDynamicFontFromOSFont(available.ToArray(), 32);
                ownsFont = true;
            }
            else font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            BuildUI();
        }

        private void OnEnable()
        {
            if (Manager == null) return;
            Manager.OnLanguageChanged += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            if (Manager != null) Manager.OnLanguageChanged -= Refresh;
        }

        private void OnDestroy()
        {
            if (ownsManager && Manager != null) Destroy(Manager.gameObject);
            if (ownsFont && font != null) Destroy(font);
        }

        private void BuildUI()
        {
            if (EventSystem.current == null)
            {
                var events = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
                events.transform.SetParent(transform, false);
            }
            var cameraObject = new GameObject("Demo Camera", typeof(Camera));
            cameraObject.transform.SetParent(transform, false);
            var camera = cameraObject.GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.045f, .065f, .1f);
            camera.cullingMask = 0;

            var canvasObject = new GameObject("Placeholder UI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(transform, false);
            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = .5f;

            AddLabel(canvasObject.transform, "title", 230, 40, true);
            AddLabel(canvasObject.transform, "description", 165, 22, true);
            AddLabel(canvasObject.transform, "welcome", 75, 32, true);
            currentLabel = AddLabel(canvasObject.transform, "current", 15, 21, false);
            formattedLabel = AddLabel(canvasObject.transform, "sample.count", -40, 21, false);
            AddLabel(canvasObject.transform, "choose", -105, 20, true);

            var dropdownObject = DefaultControls.CreateDropdown(new DefaultControls.Resources());
            dropdownObject.name = "Language Dropdown";
            dropdownObject.transform.SetParent(canvasObject.transform, false);
            var rect = dropdownObject.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            rect.sizeDelta = new Vector2(380, 50);
            rect.anchoredPosition = new Vector2(0, -165);
            LanguageDropdown = dropdownObject.GetComponent<Dropdown>();
            LanguageDropdown.ClearOptions();
            var options = new List<string>();
            foreach (var language in languages) options.Add(DisplayName(language));
            LanguageDropdown.AddOptions(options);
            foreach (var text in dropdownObject.GetComponentsInChildren<Text>(true))
            {
                text.font = font;
                text.fontSize = 20;
                text.color = new Color(.08f, .12f, .18f);
                text.raycastTarget = false;
            }
            // Unity supplies a scrollable template; all Images are plain placeholder shapes.
            var content = LanguageDropdown.template.GetComponent<ScrollRect>().content;
            content.sizeDelta = new Vector2(0, 44);
            var item = LanguageDropdown.itemText.transform.parent.GetComponent<RectTransform>();
            item.sizeDelta = new Vector2(0, 38);
            LanguageDropdown.template.sizeDelta = new Vector2(0, 180);
            var check = item.GetComponent<Toggle>().graphic.rectTransform;
            check.sizeDelta = new Vector2(8, 8);
            check.anchoredPosition = new Vector2(10, 0);
            var arrowObject = dropdownObject.transform.Find("Arrow");
            arrowObject.GetComponent<Image>().enabled = false;
            var arrowLabel = new GameObject("Arrow Label", typeof(RectTransform), typeof(Text));
            arrowLabel.transform.SetParent(arrowObject, false);
            var arrowRect = arrowLabel.GetComponent<RectTransform>();
            arrowRect.anchorMin = Vector2.zero;
            arrowRect.anchorMax = Vector2.one;
            arrowRect.sizeDelta = Vector2.zero;
            var arrow = arrowLabel.GetComponent<Text>();
            arrow.font = font;
            arrow.text = "▼";
            arrow.alignment = TextAnchor.MiddleCenter;
            arrow.fontSize = 16;
            arrow.color = new Color(.08f, .12f, .18f);
            arrow.raycastTarget = false;
            LanguageDropdown.onValueChanged.AddListener(SelectLanguage);
        }

        private Text AddLabel(Transform parent, string key, float y, int fontSize, bool bind)
        {
            var label = new GameObject(key, typeof(RectTransform), typeof(Text));
            label.transform.SetParent(parent, false);
            var rect = label.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            rect.sizeDelta = new Vector2(1100, 60);
            rect.anchoredPosition = new Vector2(0, y);
            var text = label.GetComponent<Text>();
            text.font = font;
            text.fontSize = fontSize;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 16;
            text.resizeTextMaxSize = fontSize;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;
            text.raycastTarget = false;
            // Exercise the actual IIS component, including its language-change event.
            if (bind) label.AddComponent<LocalizedText>().SetLocalizationID(key);
            return text;
        }

        private void SelectLanguage(int index)
        {
            if (Manager != null && index >= 0 && index < languages.Count)
                Manager.SetLanguage(languages[index]);
        }

        private void Refresh()
        {
            if (Manager == null || LanguageDropdown == null) return;
            var language = Manager.GetCurrentLanguage();
            currentLabel.text = Manager.GetLocalizedText("current") + ": " + DisplayName(language);
            // Exercise the original static/global lookup and formatting API.
            formattedLabel.text = LocalizationManager.Get("sample.count", 7);
            LanguageDropdown.SetValueWithoutNotify(Mathf.Max(0, languages.IndexOf(language)));
            LanguageDropdown.RefreshShownValue();
        }

        private string DisplayName(LocalizationManager.GameLanguage language)
        {
            return Manager.GetLanguageDisplayName(language) + " (" + language + ")";
        }
    }
}


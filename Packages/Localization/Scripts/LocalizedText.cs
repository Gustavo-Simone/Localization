using LocalizationSystem;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class LocalizedText : MonoBehaviour
{
    [SerializeField] private string localizationID;
    [SerializeField] private string[] formatArgs;

    private TMP_Text tmpTextComponent;
    private Text textComponent;
    private LocalizationManager boundManager;
    private Coroutine bindingRoutine;
    private bool warnedMissingKey;

    public string LocalizationID => localizationID;
    public string[] FormatArgs => formatArgs;

    private void Awake()
    {
        CacheTextComponents();
    }

    private void OnEnable()
    {
        CacheTextComponents();
        if (!TryBindManager())
        {
            bindingRoutine = StartCoroutine(BindWhenReady());
        }
    }

    private IEnumerator BindWhenReady()
    {
        while (isActiveAndEnabled)
        {
            if (TryBindManager())
            {
                bindingRoutine = null;
                yield break;
            }
            yield return null;
        }
        bindingRoutine = null;
    }

    private bool TryBindManager()
    {
        var manager = LocalizationManager.Instance;
        if (!isActiveAndEnabled || manager == null || !LocalizationManager.IsInitialized ||
            string.IsNullOrEmpty(localizationID)) return false;

        if (boundManager != manager)
        {
            if (boundManager != null) boundManager.OnLanguageChanged -= UpdateText;
            boundManager = manager;
            boundManager.OnLanguageChanged += UpdateText;
        }
        UpdateText();
        return true;
    }

    private void OnDisable()
    {
        if (bindingRoutine != null)
        {
            StopCoroutine(bindingRoutine);
            bindingRoutine = null;
        }
        if (boundManager != null) boundManager.OnLanguageChanged -= UpdateText;
        boundManager = null;
    }

    private void CacheTextComponents()
    {
        if (tmpTextComponent == null) tmpTextComponent = GetComponent<TMP_Text>();
        if (textComponent == null) textComponent = GetComponent<Text>();
    }

    public void UpdateText()
    {
        if (!LocalizationManager.IsInitialized || LocalizationManager.Instance == null ||
            string.IsNullOrEmpty(localizationID)) return;
        CacheTextComponents();

        // A key the table does not have yet keeps the text authored in the scene or prefab,
        // so a new label reads correctly in English until its row is added to the sheet.
        if (!LocalizationManager.Instance.HasKey(localizationID))
        {
            if (!warnedMissingKey)
            {
                warnedMissingKey = true;
                Debug.LogWarning($"LocalizedText on '{gameObject.name}': ID '{localizationID}' is not in the localization table. Keeping the authored text.", this);
            }
            GetComponent<LocalizationTextFontController>()?.CheckAndChangeFont();
            return;
        }

        string localizedText = formatArgs != null && formatArgs.Length > 0
            ? LocalizationManager.Get(localizationID, formatArgs)
            : LocalizationManager.Get(localizationID);

        if (tmpTextComponent != null)
            tmpTextComponent.text = localizedText;
        else if (textComponent != null)
            textComponent.text = localizedText;

        GetComponent<LocalizationTextFontController>()?.CheckAndChangeFont();
    }

    public void SetLocalizationID(string newID)
    {
        localizationID = newID;
        if (!TryBindManager()) UpdateText();
    }

    public void SetLocalizationID(string newID, params string[] newFormatArgs)
    {
        localizationID = newID;
        formatArgs = newFormatArgs;
        if (!TryBindManager()) UpdateText();
    }

    public void SetLocalizationID(string newID, params object[] newFormatArgs)
    {
        localizationID = newID;
        if (newFormatArgs == null || newFormatArgs.Length == 0)
        {
            formatArgs = null;
        }
        else
        {
            formatArgs = new string[newFormatArgs.Length];
            for (int i = 0; i < newFormatArgs.Length; i++)
            {
                formatArgs[i] = newFormatArgs[i]?.ToString() ?? "";
            }
        }
        if (!TryBindManager()) UpdateText();
    }

    public void SetFormatArgs(params string[] newFormatArgs)
    {
        formatArgs = newFormatArgs;
        UpdateText();
    }

    public void SetFormatArgs(params object[] newFormatArgs)
    {
        if (newFormatArgs == null || newFormatArgs.Length == 0)
        {
            formatArgs = null;
        }
        else
        {
            formatArgs = new string[newFormatArgs.Length];
            for (int i = 0; i < newFormatArgs.Length; i++)
            {
                formatArgs[i] = newFormatArgs[i]?.ToString() ?? "";
            }
        }
        UpdateText();
    }
}

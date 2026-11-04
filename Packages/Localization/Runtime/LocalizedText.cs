using LocalizationSystem;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class LocalizedText : MonoBehaviour
{
    [SerializeField] private string localizationID;
    private TextMeshProUGUI tmpTextComponent;
    private Text textComponent;
    private LocalizationManager boundManager;
    private Coroutine bindingRoutine;

    private void OnEnable()
    {
        CacheTextComponents();
        bindingRoutine = StartCoroutine(BindWhenReady());
    }

    private IEnumerator BindWhenReady()
    {
        while (isActiveAndEnabled)
        {
            if (TryBindManager()) yield break;
            yield return null;
        }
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
        if (bindingRoutine != null) StopCoroutine(bindingRoutine);
        bindingRoutine = null;
        if (boundManager != null) boundManager.OnLanguageChanged -= UpdateText;
        boundManager = null;
    }

    private void CacheTextComponents()
    {
        if (tmpTextComponent == null) tmpTextComponent = GetComponent<TextMeshProUGUI>();
        if (textComponent == null) textComponent = GetComponent<Text>();
    }

    public void UpdateText()
    {
        if (!LocalizationManager.IsInitialized || LocalizationManager.Instance == null ||
            string.IsNullOrEmpty(localizationID)) return;
        CacheTextComponents();
        string localizedText = LocalizationManager.Get(localizationID);
        if (tmpTextComponent != null)
            tmpTextComponent.text = localizedText;
        else if (textComponent != null)
            textComponent.text = localizedText;
        GetComponent<LocalizationTextFontController>()?.CheckAndChangeFont();
    }

    public void SetLocalizationID(string newID)
    {
        localizationID = newID;
        // Runtime-created demo text can change languages immediately in this frame.
        if (!TryBindManager()) UpdateText();
    }
}

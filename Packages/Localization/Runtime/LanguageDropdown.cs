using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Autonomous UI component that populates and manages a language selection dropdown
/// using LocalizationManager. Supports both TextMeshPro (TMP_Dropdown) and legacy UI (Dropdown).
/// Eliminates the need for any demo or glue scripts.
/// </summary>
[DisallowMultipleComponent]
public class LanguageDropdown : MonoBehaviour
{
    private TMP_Dropdown tmpDropdown;
    private Dropdown uiDropdown;
    private List<LocalizationManager.GameLanguage> availableLanguages = new List<LocalizationManager.GameLanguage>();
    private bool isSubscribed;
    private Coroutine bindingRoutine;

    public TMP_Dropdown TMPDropdown => tmpDropdown;
    public Dropdown UIDropdown => uiDropdown;
    public IReadOnlyList<LocalizationManager.GameLanguage> AvailableLanguages => availableLanguages;

    private void Awake()
    {
        CacheComponents();
    }

    private void OnEnable()
    {
        CacheComponents();
        if (!TrySetup())
        {
            bindingRoutine = StartCoroutine(BindWhenReady());
        }
    }

    private void OnDisable()
    {
        if (bindingRoutine != null)
        {
            StopCoroutine(bindingRoutine);
            bindingRoutine = null;
        }
        Unsubscribe();
    }

    private void CacheComponents()
    {
        if (tmpDropdown == null) tmpDropdown = GetComponent<TMP_Dropdown>();
        if (uiDropdown == null) uiDropdown = GetComponent<Dropdown>();
    }

    private IEnumerator BindWhenReady()
    {
        while (isActiveAndEnabled)
        {
            if (TrySetup())
            {
                bindingRoutine = null;
                yield break;
            }
            yield return null;
        }
        bindingRoutine = null;
    }

    public bool TrySetup()
    {
        var manager = LocalizationManager.Instance;
        if (manager == null || !LocalizationManager.IsInitialized) return false;

        CacheComponents();
        availableLanguages = manager.GetAvailableLanguages();
        if (availableLanguages == null || availableLanguages.Count == 0) return false;

        PopulateDropdown(manager);
        Subscribe();
        SyncCurrentValue();
        return true;
    }

    private void PopulateDropdown(LocalizationManager manager)
    {
        List<string> options = new List<string>();
        foreach (var lang in availableLanguages)
        {
            string displayName = manager.GetLanguageDisplayName(lang);
            options.Add($"{displayName} ({lang})");
        }

        if (tmpDropdown != null)
        {
            tmpDropdown.ClearOptions();
            tmpDropdown.AddOptions(options);
            tmpDropdown.onValueChanged.RemoveListener(OnValueChanged);
            tmpDropdown.onValueChanged.AddListener(OnValueChanged);
        }
        if (uiDropdown != null)
        {
            uiDropdown.ClearOptions();
            uiDropdown.AddOptions(options);
            uiDropdown.onValueChanged.RemoveListener(OnValueChanged);
            uiDropdown.onValueChanged.AddListener(OnValueChanged);
        }
    }

    private void Subscribe()
    {
        if (isSubscribed) return;
        var manager = LocalizationManager.Instance;
        if (manager != null)
        {
            manager.OnLanguageChanged += SyncCurrentValue;
            isSubscribed = true;
        }
    }

    private void Unsubscribe()
    {
        if (!isSubscribed) return;
        var manager = LocalizationManager.Instance;
        if (manager != null)
        {
            manager.OnLanguageChanged -= SyncCurrentValue;
        }
        isSubscribed = false;
    }

    private void OnValueChanged(int index)
    {
        if (index < 0 || index >= availableLanguages.Count) return;
        var manager = LocalizationManager.Instance;
        if (manager != null)
        {
            manager.SetLanguage(availableLanguages[index]);
        }
    }

    public void SyncCurrentValue()
    {
        var manager = LocalizationManager.Instance;
        if (manager == null || !LocalizationManager.IsInitialized) return;

        if (availableLanguages == null || availableLanguages.Count == 0)
        {
            availableLanguages = manager.GetAvailableLanguages();
            if (availableLanguages != null && availableLanguages.Count > 0)
            {
                PopulateDropdown(manager);
            }
        }
        if (availableLanguages == null || availableLanguages.Count == 0) return;

        var current = manager.GetCurrentLanguage();
        int index = availableLanguages.IndexOf(current);
        if (index < 0) return;

        if (tmpDropdown != null && tmpDropdown.value != index)
        {
            tmpDropdown.SetValueWithoutNotify(index);
            tmpDropdown.RefreshShownValue();
        }
        if (uiDropdown != null && uiDropdown.value != index)
        {
            uiDropdown.SetValueWithoutNotify(index);
            uiDropdown.RefreshShownValue();
        }
    }
}

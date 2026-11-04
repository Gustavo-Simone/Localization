using System.Collections;
using TMPro;
using UnityEngine;

namespace LocalizationSystem
{
    public class LocalizationTextFontController : MonoBehaviour
    {
        private TMP_FontAsset fontAsset;
        private TextMeshProUGUI text;
        private LocalizationManager boundManager;
        private Coroutine bindingRoutine;

        private void OnEnable()
        {
            CacheOriginalFont();
            bindingRoutine = StartCoroutine(BindWhenReady());
        }

        private IEnumerator BindWhenReady()
        {
            while (isActiveAndEnabled)
            {
                var manager = LocalizationManager.Instance;
                if (manager != null && LocalizationManager.IsInitialized)
                {
                    boundManager = manager;
                    boundManager.OnLanguageChanged += CheckAndChangeFont;
                    CheckAndChangeFont();
                    yield break;
                }
                yield return null;
            }
        }

        private void OnDisable()
        {
            if (bindingRoutine != null) StopCoroutine(bindingRoutine);
            bindingRoutine = null;
            if (boundManager != null) boundManager.OnLanguageChanged -= CheckAndChangeFont;
            boundManager = null;
        }

        private void CacheOriginalFont()
        {
            if (text == null) text = GetComponent<TextMeshProUGUI>();
            if (text != null && fontAsset == null) fontAsset = text.font;
        }

        public void CheckAndChangeFont()
        {
            CacheOriginalFont();
            var manager = LocalizationManager.Instance;
            if (text == null || manager == null || !LocalizationManager.IsInitialized) return;
            manager.ChangeFromText(text, fontAsset);
        }
    }
}

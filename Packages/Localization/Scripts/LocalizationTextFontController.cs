using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace LocalizationSystem
{
    /// <summary>
    /// Swaps the label's font for the one the current language needs (LanguageSettings). Add it to
    /// every TMP label that shows localized text; labels whose text is set from code can get it at
    /// run time with <see cref="Ensure"/> or <see cref="EnsureAll"/>.
    /// </summary>
    public class LocalizationTextFontController : MonoBehaviour
    {
        private static readonly List<TMP_Text> Labels = new List<TMP_Text>();

        /// <summary>
        /// Makes sure a label follows the language's font: adds this component when the label has
        /// none, and turns it back on when it was disabled. Cheap to call again on the same label.
        /// </summary>
        public static void Ensure(TMP_Text label)
        {
            if (!label) return;
            if (!label.TryGetComponent(out LocalizationTextFontController controller))
                label.gameObject.AddComponent<LocalizationTextFontController>();
            else if (!controller.enabled)
                controller.enabled = true;
        }

        /// <summary><see cref="Ensure"/> for every label under <paramref name="root"/>, inactive ones included.</summary>
        public static void EnsureAll(Component root)
        {
            if (!root) return;
            root.GetComponentsInChildren(true, Labels);
            for (int i = 0; i < Labels.Count; i++) Ensure(Labels[i]);
            Labels.Clear();
        }

        private TMP_FontAsset fontAsset;
        private TMP_Text text;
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
            if (text == null) text = GetComponent<TMP_Text>();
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

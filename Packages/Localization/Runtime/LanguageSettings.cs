using System.Collections.Generic;
using UnityEngine;
using TMPro;

namespace LocalizationSystem
{
    [CreateAssetMenu(fileName = "LanguageSettings", menuName = "Scriptable Objects/LanguageSettings")]
    public class LanguageSettings : ScriptableObject
    {
        public LocalizationManager.GameLanguage Language;
        public List<FontType> FontTypes = new List<FontType>();
        public TMP_FontAsset DefaultFont;

        public enum FontStyle 
        {
            Normal,
            Outline,
            //...
        }

        [System.Serializable]
        public class FontType
        {
            public TMP_FontAsset fontReference;
            public TMP_FontAsset Font;
        }
    }
}

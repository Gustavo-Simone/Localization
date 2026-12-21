using System;
using System.Collections.Generic;

namespace LocalizationSystem
{
    /// <summary>One text the project needs in the localization table.</summary>
    [Serializable]
    public struct LocalizationKey
    {
        public string Id;
        /// <summary>Source-language (English) text, used as the [BASE] cell of a new row.</summary>
        public string Text;
        /// <summary>Optional group shown in the first column. Empty: the part of the ID before the first underscore.</summary>
        public string Category;

        public LocalizationKey(string id, string text, string category = null)
        {
            Id = id;
            Text = text;
            Category = category;
        }
    }

    /// <summary>
    /// Implemented by ScriptableObjects whose text IDs are built from data (item names, card
    /// descriptions...). The editor key scan loads every asset of an implementing type and asks it
    /// which keys it uses, so they can be added to the sheet.
    /// </summary>
    public interface ILocalizationKeyProvider
    {
        void CollectLocalizationKeys(List<LocalizationKey> keys);
    }
}

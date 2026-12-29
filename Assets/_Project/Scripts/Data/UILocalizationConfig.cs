using System;
using UnityEngine;

namespace Skyrift.Data
{
    [Serializable]
    public sealed class LocaleTable
    {
        [Tooltip("Locale code, e.g. en, pseudo.")]
        public string locale;

        [Tooltip("Flat JSON object of key → pattern. Missing keys fall back to the fallback locale.")]
        public TextAsset table;
    }

    /// <summary>
    /// Locale list and fallback (TECH_DOC §5.13, §7.8). The base locale ships in the build; additional
    /// locales are lazy-loaded by the localization service when selected. Adding a language is a new JSON
    /// table plus one row here.
    /// </summary>
    [CreateAssetMenu(fileName = "UILocalizationConfig", menuName = "Skyrift/Config/Localization")]
    public sealed class UILocalizationConfig : DefinitionBase
    {
        [Tooltip("Locale every missing key falls back to; must appear in locales.")]
        public string fallbackLocale = "en";

        [Tooltip("Regions that read right-to-left. M3 ships LTR locales; the flag is data for M6.")]
        public string[] rtlLocales = Array.Empty<string>();

        public LocaleTable[] locales = Array.Empty<LocaleTable>();

        public override void Validate(ValidationReport report)
        {
            base.Validate(report);
            const string t = nameof(UILocalizationConfig);

            if (string.IsNullOrEmpty(fallbackLocale))
                report.Error(t, Id, "fallback", "fallbackLocale is required.");
            if (locales == null || locales.Length == 0)
            {
                report.Error(t, Id, "locales", "At least one locale table is required.");
                return;
            }

            bool hasFallback = false;
            var seen = new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < locales.Length; i++)
            {
                LocaleTable row = locales[i];
                if (row == null) { report.Error(t, Id, "locale_null", $"locales[{i}] is null."); continue; }
                if (string.IsNullOrEmpty(row.locale)) { report.Error(t, Id, "locale_code", $"locales[{i}].locale is empty."); continue; }
                if (!seen.Add(row.locale)) report.Error(t, Id, "locale_unique", $"Duplicate locale '{row.locale}'.");
                if (row.table == null) report.Error(t, Id, "locale_table", $"Locale '{row.locale}' has no table asset.");
                if (row.locale == fallbackLocale) hasFallback = true;
            }

            if (!hasFallback) report.Error(t, Id, "fallback_missing", $"Fallback locale '{fallbackLocale}' is not present in locales.");
        }
    }
}

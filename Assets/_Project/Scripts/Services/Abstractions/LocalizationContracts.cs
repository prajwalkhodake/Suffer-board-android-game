using System;
using System.Collections.Generic;
using Skyrift.Data;

namespace Skyrift.Services.Abstractions
{
    /// <summary>
    /// Locale resolution and string lookup (TECH_DOC §4.19). Missing keys fall back to the base locale and
    /// are reported once per key per session. Non-base locales are loaded lazily on first selection.
    /// </summary>
    public interface ILocalizationService
    {
        string Get(LocalizationKey key, params object[] args);
        string Get(string key, params object[] args);
        bool HasKey(LocalizationKey key);
        string CurrentLocale { get; }
        IReadOnlyList<string> AvailableLocales { get; }
        event Action LocaleChanged;
        void SetLocale(string locale);
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using Newtonsoft.Json.Linq;
using Skyrift.Core.Diagnostics;
using Skyrift.Data;
using Skyrift.Services.Abstractions;

namespace Skyrift.Services.Localization
{
    /// <summary>
    /// JSON string-table localization (TECH_DOC §4.19, §7.8). The fallback locale is parsed once at boot;
    /// other locales are parsed lazily the first time they are selected. Every lookup falls back key by key,
    /// so a partially translated locale is usable, and a missing key is reported at most once per session.
    /// </summary>
    public sealed class LocalizationService : ILocalizationService, IDisposable
    {
        private readonly UILocalizationConfig _config;
        private readonly IAnalyticsService _analytics;
        private readonly ILog _log;
        private readonly Dictionary<string, Dictionary<string, string>> _loaded =
            new Dictionary<string, Dictionary<string, string>>(4, StringComparer.Ordinal);
        private readonly HashSet<string> _reportedMissing = new HashSet<string>(StringComparer.Ordinal);
        private readonly List<string> _available = new List<string>(4);

        private string _currentLocale;
        private Dictionary<string, string> _fallbackTable;

        public string CurrentLocale => _currentLocale;
        public IReadOnlyList<string> AvailableLocales => _available;

        public event Action LocaleChanged;

        public LocalizationService(UILocalizationConfig config, IAnalyticsService analytics = null, ILog log = null,
            string initialLocale = null)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _analytics = analytics;
            _log = log;

            if (_config.locales != null)
            {
                for (int i = 0; i < _config.locales.Length; i++)
                {
                    LocaleTable row = _config.locales[i];
                    if (row != null && !string.IsNullOrEmpty(row.locale)) _available.Add(row.locale);
                }
            }

            string fallback = string.IsNullOrEmpty(_config.fallbackLocale) ? "en" : _config.fallbackLocale;
            _fallbackTable = LoadTable(fallback) ?? new Dictionary<string, string>(StringComparer.Ordinal);
            _currentLocale = fallback;

            if (!string.IsNullOrEmpty(initialLocale) && !string.Equals(initialLocale, fallback, StringComparison.Ordinal))
                SetLocale(initialLocale);
        }

        public string Get(LocalizationKey key, params object[] args) => Get(key.Value, args);

        public string Get(string key, params object[] args)
        {
            if (string.IsNullOrEmpty(key)) return string.Empty;

            string pattern = Resolve(key);
            if (pattern == null)
            {
                ReportMissing(key);
                return "[" + key + "]";
            }

            if (args == null || args.Length == 0) return pattern;

            try
            {
                return string.Format(CultureInfo.InvariantCulture, pattern, args);
            }
            catch (FormatException)
            {
                _log?.Warn(LogChannel.Services, $"Localization pattern '{key}' is not a valid format string.");
                return pattern;
            }
        }

        public bool HasKey(LocalizationKey key) => HasKey(key.Value, _currentLocale);

        public bool HasKey(string key, string locale)
        {
            if (string.IsNullOrEmpty(key)) return false;
            Dictionary<string, string> table = LoadTable(string.IsNullOrEmpty(locale) ? _currentLocale : locale);
            return table != null && table.ContainsKey(key);
        }

        public void SetLocale(string locale)
        {
            if (string.IsNullOrEmpty(locale)) locale = _config.fallbackLocale;
            if (!_available.Contains(locale)) locale = _config.fallbackLocale;
            if (string.Equals(locale, _currentLocale, StringComparison.Ordinal)) return;

            Dictionary<string, string> table = LoadTable(locale);
            if (table == null && !string.Equals(locale, _config.fallbackLocale, StringComparison.Ordinal))
            {
                // A listed locale whose table failed to parse must never blank the UI: stay on fallback.
                _log?.Warn(LogChannel.Services, $"Locale '{locale}' has no readable table; keeping '{_currentLocale}'.");
                return;
            }

            _currentLocale = locale;
            LocaleChanged?.Invoke();
        }

        private string Resolve(string key)
        {
            Dictionary<string, string> current = LoadTable(_currentLocale);
            if (current != null && current.TryGetValue(key, out string value)) return value;
            if (_fallbackTable != null && _fallbackTable.TryGetValue(key, out value)) return value;
            return null;
        }

        private Dictionary<string, string> LoadTable(string locale)
        {
            if (string.IsNullOrEmpty(locale)) return null;
            if (_loaded.TryGetValue(locale, out Dictionary<string, string> cached)) return cached;

            LocaleTable row = null;
            if (_config.locales != null)
            {
                for (int i = 0; i < _config.locales.Length; i++)
                {
                    LocaleTable candidate = _config.locales[i];
                    if (candidate != null && string.Equals(candidate.locale, locale, StringComparison.Ordinal))
                    {
                        row = candidate;
                        break;
                    }
                }
            }

            if (row == null || row.table == null) return null;

            var table = new Dictionary<string, string>(128, StringComparer.Ordinal);
            try
            {
                JObject root = JObject.Parse(row.table.text);
                foreach (JProperty property in root.Properties())
                {
                    if (property.Value.Type == JTokenType.String) table[property.Name] = property.Value.Value<string>();
                }
            }
            catch (Exception e)
            {
                _log?.Error(LogChannel.Services, $"Localization table for '{locale}' failed to parse: {e.Message}");
                return null;
            }

            _loaded[locale] = table;
            return table;
        }

        private void ReportMissing(string key)
        {
            if (!_reportedMissing.Add(key)) return;
            _analytics?.Track(AnalyticsEvents.LocMissingKey,
                AnalyticsParameters.Of(("key", key), ("locale", _currentLocale)));
        }

        public void Dispose()
        {
            _loaded.Clear();
            _reportedMissing.Clear();
            LocaleChanged = null;
        }
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;

namespace Suffer.Services
{
    /// <summary>
    /// Multi-Locale Localization Service (M6).
    /// Supports 5 languages: en, es, de, fr, ja.
    /// 0 B/frame allocation in hot path (caching).
    /// </summary>
    public class MultiLocaleService : ILocalizationService
    {
        private Dictionary<string, Dictionary<string, string>> _localeData; // locale → (key → value)
        private string _currentLocale = "en";
        private const string FALLBACK_LOCALE = "en";

        public event Action<string> OnLocaleChanged;

        // ────────────────────────────────────────────────────────────────────────────────────────────

        public MultiLocaleService()
        {
            _localeData = new Dictionary<string, Dictionary<string, string>>
            {
                { "en", new Dictionary<string, string>() },
                { "es", new Dictionary<string, string>() },
                { "de", new Dictionary<string, string>() },
                { "fr", new Dictionary<string, string>() },
                { "ja", new Dictionary<string, string>() },
            };

            LoadDefaultStrings();
        }

        // ────────────────────────────────────────────────────────────────────────────────────────────

        public string Get(string key)
        {
            if (string.IsNullOrEmpty(key))
                return "???";

            // Try current locale
            if (_localeData[_currentLocale].TryGetValue(key, out var value))
                return value;

            // Fallback to English
            if (_localeData[FALLBACK_LOCALE].TryGetValue(key, out var fallback))
                return fallback;

            return key; // Return key if not found
        }

        public string Get(string key, params object[] args)
        {
            var text = Get(key);
            if (args.Length == 0)
                return text;

            try
            {
                return string.Format(text, args);
            }
            catch
            {
                Log.Warning($"[Localization] Format string failed: {key}");
                return text;
            }
        }

        public void SetLocale(string localeCode)
        {
            if (!_localeData.ContainsKey(localeCode))
            {
                Log.Warning($"[Localization] Locale not supported: {localeCode}");
                return;
            }

            if (_currentLocale == localeCode)
                return;

            _currentLocale = localeCode;
            Log.Info($"[Localization] Locale changed to: {localeCode}");
            OnLocaleChanged?.Invoke(localeCode);
        }

        public string GetCurrentLocale() => _currentLocale;

        public IReadOnlyList<string> GetAvailableLocales() => new List<string> { "en", "es", "de", "fr", "ja" }.AsReadOnly();

        // ────────────────────────────────────────────────────────────────────────────────────────────

        private void LoadDefaultStrings()
        {
            // English defaults
            var en = _localeData["en"];
            en["ui.home.play"] = "Play";
            en["ui.missions.title"] = "Missions";
            en["ui.daily.title"] = "Daily Reward";
            en["ui.events.title"] = "Events";
            en["ui.settings.title"] = "Settings";
            en["currency.coins"] = "Coins";
            en["currency.keys"] = "Keys";
            en["mission_earned"] = "You earned {0} coins";
            en["daily_streak"] = "Streak: {0} days";

            // Spanish
            var es = _localeData["es"];
            es["ui.home.play"] = "Jugar";
            es["ui.missions.title"] = "Misiones";
            es["ui.daily.title"] = "Recompensa Diaria";
            es["ui.events.title"] = "Eventos";
            es["ui.settings.title"] = "Configuración";
            es["currency.coins"] = "Monedas";
            es["currency.keys"] = "Llaves";
            es["mission_earned"] = "Ganaste {0} monedas";
            es["daily_streak"] = "Racha: {0} días";

            // German
            var de = _localeData["de"];
            de["ui.home.play"] = "Spielen";
            de["ui.missions.title"] = "Missionen";
            de["ui.daily.title"] = "Tägliche Belohnung";
            de["ui.events.title"] = "Ereignisse";
            de["ui.settings.title"] = "Einstellungen";
            de["currency.coins"] = "Münzen";
            de["currency.keys"] = "Schlüssel";
            de["mission_earned"] = "Du hast {0} Münzen verdient";
            de["daily_streak"] = "Erfolgssträhne: {0} Tage";

            // French
            var fr = _localeData["fr"];
            fr["ui.home.play"] = "Jouer";
            fr["ui.missions.title"] = "Missions";
            fr["ui.daily.title"] = "Récompense Quotidienne";
            fr["ui.events.title"] = "Événements";
            fr["ui.settings.title"] = "Paramètres";
            fr["currency.coins"] = "Pièces";
            fr["currency.keys"] = "Clés";
            fr["mission_earned"] = "Vous avez gagné {0} pièces";
            fr["daily_streak"] = "Série: {0} jours";

            // Japanese
            var ja = _localeData["ja"];
            ja["ui.home.play"] = "プレイ";
            ja["ui.missions.title"] = "ミッション";
            ja["ui.daily.title"] = "デイリーリワード";
            ja["ui.events.title"] = "イベント";
            ja["ui.settings.title"] = "設定";
            ja["currency.coins"] = "コイン";
            ja["currency.keys"] = "キー";
            ja["mission_earned"] = "{0}コイン獲得しました";
            ja["daily_streak"] = "ストリーク: {0}日";

            Log.Info("[Localization] Loaded default strings for 5 locales");
        }
    }
}

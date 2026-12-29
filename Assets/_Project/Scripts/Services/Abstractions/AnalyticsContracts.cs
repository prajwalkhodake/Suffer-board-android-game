using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;

namespace Skyrift.Services.Abstractions
{
    /// <summary>
    /// Flat primitive-only analytics payload (TECH_DOC §10). Values are stored as invariant strings so a
    /// vendor adapter maps them 1:1 to Firebase bundle parameters without nested objects.
    /// </summary>
    public readonly struct AnalyticsParameters
    {
        private readonly string[] _keys;
        private readonly string[] _values;

        private AnalyticsParameters(string[] keys, string[] values)
        {
            _keys = keys;
            _values = values;
        }

        public static AnalyticsParameters Empty => default;

        public int Count => _keys == null ? 0 : _keys.Length;

        public string KeyAt(int index) => _keys[index];
        public string ValueAt(int index) => _values[index];

        public bool TryGet(string key, out string value)
        {
            if (_keys != null)
            {
                for (int i = 0; i < _keys.Length; i++)
                {
                    if (_keys[i] == key)
                    {
                        value = _values[i];
                        return true;
                    }
                }
            }
            value = null;
            return false;
        }

        /// <summary>
        /// Builds a payload from flat primitive pairs. Allocates; callers are transitions, run end and
        /// crash paths — never per-frame gameplay code (TECH_DOC §11.2).
        /// </summary>
        public static AnalyticsParameters Of(params (string key, object value)[] pairs)
        {
            if (pairs == null || pairs.Length == 0) return default;

            var keys = new string[pairs.Length];
            var values = new string[pairs.Length];
            for (int i = 0; i < pairs.Length; i++)
            {
                keys[i] = pairs[i].key;
                values[i] = Format(pairs[i].value);
            }
            return new AnalyticsParameters(keys, values);
        }

        public static string Format(object value)
        {
            if (value == null) return string.Empty;
            if (value is string s) return s;
            if (value is bool b) return b ? "true" : "false";
            if (value is float f) return f.ToString("0.###", CultureInfo.InvariantCulture);
            if (value is double d) return d.ToString("0.###", CultureInfo.InvariantCulture);
            if (value is IFormattable formattable) return formattable.ToString(null, CultureInfo.InvariantCulture);
            return value.ToString() ?? string.Empty;
        }
    }

    /// <summary>One queued analytics event, as delivered to a vendor adapter or test sink.</summary>
    public readonly struct AnalyticsEventRecord
    {
        public readonly string EventName;
        public readonly AnalyticsParameters Parameters;

        public AnalyticsEventRecord(string eventName, AnalyticsParameters parameters)
        {
            EventName = eventName ?? string.Empty;
            Parameters = parameters;
        }
    }

    /// <summary>
    /// Typed event + user property sink (TECH_DOC §4.17, §10). Never blocks; the implementation batches,
    /// caps its queue and drops the oldest entries. When analytics consent is denied, events are dropped.
    /// </summary>
    public interface IAnalyticsService
    {
        void Track(string eventName, AnalyticsParameters parameters = default);
        void SetUserProperty(string name, string value);
        Task FlushAsync(CancellationToken ct = default);
        int PendingCount { get; }
        bool Enabled { get; }
        void SetEnabled(bool enabled);
        event Action<AnalyticsEventRecord> Tracked;
    }

    /// <summary>Every analytics event name shipped by the game, declared once (TECH_DOC §10).</summary>
    public static class AnalyticsEvents
    {
        public const string SessionStart = "session_start";
        public const string SessionEnd = "session_end";
        public const string AppOpen = "app_open";
        public const string BootstrapCompleted = "bootstrap_completed";
        public const string BootstrapFailed = "bootstrap_failed";
        public const string TutorialStep = "tutorial_step";
        public const string TutorialCompleted = "tutorial_completed";
        public const string RunStart = "run_start";
        public const string RunEnd = "run_end";
        public const string RunPause = "run_pause";
        public const string Crash = "crash";
        public const string Stumble = "stumble";
        public const string ContinueOffered = "continue_offered";
        public const string ContinueUsed = "continue_used";
        public const string ContinueDeclined = "continue_declined";
        public const string PowerUpActivated = "powerup_activated";
        public const string PowerUpExpired = "powerup_expired";
        public const string CollectibleCollected = "collectible_collected";
        public const string MissionProgress = "mission_progress";
        public const string MissionComplete = "mission_complete";
        public const string MissionSetComplete = "mission_set_complete";
        public const string DailyRewardClaim = "daily_reward_claim";
        public const string DailyLogin = "daily_login";
        public const string ShopOpen = "shop_open";
        public const string Purchase = "purchase";
        public const string PurchaseFailed = "purchase_failed";
        public const string IapValidationFailed = "iap_validation_failed";
        public const string AdShown = "ad_shown";
        public const string AdFailed = "ad_failed";
        public const string AdRewardGranted = "ad_reward_granted";
        public const string AdRewardDenied = "ad_reward_denied";
        public const string AchievementUnlocked = "achievement_unlocked";
        public const string LeaderboardSubmit = "leaderboard_submit";
        public const string CloudSyncResult = "cloud_sync_result";
        public const string SaveRecovered = "save_recovered";
        public const string CatalogInvalid = "catalog_invalid";
        public const string TrackGenerationFallback = "track_generation_fallback";
        public const string PoolOverflow = "pool_overflow";
        public const string WorldChanged = "world_changed";
        public const string EventStarted = "event_started";
        public const string EventProgress = "event_progress";
        public const string EventRewardClaimed = "event_reward_claimed";
        public const string EventEnded = "event_ended";
        public const string SettingsChanged = "settings_changed";
        public const string DataDeletionRequested = "data_deletion_requested";
        public const string PurchaseRestore = "purchase_restore";
        public const string FpsSummary = "fps_summary";

        /// <summary>Missing localization keys are reported once per key per session (TECH_DOC §4.19).</summary>
        public const string LocMissingKey = "loc_missing_key";

        /// <summary>Screen funnel events (TECH_DOC §4.19), tracked by the navigation layer.</summary>
        public const string ScreenShown = "screen_shown";
        public const string ScreenHidden = "screen_hidden";

        /// <summary>First-run funnel steps (TECH_DOC §12.1).</summary>
        public const string FirstRunHome = "first_run_home";
        public const string FirstRunRunStarted = "first_run_run_started";
    }
}

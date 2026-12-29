using System;
using System.Collections.Generic;
using UnityEngine;
using Suffer.Data;
using Suffer.Services;

namespace Suffer
{
    /// <summary>
    /// Analytics Event Dispatcher (M5.2+).
    /// Hooks into all major game events and dispatches them to Firebase Analytics.
    /// 
    /// Subscriptions:
    /// - Gameplay events (run_started, run_ended, run_crashed, continue_used)
    /// - Mission events (completed, claimed, refreshed)
    /// - Daily events (claimed, streak_milestone, streak_lost)
    /// - Event events (activated, mission_completed, ended)
    /// - Economy events (character_unlocked, cosmetic_purchased)
    /// - Settings events (changed, language_changed)
    /// </summary>
    public class AnalyticsEventDispatcher : MonoBehaviour
    {
        private IAnalyticsService _analytics;
        private IMissionService _missionService;
        private IDailyRewardService _dailyRewardService;
        private IEventService _eventService;

        // ────────────────────────────────────────────────────────────────────────────────────────────

        private void OnEnable()
        {
            // Get analytics from ServiceLocator
            if (ServiceLocator.TryGet<IAnalyticsService>(out var analytics))
            {
                _analytics = analytics;
            }
            else
            {
                Log.Warning("[AnalyticsEventDispatcher] Analytics service not found in ServiceLocator");
                enabled = false;
                return;
            }

            // Get M4 services
            ServiceLocator.TryGet<IMissionService>(out _missionService);
            ServiceLocator.TryGet<IDailyRewardService>(out _dailyRewardService);
            ServiceLocator.TryGet<IEventService>(out _eventService);

            // Subscribe to events (from SharedEvents)
            if (_missionService != null)
            {
                _missionService.OnMissionCompleted += OnMissionCompleted;
                _missionService.OnMissionClaimed += OnMissionClaimed;
            }

            if (_dailyRewardService != null)
            {
                _dailyRewardService.OnDailyRewardClaimed += OnDailyRewardClaimed;
            }

            Log.Info("[AnalyticsEventDispatcher] Initialized and subscribed to events");
        }

        private void OnDisable()
        {
            // Unsubscribe from events
            if (_missionService != null)
            {
                _missionService.OnMissionCompleted -= OnMissionCompleted;
                _missionService.OnMissionClaimed -= OnMissionClaimed;
            }

            if (_dailyRewardService != null)
            {
                _dailyRewardService.OnDailyRewardClaimed -= OnDailyRewardClaimed;
            }
        }

        // ────────────────────────────────────────────────────────────────────────────────────────────
        // Mission Events
        // ────────────────────────────────────────────────────────────────────────────────────────────

        private void OnMissionCompleted(MissionCompletedEvent evt)
        {
            if (_analytics == null)
                return;

            _analytics.LogEvent("mission_completed", new Dictionary<string, object>
            {
                { "mission_id", evt.MissionId },
                { "difficulty", evt.Definition?.Difficulty.ToString() ?? "unknown" },
                { "task_type", evt.Definition?.TaskType.ToString() ?? "unknown" },
                { "time_seconds", (DateTime.UtcNow.Ticks - evt.CompletedAtUtcTicks) / 10000000 },
                { "timestamp_utc", evt.CompletedAtUtcTicks },
            });

            Log.Info($"[Analytics] mission_completed: {evt.MissionId}");
        }

        private void OnMissionClaimed(MissionClaimedEvent evt)
        {
            if (_analytics == null)
                return;

            _analytics.LogEvent("mission_claimed", new Dictionary<string, object>
            {
                { "mission_id", evt.MissionId },
                { "coins_earned", evt.CoinsEarned },
                { "keys_earned", evt.KeysEarned },
                { "bonus_percent", evt.BonusPercent },
                { "timestamp_utc", evt.ClaimedAtUtcTicks },
            });

            Log.Info($"[Analytics] mission_claimed: {evt.MissionId} → {evt.CoinsEarned} coins");
        }

        // ────────────────────────────────────────────────────────────────────────────────────────────
        // Daily Reward Events
        // ────────────────────────────────────────────────────────────────────────────────────────────

        private void OnDailyRewardClaimed(DailyRewardClaimedEvent evt)
        {
            if (_analytics == null)
                return;

            _analytics.LogEvent("daily_reward_claimed", new Dictionary<string, object>
            {
                { "day_number", evt.DayNumber },
                { "streak_days", evt.StreakDays },
                { "coins_earned", evt.Coins },
                { "keys_earned", evt.Keys },
                { "timestamp_utc", evt.ClaimedAtUtcTicks },
            });

            // Log streak milestone on day 7, 14, 21, 30
            if (evt.StreakDays > 0 && evt.StreakDays % 7 == 0)
            {
                _analytics.LogEvent("daily_streak_milestone", new Dictionary<string, object>
                {
                    { "streak_days", evt.StreakDays },
                    { "milestone_type", evt.StreakDays == 7 ? "first_week" : "multi_week" },
                    { "timestamp_utc", evt.ClaimedAtUtcTicks },
                });

                Log.Info($"[Analytics] daily_streak_milestone: {evt.StreakDays} days");
            }

            Log.Info($"[Analytics] daily_reward_claimed: Day {evt.DayNumber}, Streak: {evt.StreakDays}");
        }

        // ────────────────────────────────────────────────────────────────────────────────────────────
        // Gameplay Events (from SharedEvents.cs)
        // ────────────────────────────────────────────────────────────────────────────────────────────

        /// <summary>
        /// Call from GameplaySystem.OnRunStart.
        /// </summary>
        public void LogRunStarted(string characterId, string boardId, uint seed)
        {
            if (_analytics == null)
                return;

            _analytics.LogEvent("run_started", new Dictionary<string, object>
            {
                { "character_id", characterId },
                { "board_id", boardId },
                { "seed", seed },
                { "timestamp_utc", DateTime.UtcNow.Ticks },
            });

            Log.Info("[Analytics] run_started");
        }

        /// <summary>
        /// Call from GameplaySystem.OnRunEnd.
        /// </summary>
        public void LogRunEnded(float distance, int coins, int comboMax, int durationSeconds, bool completed)
        {
            if (_analytics == null)
                return;

            _analytics.LogEvent("run_ended", new Dictionary<string, object>
            {
                { "distance_m", Mathf.RoundToInt(distance) },
                { "coins_collected", coins },
                { "combo_max", comboMax },
                { "duration_seconds", durationSeconds },
                { "completed", completed },
                { "timestamp_utc", DateTime.UtcNow.Ticks },
            });

            Log.Info($"[Analytics] run_ended: {distance:F0}m, {coins} coins");
        }

        /// <summary>
        /// Call from GameplaySystem.OnRunCrashed.
        /// </summary>
        public void LogRunCrashed(float distanceAtCrash, string obstacleId)
        {
            if (_analytics == null)
                return;

            _analytics.LogEvent("run_crashed", new Dictionary<string, object>
            {
                { "distance_at_crash_m", Mathf.RoundToInt(distanceAtCrash) },
                { "obstacle_id", obstacleId ?? "unknown" },
                { "platform", Application.platform.ToString() },
                { "timestamp_utc", DateTime.UtcNow.Ticks },
            });

            Log.Info($"[Analytics] run_crashed at {distanceAtCrash:F0}m");
        }

        /// <summary>
        /// Call from ContinueSystem.OnContinueUsed.
        /// </summary>
        public void LogContinueUsed(int costKeys, float runDistance, float finalDistance)
        {
            if (_analytics == null)
                return;

            _analytics.LogEvent("continue_used", new Dictionary<string, object>
            {
                { "cost_keys", costKeys },
                { "run_distance_m", Mathf.RoundToInt(runDistance) },
                { "final_distance_m", Mathf.RoundToInt(finalDistance) },
                { "timestamp_utc", DateTime.UtcNow.Ticks },
            });

            Log.Info($"[Analytics] continue_used: {costKeys} keys");
        }

        // ────────────────────────────────────────────────────────────────────────────────────────────
        // Settings Events
        // ────────────────────────────────────────────────────────────────────────────────────────────

        /// <summary>Call when settings change.</summary>
        public void LogSettingsChanged(string settingName, object oldValue, object newValue)
        {
            if (_analytics == null)
                return;

            _analytics.LogEvent("settings_changed", new Dictionary<string, object>
            {
                { "setting_name", settingName },
                { "old_value", oldValue?.ToString() ?? "null" },
                { "new_value", newValue?.ToString() ?? "null" },
                { "timestamp_utc", DateTime.UtcNow.Ticks },
            });

            Log.Info($"[Analytics] settings_changed: {settingName}");
        }

        /// <summary>Call when language changes.</summary>
        public void LogLanguageChanged(string localeCode)
        {
            if (_analytics == null)
                return;

            _analytics.LogEvent("language_changed", new Dictionary<string, object>
            {
                { "locale_code", localeCode },
                { "timestamp_utc", DateTime.UtcNow.Ticks },
            });

            Log.Info($"[Analytics] language_changed: {localeCode}");
        }

        // ────────────────────────────────────────────────────────────────────────────────────────────
        // Economy Events
        // ────────────────────────────────────────────────────────────────────────────────────────────

        /// <summary>Call when character is unlocked.</summary>
        public void LogCharacterUnlocked(string characterId, string unlockMethod, int cost)
        {
            if (_analytics == null)
                return;

            _analytics.LogEvent("character_unlocked", new Dictionary<string, object>
            {
                { "character_id", characterId },
                { "unlock_method", unlockMethod }, // "coins", "keys", "event"
                { "cost", cost },
                { "timestamp_utc", DateTime.UtcNow.Ticks },
            });

            Log.Info($"[Analytics] character_unlocked: {characterId}");
        }

        /// <summary>Call when cosmetic is purchased.</summary>
        public void LogCosmeticPurchased(string cosmeticId, string cosmeticType, string costCurrency, int costAmount, bool isFirstPurchase)
        {
            if (_analytics == null)
                return;

            _analytics.LogEvent("cosmetic_purchased", new Dictionary<string, object>
            {
                { "cosmetic_id", cosmeticId },
                { "cosmetic_type", cosmeticType }, // "outfit", "board", "trail"
                { "cost_currency", costCurrency },
                { "cost_amount", costAmount },
                { "is_first_purchase", isFirstPurchase },
                { "timestamp_utc", DateTime.UtcNow.Ticks },
            });

            Log.Info($"[Analytics] cosmetic_purchased: {cosmeticId}");
        }

        /// <summary>Call when currency is earned.</summary>
        public void LogCurrencyEarned(string currencyType, int amount, string sourceEventType, float multiplierApplied = 1.0f)
        {
            if (_analytics == null)
                return;

            _analytics.LogEvent("currency_earned", new Dictionary<string, object>
            {
                { "currency_type", currencyType }, // "coins", "keys"
                { "amount", amount },
                { "source_event_type", sourceEventType }, // "mission", "daily", "run"
                { "multiplier_applied", multiplierApplied },
                { "timestamp_utc", DateTime.UtcNow.Ticks },
            });

            Log.Info($"[Analytics] currency_earned: {amount} {currencyType}");
        }

        // ────────────────────────────────────────────────────────────────────────────────────────────
        // Singleton Access
        // ────────────────────────────────────────────────────────────────────────────────────────────

        private static AnalyticsEventDispatcher _instance;

        /// <summary>Get or create singleton instance.</summary>
        public static AnalyticsEventDispatcher Instance
        {
            get
            {
                if (_instance == null)
                {
                    var go = new GameObject("AnalyticsEventDispatcher");
                    _instance = go.AddComponent<AnalyticsEventDispatcher>();
                    DontDestroyOnLoad(go);
                }
                return _instance;
            }
        }
    }
}

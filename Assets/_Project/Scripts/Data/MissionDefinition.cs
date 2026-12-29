using System;
using System.Collections.Generic;

namespace Suffer.Data
{
    /// <summary>
    /// Task type for missions; determines what player action satisfies progress.
    /// </summary>
    public enum MissionTaskType
    {
        RunDistance,      // "Run 500m"
        CoinCollect,      // "Collect 100 coins"
        ComboStreak,      // "Hit 10-combo streak"
        PowerUpUse,       // "Use power-up 5 times"
        CharacterUse,     // "Use Rogue 3 times"
    }

    /// <summary>
    /// Mission difficulty tier; affects reward and player perception.
    /// </summary>
    public enum MissionDifficulty
    {
        Easy,    // Easy tasks, low reward
        Normal,  // Standard difficulty
        Hard,    // Challenging, higher reward
    }

    /// <summary>
    /// Mission definition from catalog.
    /// Immutable data; instances are shared across game lifetime.
    /// </summary>
    [Serializable]
    public class MissionDefinition
    {
        public string MissionId;                    // "mission_daily_001" - unique ID
        public string TitleKey;                     // Loc key for display title
        public string DescriptionKey;              // Loc key for full description
        public MissionTaskType TaskType;           // What action completes this
        public float TaskTarget;                   // Target value (500 = 500m, 100 = 100 coins)
        public MissionDifficulty Difficulty;      // Easy/Normal/Hard
        public int RewardCoins;                   // Coins awarded on completion
        public int RewardKeys;                    // Keys awarded (usually 0, reserved for special)
        public float TimeLimitHours;              // 0 = no limit, 24 = resets daily
        public bool IsRepeatable;                 // Can be offered again after reset
    }

    /// <summary>
    /// Runtime state of a single mission instance.
    /// Mutable; persisted in save slice.
    /// </summary>
    [Serializable]
    public class MissionState
    {
        public string MissionId;                  // Reference to definition
        public float Progress;                    // 0.0 to 1.0; 1.0 = complete
        public bool IsCompleted;                  // Player hit target once
        public bool IsClaimed;                    // Player claimed reward
        public long StartTimeUtcTicks;            // When this mission became active
        public long CompleteTimeUtcTicks;         // When player completed it
        public int AttemptCount;                  // How many runs this mission was active for
    }

    /// <summary>
    /// Event definition from catalog.
    /// </summary>
    public enum EventType
    {
        Seasonal,     // 3-month event (Spring, Summer, Fall, Winter)
        Special,      // 2-week limited event
        Challenge,    // 7-day leaderboard sprint
    }

    [Serializable]
    public class EventDefinition
    {
        public string EventId;                     // "event_summer_2026"
        public string TitleKey;
        public string DescriptionKey;
        public EventType Type;
        public long StartTimeUtcTicks;
        public long EndTimeUtcTicks;
        public string ThemeColorHex;              // "#FF6B35" for visual theming
        public int MaxRewardCoins;                // Total potential earnings
        public List<string> EventMissionIds;      // Associated mission IDs
        public string LeaderboardId;              // Play Games leaderboard ID (M5+)
    }

    /// <summary>
    /// Single tier in daily reward wheel.
    /// </summary>
    [Serializable]
    public class DailyRewardTier
    {
        public int DayNumber;                      // 1-7
        public int RewardCoins;
        public int RewardKeys;
        public string RewardId;                    // Optional cosmetic ID for special days
    }

    /// <summary>
    /// Daily reward definition (7-day cycle).
    /// Shared catalog data.
    /// </summary>
    [Serializable]
    public class DailyRewardDefinition
    {
        public List<DailyRewardTier> RewardWheel;  // 7-day cycle
        public int StreakResetDays;                // 3 = streak resets after 3 days missed
        public float BonusMultiplierPerDay;        // 1.1 = 10% per consecutive day
    }

    /// <summary>
    /// Runtime state for daily reward tracking.
    /// Persisted in save slice.
    /// </summary>
    [Serializable]
    public class DailyRewardState
    {
        public int CurrentDayNumber;              // 1-7
        public int StreakDays;                    // Consecutive day cycles completed
        public long LastClaimTimeUtcTicks;        // UTC time of last claim
        public bool HasClaimedToday;              // Already claimed in current day?
        public int TotalClaimed;                  // Lifetime counter for display
    }
}

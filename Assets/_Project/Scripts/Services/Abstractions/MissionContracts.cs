using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Suffer.Data;

namespace Suffer.Services
{
    // ── Events ───────────────────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Fired when a mission completes (hits 100% progress).
    /// </summary>
    public struct MissionCompletedEvent
    {
        public string MissionId;
        public MissionDefinition Definition;
        public long CompletedAtUtcTicks;
    }

    /// <summary>
    /// Fired when player claims a completed mission reward.
    /// </summary>
    public struct MissionClaimedEvent
    {
        public string MissionId;
        public int CoinsEarned;
        public int KeysEarned;
        public int BonusPercent;
        public long ClaimedAtUtcTicks;
    }

    // ── Contracts ────────────────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Mission progression service (M4+).
    /// Owns the active mission set, tracks progress, generates rewards.
    /// 
    /// Lifecycle:
    /// 1. BootAsync() — load catalog from definitions + load save state
    /// 2. GetActiveMissions() — query at any time
    /// 3. UpdateMissionProgress() — called from gameplay system on run end
    /// 4. GetCompletionBonus() — query multiplier for reward calculation
    /// 5. ClaimMission() — player taps claim button
    /// 6. CheckRefresh() / RefreshMissionsAsync() — daily reset
    /// </summary>
    public interface IMissionService
    {
        // ── State Queries ────────────────────────────────────────────────────────────

        /// <summary>Returns the 3 currently active missions (read-only).</summary>
        IReadOnlyList<MissionState> GetActiveMissions();

        /// <summary>Completion bonus as a percentage (10, 20, 30, etc.).</summary>
        int GetCompletionBonus();

        /// <summary>Time remaining until next auto-refresh (or 0 if should refresh now).</summary>
        TimeSpan GetTimeUntilRefresh();

        // ── Progress Tracking ────────────────────────────────────────────────────────

        /// <summary>
        /// Update progress on a single mission.
        /// Progress is clamped to [0, 1].
        /// If progress hits 1.0, fires MissionCompletedEvent.
        /// Non-blocking; completion detection is synchronous.
        /// </summary>
        void UpdateMissionProgress(string missionId, float delta);

        /// <summary>
        /// Complete a mission immediately (used for testing or force-complete).
        /// Fires MissionCompletedEvent if not already completed.
        /// </summary>
        void CompleteMission(string missionId);

        /// <summary>
        /// Claim a completed mission reward.
        /// Fires MissionClaimedEvent.
        /// No-op if mission not completed or already claimed.
        /// </summary>
        void ClaimMission(string missionId);

        // ── Refresh ──────────────────────────────────────────────────────────────────

        /// <summary>Check if missions should auto-refresh (24h elapsed).</summary>
        bool ShouldRefresh();

        /// <summary>Synchronously refresh mission set (pick 3 new from pool, one per difficulty).</summary>
        void RefreshMissions();

        /// <summary>Async version; waits for save to persist new set.</summary>
        Task RefreshMissionsAsync();

        // ── Definition Access ────────────────────────────────────────────────────────

        /// <summary>Get a mission definition by ID (or null if not found).</summary>
        MissionDefinition GetDefinition(string missionId);

        // ── Events ───────────────────────────────────────────────────────────────────

        event Action<MissionCompletedEvent> OnMissionCompleted;
        event Action<MissionClaimedEvent> OnMissionClaimed;
    }

    /// <summary>
    /// Event service (M4+).
    /// Owns the event catalog and checks which events are currently active.
    /// 
    /// Lifecycle:
    /// 1. BootAsync() — load catalog from definitions
    /// 2. GetActiveEvents() — query at any time (checks UTC time)
    /// 3. GetEventMissions(eventId) — query missions in an event
    /// </summary>
    public interface IEventService
    {
        /// <summary>Returns events currently active (by UTC time).</summary>
        IReadOnlyList<EventDefinition> GetActiveEvents();

        /// <summary>Check if a specific event is active.</summary>
        bool IsEventActive(string eventId);

        /// <summary>Get all missions associated with an event.</summary>
        IReadOnlyList<MissionDefinition> GetEventMissions(string eventId);

        /// <summary>Get an event definition by ID (or null).</summary>
        EventDefinition GetDefinition(string eventId);
    }

    /// <summary>
    /// Daily reward service (M4+).
    /// Owns the daily reward cycle, streak tracking, and claim logic.
    /// 
    /// Lifecycle:
    /// 1. BootAsync() — load catalog + load save state
    /// 2. GetState() — query current day, streak, etc.
    /// 3. GetCurrentReward() — query today's reward
    /// 4. CanClaimToday() — check if button should be enabled
    /// 5. ClaimReward() — player taps claim
    /// </summary>
    public interface IDailyRewardService
    {
        /// <summary>Get current reward state (day, streak, etc.).</summary>
        DailyRewardState GetState();

        /// <summary>Get the reward tier for the current day number.</summary>
        DailyRewardTier GetCurrentReward();

        /// <summary>Check if player can claim today (time-gated to 20h after last claim).</summary>
        bool CanClaimToday();

        /// <summary>Time remaining until next claim is available (TimeSpan.Zero if can claim now).</summary>
        TimeSpan GetTimeUntilNextClaim();

        /// <summary>Number of days until streak resets if player doesn't claim.</summary>
        int GetStreakDaysRemaining();

        /// <summary>Claim today's reward and increment to next day.</summary>
        void ClaimReward();

        // ── Events ───────────────────────────────────────────────────────────────────

        event Action<DailyRewardClaimedEvent> OnDailyRewardClaimed;
    }

    /// <summary>
    /// Fired when player claims a daily reward.
    /// </summary>
    public struct DailyRewardClaimedEvent
    {
        public int Coins;
        public int Keys;
        public int DayNumber;
        public int StreakDays;
        public long ClaimedAtUtcTicks;
    }
}

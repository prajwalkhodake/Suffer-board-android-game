using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Suffer.Services
{
    // ── Analytics ────────────────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Analytics service for Firebase Analytics integration.
    /// Events are queued if offline and flushed on reconnect.
    /// </summary>
    public interface IAnalyticsService
    {
        /// <summary>Log a named event with optional parameters (non-blocking).</summary>
        void LogEvent(string eventName, Dictionary<string, object> parameters = null);

        /// <summary>Set the user ID for funnel tracking (usually Play Games ID).</summary>
        void SetUserId(string userId);

        /// <summary>Set a user property (persisted across sessions).</summary>
        void SetUserProperty(string key, string value);

        /// <summary>Mark start of user session (called on app open).</summary>
        void StartSession();

        /// <summary>Mark end of user session (called on app close).</summary>
        void EndSession();

        /// <summary>Explicitly flush queued events to Firebase (optional).</summary>
        Task FlushAsync();
    }

    // ── Crash Reporting ──────────────────────────────────────────────────────────────────────────────

    public enum LogSeverity
    {
        Info,
        Warning,
        Error,
    }

    /// <summary>
    /// Crash reporting service for Firebase Crashlytics integration.
    /// All exceptions are logged with stack trace and custom context.
    /// </summary>
    public interface ICrashReportingService
    {
        /// <summary>Log an exception with optional context (non-blocking).</summary>
        void LogException(Exception exception, string context = null);

        /// <summary>Log a message at specified severity (non-blocking).</summary>
        void LogMessage(string message, LogSeverity severity);

        /// <summary>Set a custom key-value pair that appears in crash reports.</summary>
        void SetCustomKey(string key, string value);

        /// <summary>Clear all custom keys (usually on new session).</summary>
        void ClearCustomKeys();
    }

    // ── Remote Config ────────────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Remote configuration service for Firebase Remote Config integration.
    /// Provides live feature flags, mission pools, and event definitions without rebuild.
    /// </summary>
    public interface IRemoteConfigService
    {
        /// <summary>Get a config value; returns default if not found or network unavailable.</summary>
        T GetValue<T>(string key, T defaultValue);

        /// <summary>Check if a key exists in Remote Config.</summary>
        bool HasKey(string key);

        /// <summary>Manually refresh Remote Config from Firebase (or auto-refresh on boot).</summary>
        Task<bool> RefreshAsync();

        /// <summary>Get the time since last successful refresh.</summary>
        TimeSpan TimeSinceLastRefresh { get; }

        /// <summary>Subscribe to changes on a specific key; returns disposable for unsubscribe.</summary>
        IDisposable Subscribe(string key, Action<object> onChanged);

        /// <summary>Get all keys in current Remote Config.</summary>
        IReadOnlyList<string> GetAllKeys();
    }

    // ── Cloud Save Sync ──────────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Cloud save service for Firebase Firestore integration.
    /// Provides multi-device consistency and conflict resolution.
    /// </summary>
    public interface ICloudSaveService
    {
        /// <summary>Upload local save to cloud (non-blocking, returns immediately).</summary>
        Task<Result<SaveSnapshot>> UploadAsync(SaveSnapshot local);

        /// <summary>Download latest save from cloud.</summary>
        Task<Result<SaveSnapshot>> DownloadAsync();

        /// <summary>Resolve conflict between local and remote saves (called if versions differ).</summary>
        Task<Result<SaveSnapshot>> ResolveConflictAsync(SaveSnapshot local, SaveSnapshot remote);

        /// <summary>Check if cloud save is newer than local (by timestamp).</summary>
        bool IsCloudNewer(SaveSnapshot local, SaveSnapshot remote);

        /// <summary>Get the last successful sync timestamp (UTC).</summary>
        DateTime LastSyncUtc { get; }

        /// <summary>Check if currently synced (cloud and local in sync).</summary>
        bool IsSynced { get; }
    }

    // ── Play Games ───────────────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Leaderboard result row from Play Games.
    /// </summary>
    public struct LeaderboardRow
    {
        public string PlayerId;
        public string PlayerName;
        public long Score;
        public int Rank;
        public long ScoreTimeMs;
    }

    /// <summary>
    /// Snapshot of leaderboard state from Play Games.
    /// </summary>
    public struct LeaderboardSnapshot
    {
        public string LeaderboardId;
        public List<LeaderboardRow> Rows;
        public long PlayerScore;
        public int PlayerRank;
        public int TotalPlayers;
    }

    /// <summary>
    /// Play Games Services integration.
    /// Provides authentication, leaderboards, and achievements.
    /// </summary>
    public interface IPlayGamesService
    {
        // ── Authentication ──────────────────────────────────────────────────────────────

        /// <summary>Initiate Google Play Games sign-in.</summary>
        Task<Result<bool>> SignInAsync();

        /// <summary>Sign out from Play Games.</summary>
        Task SignOutAsync();

        /// <summary>Check if currently signed in.</summary>
        bool IsSignedIn { get; }

        /// <summary>Get the current player ID (or empty if not signed in).</summary>
        string PlayerId { get; }

        /// <summary>Get the current player name (or empty if not signed in).</summary>
        string PlayerName { get; }

        // ── Leaderboards ────────────────────────────────────────────────────────────────

        /// <summary>Submit a score to a leaderboard (async, non-blocking).</summary>
        Task<Result<bool>> SubmitScoreAsync(string leaderboardId, long score);

        /// <summary>Fetch leaderboard data (top N players + current player's rank).</summary>
        Task<Result<LeaderboardSnapshot>> FetchLeaderboardAsync(string leaderboardId, int resultCount = 25);

        // ── Achievements ────────────────────────────────────────────────────────────────

        /// <summary>Unlock an achievement (non-blocking).</summary>
        Task<Result<bool>> UnlockAchievementAsync(string achievementId);

        /// <summary>Increment an incremental achievement by points (non-blocking).</summary>
        Task<Result<bool>> IncrementAchievementAsync(string achievementId, int points);
    }

    // ── Convenience Types ────────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Generic result type for async operations (success + error info).
    /// </summary>
    public struct Result<T>
    {
        public bool IsSuccess { get; private set; }
        public T Value { get; private set; }
        public string ErrorMessage { get; private set; }

        public static Result<T> Ok(T value) => new Result<T> { IsSuccess = true, Value = value };
        public static Result<T> Fail(string error) => new Result<T> { IsSuccess = false, ErrorMessage = error };

        public override string ToString() => IsSuccess ? $"Ok({Value})" : $"Fail({ErrorMessage})";
    }
}

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Skyrift.Core;
using Skyrift.Data;

namespace Skyrift.Services.Abstractions
{
    /// <summary>Crash/exception sink (TECH_DOC §4.17). Disabled until analytics consent resolves.</summary>
    public interface ICrashReportingService
    {
        void LogException(Exception exception, string context = null);
        void SetCustomKey(string key, string value);
        void SetEnabled(bool enabled);
    }

    /// <summary>Anonymous-first identity (TECH_DOC §4.17). Sign-in is optional and never blocks play.</summary>
    public interface IAuthService
    {
        string UserId { get; }
        bool IsSignedIn { get; }
        Task<Result> SignInAnonymouslyAsync(CancellationToken ct);
        Task<Result> LinkAccountAsync(string provider, CancellationToken ct);
    }

    /// <summary>Cloud copy of a save document and its conflict-resolution metadata (TECH_DOC §4.17.1).</summary>
    public sealed class CloudSaveRecord
    {
        public string PayloadJson;
        public int SchemaVersion;
        public long Revision;
        public long UpdatedAtUtcTicks;
        public string DeviceIdHash;
    }

    public interface ICloudSaveService
    {
        bool IsAvailable { get; }
        Task<Result<CloudSaveRecord>> PullAsync(CancellationToken ct);
        Task<Result> PushAsync(SaveSnapshot snapshot, CancellationToken ct);
        Task<Result> DeleteAsync(CancellationToken ct);
    }

    /// <summary>Where an ad can appear (TECH_DOC §6.5, §9).</summary>
    public enum AdPlacement
    {
        RewardedContinue = 0,
        RewardedDoubleCoins,
        RewardedDailyGift,
        RewardedShopOffer,
        Interstitial,
        Banner
    }

    /// <summary>
    /// Ad mediation seam (TECH_DOC §4.17, §6.5). Rewarded rewards are only ever granted after the SDK reward
    /// callback; interstitial placement goes through the frequency policy before this is called.
    /// </summary>
    public interface IAdsService
    {
        bool IsReady(AdPlacement placement);

        /// <summary>Shows a rewarded ad. Completes Ok only when the reward callback fired.</summary>
        Task<Result> ShowRewardedAsync(AdPlacement placement, CancellationToken ct);

        /// <summary>Shows an interstitial. Callers must have checked frequency caps first.</summary>
        Task<Result> ShowInterstitialAsync(CancellationToken ct);

        void SetBannerVisible(bool visible);
    }

    public sealed class IapProductInfo
    {
        public string ProductId;
        public string DisplayName;
        public decimal Price;
        public string CurrencyCode;
        public bool Available;
    }

    public sealed class IapPurchase
    {
        public string ProductId;
        public string TransactionId;
        public string Receipt;
    }

    /// <summary>Store purchase seam (TECH_DOC §4.17, §6.4). Idempotency by transaction id is the shop's job.</summary>
    public interface IIapService
    {
        bool IsAvailable { get; }
        IReadOnlyList<IapProductInfo> Products { get; }
        Task<Result<IapPurchase>> PurchaseAsync(string productId, CancellationToken ct);
        Task<Result> RestoreAsync(CancellationToken ct);
    }

    public readonly struct LeaderboardEntry
    {
        public readonly int Rank;
        public readonly string DisplayName;
        public readonly long Score;
        public readonly bool IsPlayer;

        public LeaderboardEntry(int rank, string displayName, long score, bool isPlayer)
        {
            Rank = rank;
            DisplayName = displayName ?? string.Empty;
            Score = score;
            IsPlayer = isPlayer;
        }
    }

    /// <summary>Play Games platform seam (TECH_DOC §4.17). The M3 stub is a local offline board.</summary>
    public interface IPlayGamesService
    {
        bool IsSignedIn { get; }
        Task<Result> SignInAsync(CancellationToken ct);
        Task<Result> UnlockAchievementAsync(string achievementId, CancellationToken ct);
        Task<Result> SubmitScoreAsync(string leaderboardId, long score, CancellationToken ct);
        Task<Result<IReadOnlyList<LeaderboardEntry>>> GetLeaderboardAsync(string leaderboardId, int maxEntries, CancellationToken ct);
    }

    public enum HapticCue
    {
        Light = 0,
        Medium,
        Heavy,
        Success,
        Failure
    }

    /// <summary>Short haptic cues; respects the accessibility toggle (TECH_DOC §4.17, §4.19).</summary>
    public interface IHapticsService
    {
        bool Enabled { get; set; }
        void Play(HapticCue cue);
    }

    /// <summary>UMP/GDPR consent seam (TECH_DOC §4.17). Must resolve before ads or analytics identity.</summary>
    public interface IConsentService
    {
        bool IsResolved { get; }
        bool IsChildSafe { get; }
        bool AnalyticsAllowed { get; }
        bool AdsPersonalizationAllowed { get; }
        Task<Result> ResolveAsync(CancellationToken ct);
        Task<Result> ShowPrivacyOptionsAsync(CancellationToken ct);
    }

    public interface INotificationService
    {
        bool IsOptedIn { get; }
        Task<Result> ScheduleDailyReminderAsync(int hourUtc, CancellationToken ct);
        void CancelAll();
    }

    /// <summary>Optional adapter initialisation hook (TECH_DOC §4.17 extension point).</summary>
    public interface IServiceAdapter
    {
        string Name { get; }
        Task<Result> InitializeAsync(CancellationToken ct);
    }
}

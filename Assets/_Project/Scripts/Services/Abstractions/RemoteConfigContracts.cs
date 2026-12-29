using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Skyrift.Core;

namespace Skyrift.Services.Abstractions
{
    /// <summary>Where the current Remote Config value came from (TECH_DOC §4.16).</summary>
    public enum RemoteConfigSource
    {
        Default = 0,
        Cached,
        Network
    }

    /// <summary>
    /// Typed Remote Config key (TECH_DOC §4.16, §9). Declared once in <see cref="RemoteConfigKeys"/>; the
    /// default and safe range travel with the key so a read can never be unclamped.
    /// </summary>
    public readonly struct RemoteConfigKey<T>
    {
        public readonly string Key;
        public readonly T DefaultValue;
        public readonly bool HasRange;
        public readonly double Min;
        public readonly double Max;

        public RemoteConfigKey(string key, T defaultValue)
        {
            Key = key ?? throw new ArgumentNullException(nameof(key));
            DefaultValue = defaultValue;
            HasRange = false;
            Min = 0d;
            Max = 0d;
        }

        public RemoteConfigKey(string key, T defaultValue, double min, double max)
        {
            Key = key ?? throw new ArgumentNullException(nameof(key));
            DefaultValue = defaultValue;
            HasRange = true;
            Min = min;
            Max = max;
        }
    }

    /// <summary>
    /// The single declaration of every Remote Config key (TECH_DOC §9). Adding a key is one field here,
    /// one default row in the <c>RemoteConfigDefaults</c> asset and one read at the consumer.
    /// </summary>
    public static class RemoteConfigKeys
    {
        // Flags
        public static readonly RemoteConfigKey<bool> FlagAds = new RemoteConfigKey<bool>("flag.ads", true);
        public static readonly RemoteConfigKey<bool> FlagIap = new RemoteConfigKey<bool>("flag.iap", true);
        public static readonly RemoteConfigKey<bool> FlagCloudSave = new RemoteConfigKey<bool>("flag.cloud_save", true);
        public static readonly RemoteConfigKey<bool> FlagEvents = new RemoteConfigKey<bool>("flag.events", true);
        public static readonly RemoteConfigKey<bool> FlagLeaderboards = new RemoteConfigKey<bool>("flag.leaderboards", true);
        public static readonly RemoteConfigKey<bool> FlagTutorial = new RemoteConfigKey<bool>("flag.tutorial", true);
        public static readonly RemoteConfigKey<bool> FlagChildSafe = new RemoteConfigKey<bool>("flag.child_safe", false);
        public static readonly RemoteConfigKey<bool> FlagMaintenance = new RemoteConfigKey<bool>("flag.maintenance", false);

        // Balance
        public static readonly RemoteConfigKey<float> BalanceSpeedScale = new RemoteConfigKey<float>("balance.speed_scale", 1f, 0.5, 1.5);
        public static readonly RemoteConfigKey<float> BalanceSpeedCapScale = new RemoteConfigKey<float>("balance.speed_cap_scale", 1f, 0.5, 1.5);
        public static readonly RemoteConfigKey<float> BalanceDifficultyScale = new RemoteConfigKey<float>("balance.difficulty_scale", 1f, 0.5, 2.0);
        public static readonly RemoteConfigKey<float> BalanceScoreMultiplierBase = new RemoteConfigKey<float>("balance.score_multiplier_base", 1f, 1.0, 5.0);
        public static readonly RemoteConfigKey<float> BalanceCoinValueScale = new RemoteConfigKey<float>("balance.coin_value_scale", 1f, 0.5, 2.0);
        public static readonly RemoteConfigKey<float> BalanceContinueKeyCostScale = new RemoteConfigKey<float>("balance.continue_key_cost_scale", 1f, 0.5, 2.0);
        public static readonly RemoteConfigKey<float> BalanceRewardScale = new RemoteConfigKey<float>("balance.reward_scale", 1f, 0.5, 2.0);

        // Ads
        public static readonly RemoteConfigKey<int> AdsInterstitialCooldownSeconds = new RemoteConfigKey<int>("ads.interstitial_cooldown_sec", 120, 60, 900);
        public static readonly RemoteConfigKey<int> AdsInterstitialRunsBetween = new RemoteConfigKey<int>("ads.interstitial_runs_between", 3, 2, 20);
        public static readonly RemoteConfigKey<int> AdsInterstitialSessionCap = new RemoteConfigKey<int>("ads.interstitial_session_cap", 4, 0, 10);
        public static readonly RemoteConfigKey<bool> AdsBannerEnabled = new RemoteConfigKey<bool>("ads.banner_enabled", true);
        public static readonly RemoteConfigKey<bool> AdsRewardedContinueEnabled = new RemoteConfigKey<bool>("ads.rewarded_continue_enabled", true);
        public static readonly RemoteConfigKey<bool> AdsRewardedDoubleEnabled = new RemoteConfigKey<bool>("ads.rewarded_double_enabled", true);

        // Shop
        public static readonly RemoteConfigKey<int> ShopDailyDealCount = new RemoteConfigKey<int>("shop.daily_deal_count", 3, 1, 6);
        public static readonly RemoteConfigKey<int> ShopDiscountPercentMax = new RemoteConfigKey<int>("shop.discount_percent_max", 30, 0, 90);

        // Events / world / missions
        public static readonly RemoteConfigKey<string> EventActiveId = new RemoteConfigKey<string>("event.active_id", string.Empty);
        public static readonly RemoteConfigKey<string> EventScheduleJson = new RemoteConfigKey<string>("event.schedule_json", "[]");
        public static readonly RemoteConfigKey<string> WorldActiveId = new RemoteConfigKey<string>("world.active_id", string.Empty);
        public static readonly RemoteConfigKey<int> MissionSetSize = new RemoteConfigKey<int>("mission.set_size", 3, 2, 5);
        public static readonly RemoteConfigKey<float> MissionMultiplierStep = new RemoteConfigKey<float>("mission.multiplier_step", 0.25f, 0.0, 1.0);

        // Feature / performance / live-ops
        public static readonly RemoteConfigKey<bool> TutorialForceShow = new RemoteConfigKey<bool>("tutorial.force_show", false);
        public static readonly RemoteConfigKey<int> PerfForceQuality = new RemoteConfigKey<int>("perf.force_quality", 0, 0, 3);
        public static readonly RemoteConfigKey<int> PerfTargetFps = new RemoteConfigKey<int>("perf.target_fps", 60, 30, 120);
        public static readonly RemoteConfigKey<int> LiveFocus = new RemoteConfigKey<int>("live.focus", 0, 0, 2);
        public static readonly RemoteConfigKey<string> LiveAbGroup = new RemoteConfigKey<string>("live.ab_group", string.Empty);

        /// <summary>All declared keys, in registry order. Used by tests to assert parity with defaults.</summary>
        public static readonly string[] AllKeyNames =
        {
            "flag.ads", "flag.iap", "flag.cloud_save", "flag.events", "flag.leaderboards", "flag.tutorial",
            "flag.child_safe", "flag.maintenance",
            "balance.speed_scale", "balance.speed_cap_scale", "balance.difficulty_scale",
            "balance.score_multiplier_base", "balance.coin_value_scale", "balance.continue_key_cost_scale",
            "balance.reward_scale",
            "ads.interstitial_cooldown_sec", "ads.interstitial_runs_between", "ads.interstitial_session_cap",
            "ads.banner_enabled", "ads.rewarded_continue_enabled", "ads.rewarded_double_enabled",
            "shop.daily_deal_count", "shop.discount_percent_max",
            "event.active_id", "event.schedule_json", "world.active_id",
            "mission.set_size", "mission.multiplier_step", "tutorial.force_show",
            "perf.force_quality", "perf.target_fps", "live.focus", "live.ab_group"
        };
    }

    /// <summary>Feature flags gate every major feature (TECH_DOC §4.16). With all flags off the game boots offline.</summary>
    public enum FeatureFlag
    {
        Ads = 0,
        Iap,
        CloudSave,
        Events,
        Leaderboards,
        Tutorial,
        ChildSafe,
        Maintenance
    }

    /// <summary>
    /// Extension point for overriding a flag per AB group / world without editing the flag registry
    /// (TECH_DOC §4.16). Return null to defer to the Remote Config value.
    /// </summary>
    public interface IGate
    {
        bool? Evaluate(FeatureFlag flag);
    }

    /// <summary>Alias kept for the TECH_DOC §4.16 extension-point name (<c>IFeatureFlag</c>).</summary>
    public interface IFeatureFlag : IGate
    {
    }

    public interface IRemoteConfigService
    {
        T Get<T>(RemoteConfigKey<T> key);
        bool TryGet<T>(RemoteConfigKey<T> key, out T value);
        Task<Result> RefreshAsync(CancellationToken ct);
        RemoteConfigSource Source { get; }
        event Action Refreshed;
    }

    public interface IFeatureFlags
    {
        bool IsEnabled(FeatureFlag flag);
        IReadOnlyList<FeatureFlag> All { get; }
    }

    /// <summary>Network/cache adapter seam for Remote Config (Firebase in M5, in-memory in M3).</summary>
    public interface IRemoteConfigProvider
    {
        Task<Result<IReadOnlyDictionary<string, string>>> FetchAsync(CancellationToken ct);
    }
}

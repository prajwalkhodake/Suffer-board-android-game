using System;
using System.Threading;
using System.Threading.Tasks;
using Skyrift.Core;
using Skyrift.Core.Diagnostics;
using Skyrift.Data;
using Skyrift.Services.Abstractions;
using Skyrift.Services.Config;

namespace Skyrift.Services.Adapters
{
    /// <summary>
    /// Simulated ad mediation (TECH_DOC §4.17, §6.5). Rewarded placements complete with a reward; interstitials
    /// and banners are no-ops that still report analytics. Every placement is gated by the ads feature flag
    /// and the placement's Remote Config key, so a kill-switch works without a build.
    /// </summary>
    public sealed class MockAdsService : IAdsService
    {
        private readonly AdsConfig _config;
        private readonly IRemoteConfigService _configService;
        private readonly IAnalyticsService _analytics;
        private readonly ILog _log;

        public bool BannerVisible { get; private set; }
        public bool AlwaysFailRewarded { get; set; }
        public int ShownCount { get; private set; }

        public MockAdsService(AdsConfig config, IRemoteConfigService configService,
            IAnalyticsService analytics = null, ILog log = null)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _configService = configService;
            _analytics = analytics;
            _log = log;
        }

        public bool IsEnabled
        {
            get
            {
                if (_configService == null) return true;
                return _configService.Get(RemoteConfigKeys.FlagAds);
            }
        }

        public bool IsPlacementAllowed(AdPlacement placement)
        {
            if (!IsEnabled) return false;
            if (_configService == null) return true;

            switch (placement)
            {
                case AdPlacement.RewardedContinue:
                    return _configService.Get(RemoteConfigKeys.AdsRewardedContinueEnabled) && _config.rewardedContinueEnabled;
                case AdPlacement.RewardedDoubleCoins:
                    return _configService.Get(RemoteConfigKeys.AdsRewardedDoubleEnabled) && _config.rewardedDoubleEnabled;
                case AdPlacement.Banner:
                    return _configService.Get(RemoteConfigKeys.AdsBannerEnabled) && _config.bannerEnabled;
                default:
                    return true;
            }
        }

        public bool IsReady(AdPlacement placement) => IsPlacementAllowed(placement);

        public Task<Result> ShowRewardedAsync(AdPlacement placement, CancellationToken ct)
        {
            if (ct.IsCancellationRequested) return Task.FromResult(Result.Fail(ErrorCodes.Cancelled));
            if (!IsPlacementAllowed(placement))
            {
                _analytics?.Track(AnalyticsEvents.AdFailed, AnalyticsParameters.Of(("placement", placement.ToString()), ("reason", "disabled")));
                return Task.FromResult(Result.Fail(ErrorCodes.NotAvailable, "Rewarded placement is disabled."));
            }

            if (AlwaysFailRewarded)
            {
                _analytics?.Track(AnalyticsEvents.AdFailed, AnalyticsParameters.Of(("placement", placement.ToString()), ("reason", "no_fill")));
                _analytics?.Track(AnalyticsEvents.AdRewardDenied, AnalyticsParameters.Of(("placement", placement.ToString())));
                return Task.FromResult(Result.Fail(ErrorCodes.NotAvailable, "No fill."));
            }

            ShownCount++;
            _analytics?.Track(AnalyticsEvents.AdShown, AnalyticsParameters.Of(("placement", placement.ToString()), ("format", "rewarded")));
            _analytics?.Track(AnalyticsEvents.AdRewardGranted, AnalyticsParameters.Of(("placement", placement.ToString())));
            return Task.FromResult(Result.Ok());
        }

        public Task<Result> ShowInterstitialAsync(CancellationToken ct)
        {
            if (ct.IsCancellationRequested) return Task.FromResult(Result.Fail(ErrorCodes.Cancelled));
            if (!IsEnabled)
            {
                _analytics?.Track(AnalyticsEvents.AdFailed, AnalyticsParameters.Of(("placement", "interstitial"), ("reason", "disabled")));
                return Task.FromResult(Result.Fail(ErrorCodes.NotAvailable));
            }

            ShownCount++;
            _analytics?.Track(AnalyticsEvents.AdShown, AnalyticsParameters.Of(("placement", "interstitial"), ("format", "interstitial")));
            return Task.FromResult(Result.Ok());
        }

        public void SetBannerVisible(bool visible)
        {
            BannerVisible = visible && IsPlacementAllowed(AdPlacement.Banner);
        }
    }
}

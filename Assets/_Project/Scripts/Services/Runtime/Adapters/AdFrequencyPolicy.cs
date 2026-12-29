using System;
using Skyrift.Core.Time;
using Skyrift.Data;
using Skyrift.Services.Abstractions;

namespace Skyrift.Services.Adapters
{
    /// <summary>Why an interstitial may or may not show right now (TECH_DOC §6.5, §9).</summary>
    public enum InterstitialDecision
    {
        Allowed = 0,
        Disabled,
        SessionCapReached,
        NotEnoughRuns,
        Cooldown
    }

    /// <summary>
    /// Interstitial cadence check. Interstitials are only ever considered between runs; this policy enforces
    /// the Remote-Config-overridable cap, runs-between and cooldown before <see cref="IAdsService"/> is called.
    /// </summary>
    public sealed class AdFrequencyPolicy
    {
        private readonly AdsConfig _config;
        private readonly IRemoteConfigService _remote;
        private readonly IClock _clock;

        private double _lastShownSeconds;
        private bool _hasShown;

        public int SessionShown { get; private set; }
        public int RunsSinceLast { get; private set; }
        public int RunsBetween => Math.Max(1, _remote != null ? _remote.Get(RemoteConfigKeys.AdsInterstitialRunsBetween) : _config.interstitialRunsBetween);
        public int SessionCap => Math.Max(0, _remote != null ? _remote.Get(RemoteConfigKeys.AdsInterstitialSessionCap) : _config.interstitialSessionCap);
        public int CooldownSeconds => Math.Max(0, _remote != null ? _remote.Get(RemoteConfigKeys.AdsInterstitialCooldownSeconds) : _config.interstitialCooldownSeconds);

        public AdFrequencyPolicy(AdsConfig config, IRemoteConfigService remote, IClock clock)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _remote = remote;
            _clock = clock;
        }

        public void RecordRunCompleted()
        {
            RunsSinceLast++;
        }

        public InterstitialDecision Evaluate()
        {
            if (SessionCap <= 0) return InterstitialDecision.Disabled;
            if (SessionShown >= SessionCap) return InterstitialDecision.SessionCapReached;
            if (RunsSinceLast < RunsBetween) return InterstitialDecision.NotEnoughRuns;
            if (_hasShown && CooldownSeconds > 0 && NowSeconds() - _lastShownSeconds < CooldownSeconds)
                return InterstitialDecision.Cooldown;
            return InterstitialDecision.Allowed;
        }

        public bool TryBeginInterstitial(out InterstitialDecision decision)
        {
            decision = Evaluate();
            return decision == InterstitialDecision.Allowed;
        }

        public void RecordInterstitialShown()
        {
            SessionShown++;
            RunsSinceLast = 0;
            _hasShown = true;
            _lastShownSeconds = NowSeconds();
        }

        public void ResetSession()
        {
            SessionShown = 0;
            RunsSinceLast = 0;
            _hasShown = false;
            _lastShownSeconds = 0d;
        }

        private double NowSeconds()
        {
            return _clock != null ? _clock.NowUtcTicks / (double)TimeSpan.TicksPerSecond : 0d;
        }
    }
}

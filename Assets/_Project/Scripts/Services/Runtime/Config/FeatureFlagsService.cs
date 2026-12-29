using System;
using System.Collections.Generic;
using Skyrift.Services.Abstractions;

namespace Skyrift.Services.Config
{
    /// <summary>
    /// Feature flag facade over Remote Config (TECH_DOC §4.16). Gates are consulted first so an AB/world
    /// override is a registration, not a change to the flag registry. With every flag off the game still
    /// boots: callers treat a disabled flag as "hide / no-op", never as a boot failure.
    /// </summary>
    public sealed class FeatureFlagsService : IFeatureFlags
    {
        private readonly IRemoteConfigService _config;
        private readonly IGate[] _gates;
        private static readonly FeatureFlag[] AllFlags = (FeatureFlag[])Enum.GetValues(typeof(FeatureFlag));

        public FeatureFlagsService(IRemoteConfigService config, IEnumerable<IGate> gates = null)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _gates = gates != null ? new List<IGate>(gates).ToArray() : Array.Empty<IGate>();
        }

        public IReadOnlyList<FeatureFlag> All => AllFlags;

        public bool IsEnabled(FeatureFlag flag)
        {
            for (int i = 0; i < _gates.Length; i++)
            {
                bool? overridden = _gates[i]?.Evaluate(flag);
                if (overridden.HasValue) return overridden.Value;
            }

            return flag switch
            {
                FeatureFlag.Ads => _config.Get(RemoteConfigKeys.FlagAds),
                FeatureFlag.Iap => _config.Get(RemoteConfigKeys.FlagIap),
                FeatureFlag.CloudSave => _config.Get(RemoteConfigKeys.FlagCloudSave),
                FeatureFlag.Events => _config.Get(RemoteConfigKeys.FlagEvents),
                FeatureFlag.Leaderboards => _config.Get(RemoteConfigKeys.FlagLeaderboards),
                FeatureFlag.Tutorial => _config.Get(RemoteConfigKeys.FlagTutorial),
                FeatureFlag.ChildSafe => _config.Get(RemoteConfigKeys.FlagChildSafe),
                FeatureFlag.Maintenance => _config.Get(RemoteConfigKeys.FlagMaintenance),
                _ => false
            };
        }
    }
}

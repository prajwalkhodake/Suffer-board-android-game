using System;
using System.Threading;
using System.Threading.Tasks;
using Skyrift.Core;
using Skyrift.Core.Diagnostics;
using Skyrift.Data;
using Skyrift.Services.Abstractions;

namespace Skyrift.Services.Adapters
{
    /// <summary>
    /// UMP/GDPR consent state backed by the persisted settings slice (TECH_DOC §4.17). Child-safe mode is
    /// driven by Remote Config and always overrides personalization and analytics to "denied".
    /// </summary>
    public sealed class LocalConsentService : IConsentService, IDisposable
    {
        private readonly ISaveService _save;
        private readonly IRemoteConfigService _config;
        private readonly ILog _log;
        private bool _resolved;
        private bool _disposed;

        public bool IsResolved => _resolved;
        public bool IsChildSafe => _config != null && _config.Get(Skyrift.Services.Abstractions.RemoteConfigKeys.FlagChildSafe);
        public bool AnalyticsAllowed => !IsChildSafe && _save.Current.slices.settings.analyticsConsent;
        public bool AdsPersonalizationAllowed => !IsChildSafe && _save.Current.slices.settings.adsPersonalizationConsent;

        public LocalConsentService(ISaveService save, IRemoteConfigService config, ILog log = null)
        {
            _save = save ?? throw new ArgumentNullException(nameof(save));
            _config = config;
            _log = log;
            _save.Loaded += OnSaveLoaded;
        }

        public Task<Result> ResolveAsync(CancellationToken ct)
        {
            if (ct.IsCancellationRequested) return Task.FromResult(Result.Fail(ErrorCodes.Cancelled));
            _resolved = true;
            _log?.Info(LogChannel.Services,
                $"Consent resolved: childSafe={IsChildSafe}, analytics={AnalyticsAllowed}, adsPersonalization={AdsPersonalizationAllowed}.");
            return Task.FromResult(Result.Ok());
        }

        public Task<Result> ShowPrivacyOptionsAsync(CancellationToken ct)
        {
            if (ct.IsCancellationRequested) return Task.FromResult(Result.Fail(ErrorCodes.Cancelled));
            // Local builds have no UMP form: the settings screen is the privacy options surface.
            _resolved = true;
            return Task.FromResult(Result.Ok());
        }

        private void OnSaveLoaded(SaveLoadedEvent evt) => _resolved = true;

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _save.Loaded -= OnSaveLoaded;
        }
    }
}

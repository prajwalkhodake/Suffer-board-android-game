using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Skyrift.Core;
using Skyrift.Core.Diagnostics;
using Skyrift.Data;
using Skyrift.Services.Abstractions;

namespace Skyrift.Services.Config
{
    /// <summary>
    /// Typed, clamped Remote Config registry (TECH_DOC §4.16, §9). Values come from the
    /// <see cref="RemoteConfigDefaults"/> asset first, then from a cached provider, then from the network.
    /// Every read passes through the key's declared range; an out-of-range value is clamped and reported,
    /// never trusted.
    /// </summary>
    public sealed class RemoteConfigService : IRemoteConfigService, IDisposable
    {
        private readonly RemoteConfigDefaults _defaults;
        private readonly IRemoteConfigProvider _provider;
        private readonly IAnalyticsService _analytics;
        private readonly ILog _log;
        private readonly Dictionary<string, string> _values = new Dictionary<string, string>(64, StringComparer.Ordinal);
        private bool _disposed;

        public RemoteConfigSource Source { get; private set; } = RemoteConfigSource.Default;
        public event Action Refreshed;

        public RemoteConfigService(RemoteConfigDefaults defaults, IRemoteConfigProvider provider = null,
            IAnalyticsService analytics = null, ILog log = null)
        {
            _defaults = defaults ?? throw new ArgumentNullException(nameof(defaults));
            _provider = provider;
            _analytics = analytics;
            _log = log;

            // Asset values are the offline defaults. Keys absent from the asset fall back to the literal on
            // RemoteConfigKey<T> at read time, so a missing row degrades rather than throwing.
            if (_defaults.entries != null)
            {
                for (int i = 0; i < _defaults.entries.Length; i++)
                {
                    RemoteConfigEntry entry = _defaults.entries[i];
                    if (!string.IsNullOrEmpty(entry.key)) _values[entry.key] = entry.value ?? string.Empty;
                }
            }
        }

        /// <summary>Applies a previously cached map; used by the boot step and tests (source = Cached).</summary>
        public void ApplyCached(IReadOnlyDictionary<string, string> cached)
        {
            if (cached == null) return;
            foreach (KeyValuePair<string, string> pair in cached)
            {
                if (!string.IsNullOrEmpty(pair.Key)) _values[pair.Key] = pair.Value ?? string.Empty;
            }
            if (Source == RemoteConfigSource.Default) Source = RemoteConfigSource.Cached;
        }

        public T Get<T>(RemoteConfigKey<T> key)
        {
            return TryGet(key, out T value) ? value : key.DefaultValue;
        }

        public bool TryGet<T>(RemoteConfigKey<T> key, out T value)
        {
            value = key.DefaultValue;
            if (string.IsNullOrEmpty(key.Key) || !_values.TryGetValue(key.Key, out string raw) || raw == null)
                return false;

            if (!TryParse(raw, out T parsed))
                return false;

            if (key.HasRange && (typeof(T) == typeof(float) || typeof(T) == typeof(int)))
            {
                double numeric = Convert.ToDouble(parsed, CultureInfo.InvariantCulture);
                if (numeric < key.Min || numeric > key.Max)
                {
                    double clampedValue = Math.Max(key.Min, Math.Min(key.Max, numeric));
                    bool isInt = typeof(T) == typeof(int);
                    if (isInt) clampedValue = Math.Round(clampedValue);
                    parsed = (T)Convert.ChangeType(clampedValue, typeof(T), CultureInfo.InvariantCulture);
                    _log?.Warn(LogChannel.Services,
                        $"Remote Config '{key.Key}'={raw} is outside [{key.Min}, {key.Max}]; clamped to {clampedValue}.");
                    _analytics?.Track("rc_clamped",
                        AnalyticsParameters.Of(("key", key.Key), ("raw", raw), ("min", key.Min), ("max", key.Max)));
                }
            }

            value = parsed;
            return true;
        }

        private static bool TryParse<T>(string raw, out T value)
        {
            value = default;

            if (typeof(T) == typeof(string))
            {
                value = (T)(object)raw;
                return true;
            }

            if (typeof(T) == typeof(bool))
            {
                if (bool.TryParse(raw.Trim(), out bool parsed))
                {
                    value = (T)(object)parsed;
                    return true;
                }
                return false;
            }

            if (typeof(T) == typeof(int))
            {
                if (!int.TryParse(raw.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
                    return false;
                value = (T)(object)parsed;
                return true;
            }

            if (typeof(T) == typeof(float))
            {
                if (!float.TryParse(raw.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed) ||
                    float.IsNaN(parsed) || float.IsInfinity(parsed))
                    return false;
                value = (T)(object)parsed;
                return true;
            }

            return false;
        }

        public async Task<Result> RefreshAsync(CancellationToken ct)
        {
            if (_disposed) return Result.Fail(ErrorCodes.NotAvailable, "RemoteConfigService is disposed.");
            if (ct.IsCancellationRequested) return Result.Fail(ErrorCodes.Cancelled);
            if (_provider == null) return Result.Fail(ErrorCodes.NotAvailable, "No Remote Config provider is configured.");

            Result<IReadOnlyDictionary<string, string>> fetched;
            try
            {
                fetched = await _provider.FetchAsync(ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return Result.Fail(ErrorCodes.Cancelled);
            }
            catch (Exception e)
            {
                _log?.Warn(LogChannel.Services, $"Remote Config refresh threw: {e.GetType().Name}: {e.Message}");
                return Result.Fail(ErrorCodes.SystemError, e.Message);
            }

            if (!fetched.IsSuccess) return fetched.WithoutValue();

            if (fetched.Value != null)
            {
                foreach (KeyValuePair<string, string> pair in fetched.Value)
                {
                    if (!string.IsNullOrEmpty(pair.Key)) _values[pair.Key] = pair.Value ?? string.Empty;
                }
            }

            Source = RemoteConfigSource.Network;
            Refreshed?.Invoke();
            return Result.Ok();
        }

        public void Dispose()
        {
            _disposed = true;
            _values.Clear();
            Refreshed = null;
        }
    }
}

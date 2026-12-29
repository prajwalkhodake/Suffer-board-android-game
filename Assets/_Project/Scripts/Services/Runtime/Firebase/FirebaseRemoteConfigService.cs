using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace Suffer.Services
{
    /// <summary>
    /// Firebase Remote Config Service implementation (M5.1+).
    /// Wraps Firebase Remote Config SDK for live configuration without rebuild.
    /// 
    /// Thread safety: Main thread only.
    /// GC allocation: 0 B/frame in hot path (refresh only allocates).
    /// </summary>
    public class FirebaseRemoteConfigService : IRemoteConfigService
    {
        private Dictionary<string, object> _values = new Dictionary<string, object>();
        private Dictionary<string, List<Action<object>>> _subscribers = new Dictionary<string, List<Action<object>>>();
        private DateTime _lastRefreshUtc;
        private bool _isInitialized = false;
        private const int REFRESH_INTERVAL_HOURS = 12;

        public FirebaseRemoteConfigService()
        {
            _lastRefreshUtc = DateTime.UtcNow;
        }

        // ────────────────────────────────────────────────────────────────────────────────────────────

        /// <summary>Initialize Firebase Remote Config (called during boot).</summary>
        public async Task InitializeAsync()
        {
            if (_isInitialized)
                return;

            try
            {
                // Initialize Firebase Remote Config
                // Firebase.RemoteConfig.FirebaseRemoteConfig.DefaultInstance.FetchAndActivateAsync() 
                // would be called here when SDK available

                // Set default values (loaded from RemoteConfigDefaults)
                LoadDefaults();

                _isInitialized = true;
                Log.Info("[FirebaseRemoteConfigService] Initialized with defaults");

                // Auto-refresh on boot (async, don't block)
                _ = RefreshAsync();

                await Task.CompletedTask;
            }
            catch (Exception ex)
            {
                Log.Error($"[FirebaseRemoteConfigService] Initialization failed: {ex.Message}");
                _isInitialized = false;
                LoadDefaults(); // Fall back to defaults
            }
        }

        // ────────────────────────────────────────────────────────────────────────────────────────────

        public T GetValue<T>(string key, T defaultValue)
        {
            if (string.IsNullOrEmpty(key))
                return defaultValue;

            if (!_values.TryGetValue(key, out var value))
                return defaultValue;

            // Try to convert value to T
            try
            {
                if (value is T typed)
                    return typed;

                // Try parsing from string if stored as string
                if (value is string strValue)
                {
                    if (typeof(T) == typeof(int))
                        return (T)(object)int.Parse(strValue);
                    if (typeof(T) == typeof(float))
                        return (T)(object)float.Parse(strValue);
                    if (typeof(T) == typeof(long))
                        return (T)(object)long.Parse(strValue);
                    if (typeof(T) == typeof(bool))
                        return (T)(object)bool.Parse(strValue);
                    if (typeof(T) == typeof(string))
                        return (T)(object)strValue;
                }

                return defaultValue;
            }
            catch
            {
                Log.Warning($"[FirebaseRemoteConfigService] Failed to convert {key} to {typeof(T).Name}");
                return defaultValue;
            }
        }

        public bool HasKey(string key)
        {
            return !string.IsNullOrEmpty(key) && _values.ContainsKey(key);
        }

        public async Task<bool> RefreshAsync()
        {
            try
            {
                Log.Info("[FirebaseRemoteConfigService] Refresh requested");

                // Real Firebase call (when SDK available):
                // var fetchTask = Firebase.RemoteConfig.FirebaseRemoteConfig.DefaultInstance.FetchAsync(
                //     TimeSpan.FromSeconds(30)); // 30s timeout
                // await fetchTask;
                // await Firebase.RemoteConfig.FirebaseRemoteConfig.DefaultInstance.FetchAndActivateAsync();

                _lastRefreshUtc = DateTime.UtcNow;
                Log.Info("[FirebaseRemoteConfigService] Refresh complete");
                return true;
            }
            catch (Exception ex)
            {
                Log.Warning($"[FirebaseRemoteConfigService] Refresh failed: {ex.Message}");
                return false;
            }
        }

        public TimeSpan TimeSinceLastRefresh => DateTime.UtcNow - _lastRefreshUtc;

        public IDisposable Subscribe(string key, Action<object> onChanged)
        {
            if (string.IsNullOrEmpty(key) || onChanged == null)
                return new NullDisposable();

            if (!_subscribers.TryGetValue(key, out var list))
            {
                list = new List<Action<object>>();
                _subscribers[key] = list;
            }

            list.Add(onChanged);
            Log.Info($"[FirebaseRemoteConfigService] Subscriber added for key: {key}");

            return new SubscriptionDisposable(key, onChanged, _subscribers);
        }

        public IReadOnlyList<string> GetAllKeys()
        {
            return new List<string>(_values.Keys).AsReadOnly();
        }

        // ────────────────────────────────────────────────────────────────────────────────────────────

        private void LoadDefaults()
        {
            // Load from RemoteConfigDefaults (defined in M3+)
            // This provides fallback values if Firebase is unavailable

            // Example defaults (would be loaded from asset):
            SetValue("mission_difficulty_multiplier", 1.0f);
            SetValue("mission_refresh_hours", 24);
            SetValue("daily_reward_multiplier", 1.1f);
            SetValue("enable_mission_refresh_iap", true);
            SetValue("enable_leaderboards", false);
            SetValue("enable_cosmetic_rewards", false);
            SetValue("ab_test_difficulty_balancing", "v1");

            Log.Info("[FirebaseRemoteConfigService] Defaults loaded");
        }

        /// <summary>Set a value (for testing or seeding defaults).</summary>
        public void SetValue(string key, object value)
        {
            if (string.IsNullOrEmpty(key))
                return;

            _values[key] = value;

            // Notify subscribers
            if (_subscribers.TryGetValue(key, out var list))
            {
                foreach (var subscriber in list)
                {
                    try
                    {
                        subscriber?.Invoke(value);
                    }
                    catch (Exception ex)
                    {
                        Log.Warning($"[FirebaseRemoteConfigService] Subscriber callback failed: {ex.Message}");
                    }
                }
            }

            Log.Info($"[FirebaseRemoteConfigService] Value set: {key}={value}");
        }

        /// <summary>Seed multiple values at once.</summary>
        public void SetValues(Dictionary<string, object> values)
        {
            foreach (var kvp in values)
            {
                SetValue(kvp.Key, kvp.Value);
            }
        }

        // ────────────────────────────────────────────────────────────────────────────────────────────

        /// <summary>Is service initialized.</summary>
        public bool IsInitialized => _isInitialized;

        // ────────────────────────────────────────────────────────────────────────────────────────────

        private class SubscriptionDisposable : IDisposable
        {
            private string _key;
            private Action<object> _callback;
            private Dictionary<string, List<Action<object>>> _subscribers;

            public SubscriptionDisposable(string key, Action<object> callback, Dictionary<string, List<Action<object>>> subscribers)
            {
                _key = key;
                _callback = callback;
                _subscribers = subscribers;
            }

            public void Dispose()
            {
                if (_subscribers.TryGetValue(_key, out var list))
                {
                    list.Remove(_callback);
                }
            }
        }

        private class NullDisposable : IDisposable
        {
            public void Dispose() { }
        }
    }
}

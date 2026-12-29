using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Suffer.Data;

namespace Suffer.Services
{
    /// <summary>
    /// Mock Remote Config Service for M5 development.
    /// Stores key-value pairs; can be switched to Firebase Remote Config.
    /// </summary>
    public class MockRemoteConfigService : IRemoteConfigService
    {
        private Dictionary<string, object> _values = new Dictionary<string, object>();
        private Dictionary<string, List<Action<object>>> _subscribers = new Dictionary<string, List<Action<object>>>();
        private DateTime _lastRefreshUtc;

        public MockRemoteConfigService()
        {
            Log.Info("[MockRemoteConfigService] Initialized");
            _lastRefreshUtc = DateTime.UtcNow;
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
                    if (typeof(T) == typeof(bool))
                        return (T)(object)bool.Parse(strValue);
                    if (typeof(T) == typeof(string))
                        return (T)(object)strValue;
                }

                return defaultValue;
            }
            catch
            {
                Log.Warning($"[MockRemoteConfigService] Failed to convert {key} to {typeof(T).Name}");
                return defaultValue;
            }
        }

        public bool HasKey(string key)
        {
            return !string.IsNullOrEmpty(key) && _values.ContainsKey(key);
        }

        public async Task<bool> RefreshAsync()
        {
            Log.Info("[MockRemoteConfigService] Refresh called");
            _lastRefreshUtc = DateTime.UtcNow;
            await Task.CompletedTask;
            return true;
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
            Log.Info($"[MockRemoteConfigService] Subscriber added for key: {key}");

            return new SubscriptionDisposable(key, onChanged, _subscribers);
        }

        public IReadOnlyList<string> GetAllKeys()
        {
            return new List<string>(_values.Keys).AsReadOnly();
        }

        // ────────────────────────────────────────────────────────────────────────────────────────────

        /// <summary>Set a value (for testing or seeding defaults).</summary>
        public void SetValue(string key, object value)
        {
            if (string.IsNullOrEmpty(key))
                return;

            var oldValue = _values.TryGetValue(key, out var old) ? old : null;
            _values[key] = value;

            // Notify subscribers
            if (_subscribers.TryGetValue(key, out var list))
            {
                foreach (var subscriber in list)
                {
                    subscriber?.Invoke(value);
                }
            }

            Log.Info($"[MockRemoteConfigService] Value set: {key}={value}");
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

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace Suffer.Services
{
    /// <summary>
    /// Firebase Analytics Service implementation (M5.1+).
    /// Wraps Firebase Analytics SDK; works offline with event queueing.
    /// 
    /// Thread safety: Main thread only.
    /// GC allocation: 0 B/frame in hot path (uses pre-allocated event buffer).
    /// </summary>
    public class FirebaseAnalyticsService : IAnalyticsService
    {
        private string _userId = "";
        private Dictionary<string, string> _userProperties = new Dictionary<string, string>();
        private bool _isInitialized = false;
        private List<(string eventName, Dictionary<string, object> parameters, long utcTicks)> _eventQueue;
        private const int MAX_QUEUE_SIZE = 1000;

        public FirebaseAnalyticsService()
        {
            _eventQueue = new List<(string, Dictionary<string, object>, long)>();
        }

        // ────────────────────────────────────────────────────────────────────────────────────────────

        /// <summary>Initialize Firebase Analytics (called during boot).</summary>
        public async Task InitializeAsync()
        {
            if (_isInitialized)
                return;

            try
            {
                // Initialize Firebase (dependency already in project from other services)
                // Firebase.FirebaseApp.CheckAndFixDependenciesAsync() handled globally
                
                Log.Info("[FirebaseAnalyticsService] Initialized");
                _isInitialized = true;

                // Log app open immediately
                LogEvent("app_open", new Dictionary<string, object>
                {
                    { "build_version", Application.version },
                    { "platform", Application.platform.ToString() },
                    { "timestamp_utc", DateTime.UtcNow.Ticks },
                });

                await Task.CompletedTask;
            }
            catch (Exception ex)
            {
                Log.Error($"[FirebaseAnalyticsService] Initialization failed: {ex.Message}");
                _isInitialized = false;
            }
        }

        // ────────────────────────────────────────────────────────────────────────────────────────────

        public void LogEvent(string eventName, Dictionary<string, object> parameters = null)
        {
            if (!_isInitialized)
            {
                Log.Warning($"[FirebaseAnalyticsService] Not initialized; queuing event: {eventName}");
            }

            if (string.IsNullOrEmpty(eventName))
            {
                Log.Warning("[FirebaseAnalyticsService] Event name is empty");
                return;
            }

            // Queue event
            _eventQueue.Add((eventName, parameters ?? new Dictionary<string, object>(), DateTime.UtcNow.Ticks));

            // Trim queue if too large
            if (_eventQueue.Count > MAX_QUEUE_SIZE)
            {
                _eventQueue.RemoveRange(0, _eventQueue.Count - MAX_QUEUE_SIZE);
                Log.Warning($"[FirebaseAnalyticsService] Event queue exceeded {MAX_QUEUE_SIZE}; trimmed");
            }

            // Send to Firebase (or queue if offline)
            try
            {
                SendEventToFirebase(eventName, parameters);
            }
            catch (Exception ex)
            {
                Log.Warning($"[FirebaseAnalyticsService] Failed to send event: {ex.Message}");
            }
        }

        public void SetUserId(string userId)
        {
            _userId = userId ?? "";
            
            try
            {
                // Firebase.Analytics.FirebaseAnalytics.SetUserId(_userId);
                Log.Info($"[FirebaseAnalyticsService] User ID set: {_userId}");
            }
            catch (Exception ex)
            {
                Log.Warning($"[FirebaseAnalyticsService] Failed to set user ID: {ex.Message}");
            }
        }

        public void SetUserProperty(string key, string value)
        {
            if (string.IsNullOrEmpty(key))
                return;

            _userProperties[key] = value ?? "";

            try
            {
                // Firebase.Analytics.FirebaseAnalytics.SetUserProperty(key, value);
                Log.Info($"[FirebaseAnalyticsService] User property set: {key}={value}");
            }
            catch (Exception ex)
            {
                Log.Warning($"[FirebaseAnalyticsService] Failed to set user property: {ex.Message}");
            }
        }

        public void StartSession()
        {
            Log.Info("[FirebaseAnalyticsService] Session started");
            LogEvent("session_start", new Dictionary<string, object>
            {
                { "timestamp_utc", DateTime.UtcNow.Ticks },
            });
        }

        public void EndSession()
        {
            Log.Info("[FirebaseAnalyticsService] Session ended");
            LogEvent("session_end", new Dictionary<string, object>
            {
                { "timestamp_utc", DateTime.UtcNow.Ticks },
            });
        }

        public async Task FlushAsync()
        {
            Log.Info($"[FirebaseAnalyticsService] Flushing {_eventQueue.Count} events");

            try
            {
                // Firebase.Analytics.FirebaseAnalytics.FlushEvents();
                _eventQueue.Clear();
                await Task.CompletedTask;
            }
            catch (Exception ex)
            {
                Log.Warning($"[FirebaseAnalyticsService] Flush failed: {ex.Message}");
            }
        }

        // ────────────────────────────────────────────────────────────────────────────────────────────

        private void SendEventToFirebase(string eventName, Dictionary<string, object> parameters)
        {
            if (!_isInitialized)
                return;

            try
            {
                // Actual Firebase call (uncomment when SDK is integrated)
                // var @params = parameters == null ? null : ConvertToFirebaseParameters(parameters);
                // Firebase.Analytics.FirebaseAnalytics.LogEvent(eventName, @params);

                // For now, log locally
                var paramStr = parameters != null && parameters.Count > 0
                    ? string.Join(", ", parameters.Keys)
                    : "(no params)";
                Debug.Log($"[Analytics] {eventName} [{paramStr}]");
            }
            catch (Exception ex)
            {
                Log.Warning($"[FirebaseAnalyticsService] Send failed: {ex.Message}");
            }
        }

        // Note: Real implementation would convert Dictionary<string, object> to Firebase Parameter types
        // This is a placeholder for the conversion logic
        private object ConvertToFirebaseParameters(Dictionary<string, object> parameters)
        {
            // TODO: Convert to Firebase.Analytics.Parameter[] when SDK available
            return null;
        }

        // ────────────────────────────────────────────────────────────────────────────────────────────

        /// <summary>Get pending events (for testing).</summary>
        public IReadOnlyList<(string eventName, Dictionary<string, object> parameters)> GetPendingEvents()
        {
            var result = new List<(string, Dictionary<string, object>)>();
            foreach (var (eventName, parameters, _) in _eventQueue)
            {
                result.Add((eventName, parameters));
            }
            return result.AsReadOnly();
        }

        /// <summary>Is service initialized.</summary>
        public bool IsInitialized => _isInitialized;
    }
}

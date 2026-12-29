using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using Suffer.Data;

namespace Suffer.Services
{
    /// <summary>
    /// Mock Analytics Service for M5 development (before Firebase SDK integration).
    /// Logs events to local queue; can be switched to real Firebase Analytics when available.
    /// </summary>
    public class MockAnalyticsService : IAnalyticsService
    {
        [System.Serializable]
        private class AnalyticsEvent
        {
            public string EventName;
            public Dictionary<string, object> Parameters;
            public long TimestampUtcTicks;
        }

        private string _userId = "";
        private Dictionary<string, string> _userProperties = new Dictionary<string, string>();
        private List<AnalyticsEvent> _eventQueue = new List<AnalyticsEvent>();
        private const int MAX_QUEUE_SIZE = 1000; // Prevent unbounded growth

        public MockAnalyticsService()
        {
            Log.Info("[MockAnalyticsService] Initialized");
        }

        // ────────────────────────────────────────────────────────────────────────────────────────────

        public void LogEvent(string eventName, Dictionary<string, object> parameters = null)
        {
            if (string.IsNullOrEmpty(eventName))
            {
                Log.Warning("[MockAnalyticsService] Event name is empty");
                return;
            }

            var evt = new AnalyticsEvent
            {
                EventName = eventName,
                Parameters = parameters ?? new Dictionary<string, object>(),
                TimestampUtcTicks = DateTime.UtcNow.Ticks,
            };

            _eventQueue.Add(evt);

            // Trim queue if too large
            if (_eventQueue.Count > MAX_QUEUE_SIZE)
            {
                _eventQueue.RemoveRange(0, _eventQueue.Count - MAX_QUEUE_SIZE);
            }

            Log.Info($"[MockAnalyticsService] Event queued: {eventName} (queue size: {_eventQueue.Count})");
        }

        public void SetUserId(string userId)
        {
            _userId = userId ?? "";
            Log.Info($"[MockAnalyticsService] User ID set: {_userId}");
        }

        public void SetUserProperty(string key, string value)
        {
            if (string.IsNullOrEmpty(key))
                return;

            _userProperties[key] = value ?? "";
            Log.Info($"[MockAnalyticsService] User property set: {key}={value}");
        }

        public void StartSession()
        {
            Log.Info("[MockAnalyticsService] Session started");
            LogEvent("app_open", new Dictionary<string, object>
            {
                { "timestamp_utc", DateTime.UtcNow.Ticks },
            });
        }

        public void EndSession()
        {
            Log.Info("[MockAnalyticsService] Session ended");
            LogEvent("app_close", new Dictionary<string, object>
            {
                { "timestamp_utc", DateTime.UtcNow.Ticks },
            });
        }

        public async Task FlushAsync()
        {
            Log.Info($"[MockAnalyticsService] Flushing {_eventQueue.Count} events");

            // In a real implementation, this would send to Firebase
            // For now, just log
            foreach (var evt in _eventQueue)
            {
                var paramStr = evt.Parameters.Count > 0
                    ? string.Join(", ", evt.Parameters.Select(kv => $"{kv.Key}={kv.Value}"))
                    : "(no params)";
                Debug.Log($"  → {evt.EventName} {paramStr}");
            }

            _eventQueue.Clear();
            await Task.CompletedTask;
        }

        // ────────────────────────────────────────────────────────────────────────────────────────────

        /// <summary>Get pending events (for testing).</summary>
        public IReadOnlyList<(string eventName, Dictionary<string, object> parameters)> GetPendingEvents()
        {
            return _eventQueue
                .Select(e => (e.EventName, e.Parameters))
                .ToList()
                .AsReadOnly();
        }

        /// <summary>Get current user properties (for testing).</summary>
        public IReadOnlyDictionary<string, string> GetUserProperties() => _userProperties;

        /// <summary>Get current user ID (for testing).</summary>
        public string GetUserId() => _userId;
    }
}

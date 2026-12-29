using System;
using System.Collections.Generic;
using UnityEngine;

namespace Suffer.Services
{
    /// <summary>
    /// Mock Crash Reporting Service for M5 development.
    /// Logs exceptions and messages to local queue; can be switched to Firebase Crashlytics.
    /// </summary>
    public class MockCrashReportingService : ICrashReportingService
    {
        [System.Serializable]
        private class CrashLogEntry
        {
            public string Type; // "Exception" or "Message"
            public string Message;
            public string StackTrace;
            public string Severity; // For messages: Info, Warning, Error
            public string Context;
            public long TimestampUtcTicks;
        }

        private List<CrashLogEntry> _logs = new List<CrashLogEntry>();
        private Dictionary<string, string> _customKeys = new Dictionary<string, string>();
        private const int MAX_LOGS = 500;

        public MockCrashReportingService()
        {
            Log.Info("[MockCrashReportingService] Initialized");
        }

        // ────────────────────────────────────────────────────────────────────────────────────────────

        public void LogException(Exception exception, string context = null)
        {
            if (exception == null)
                return;

            var entry = new CrashLogEntry
            {
                Type = "Exception",
                Message = exception.Message,
                StackTrace = exception.StackTrace,
                Context = context,
                TimestampUtcTicks = DateTime.UtcNow.Ticks,
            };

            _logs.Add(entry);
            if (_logs.Count > MAX_LOGS)
            {
                _logs.RemoveAt(0);
            }

            Log.Error($"[MockCrashReportingService] Exception logged: {exception.GetType().Name}: {exception.Message}");
            if (!string.IsNullOrEmpty(context))
                Log.Error($"  Context: {context}");
        }

        public void LogMessage(string message, LogSeverity severity)
        {
            if (string.IsNullOrEmpty(message))
                return;

            var entry = new CrashLogEntry
            {
                Type = "Message",
                Message = message,
                Severity = severity.ToString(),
                TimestampUtcTicks = DateTime.UtcNow.Ticks,
            };

            _logs.Add(entry);
            if (_logs.Count > MAX_LOGS)
            {
                _logs.RemoveAt(0);
            }

            Log.Info($"[MockCrashReportingService] Message logged ({severity}): {message}");
        }

        public void SetCustomKey(string key, string value)
        {
            if (string.IsNullOrEmpty(key))
                return;

            _customKeys[key] = value ?? "";
            Log.Info($"[MockCrashReportingService] Custom key set: {key}={value}");
        }

        public void ClearCustomKeys()
        {
            _customKeys.Clear();
            Log.Info("[MockCrashReportingService] Custom keys cleared");
        }

        // ────────────────────────────────────────────────────────────────────────────────────────────

        /// <summary>Get logged entries (for testing).</summary>
        public IReadOnlyList<(string type, string message)> GetLogEntries()
        {
            return _logs.ConvertAll(e => (e.Type, e.Message)).AsReadOnly();
        }

        /// <summary>Get custom keys (for testing).</summary>
        public IReadOnlyDictionary<string, string> GetCustomKeys() => _customKeys;
    }
}

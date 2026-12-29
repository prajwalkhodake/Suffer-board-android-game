using System;
using System.Collections.Generic;
using Skyrift.Services.Abstractions;

namespace Skyrift.Services.Adapters
{
    /// <summary>Crash reporting mock (TECH_DOC §4.17). Keeps the last errors in memory for tests and logs.</summary>
    public sealed class NullCrashReportingService : ICrashReportingService
    {
        private readonly List<string> _records = new List<string>(8);
        private readonly Dictionary<string, string> _keys = new Dictionary<string, string>(StringComparer.Ordinal);

        public bool Enabled { get; private set; } = true;
        public IReadOnlyList<string> Records => _records;
        public IReadOnlyDictionary<string, string> CustomKeys => _keys;

        public void LogException(Exception exception, string context = null)
        {
            if (!Enabled || exception == null) return;
            _records.Add($"{context ?? "none"}: {exception.GetType().Name}: {exception.Message}");
        }

        public void SetCustomKey(string key, string value)
        {
            if (!string.IsNullOrEmpty(key)) _keys[key] = value ?? string.Empty;
        }

        public void SetEnabled(bool enabled) => Enabled = enabled;
    }
}

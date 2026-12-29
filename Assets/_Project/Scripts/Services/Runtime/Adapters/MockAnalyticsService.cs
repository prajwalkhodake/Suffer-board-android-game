using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Skyrift.Core;
using Skyrift.Services.Abstractions;

namespace Skyrift.Services.Adapters
{
    /// <summary>
    /// In-process analytics queue (TECH_DOC §4.17, §10). Never blocks, caps its queue and drops the oldest
    /// record on overflow. A vendor adapter (Firebase in M5) replaces this behind the same interface.
    /// </summary>
    public sealed class MockAnalyticsService : IAnalyticsService, IDisposable
    {
        public const int DefaultQueueCapacity = 256;

        private readonly Queue<AnalyticsEventRecord> _queue;
        private readonly Dictionary<string, string> _userProperties = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly int _capacity;
        private bool _enabled;

        public bool Enabled => _enabled;
        public int PendingCount => _queue.Count;
        public IReadOnlyDictionary<string, string> UserProperties => _userProperties;
        public int DroppedCount { get; private set; }

        public event Action<AnalyticsEventRecord> Tracked;

        public MockAnalyticsService(bool enabled = true, int capacity = DefaultQueueCapacity)
        {
            _enabled = enabled;
            _capacity = Math.Max(1, capacity);
            _queue = new Queue<AnalyticsEventRecord>(_capacity);
        }

        public void Track(string eventName, AnalyticsParameters parameters = default)
        {
            if (!_enabled || string.IsNullOrEmpty(eventName)) return;

            if (_queue.Count >= _capacity)
            {
                _queue.Dequeue();
                DroppedCount++;
            }

            var record = new AnalyticsEventRecord(eventName, parameters);
            _queue.Enqueue(record);
            Tracked?.Invoke(record);
        }

        public void SetUserProperty(string name, string value)
        {
            if (string.IsNullOrEmpty(name)) return;
            _userProperties[name] = value ?? string.Empty;
        }

        public Task FlushAsync(CancellationToken ct = default)
        {
            if (ct.IsCancellationRequested) return Task.FromResult(Result.Fail(ErrorCodes.Cancelled));
            _queue.Clear();
            return Task.FromResult(Result.Ok());
        }

        public void SetEnabled(bool enabled)
        {
            _enabled = enabled;
            if (!enabled) _queue.Clear();
        }

        public void Dispose()
        {
            _queue.Clear();
            _userProperties.Clear();
            Tracked = null;
        }
    }
}

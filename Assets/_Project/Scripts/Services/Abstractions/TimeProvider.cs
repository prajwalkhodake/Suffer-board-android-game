using System;

namespace Suffer.Services
{
    /// <summary>
    /// Time provider abstraction for UTC time queries.
    /// Used by services that need deterministic time (missions, daily rewards, events).
    /// Allows testing with fake time (SetUp() can mock this).
    /// </summary>
    public interface ITimeProvider
    {
        /// <summary>Current UTC time.</summary>
        DateTime UtcNow { get; }

        /// <summary>Current UTC time as ticks (DateTime.UtcNow.Ticks).</summary>
        long UtcNowTicks { get; }
    }

    /// <summary>
    /// Default implementation: wraps System.DateTime.UtcNow.
    /// </summary>
    public class SystemTimeProvider : ITimeProvider
    {
        public DateTime UtcNow => DateTime.UtcNow;
        public long UtcNowTicks => DateTime.UtcNow.Ticks;
    }
}

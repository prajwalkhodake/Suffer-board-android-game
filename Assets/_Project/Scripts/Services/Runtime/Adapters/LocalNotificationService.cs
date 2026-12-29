using System.Threading;
using System.Threading.Tasks;
using Skyrift.Core;
using Skyrift.Services.Abstractions;

namespace Skyrift.Services.Adapters
{
    /// <summary>Local daily-reminder stub (TECH_DOC §4.17). Opt-in only; scheduling is simulated until M5.</summary>
    public sealed class LocalNotificationService : INotificationService
    {
        public bool IsOptedIn { get; set; }
        public int ScheduledHourUtc { get; private set; } = -1;
        public int ScheduledCount { get; private set; }

        public Task<Result> ScheduleDailyReminderAsync(int hourUtc, CancellationToken ct)
        {
            if (ct.IsCancellationRequested) return Task.FromResult(Result.Fail(ErrorCodes.Cancelled));
            if (!IsOptedIn) return Task.FromResult(Result.Fail(ErrorCodes.NotAvailable, "Notifications are opted out."));
            if (hourUtc < 0 || hourUtc > 23) return Task.FromResult(Result.Fail(ErrorCodes.InvalidArgument, "hourUtc must be 0..23."));

            ScheduledHourUtc = hourUtc;
            ScheduledCount++;
            return Task.FromResult(Result.Ok());
        }

        public void CancelAll()
        {
            ScheduledHourUtc = -1;
        }
    }
}

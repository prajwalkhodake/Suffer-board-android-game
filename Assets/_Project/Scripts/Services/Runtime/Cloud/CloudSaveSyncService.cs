using System;
using System.Threading;
using System.Threading.Tasks;
using Skyrift.Core;
using Skyrift.Core.Diagnostics;
using Skyrift.Data;
using Skyrift.Services.Abstractions;
using Skyrift.Services.Save;

namespace Skyrift.Services.Cloud
{
    /// <summary>
    /// One-round cloud reconciliation (TECH_DOC §4.17.1, §6.6): pull → migrate → resolve → push local if it
    /// won. Every resolution emits <c>cloud_sync_result</c>. Never throws; transport failures degrade to the
    /// local save so an offline boot is always playable.
    /// </summary>
    public sealed class CloudSaveSyncService
    {
        private readonly ICloudSaveService _cloud;
        private readonly SaveMigrator _migrator;
        private readonly IAnalyticsService _analytics;
        private readonly ILog _log;

        public CloudSaveSyncService(ICloudSaveService cloud, SaveMigrator migrator,
            IAnalyticsService analytics = null, ILog log = null)
        {
            _cloud = cloud ?? throw new ArgumentNullException(nameof(cloud));
            _migrator = migrator ?? new SaveMigrator(new IMigrationStep[] { new MigrationV1ToV2() });
            _analytics = analytics;
            _log = log;
        }

        public async Task<Result<CloudSyncDecision>> SyncAsync(SaveSnapshot local, long syncBaselineTicks, CancellationToken ct)
        {
            if (local == null) return Result<CloudSyncDecision>.Fail(ErrorCodes.InvalidArgument);
            if (ct.IsCancellationRequested) return Result<CloudSyncDecision>.Fail(ErrorCodes.Cancelled);

            Result<CloudSaveRecord> pulled;
            try
            {
                pulled = await _cloud.PullAsync(ct).ConfigureAwait(false);
            }
            catch (Exception e)
            {
                pulled = Result<CloudSaveRecord>.Fail(ErrorCodes.SystemError, e.Message);
            }

            if (!pulled.IsSuccess)
            {
                if (pulled.ErrorCode == ErrorCodes.NotFound)
                {
                    // First device: no remote copy yet. Push local so the next device has something to pull.
                    bool pushed = await TryPush(local, ct).ConfigureAwait(false);
                    Emit("local", "no_remote");
                    return Result<CloudSyncDecision>.Ok(new CloudSyncDecision(CloudSyncWinner.Local, "no_remote", local, pushed));
                }

                _log?.Warn(LogChannel.Services, $"Cloud pull failed ({pulled.ErrorCode}); using local save.");
                Emit("local", "pull_failed");
                return Result<CloudSyncDecision>.Ok(new CloudSyncDecision(CloudSyncWinner.Local, "pull_failed", local, false));
            }

            Result<SaveSnapshot> remote = CloudConflictResolver.MigrateRemotePayload(pulled.Value.PayloadJson, _migrator);
            if (!remote.IsSuccess)
            {
                _log?.Warn(LogChannel.Services, $"Cloud payload invalid ({remote.ErrorCode}); local save wins and is pushed.");
                bool pushed = await TryPush(local, ct).ConfigureAwait(false);
                Emit("local", "remote_invalid");
                return Result<CloudSyncDecision>.Ok(new CloudSyncDecision(CloudSyncWinner.Local, "remote_invalid", local, pushed));
            }

            CloudSyncDecision decision = CloudConflictResolver.Resolve(local, remote.Value, syncBaselineTicks);
            bool pushedLocal = false;
            if (decision.Winner == CloudSyncWinner.Local)
                pushedLocal = await TryPush(decision.Merged, ct).ConfigureAwait(false);

            Emit(decision.Winner == CloudSyncWinner.Remote ? "remote" : "local", decision.Reason);
            return Result<CloudSyncDecision>.Ok(new CloudSyncDecision(decision.Winner, decision.Reason, decision.Merged, pushedLocal));
        }

        private async Task<bool> TryPush(SaveSnapshot snapshot, CancellationToken ct)
        {
            try
            {
                Result pushed = await _cloud.PushAsync(snapshot, ct).ConfigureAwait(false);
                if (!pushed.IsSuccess) _log?.Warn(LogChannel.Services, $"Cloud push failed: {pushed.ErrorCode}.");
                return pushed.IsSuccess;
            }
            catch (Exception e)
            {
                _log?.Warn(LogChannel.Services, $"Cloud push threw: {e.Message}");
                return false;
            }
        }

        private void Emit(string winner, string reason)
        {
            _analytics?.Track(AnalyticsEvents.CloudSyncResult,
                AnalyticsParameters.Of(("winner", winner), ("reason", reason)));
        }
    }
}

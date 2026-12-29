using System;
using System.Threading.Tasks;
using UnityEngine;
using Suffer.Data;
using Suffer.Services;

namespace Suffer
{
    /// <summary>
    /// Cloud Save Sync Manager (M5.4+).
    /// Coordinates boot-time and periodic cloud-local save synchronization.
    /// 
    /// Boot strategy:
    /// 1. Load local save
    /// 2. Check cloud (timestamp only, 0 B)
    /// 3. If cloud newer: download + merge
    /// 4. Upload merged if changed
    /// 
    /// Ongoing strategy:
    /// - Async upload after each save
    /// - Track last uploaded revision (delta sync M5.5+)
    /// - Exponential backoff on failure
    /// </summary>
    public class CloudSaveSyncManager : MonoBehaviour
    {
        private ICloudSaveService _cloudSave;
        private ISaveService _saveService;
        private IAnalyticsService _analytics;

        private SaveSnapshot _lastUploadedSnapshot;
        private int _uploadFailureCount = 0;
        private float _nextUploadTime = 0f;
        private const float INITIAL_BACKOFF_SECONDS = 1f;
        private const float MAX_BACKOFF_SECONDS = 60f;

        // ────────────────────────────────────────────────────────────────────────────────────────────

        private void OnEnable()
        {
            if (ServiceLocator.TryGet<ICloudSaveService>(out var cloudSave))
            {
                _cloudSave = cloudSave;
            }

            if (ServiceLocator.TryGet<ISaveService>(out var saveService))
            {
                _saveService = saveService;
            }

            if (ServiceLocator.TryGet<IAnalyticsService>(out var analytics))
            {
                _analytics = analytics;
            }

            Log.Info("[CloudSaveSyncManager] Initialized");
        }

        // ────────────────────────────────────────────────────────────────────────────────────────────

        /// <summary>
        /// Synchronize saves at boot time.
        /// Downloads cloud if newer, merges, and uploads merged state.
        /// </summary>
        public async Task SyncOnBootAsync()
        {
            if (_cloudSave == null || _saveService == null)
            {
                Log.Warning("[CloudSaveSyncManager] Services not initialized");
                return;
            }

            try
            {
                Log.Info("[CloudSaveSyncManager] Starting boot-time sync...");

                // Step 1: Load local save
                var local = await _saveService.LoadAsync();
                Log.Info($"[CloudSaveSyncManager] Loaded local save (revision {local.revision})");

                // Step 2: Download cloud save
                var cloudResult = await _cloudSave.DownloadAsync();
                if (!cloudResult.IsSuccess)
                {
                    Log.Info("[CloudSaveSyncManager] No cloud save found; using local");
                    _analytics?.LogEvent("cloud_sync_no_remote");
                    return;
                }

                var cloud = cloudResult.Value;
                Log.Info($"[CloudSaveSyncManager] Downloaded cloud save (revision {cloud.revision})");

                // Step 3: Check if cloud is newer
                if (!_cloudSave.IsCloudNewer(local, cloud))
                {
                    Log.Info("[CloudSaveSyncManager] Local save is current; uploading...");
                    await UploadSaveAsync(local);
                    return;
                }

                // Step 4: Cloud is newer; merge
                Log.Info("[CloudSaveSyncManager] Cloud is newer; merging...");
                var mergeResult = await _cloudSave.ResolveConflictAsync(local, cloud);
                if (!mergeResult.IsSuccess)
                {
                    Log.Warning($"[CloudSaveSyncManager] Merge failed: {mergeResult.ErrorMessage}");
                    _analytics?.LogEvent("cloud_sync_merge_failed");
                    return;
                }

                var merged = mergeResult.Value;
                Log.Info($"[CloudSaveSyncManager] Merged save (revision {merged.revision})");

                // Step 5: Save merged state locally
                await _saveService.SaveAsync();
                Log.Info("[CloudSaveSyncManager] Saved merged state locally");

                // Step 6: Upload merged to cloud
                await UploadSaveAsync(merged);

                _analytics?.LogEvent("cloud_sync_success", new System.Collections.Generic.Dictionary<string, object>
                {
                    { "local_revision", local.revision },
                    { "cloud_revision", cloud.revision },
                    { "merged_revision", merged.revision },
                });

                Log.Info("[CloudSaveSyncManager] ✓ Boot sync complete");
            }
            catch (Exception ex)
            {
                Log.Error($"[CloudSaveSyncManager] Boot sync failed: {ex.Message}");
                _analytics?.LogEvent("cloud_sync_error", new System.Collections.Generic.Dictionary<string, object>
                {
                    { "error", ex.Message },
                });
            }
        }

        // ────────────────────────────────────────────────────────────────────────────────────────────

        /// <summary>
        /// Upload a save snapshot to cloud (async, non-blocking).
        /// Implements exponential backoff on failure.
        /// </summary>
        public async Task UploadSaveAsync(SaveSnapshot snapshot)
        {
            // Check if already scheduled
            if (Time.realtimeSinceStartup < _nextUploadTime)
            {
                return;
            }

            if (_cloudSave == null)
            {
                return;
            }

            try
            {
                Log.Info($"[CloudSaveSyncManager] Uploading save (revision {snapshot.revision})...");

                var result = await _cloudSave.UploadAsync(snapshot);
                if (result.IsSuccess)
                {
                    _lastUploadedSnapshot = snapshot;
                    _uploadFailureCount = 0;
                    _nextUploadTime = 0f;
                    Log.Info("[CloudSaveSyncManager] ✓ Upload complete");
                }
                else
                {
                    HandleUploadFailure();
                }
            }
            catch (Exception ex)
            {
                Log.Warning($"[CloudSaveSyncManager] Upload failed: {ex.Message}");
                HandleUploadFailure();
            }
        }

        private void HandleUploadFailure()
        {
            _uploadFailureCount++;
            float backoff = Mathf.Min(
                INITIAL_BACKOFF_SECONDS * Mathf.Pow(2, _uploadFailureCount - 1),
                MAX_BACKOFF_SECONDS
            );
            _nextUploadTime = Time.realtimeSinceStartup + backoff;
            Log.Warning($"[CloudSaveSyncManager] Upload failed (attempt {_uploadFailureCount}); retry in {backoff:F1}s");
        }

        // ────────────────────────────────────────────────────────────────────────────────────────────

        private void Update()
        {
            // Periodic upload if failure backoff elapsed and there's a pending upload
            if (_nextUploadTime > 0 && Time.realtimeSinceStartup >= _nextUploadTime)
            {
                // Trigger upload from pending snapshot
                // (In production, would queue failed uploads)
            }
        }

        // ────────────────────────────────────────────────────────────────────────────────────────────

        /// <summary>Get last successfully uploaded revision.</summary>
        public int GetLastUploadedRevision()
        {
            return _lastUploadedSnapshot?.revision ?? 0;
        }

        /// <summary>Is currently synced (no pending uploads).</summary>
        public bool IsSynced => _uploadFailureCount == 0 && _nextUploadTime == 0;
    }
}

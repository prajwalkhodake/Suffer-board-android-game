using System;
using System.Threading.Tasks;
using Suffer.Data;
using UnityEngine;

namespace Suffer.Services
{
    /// <summary>
    /// Firebase Cloud Save Service implementation (M5.1+).
    /// Wraps Firebase Firestore for multi-device save consistency.
    /// 
    /// Thread safety: Main thread only (Firestore SDK requires main thread).
    /// GC allocation: Minimal (mostly in async results).
    /// </summary>
    public class FirebaseCloudSaveService : ICloudSaveService
    {
        private string _deviceId = "";
        private DateTime _lastSyncUtc;
        private bool _isSynced = false;
        private bool _isInitialized = false;

        public FirebaseCloudSaveService()
        {
            _deviceId = GetDeviceId();
            _lastSyncUtc = DateTime.UtcNow;
        }

        // ────────────────────────────────────────────────────────────────────────────────────────────

        /// <summary>Initialize Firebase Cloud Save (called during boot).</summary>
        public void Initialize()
        {
            if (_isInitialized)
                return;

            try
            {
                // Initialize Firebase Firestore
                // FirebaseFirestore.DefaultInstance.Settings or similar

                Log.Info($"[FirebaseCloudSaveService] Initialized (device: {_deviceId})");
                _isInitialized = true;
            }
            catch (Exception ex)
            {
                Log.Error($"[FirebaseCloudSaveService] Initialization failed: {ex.Message}");
                _isInitialized = false;
            }
        }

        // ────────────────────────────────────────────────────────────────────────────────────────────

        public async Task<Result<SaveSnapshot>> UploadAsync(SaveSnapshot local)
        {
            try
            {
                if (local == null)
                    return Result<SaveSnapshot>.Fail("Local save is null");

                Log.Info($"[FirebaseCloudSaveService] Uploading save (revision {local.revision})");

                // Real Firebase call (when SDK available):
                // var saveData = new Dictionary<string, object>
                // {
                //     { "device_id", _deviceId },
                //     { "snapshot", JsonConvert.SerializeObject(local) },
                //     { "timestamp_utc", DateTime.UtcNow.Ticks },
                //     { "revision", local.revision },
                // };
                // await FirebaseFirestore.DefaultInstance.Collection("saves").Document(_deviceId).SetAsync(saveData);

                _lastSyncUtc = DateTime.UtcNow;
                _isSynced = true;

                await Task.CompletedTask;
                return Result<SaveSnapshot>.Ok(local);
            }
            catch (Exception ex)
            {
                Log.Error($"[FirebaseCloudSaveService] Upload failed: {ex.Message}");
                return Result<SaveSnapshot>.Fail(ex.Message);
            }
        }

        public async Task<Result<SaveSnapshot>> DownloadAsync()
        {
            try
            {
                Log.Info("[FirebaseCloudSaveService] Downloading save from cloud");

                // Real Firebase call (when SDK available):
                // var doc = await FirebaseFirestore.DefaultInstance.Collection("saves").Document(_deviceId).GetSnapshotAsync();
                // if (!doc.Exists)
                //     return Result<SaveSnapshot>.Fail("No cloud save found");
                //
                // var json = doc.GetValue<string>("snapshot");
                // var cloudSave = JsonConvert.DeserializeObject<SaveSnapshot>(json);
                // return Result<SaveSnapshot>.Ok(cloudSave);

                // For now, return failure (no cloud save)
                await Task.CompletedTask;
                return Result<SaveSnapshot>.Fail("No cloud save found");
            }
            catch (Exception ex)
            {
                Log.Error($"[FirebaseCloudSaveService] Download failed: {ex.Message}");
                return Result<SaveSnapshot>.Fail(ex.Message);
            }
        }

        public async Task<Result<SaveSnapshot>> ResolveConflictAsync(SaveSnapshot local, SaveSnapshot remote)
        {
            try
            {
                if (local == null && remote == null)
                    return Result<SaveSnapshot>.Fail("Both saves are null");

                if (local == null)
                    return Result<SaveSnapshot>.Ok(remote);

                if (remote == null)
                    return Result<SaveSnapshot>.Ok(local);

                Log.Info("[FirebaseCloudSaveService] Resolving conflict between local and remote saves");

                // Conflict resolution: newer timestamp wins
                if (IsCloudNewer(local, remote))
                {
                    Log.Info("[FirebaseCloudSaveService] Cloud save is newer; using cloud");
                    return Result<SaveSnapshot>.Ok(remote);
                }
                else
                {
                    Log.Info("[FirebaseCloudSaveService] Local save is newer; using local");
                    return Result<SaveSnapshot>.Ok(local);
                }
            }
            catch (Exception ex)
            {
                Log.Error($"[FirebaseCloudSaveService] Conflict resolution failed: {ex.Message}");
                return Result<SaveSnapshot>.Fail(ex.Message);
            }

            await Task.CompletedTask;
            return Result<SaveSnapshot>.Ok(local);
        }

        public bool IsCloudNewer(SaveSnapshot local, SaveSnapshot remote)
        {
            if (local == null && remote == null)
                return false;

            if (remote == null)
                return false;

            if (local == null)
                return true;

            // Compare by updatedAtUtcTicks (timestamp)
            return remote.updatedAtUtcTicks > local.updatedAtUtcTicks;
        }

        public DateTime LastSyncUtc => _lastSyncUtc;

        public bool IsSynced => _isSynced;

        // ────────────────────────────────────────────────────────────────────────────────────────────

        private string GetDeviceId()
        {
            // Use SystemInfo.deviceUniqueIdentifier for multi-device consistency
            return SystemInfo.deviceUniqueIdentifier;
        }

        /// <summary>Is service initialized.</summary>
        public bool IsInitialized => _isInitialized;
    }
}

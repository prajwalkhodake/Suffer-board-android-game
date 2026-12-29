using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Skyrift.Core;
using Skyrift.Core.Diagnostics;
using Skyrift.Core.Time;
using Skyrift.Data;
using Skyrift.Services.Abstractions;
using UnityEngine;

namespace Skyrift.Services.Save
{
    /// <summary>
    /// Local encrypted, versioned save service (TECH_DOC §4.15, §8.1).
    ///
    /// <b>Write path.</b> Snapshot → per-slice JSON → AES-256-GCM → envelope with SHA-256 checksum →
    /// <c>save.tmp</c> (flushed to disk) → atomic replace over <c>save.json</c>, keeping one generation in
    /// <c>save.bak</c>. Debounced dirty writes coalesce; high-value reasons flush immediately.
    ///
    /// <b>Load path.</b> Parse envelope → verify checksum (fall back to <c>save.bak</c>) → decrypt each
    /// slice independently (a broken slice falls back to its default) → migrate the JSON document → only
    /// then materialize typed slices. Corrupt input is quarantined and defaults load; this method never
    /// throws on bad data.
    ///
    /// <b>Forward compatibility.</b> A file written by a newer schema version is never migrated or
    /// overwritten: the service enters read-only safe mode and serves defaults (§8.1).
    /// </summary>
    public sealed class SaveService : ISaveService, IDisposable
    {
        /// <summary>Coalescing window for <see cref="MarkDirty"/> writes, in unscaled seconds (§4.15).</summary>
        public const float DebounceSeconds = 1.5f;

        private readonly string _directory;
        private readonly string _filePath;
        private readonly string _backupPath;
        private readonly string _tempPath;
        private readonly ISaveEncryptionProvider _encryption;
        private readonly SaveMigrator _migrator;
        private readonly IReadOnlyList<ISaveSliceCodec> _codecs;
        private readonly IClock _clock;
        private readonly ILog _log;
        private IAnalyticsService _analytics;
        private readonly ICloudSaveService _cloud;
        private readonly string _deviceIdHash;

        private readonly SemaphoreSlim _writeLock = new SemaphoreSlim(1, 1);
        private SaveSnapshot _current;
        private bool _safeMode;
        private bool _dirty;
        private float _debounceRemaining;
        private bool _disposed;

        public SaveSnapshot Current => _current ?? (_current = CreateDefault());

        public bool IsReadOnlySafeMode => _safeMode;

        public string SaveDirectory => _directory;
        public string SavePath => _filePath;
        public string BackupPath => _backupPath;

        public event Action<SaveLoadedEvent> Loaded;

        /// <summary>Late-bound analytics sink; adapters are built after the save service during boot.</summary>
        public IAnalyticsService Analytics
        {
            get => _analytics;
            set => _analytics = value;
        }

        public SaveService(
            string directory,
            ISaveEncryptionProvider encryption,
            IClock clock,
            ILog log,
            IAnalyticsService analytics = null,
            ICloudSaveService cloud = null,
            string deviceIdHash = null,
            SaveMigrator migrator = null,
            IReadOnlyList<ISaveSliceCodec> codecs = null)
        {
            if (string.IsNullOrEmpty(directory)) throw new ArgumentException("Save directory is required.", nameof(directory));

            _directory = directory;
            _filePath = Path.Combine(directory, SaveFileFormat.FileName);
            _backupPath = Path.Combine(directory, SaveFileFormat.BackupFileName);
            _tempPath = Path.Combine(directory, SaveFileFormat.TempFileName);
            _encryption = encryption ?? throw new ArgumentNullException(nameof(encryption));
            _migrator = migrator ?? new SaveMigrator(new IMigrationStep[] { new MigrationV1ToV2() });
            _codecs = codecs ?? SaveSliceCodecs.CreateDefault();
            _clock = clock;
            _log = log;
            _analytics = analytics;
            _cloud = cloud;
            _deviceIdHash = string.IsNullOrEmpty(deviceIdHash) ? ComputeDefaultDeviceIdHash() : deviceIdHash;
            _current = CreateDefault();
        }

        /// <summary>Stable, non-reversible device hint stored alongside the save for conflict detection.</summary>
        public static string ComputeDefaultDeviceIdHash()
        {
            string material = (SystemInfo.deviceUniqueIdentifier ?? "unknown") + "|" + (UnityEngine.Application.identifier ?? "skyrift");
            return SaveJson.Sha256Hex(material).Substring(0, 24);
        }

        private SaveSnapshot CreateDefault()
        {
            SaveSnapshot snapshot = SaveSnapshot.CreateDefault();
            snapshot.deviceIdHash = _deviceIdHash;
            return snapshot;
        }

        // ── Load ─────────────────────────────────────────────────────────────────────────────────────

        public Task<Result> LoadAsync(CancellationToken ct)
        {
            if (ct.IsCancellationRequested) return Task.FromResult(Result.Fail(ErrorCodes.Cancelled));
            if (_disposed) return Task.FromResult(Result.Fail(ErrorCodes.NotAvailable, "SaveService is disposed."));
            return Task.FromResult(LoadInternal());
        }

        private Result LoadInternal()
        {
            _dirty = false;
            _debounceRemaining = 0f;

            if (!File.Exists(_filePath))
            {
                _safeMode = false;
                _current = CreateDefault();
                RaiseLoaded(recovered: false, readOnly: false, migrated: false);
                return Result.Ok();
            }

            bool primaryCorrupt = false;
            string primaryError = null;
            SaveEnvelope envelope = null;

            if (!TryReadEnvelope(_filePath, out envelope, out primaryError))
            {
                primaryCorrupt = true;
                if (!TryReadEnvelope(_backupPath, out envelope, out _))
                {
                    Quarantine(_filePath, "corrupt");
                    ReportRecovered(primaryError);
                    _safeMode = false;
                    _current = CreateDefault();
                    RaiseLoaded(recovered: true, readOnly: false, migrated: false);
                    return Result.Ok();
                }
            }

            // Forward compatibility: a newer build wrote this file. Load read-only defaults and never
            // overwrite it, so a downgraded app cannot destroy progress it does not understand (§8.1).
            if (envelope.SchemaVersion > SaveSchema.CurrentVersion)
            {
                _log?.Warn(LogChannel.Save,
                    $"Save schema {envelope.SchemaVersion} is newer than {SaveSchema.CurrentVersion}; loading read-only safe mode.");
                _safeMode = true;
                _current = CreateDefault();
                RaiseLoaded(recovered: false, readOnly: true, migrated: false);
                return Result.Ok();
            }

            if (envelope.EncVersion != _encryption.EncVersion)
            {
                // Key rotation is a migration in its own right (§8.1). Until that migration exists, the
                // slices cannot be decrypted by this build, so the honest result is recovery + defaults.
                Quarantine(_filePath, "enckey");
                ReportRecovered("enc_version");
                _safeMode = false;
                _current = CreateDefault();
                RaiseLoaded(recovered: true, readOnly: false, migrated: false);
                return Result.Ok();
            }

            bool recovered = false;
            int sourceVersion = envelope.SchemaVersion;
            var document = new SaveDocument(envelope.SchemaVersion);

            foreach (KeyValuePair<string, string> pair in envelope.EncryptedSlices)
            {
                if (!TryDecryptSlice(pair.Value, out byte[] plain))
                {
                    recovered = true;
                    _log?.Warn(LogChannel.Save, $"Save slice '{pair.Key}' failed to decrypt; using its default.");
                    continue;
                }

                if (!SaveJson.TryParseObject(Encoding.UTF8.GetString(plain), out JObject slice))
                {
                    recovered = true;
                    _log?.Warn(LogChannel.Save, $"Save slice '{pair.Key}' is not a JSON object; using its default.");
                    continue;
                }

                document.SetSlice(pair.Key, slice);
            }

            Result migration = _migrator.Migrate(document);
            if (!migration.IsSuccess)
            {
                Quarantine(_filePath, "unmigratable");
                ReportRecovered(migration.ErrorCode);
                _safeMode = false;
                _current = CreateDefault();
                RaiseLoaded(recovered: true, readOnly: false, migrated: false);
                return Result.Ok();
            }

            SaveSnapshot snapshot = Materialize(document, ref recovered);
            snapshot.schemaVersion = SaveSchema.CurrentVersion;
            snapshot.revision = envelope.Revision;
            snapshot.updatedAtUtcTicks = envelope.UpdatedAtUtcTicks;
            snapshot.deviceIdHash = string.IsNullOrEmpty(envelope.DeviceIdHash) ? _deviceIdHash : envelope.DeviceIdHash;

            if (primaryCorrupt)
            {
                Quarantine(_filePath, "corrupt");
                recovered = true;
                ReportRecovered(primaryError);
            }
            else if (recovered)
            {
                ReportRecovered("slice_corrupt");
            }

            bool migrated = sourceVersion < SaveSchema.CurrentVersion;
            _safeMode = false;
            _current = snapshot;
            RaiseLoaded(recovered, readOnly: false, migrated);
            return Result.Ok();
        }

        private bool TryReadEnvelope(string path, out SaveEnvelope envelope, out string error)
        {
            envelope = null;
            error = null;
            try
            {
                if (!File.Exists(path))
                {
                    error = "missing";
                    return false;
                }

                string json = File.ReadAllText(path, Encoding.UTF8);
                return SaveEnvelope.TryParse(json, out envelope, out error);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                error = "io_error";
                return false;
            }
        }

        private bool TryDecryptSlice(string base64, out byte[] plain)
        {
            plain = null;
            if (string.IsNullOrEmpty(base64)) return false;

            byte[] data;
            try
            {
                data = Convert.FromBase64String(base64);
            }
            catch (FormatException)
            {
                return false;
            }

            return _encryption.TryUnprotect(data, out plain);
        }

        private SaveSnapshot Materialize(ISaveDocument document, ref bool recovered)
        {
            SaveSnapshot snapshot = CreateDefault();
            for (int i = 0; i < _codecs.Count; i++)
            {
                ISaveSliceCodec codec = _codecs[i];
                if (!document.TryGetSlice(codec.SliceName, out JObject node) || node == null) continue;

                try
                {
                    object slice = codec.Deserialize(node.ToString(Formatting.None));
                    if (slice != null) AssignSlice(snapshot, codec.SliceName, slice);
                }
                catch (Exception e)
                {
                    recovered = true;
                    _log?.Warn(LogChannel.Save,
                        $"Save slice '{codec.SliceName}' could not be materialized ({e.GetType().Name}); using its default.");
                }
            }
            return snapshot;
        }

        private static void AssignSlice(SaveSnapshot snapshot, string name, object slice)
        {
            switch (name)
            {
                case SaveSliceNames.Economy: snapshot.slices.economy = (EconomySlice)slice; break;
                case SaveSliceNames.Ownership: snapshot.slices.ownership = (OwnershipSlice)slice; break;
                case SaveSliceNames.Progression: snapshot.slices.progression = (ProgressionSlice)slice; break;
                case SaveSliceNames.Settings: snapshot.slices.settings = (SettingsSlice)slice; break;
                case SaveSliceNames.Stats: snapshot.slices.stats = (StatsSlice)slice; break;
                case SaveSliceNames.Missions: snapshot.slices.missions = (MissionsSlice)slice; break;
                case SaveSliceNames.Events: snapshot.slices.events = (EventsSlice)slice; break;
                case SaveSliceNames.Run: snapshot.slices.run = (RunSlice)slice; break;
            }
        }

        private static object GetSlice(SaveSnapshot snapshot, string name)
        {
            switch (name)
            {
                case SaveSliceNames.Economy: return snapshot.slices.economy;
                case SaveSliceNames.Ownership: return snapshot.slices.ownership;
                case SaveSliceNames.Progression: return snapshot.slices.progression;
                case SaveSliceNames.Settings: return snapshot.slices.settings;
                case SaveSliceNames.Stats: return snapshot.slices.stats;
                case SaveSliceNames.Missions: return snapshot.slices.missions;
                case SaveSliceNames.Events: return snapshot.slices.events;
                case SaveSliceNames.Run: return snapshot.slices.run;
                default: return null;
            }
        }

        private void RaiseLoaded(bool recovered, bool readOnly, bool migrated)
        {
            try
            {
                Loaded?.Invoke(new SaveLoadedEvent(Current, recovered, readOnly, migrated));
            }
            catch (Exception e)
            {
                _log?.Error(LogChannel.Save, $"SaveService.Loaded handler threw: {e.GetType().Name}: {e.Message}");
            }
        }

        private void ReportRecovered(string reason)
        {
            _analytics?.Track(AnalyticsEvents.SaveRecovered, AnalyticsParameters.Of(("reason", reason ?? "unknown")));
        }

        private void Quarantine(string path, string suffix)
        {
            try
            {
                if (!File.Exists(path)) return;
                string quarantine = Path.Combine(_directory, $"save.{suffix}.{NowTicks()}.json");
                File.Move(path, quarantine);
                _log?.Warn(LogChannel.Save, $"Quarantined unreadable save to {Path.GetFileName(quarantine)}.");
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                _log?.Warn(LogChannel.Save, $"Could not quarantine save file: {e.Message}");
            }
        }

        // ── Save ─────────────────────────────────────────────────────────────────────────────────────

        public async Task<Result> SaveAsync(SaveFlushReason reason, CancellationToken ct)
        {
            if (_disposed) return Result.Fail(ErrorCodes.NotAvailable, "SaveService is disposed.");
            if (ct.IsCancellationRequested) return Result.Fail(ErrorCodes.Cancelled);

            await _writeLock.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                return SaveInternal(reason);
            }
            catch (OperationCanceledException)
            {
                return Result.Fail(ErrorCodes.Cancelled);
            }
            finally
            {
                _writeLock.Release();
            }
        }

        private Result SaveInternal(SaveFlushReason reason)
        {
            if (_safeMode)
                return Result.Fail(ErrorCodes.NotAvailable, "Save is read-only: the local file was written by a newer schema.");

            SaveSnapshot snapshot = Current;
            try
            {
                Directory.CreateDirectory(_directory);

                var envelope = new SaveEnvelope
                {
                    SchemaVersion = SaveSchema.CurrentVersion,
                    Revision = snapshot.revision + 1,
                    UpdatedAtUtcTicks = NowTicks(),
                    DeviceIdHash = string.IsNullOrEmpty(snapshot.deviceIdHash) ? _deviceIdHash : snapshot.deviceIdHash,
                    EncVersion = _encryption.EncVersion
                };

                for (int i = 0; i < _codecs.Count; i++)
                {
                    ISaveSliceCodec codec = _codecs[i];
                    object slice = GetSlice(snapshot, codec.SliceName);
                    if (slice == null) continue;

                    string json = codec.Serialize(slice);
                    byte[] protectedBytes = _encryption.Protect(Encoding.UTF8.GetBytes(json));
                    envelope.EncryptedSlices[codec.SliceName] = Convert.ToBase64String(protectedBytes);
                }

                JObject root = envelope.ToJson();
                byte[] bytes = new UTF8Encoding(false).GetBytes(root.ToString(Formatting.None));

                using (var stream = new FileStream(_tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    stream.Write(bytes, 0, bytes.Length);
                    // fsync before the rename: a crash between write and rename must leave the previous
                    // generation intact, never a half-written file under the real name (§8.1).
                    stream.Flush(true);
                }

                CommitTempFile();

                snapshot.revision = envelope.Revision;
                snapshot.updatedAtUtcTicks = envelope.UpdatedAtUtcTicks;
                snapshot.deviceIdHash = envelope.DeviceIdHash;
                snapshot.schemaVersion = SaveSchema.CurrentVersion;

                _dirty = false;
                _debounceRemaining = 0f;
                return Result.Ok();
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is JsonException)
            {
                _log?.Error(LogChannel.Save, $"Save failed ({reason}): {e.GetType().Name}: {e.Message}");
                return Result.Fail(ErrorCodes.SystemError, e.Message);
            }
        }

        private void CommitTempFile()
        {
            if (File.Exists(_filePath))
            {
                try
                {
                    // File.Replace is the atomic swap on the same volume and keeps the previous generation in
                    // save.bak. Not every Unity platform implements it, so the copy fallback is explicit.
                    File.Replace(_tempPath, _filePath, _backupPath);
                    return;
                }
                catch (PlatformNotSupportedException)
                {
                }
                catch (IOException)
                {
                    // Fall through to the portable sequence below; the data is already durable in save.tmp.
                }

                File.Copy(_filePath, _backupPath, true);
                File.Delete(_filePath);
            }

            File.Move(_tempPath, _filePath);
        }

        // ── Dirty tracking / reset ───────────────────────────────────────────────────────────────────

        /// <summary>
        /// Replaces the in-memory snapshot after an external reconciliation (cloud remote won). Keeps the
        /// schema at the current version, clears the safe-mode flag and notifies listeners as a fresh load.
        /// Only called during boot before the dependent services hydrate.
        /// </summary>
        public void AdoptSnapshot(SaveSnapshot snapshot)
        {
            if (_disposed) return;
            if (snapshot == null) return;

            _safeMode = false;
            _dirty = false;
            _debounceRemaining = 0f;
            snapshot.schemaVersion = SaveSchema.CurrentVersion;
            if (string.IsNullOrEmpty(snapshot.deviceIdHash)) snapshot.deviceIdHash = _deviceIdHash;
            _current = snapshot;
            RaiseLoaded(recovered: false, readOnly: false, migrated: false);
        }

        public void MarkDirty(SaveSlice slice)
        {
            if (_disposed || _safeMode) return;
            _dirty = true;
            _debounceRemaining = DebounceSeconds;
        }

        /// <summary>
        /// Drives the coalescing window from unscaled time (called by the composition root's Update). A
        /// dirty save is written after <see cref="DebounceSeconds"/> of quiet; high-value writes call
        /// <see cref="SaveAsync"/> directly and reset this timer.
        /// </summary>
        public void Tick(float unscaledDeltaSeconds)
        {
            if (_disposed || _safeMode || !_dirty) return;
            if (unscaledDeltaSeconds <= 0f) return;

            _debounceRemaining -= unscaledDeltaSeconds;
            if (_debounceRemaining > 0f) return;

            _dirty = false;
            _debounceRemaining = 0f;
            _ = SaveAsync(SaveFlushReason.Debounced, CancellationToken.None);
        }

        public async Task<Result> ResetAsync()
        {
            if (_disposed) return Result.Fail(ErrorCodes.NotAvailable, "SaveService is disposed.");

            await _writeLock.WaitAsync().ConfigureAwait(false);
            try
            {
                DeleteIfExists(_tempPath);
                DeleteIfExists(_filePath);
                DeleteIfExists(_backupPath);

                _dirty = false;
                _debounceRemaining = 0f;
                _safeMode = false;
                _current = CreateDefault();
            }
            finally
            {
                _writeLock.Release();
            }

            Result cloud = Result.Ok();
            if (_cloud != null)
            {
                try
                {
                    cloud = await _cloud.DeleteAsync(CancellationToken.None).ConfigureAwait(false);
                    if (!cloud.IsSuccess)
                        _log?.Warn(LogChannel.Save, $"Local save wiped but cloud delete failed: {cloud.ErrorCode}.");
                }
                catch (Exception e)
                {
                    cloud = Result.Fail(ErrorCodes.SystemError, e.Message);
                }
            }

            RaiseLoaded(recovered: false, readOnly: false, migrated: false);
            return cloud;
        }

        private static void DeleteIfExists(string path)
        {
            try
            {
                if (File.Exists(path)) File.Delete(path);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        private long NowTicks()
        {
            if (_clock != null) return (long)_clock.NowUtcTicks;
            return DateTime.UtcNow.Ticks;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _writeLock.Dispose();
        }
    }
}

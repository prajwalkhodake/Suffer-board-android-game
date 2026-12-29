using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Skyrift.Core;

namespace Skyrift.Data
{
    /// <summary>The eight independently droppable save slices (TECH_DOC §4.15, §5.15).</summary>
    public enum SaveSlice
    {
        Run = 0,
        Ownership,
        Progression,
        Settings,
        Missions,
        Events,
        Stats,
        Economy
    }

    /// <summary>Why a save flush was requested. High-value reasons bypass the debounce window (§4.15).</summary>
    public enum SaveFlushReason
    {
        Debounced = 0,
        Manual,
        RunEnd,
        Purchase,
        Unlock,
        AppPause,
        Reset
    }

    /// <summary>Canonical slice names used as JSON keys and codec ids.</summary>
    public static class SaveSliceNames
    {
        public const string Run = "run";
        public const string Ownership = "ownership";
        public const string Progression = "progression";
        public const string Settings = "settings";
        public const string Missions = "missions";
        public const string Events = "events";
        public const string Stats = "stats";
        public const string Economy = "economy";

        public static readonly string[] All =
        {
            Run, Ownership, Progression, Settings, Missions, Events, Stats, Economy
        };

        public static string For(SaveSlice slice)
        {
            switch (slice)
            {
                case SaveSlice.Run: return Run;
                case SaveSlice.Ownership: return Ownership;
                case SaveSlice.Progression: return Progression;
                case SaveSlice.Settings: return Settings;
                case SaveSlice.Missions: return Missions;
                case SaveSlice.Events: return Events;
                case SaveSlice.Stats: return Stats;
                case SaveSlice.Economy: return Economy;
                default: return string.Empty;
            }
        }
    }

    /// <summary>Schema version constants (TECH_DOC §8.1). Never reuse or skip a version number.</summary>
    public static class SaveSchema
    {
        /// <summary>
        /// Current schema version. v1 was the initial save layout; v2 replaced the v1 boolean sound
        /// switches (<c>musicOn</c>/<c>sfxOn</c>) with <c>musicVolume</c>/<c>sfxVolume</c> and added the
        /// progression tutorial flag. Migration: <c>MigrationV1ToV2</c>.
        /// </summary>
        public const int CurrentVersion = 2;

        /// <summary>Oldest version with a migration hop to <see cref="CurrentVersion"/>.</summary>
        public const int MinSupportedVersion = 1;
    }

    /// <summary>
    /// Mutable JSON view of one save during load/migration (TECH_DOC §4.15, §8.1). Migration steps are pure
    /// functions over this document; typed slices are materialized only after the chain has run.
    /// </summary>
    public interface ISaveDocument
    {
        int SchemaVersion { get; set; }
        bool TryGetSlice(string sliceName, out JObject slice);
        void SetSlice(string sliceName, JObject slice);
        bool RemoveSlice(string sliceName);
        IEnumerable<string> SliceNames { get; }
    }

    /// <summary>One version hop <c>FromVersion → ToVersion</c> over the JSON document (TECH_DOC §8.1).</summary>
    public interface IMigrationStep
    {
        int FromVersion { get; }
        int ToVersion { get; }
        void Migrate(ISaveDocument document);
    }

    /// <summary>
    /// Authenticated encryption seam for save slices (TECH_DOC §4.15, §8.1). The shipped implementation is
    /// AES-256-GCM; tests may substitute a fake to simulate corruption or key rotation.
    /// </summary>
    public interface ISaveEncryptionProvider
    {
        int EncVersion { get; }
        byte[] Protect(byte[] plain);
        bool TryUnprotect(byte[] data, out byte[] plain);
    }

    /// <summary>
    /// A slice codec (TECH_DOC §4.15 extension point). A new <see cref="SaveSlice"/> value plus a codec is a
    /// new save node; the save service never needs to know what the slice contains.
    /// </summary>
    public interface ISaveSliceCodec
    {
        string SliceName { get; }
        object CreateDefault();
        object Deserialize(string json);
        string Serialize(object slice);
    }

    /// <summary>Durable player-state service contract (TECH_DOC §4.15).</summary>
    public interface ISaveService
    {
        SaveSnapshot Current { get; }

        /// <summary>True when the local file was written by a newer build (forward-compat safe mode, §8.1).</summary>
        bool IsReadOnlySafeMode { get; }

        Task<Result> LoadAsync(CancellationToken ct);
        Task<Result> SaveAsync(SaveFlushReason reason, CancellationToken ct);
        Task<Result> ResetAsync();
        void MarkDirty(SaveSlice slice);
        event Action<SaveLoadedEvent> Loaded;
    }

    /// <summary>Payload of <see cref="ISaveService.Loaded"/>. Carries recovery flags for analytics and tests.</summary>
    public sealed class SaveLoadedEvent
    {
        public readonly SaveSnapshot Snapshot;
        public readonly bool Recovered;
        public readonly bool ReadOnlySafeMode;
        public readonly bool Migrated;

        public SaveLoadedEvent(SaveSnapshot snapshot, bool recovered, bool readOnlySafeMode, bool migrated)
        {
            Snapshot = snapshot;
            Recovered = recovered;
            ReadOnlySafeMode = readOnlySafeMode;
            Migrated = migrated;
        }
    }
}

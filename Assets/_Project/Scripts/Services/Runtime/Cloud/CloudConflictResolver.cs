using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Skyrift.Core;
using Skyrift.Data;
using Skyrift.Services.Save;

namespace Skyrift.Services.Cloud
{
    public enum CloudSyncWinner
    {
        Local = 0,
        Remote
    }

    /// <summary>Outcome of one cloud reconciliation (TECH_DOC §4.17.1).</summary>
    public readonly struct CloudSyncDecision
    {
        public readonly CloudSyncWinner Winner;
        public readonly string Reason;
        public readonly SaveSnapshot Merged;
        public readonly bool Pushed;

        public CloudSyncDecision(CloudSyncWinner winner, string reason, SaveSnapshot merged, bool pushed)
        {
            Winner = winner;
            Reason = reason ?? string.Empty;
            Merged = merged;
            Pushed = pushed;
        }
    }

    /// <summary>
    /// Pure reconciliation rules for cloud saves (TECH_DOC §4.17.1). Kept static and deterministic so the
    /// conflict matrix is testable without files, network or timing.
    /// </summary>
    public static class CloudConflictResolver
    {
        /// <summary>
        /// Parses a cloud payload and migrates it to the current schema. Never throws; an unparseable payload
        /// or a missing migration hop becomes a failed Result so the local save wins safely.
        /// </summary>
        public static Result<SaveSnapshot> MigrateRemotePayload(string payloadJson, SaveMigrator migrator)
        {
            if (string.IsNullOrEmpty(payloadJson)) return Result<SaveSnapshot>.Fail(ErrorCodes.InvalidArgument, "Empty cloud payload.");

            JObject root;
            try
            {
                root = JObject.Parse(payloadJson);
            }
            catch (JsonException e)
            {
                return Result<SaveSnapshot>.Fail(ErrorCodes.CatalogInvalid, e.Message);
            }

            int version = root.Value<int?>("schemaVersion") ?? 0;
            if (version <= 0) return Result<SaveSnapshot>.Fail(ErrorCodes.CatalogInvalid, "Cloud save has no schemaVersion.");
            if (version > SaveSchema.CurrentVersion)
                return Result<SaveSnapshot>.Fail(ErrorCodes.NotAvailable, "Cloud save is newer than this build.");

            if (version < SaveSchema.CurrentVersion)
            {
                var document = new SaveDocument(version);
                if (root["slices"] is JObject slices)
                {
                    foreach (JProperty property in slices.Properties())
                    {
                        if (property.Value is JObject sliceObject) document.SetSlice(property.Name, sliceObject);
                    }
                }

                SaveMigrator chain = migrator ?? new SaveMigrator(new IMigrationStep[] { new MigrationV1ToV2() });
                Result migrated = chain.Migrate(document);
                if (!migrated.IsSuccess)
                    return Result<SaveSnapshot>.Fail(migrated.ErrorCode, migrated.Message);

                root["schemaVersion"] = SaveSchema.CurrentVersion;
                var rebuilt = new JObject();
                foreach (string name in document.SliceNames)
                {
                    if (document.TryGetSlice(name, out JObject slice) && slice != null) rebuilt[name] = slice;
                }
                root["slices"] = rebuilt;
            }

            try
            {
                SaveSnapshot snapshot = root.ToObject<SaveSnapshot>();
                if (snapshot == null) return Result<SaveSnapshot>.Fail(ErrorCodes.CatalogInvalid, "Cloud save could not be materialized.");
                if (snapshot.slices == null) snapshot.slices = new SaveSlices();
                snapshot.schemaVersion = SaveSchema.CurrentVersion;
                return Result<SaveSnapshot>.Ok(snapshot);
            }
            catch (JsonException e)
            {
                return Result<SaveSnapshot>.Fail(ErrorCodes.CatalogInvalid, e.Message);
            }
        }

        /// <summary>
        /// Applies §4.17.1: remote wins only when it is both a higher revision and newer than the local sync
        /// baseline; otherwise local wins. Stats and Progression are max-merged; Economy and Ownership are
        /// taken wholesale from the winner.
        /// </summary>
        public static CloudSyncDecision Resolve(SaveSnapshot local, SaveSnapshot remote, long syncBaselineTicks)
        {
            if (local == null) throw new ArgumentNullException(nameof(local));

            bool hasRemote = remote != null;
            bool remoteWins = hasRemote
                              && remote.revision > local.revision
                              && remote.updatedAtUtcTicks > syncBaselineTicks;

            SaveSnapshot winner = remoteWins ? remote.DeepClone() : local.DeepClone();
            SaveSnapshot loser = remoteWins ? local : remote;
            if (loser != null)
            {
                MaxMergeStats(winner.slices.stats, loser.slices.stats);
                MaxMergeProgression(winner.slices.progression, loser.slices.progression);
            }

            string reason;
            if (!hasRemote) reason = "no_remote";
            else if (remoteWins) reason = "remote_newer";
            else if (remote.revision > local.revision) reason = "remote_not_newer_than_baseline";
            else reason = "local_revision_ahead";

            return new CloudSyncDecision(remoteWins ? CloudSyncWinner.Remote : CloudSyncWinner.Local,
                reason, winner, pushed: false);
        }

        private static void MaxMergeStats(StatsSlice target, StatsSlice other)
        {
            if (target == null || other == null) return;

            target.runsStarted = Math.Max(target.runsStarted, other.runsStarted);
            target.runsCompleted = Math.Max(target.runsCompleted, other.runsCompleted);
            target.totalDistance = Math.Max(target.totalDistance, other.totalDistance);
            target.totalCoins = Math.Max(target.totalCoins, other.totalCoins);
            target.totalKeys = Math.Max(target.totalKeys, other.totalKeys);
            target.continuesUsed = Math.Max(target.continuesUsed, other.continuesUsed);
            target.playSeconds = Math.Max(target.playSeconds, other.playSeconds);

            var byCause = new Dictionary<string, long>(StringComparer.Ordinal);
            AddCrashes(byCause, target.crashesByCause);
            AddCrashes(byCause, other.crashesByCause);
            var merged = new List<CrashCountRow>(byCause.Count);
            foreach (KeyValuePair<string, long> pair in byCause)
                if (!string.IsNullOrEmpty(pair.Key)) merged.Add(new CrashCountRow { cause = pair.Key, count = pair.Value });
            merged.Sort((a, b) => string.CompareOrdinal(a.cause, b.cause));
            target.crashesByCause = merged.ToArray();
        }

        private static void AddCrashes(Dictionary<string, long> into, CrashCountRow[] rows)
        {
            if (rows == null) return;
            for (int i = 0; i < rows.Length; i++)
            {
                CrashCountRow row = rows[i];
                if (row == null || string.IsNullOrEmpty(row.cause)) continue;
                into.TryGetValue(row.cause, out long existing);
                into[row.cause] = Math.Max(existing, row.count);
            }
        }

        private static void MaxMergeProgression(ProgressionSlice target, ProgressionSlice other)
        {
            if (target == null || other == null) return;

            target.playerLevel = Math.Max(target.playerLevel, other.playerLevel);
            target.xp = Math.Max(target.xp, other.xp);
            target.highestScore = Math.Max(target.highestScore, other.highestScore);
            target.tutorialCompleted = target.tutorialCompleted || other.tutorialCompleted;

            MaxMergeLevels(target.powerUpLevels, other.powerUpLevels);
            MaxMergeLevels(target.characterLevels, other.characterLevels);
            MaxMergeMissionSets(target.missions, other.missions);
        }

        private static void MaxMergeLevels(Dictionary<string, int> target, Dictionary<string, int> other)
        {
            target ??= new Dictionary<string, int>(StringComparer.Ordinal);
            if (other == null) return;
            foreach (KeyValuePair<string, int> pair in other)
            {
                target.TryGetValue(pair.Key, out int existing);
                target[pair.Key] = Math.Max(existing, pair.Value);
            }
        }

        private static void MaxMergeMissionSets(Dictionary<string, MissionSetSave> target, Dictionary<string, MissionSetSave> other)
        {
            target ??= new Dictionary<string, MissionSetSave>(StringComparer.Ordinal);
            if (other == null) return;

            foreach (KeyValuePair<string, MissionSetSave> pair in other)
            {
                if (!target.TryGetValue(pair.Key, out MissionSetSave mine) || mine == null)
                {
                    target[pair.Key] = pair.Value;
                    continue;
                }

                mine.completed = mine.completed || pair.Value.completed;
                var rows = new Dictionary<string, MissionProgressSave>(StringComparer.Ordinal);
                if (mine.progress != null)
                    for (int i = 0; i < mine.progress.Length; i++)
                        if (mine.progress[i] != null) rows[mine.progress[i].missionId] = mine.progress[i];

                if (pair.Value.progress != null)
                {
                    for (int i = 0; i < pair.Value.progress.Length; i++)
                    {
                        MissionProgressSave theirs = pair.Value.progress[i];
                        if (theirs == null) continue;
                        if (rows.TryGetValue(theirs.missionId, out MissionProgressSave existing))
                        {
                            existing.value = Math.Max(existing.value, theirs.value);
                            existing.completed = existing.completed || theirs.completed;
                        }
                        else
                        {
                            rows[theirs.missionId] = theirs;
                        }
                    }
                }

                var merged = new List<MissionProgressSave>(rows.Values);
                merged.Sort((a, b) => string.CompareOrdinal(a.missionId, b.missionId));
                mine.progress = merged.ToArray();
            }
        }
    }
}

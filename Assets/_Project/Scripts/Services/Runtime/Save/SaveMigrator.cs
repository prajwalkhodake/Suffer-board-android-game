using System;
using System.Collections.Generic;
using Skyrift.Core;
using Skyrift.Data;
using Newtonsoft.Json.Linq;

namespace Skyrift.Services.Save
{
    /// <summary>
    /// Applies <see cref="IMigrationStep"/> hops in order until <see cref="SaveSchema.CurrentVersion"/>
    /// (TECH_DOC §8.1). A missing hop fails the chain at boot/validation; at load time it degrades to
    /// defaults with <c>save_recovered</c> rather than throwing.
    /// </summary>
    public sealed class SaveMigrator
    {
        private readonly List<IMigrationStep> _steps;

        public SaveMigrator(IEnumerable<IMigrationStep> steps)
        {
            _steps = new List<IMigrationStep>(steps ?? Array.Empty<IMigrationStep>());
            _steps.Sort((a, b) => a.FromVersion.CompareTo(b.FromVersion));
        }

        public IReadOnlyList<IMigrationStep> Steps => _steps;

        /// <summary>Every hop from <see cref="SaveSchema.MinSupportedVersion"/> to current is present and contiguous.</summary>
        public bool IsChainComplete(out string error)
        {
            error = null;
            for (int version = SaveSchema.MinSupportedVersion; version < SaveSchema.CurrentVersion; version++)
            {
                IMigrationStep step = Find(version);
                if (step == null)
                {
                    error = $"Missing save migration hop {version} → {version + 1}.";
                    return false;
                }
                if (step.ToVersion != version + 1)
                {
                    error = $"Save migration from {version} targets {step.ToVersion}; hops must be N → N+1.";
                    return false;
                }
            }

            for (int i = 0; i < _steps.Count; i++)
            {
                if (_steps[i].ToVersion <= _steps[i].FromVersion)
                {
                    error = $"Save migration step {_steps[i].GetType().Name} has non-increasing versions.";
                    return false;
                }
            }

            return true;
        }

        /// <summary>Migrates <paramref name="document"/> in place. Never throws for a missing hop.</summary>
        public Result Migrate(ISaveDocument document)
        {
            if (document == null) return Result.Fail(ErrorCodes.InvalidArgument, "Save document is null.");

            int version = document.SchemaVersion;
            if (version > SaveSchema.CurrentVersion)
                return Result.Fail(ErrorCodes.NotAvailable, $"Save schema {version} is newer than supported {SaveSchema.CurrentVersion}.");

            int guard = 0;
            while (version < SaveSchema.CurrentVersion)
            {
                if (++guard > 64) return Result.Fail(ErrorCodes.SystemError, "Migration loop detected.");
                IMigrationStep step = Find(version);
                if (step == null)
                    return Result.Fail(ErrorCodes.NotAvailable, $"No save migration registered for version {version}.");

                step.Migrate(document);
                version = step.ToVersion;
                document.SchemaVersion = version;
            }

            return Result.Ok();
        }

        private IMigrationStep Find(int fromVersion)
        {
            for (int i = 0; i < _steps.Count; i++)
                if (_steps[i].FromVersion == fromVersion) return _steps[i];
            return null;
        }
    }

    /// <summary>
    /// v1 → v2: replaces the boolean sound switches (<c>musicOn</c>/<c>sfxOn</c>) with volume scalars
    /// (<c>musicVolume</c>/<c>sfxVolume</c>) and adds the optional progression tutorial flag. Only the
    /// affected nodes are touched; unknown/extra fields are preserved (TECH_DOC §8.2).
    /// </summary>
    public sealed class MigrationV1ToV2 : IMigrationStep
    {
        public int FromVersion => 1;
        public int ToVersion => 2;

        public void Migrate(ISaveDocument document)
        {
            if (document == null) return;

            if (document.TryGetSlice(SaveSliceNames.Settings, out JObject settings) && settings != null)
            {
                if (settings.TryGetValue("musicOn", out JToken musicOn) && musicOn.Type == JTokenType.Boolean)
                    settings["musicVolume"] = musicOn.Value<bool>() ? 1f : 0f;
                if (settings.TryGetValue("sfxOn", out JToken sfxOn) && sfxOn.Type == JTokenType.Boolean)
                    settings["sfxVolume"] = sfxOn.Value<bool>() ? 1f : 0f;

                settings.Remove("musicOn");
                settings.Remove("sfxOn");
                document.SetSlice(SaveSliceNames.Settings, settings);
            }

            if (document.TryGetSlice(SaveSliceNames.Progression, out JObject progression) && progression != null)
            {
                if (!progression.ContainsKey("tutorialCompleted"))
                    progression["tutorialCompleted"] = false;
                document.SetSlice(SaveSliceNames.Progression, progression);
            }
        }
    }
}

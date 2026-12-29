using System;
using UnityEngine;

namespace Skyrift.Data
{
    [Serializable]
    public struct RemoteConfigEntry
    {
        public string key;
        public string value;
    }

    /// <summary>
    /// Offline defaults for every Remote Config key (TECH_DOC §4.16, §9). Values are stored as strings and
    /// parsed/typed by <c>RemoteConfigService</c> using the single key registry, so adding a key is a row
    /// here plus one declaration in <c>RemoteConfigKeys</c>. This asset never holds vendor SDK state.
    /// </summary>
    [CreateAssetMenu(fileName = "RemoteConfigDefaults", menuName = "Skyrift/Config/Remote Config Defaults")]
    public sealed class RemoteConfigDefaults : DefinitionBase
    {
        public RemoteConfigEntry[] entries = Array.Empty<RemoteConfigEntry>();

        public bool TryGet(string key, out string value)
        {
            if (entries != null)
            {
                for (int i = 0; i < entries.Length; i++)
                {
                    if (entries[i].key == key)
                    {
                        value = entries[i].value ?? string.Empty;
                        return true;
                    }
                }
            }
            value = null;
            return false;
        }

        public override void Validate(ValidationReport report)
        {
            base.Validate(report);
            const string t = nameof(RemoteConfigDefaults);

            if (entries == null || entries.Length == 0)
            {
                report.Error(t, Id, "entries", "Remote Config defaults must not be empty.");
                return;
            }

            var seen = new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < entries.Length; i++)
            {
                if (string.IsNullOrEmpty(entries[i].key))
                    report.Error(t, Id, "entry_key", $"entries[{i}].key is empty.");
                else if (!seen.Add(entries[i].key))
                    report.Error(t, Id, "entry_unique", $"Duplicate Remote Config key '{entries[i].key}'.");
            }
        }
    }
}

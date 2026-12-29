using System;
using System.Collections.Generic;
using UnityEngine;

namespace Skyrift.Data
{
    /// <summary>One weighted row of a reward table (TECH_DOC §5.9).</summary>
    [Serializable]
    public sealed class RewardEntry
    {
        [Tooltip("Unique id within this table; referenced by guaranteedEntryIds and pity rules.")]
        public string entryId;

        [Min(0f)] public float weight = 1f;

        public RewardBundle bundle = new RewardBundle();

        [Tooltip("Entry is ineligible below this player level. 0 = always eligible.")]
        [Min(0)] public int minPlayerLevel;

        [Tooltip("Maximum times this entry may roll per session. 0 = unlimited.")]
        [Min(0)] public int maxPerSession;
    }

    /// <summary>
    /// Pity rule: after <see cref="threshold"/> rolls of <see cref="tableId"/> (empty = the owning table)
    /// without a forced entry, the next roll is forced to <see cref="forcedEntryId"/>.
    /// </summary>
    [Serializable]
    public sealed class PityRule
    {
        [Tooltip("Table whose roll counter drives the pity. Empty = this table's id.")]
        public string tableId;

        [Min(1)] public int threshold = 10;

        [Tooltip("Entry id inside this table that is forced when the threshold is reached.")]
        public string forcedEntryId;
    }

    /// <summary>
    /// Weighted reward table with optional guarantees and pity (TECH_DOC §5.9, §4.14). The resolver
    /// interprets all fields; adding a new box or reward source is a new asset.
    /// </summary>
    [CreateAssetMenu(fileName = "RewardTableDefinition", menuName = "Skyrift/Rewards/Reward Table")]
    public sealed class RewardTableDefinition : DefinitionBase
    {
        public RewardEntry[] entries = Array.Empty<RewardEntry>();

        [Tooltip("Minimum and maximum rolls per open. 1 <= x <= y.")]
        public Vector2Int rolls = new Vector2Int(1, 1);

        [Tooltip("Entry ids that are always granted once per open, in addition to weighted rolls.")]
        public string[] guaranteedEntryIds = Array.Empty<string>();

        public PityRule[] pityRules = Array.Empty<PityRule>();

        public override void Validate(ValidationReport report)
        {
            base.Validate(report);
            const string t = nameof(RewardTableDefinition);

            if (entries == null || entries.Length == 0)
            {
                report.Error(t, Id, "entries", "At least one reward entry is required.");
                return;
            }

            if (rolls.x < 1 || rolls.y < rolls.x)
                report.Error(t, Id, "rolls", "rolls must satisfy 1 <= x <= y.");

            var seen = new HashSet<string>();
            float totalWeight = 0f;
            for (int i = 0; i < entries.Length; i++)
            {
                RewardEntry e = entries[i];
                if (e == null) { report.Error(t, Id, "entry_null", $"entries[{i}] is null."); continue; }
                if (string.IsNullOrEmpty(e.entryId)) report.Error(t, Id, "entry_id", $"entries[{i}].entryId is required.");
                else if (!seen.Add(e.entryId)) report.Error(t, Id, "entry_unique", $"Duplicate entry id '{e.entryId}'.");
                if (e.weight < 0f) report.Error(t, Id, "weight", $"entries[{i}].weight must be >= 0.");
                if (e.bundle == null || !e.bundle.HasContent)
                    report.Error(t, Id, "bundle", $"entries[{i}].bundle must contain at least one reward.");
                totalWeight += Mathf.Max(0f, e.weight);
            }

            if (totalWeight <= 0f) report.Error(t, Id, "total_weight", "Sum of entry weights must be > 0.");

            if (guaranteedEntryIds != null)
            {
                for (int i = 0; i < guaranteedEntryIds.Length; i++)
                    if (!seen.Contains(guaranteedEntryIds[i]))
                        report.Error(t, Id, "guaranteed_ref", $"guaranteedEntryIds[{i}] '{guaranteedEntryIds[i]}' does not match any entry.");
            }

            if (pityRules != null)
            {
                for (int i = 0; i < pityRules.Length; i++)
                {
                    PityRule p = pityRules[i];
                    if (p == null) { report.Error(t, Id, "pity_null", $"pityRules[{i}] is null."); continue; }
                    if (p.threshold <= 0) report.Error(t, Id, "pity_threshold", $"pityRules[{i}].threshold must be > 0.");
                    if (string.IsNullOrEmpty(p.forcedEntryId) || !seen.Contains(p.forcedEntryId))
                        report.Error(t, Id, "pity_entry", $"pityRules[{i}].forcedEntryId must exist in entries.");
                }
            }
        }
    }
}

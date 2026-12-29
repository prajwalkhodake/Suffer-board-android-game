using System;
using System.Collections.Generic;
using UnityEngine;

namespace Skyrift.Data
{
    /// <summary>Stacking rule for a power-up that is activated while already active (TECH_DOC §4.10).</summary>
    public enum StackingRule
    {
        RefreshDuration = 0,
        ExtendDuration,
        ReplaceWithLonger,
        AddCharges,
        IgnoreWhileActive,
        QueueUntilExpired
    }

    /// <summary>
    /// Well-known effect channels (TECH_DOC §4.10). A power-up that only contributes to these needs no
    /// code: the service aggregates active contributions and the run reads the resulting channel value.
    /// </summary>
    public enum PowerUpChannel
    {
        Speed = 0,
        JumpHeight,
        PickupRadius,
        ScoreMultiplier,
        CrashAbsorb,
        Invulnerability,
        FxIntensity
    }

    [Serializable]
    public sealed class PowerUpChannelContribution
    {
        public PowerUpChannel channel;
        [Tooltip("Magnitude in the channel's unit: fractional bonus for Speed/JumpHeight, metres for PickupRadius, multiplier for ScoreMultiplier, charges/flag for CrashAbsorb/Invulnerability, 0..1 for FxIntensity.")]
        public float magnitude = 1f;

        [Tooltip("Optional curve over normalised remaining life (X=0 at activation, X=1 at expiry). Empty = constant magnitude.")]
        public AnimationCurve curve;

        public float Evaluate(float normalizedLife)
        {
            float t = Mathf.Clamp01(normalizedLife);
            if (curve == null || curve.length == 0) return magnitude;
            return magnitude * curve.Evaluate(t);
        }
    }

    [Serializable]
    public sealed class PowerUpLevelEntry
    {
        [Min(1)] public int level = 1;
        [Tooltip("Multiplier applied to baseDurationSeconds at this level.")]
        [Min(0f)] public float durationMultiplier = 1f;
        [Tooltip("Extra charges granted above the base one, clamped to maxCharges.")]
        [Min(0)] public int chargeBonus;
        [Tooltip("Soft-currency cost to reach this level from the previous one. 0 for level 1.")]
        [Min(0)] public int upgradeCost;
    }

    /// <summary>
    /// Level table for a power-up (TECH_DOC §4.10). Levels are contiguous from 1 and upgrade costs are
    /// non-decreasing, checked by <see cref="ValidateLevels"/>.
    /// </summary>
    [Serializable]
    public sealed class PowerUpLevelTable
    {
        public List<PowerUpLevelEntry> levels = new List<PowerUpLevelEntry> { new PowerUpLevelEntry { level = 1 } };

        /// <summary>Clamped lookup; a level outside the table resolves to the nearest authored row.</summary>
        public PowerUpLevelEntry EntryFor(int level)
        {
            if (levels == null || levels.Count == 0) return new PowerUpLevelEntry();
            for (int i = 0; i < levels.Count; i++)
            {
                if (levels[i] != null && levels[i].level == level) return levels[i];
            }

            int index = Mathf.Clamp(level - 1, 0, levels.Count - 1);
            return levels[index] ?? new PowerUpLevelEntry();
        }

        public int MaxLevel => levels == null || levels.Count == 0 ? 1 : levels[levels.Count - 1].level;
    }

    /// <summary>
    /// A power-up archetype (TECH_DOC §5.8, §7.2). Stacking, priority, duration, charges and channel
    /// contributions are all data; adding a variant that touches only known channels is a new asset.
    /// </summary>
    [CreateAssetMenu(fileName = "PowerUpDefinition", menuName = "Skyrift/PowerUps/PowerUp")]
    public sealed class PowerUpDefinition : DefinitionBase
    {
        [Tooltip("HUD/icon address.")]
        public string iconAddress;

        [Tooltip("HUD icon address; falls back to iconAddress when empty.")]
        public string hudIconAddress;

        public StackingRule stackingRule = StackingRule.RefreshDuration;

        [Tooltip("Higher wins when two power-ups conflict on the same channel.")]
        public int priority;

        [Min(0.1f)] public float baseDurationSeconds = 10f;

        [Min(1)] public int maxCharges = 1;

        public PowerUpLevelTable levelTable = new PowerUpLevelTable();

        [Tooltip("Optional Addressables key for a custom PowerUpEffectBehaviour asset.")]
        public string effectBehaviourAddress;

        [Tooltip("Optional IActorCondition id resolved at activation time.")]
        public string activationConditionId;

        public PowerUpChannelContribution[] channels = Array.Empty<PowerUpChannelContribution>();

        [Tooltip("Collectible id that grants this power-up when picked up.")]
        public string pickupCollectibleId;

        public string sfxId;
        public string vfxKey;

        public override void Validate(ValidationReport report)
        {
            base.Validate(report);
            const string t = nameof(PowerUpDefinition);

            if (baseDurationSeconds <= 0f) report.Error(t, Id, "duration", "baseDurationSeconds must be > 0.");
            if (maxCharges < 1) report.Error(t, Id, "charges", "maxCharges must be >= 1.");
            ValidateLevels(report);

            if (channels != null)
            {
                for (int i = 0; i < channels.Length; i++)
                {
                    PowerUpChannelContribution c = channels[i];
                    if (c == null) { report.Error(t, Id, "channel_null", $"channels[{i}] is null."); continue; }
                    if (c.channel == PowerUpChannel.ScoreMultiplier && c.magnitude < 1f)
                        report.Error(t, Id, "score_multiplier", $"channels[{i}] ScoreMultiplier must be >= 1.");
                }
            }
        }

        private void ValidateLevels(ValidationReport report)
        {
            const string t = nameof(PowerUpDefinition);
            if (levelTable == null || levelTable.levels == null || levelTable.levels.Count == 0)
            {
                report.Error(t, Id, "levels", "levelTable needs at least a level 1 row.");
                return;
            }

            int previousCost = int.MinValue;
            for (int i = 0; i < levelTable.levels.Count; i++)
            {
                PowerUpLevelEntry entry = levelTable.levels[i];
                if (entry == null) { report.Error(t, Id, "level_null", $"levelTable.levels[{i}] is null."); continue; }
                if (entry.level != i + 1)
                    report.Error(t, Id, "levels_contiguous", $"levelTable.levels[{i}].level must be {i + 1} (contiguous from 1).");
                if (entry.durationMultiplier <= 0f)
                    report.Error(t, Id, "duration_multiplier", $"level {entry.level} durationMultiplier must be > 0.");
                if (entry.upgradeCost < 0)
                    report.Error(t, Id, "upgrade_cost", $"level {entry.level} upgradeCost must be >= 0.");
                if (entry.upgradeCost < previousCost)
                    report.Error(t, Id, "upgrade_cost_order", $"level {entry.level} upgradeCost must be non-decreasing.");
                if (entry.level == 1 && entry.upgradeCost != 0)
                    report.Error(t, Id, "level1_cost", "level 1 upgradeCost must be 0.");
                previousCost = entry.upgradeCost;
            }
        }
    }
}

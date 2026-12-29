using UnityEngine;

namespace Skyrift.Data
{
    /// <summary>
    /// A character perk (TECH_DOC §4.14, §5.1). Perks contribute to the same effect channels as power-ups,
    /// so a new perk on an existing channel is data only. Gameplay applies the contribution as a modifier.
    /// </summary>
    [CreateAssetMenu(fileName = "PerkDefinition", menuName = "Skyrift/Meta/Perk")]
    public sealed class PerkDefinition : DefinitionBase
    {
        [Tooltip("Localization key for the perk description.")]
        public string descriptionKey;

        [Tooltip("Effect channel the perk contributes to.")]
        public PowerUpChannel channel = PowerUpChannel.Speed;

        [Tooltip("Channel unit: fractional bonus for Speed/JumpHeight, metres for PickupRadius, multiplier for ScoreMultiplier.")]
        public float magnitude = 0.02f;

        public override void Validate(ValidationReport report)
        {
            base.Validate(report);
            const string t = nameof(PerkDefinition);

            if (magnitude == 0f || float.IsNaN(magnitude) || float.IsInfinity(magnitude))
                report.Error(t, Id, "magnitude", "magnitude must be a finite, non-zero value.");
            if (Mathf.Abs(magnitude) > 2f)
                report.Warn(t, Id, "magnitude_range", "Perk magnitude is unusually large; check the channel unit.");
        }
    }
}

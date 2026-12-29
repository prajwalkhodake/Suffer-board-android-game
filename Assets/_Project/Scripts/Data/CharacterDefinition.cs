using System;
using UnityEngine;

namespace Skyrift.Data
{
    /// <summary>How an owned thing (character, cosmetic, trail) is obtained (TECH_DOC §5.1, §5.2).</summary>
    public enum UnlockKind
    {
        Free = 0,
        SoftCurrency,
        HardCurrency,
        Keys,
        Event,
        Achievement
    }

    /// <summary>Purely cosmetic character statistics; never read by gameplay balance (TECH_DOC §5.1).</summary>
    [Serializable]
    public struct CharacterStats
    {
        [Tooltip("Cosmetic voice pitch multiplier for placeholder barks.")]
        public float voicePitch;

        [Tooltip("Trail emitter offset in metres.")]
        public float trailOffset;
    }

    /// <summary>
    /// A playable character (TECH_DOC §5.1, §7.1). Adding a character is a new asset plus optional
    /// cosmetic assets and, when it has a perk, a <see cref="PerkDefinition"/> — never a code change.
    /// </summary>
    [CreateAssetMenu(fileName = "CharacterDefinition", menuName = "Skyrift/Meta/Character")]
    public sealed class CharacterDefinition : DefinitionBase
    {
        [Tooltip("Localization key for the character description.")]
        public string descriptionKey;

        [Tooltip("Addressables key of the portrait sprite used by character select.")]
        public string portraitAddress;

        [Tooltip("Addressables key of the character prefab. The prefab root carries PlayerAvatar.")]
        public string prefabAddress;

        public UnlockKind unlockKind = UnlockKind.Free;

        [Tooltip("Price entries; at most two. Empty for Free.")]
        public CurrencyAmount[] unlockPrice = Array.Empty<CurrencyAmount>();

        [Tooltip("Optional perk id resolved in the perk catalog.")]
        public string perkId;

        [Tooltip("The outfit this character wears when no outfit is selected.")]
        public string defaultOutfitId;

        public CharacterStats stats;

        [Min(0)] public int sortOrder;

        [Tooltip("Retired content stays resolvable for old saves but is never offered (TECH_DOC §8.3).")]
        public bool retired;

        public override void Validate(ValidationReport report)
        {
            base.Validate(report);
            const string t = nameof(CharacterDefinition);

            if (string.IsNullOrEmpty(descriptionKey))
                report.Error(t, Id, "description_key", "descriptionKey is required.");
            if (string.IsNullOrEmpty(portraitAddress))
                report.Error(t, Id, "portrait_address", "portraitAddress is required.");
            if (string.IsNullOrEmpty(prefabAddress))
                report.Error(t, Id, "prefab_address", "prefabAddress is required.");
            if (string.IsNullOrEmpty(defaultOutfitId))
                report.Error(t, Id, "default_outfit", "defaultOutfitId is required.");
            if (sortOrder < 0)
                report.Error(t, Id, "sort_order", "sortOrder must be >= 0.");

            ValidateUnlock(t, unlockKind, unlockPrice, report);
        }

        /// <summary>Shared unlock-price rule for characters, outfits, boards and trails (§5.1, §5.2).</summary>
        internal static void ValidateUnlock(string type, UnlockKind kind, CurrencyAmount[] price, ValidationReport report)
        {
            if (price != null && price.Length > 2)
                report.Error(type, "-", "unlock_price", "unlockPrice may contain at most two entries.");

            if (price != null)
            {
                for (int i = 0; i < price.Length; i++)
                {
                    if (string.IsNullOrEmpty(price[i].currencyId) || price[i].amount < 0)
                        report.Error(type, "-", "unlock_price", $"unlockPrice[{i}] must have a currencyId and a non-negative amount.");
                }
            }

            bool hasPositivePrice = false;
            if (price != null)
                for (int i = 0; i < price.Length; i++)
                    if (price[i].amount > 0) hasPositivePrice = true;

            if (kind == UnlockKind.Free && hasPositivePrice)
                report.Error(type, "-", "free_price", "A Free item must not carry a price.");

            if (kind == UnlockKind.SoftCurrency && !hasPositivePrice)
                report.Error(type, "-", "price_missing", "A SoftCurrency item needs a positive price.");
            if (kind == UnlockKind.HardCurrency && !hasPositivePrice)
                report.Error(type, "-", "price_missing", "A HardCurrency item needs a positive price.");
            if (kind == UnlockKind.Keys && !hasPositivePrice)
                report.Error(type, "-", "price_missing", "A Keys item needs a positive price.");
        }
    }
}

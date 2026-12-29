using System;
using UnityEngine;

namespace Skyrift.Data
{
    /// <summary>Shared authoring shape of outfits, boards and trails (TECH_DOC §5.2).</summary>
    public abstract class CosmeticDefinition : DefinitionBase
    {
        [Tooltip("Localization key for the cosmetic description.")]
        public string descriptionKey;

        [Tooltip("Outfit only: the character this outfit belongs to.")]
        public string ownerCharacterId;

        [Tooltip("Addressables key of the visual prefab (or material variant host).")]
        public string prefabAddress;

        [Tooltip("Addressables key / material name of the colour variant.")]
        public string materialVariantAddress;

        public UnlockKind unlockKind = UnlockKind.SoftCurrency;

        public CurrencyAmount[] unlockPrice = Array.Empty<CurrencyAmount>();

        [Tooltip("Exactly one default per owner (per type) is required.")]
        public bool isDefault;

        [Min(0)] public int sortOrder;

        public bool retired;

        public override void Validate(ValidationReport report)
        {
            base.Validate(report);
            string t = GetType().Name;

            if (string.IsNullOrEmpty(descriptionKey))
                report.Error(t, Id, "description_key", "descriptionKey is required.");
            if (string.IsNullOrEmpty(prefabAddress))
                report.Error(t, Id, "prefab_address", "prefabAddress is required.");
            if (string.IsNullOrEmpty(materialVariantAddress))
                report.Error(t, Id, "material_address", "materialVariantAddress is required.");
            if (sortOrder < 0)
                report.Error(t, Id, "sort_order", "sortOrder must be >= 0.");

            if (this is OutfitDefinition && string.IsNullOrEmpty(ownerCharacterId))
                report.Error(t, Id, "owner_character", "An outfit must name its ownerCharacterId.");
            if (this is OutfitDefinition && isDefault && unlockKind != UnlockKind.Free)
                report.Error(t, Id, "default_not_free", "A default outfit must be Free.");

            CharacterDefinition.ValidateUnlock(t, unlockKind, unlockPrice, report);
        }
    }

    [CreateAssetMenu(fileName = "OutfitDefinition", menuName = "Skyrift/Meta/Outfit")]
    public sealed class OutfitDefinition : CosmeticDefinition
    {
    }

    [CreateAssetMenu(fileName = "BoardDefinition", menuName = "Skyrift/Meta/Board")]
    public sealed class BoardDefinition : CosmeticDefinition
    {
    }

    [CreateAssetMenu(fileName = "TrailDefinition", menuName = "Skyrift/Meta/Trail")]
    public sealed class TrailDefinition : CosmeticDefinition
    {
    }
}

using UnityEngine;

namespace Skyrift.Data
{
    /// <summary>
    /// One pickup archetype (TECH_DOC §5.6). The kind selects the award route
    /// (<c>ICollectibleKindBehaviour</c> in Gameplay); everything else is data so a new coin tier, key,
    /// gem, power-up capsule or mystery box is a row and a prefab, never a code edit.
    /// </summary>
    [CreateAssetMenu(fileName = "CollectibleDefinition", menuName = "Skyrift/Collectibles/Collectible")]
    public sealed class CollectibleDefinition : DefinitionBase
    {
        [Tooltip("Drives award routing in Gameplay.")]
        public CollectibleKind kind = CollectibleKind.Coin;

        [Tooltip("Addressables key of the prefab. M2 resolves it through the local catalog.")]
        public string prefabAddress;

        [Tooltip("Units granted per pickup. Currency kinds credit this many units of currencyId.")]
        [Min(0)] public int baseValue = 1;

        [Tooltip("Currency credited for Coin/Key/Gem kinds.")]
        public string currencyId = CurrencyIds.Coins;

        [Tooltip("Power-up granted when kind == PowerUpPickup.")]
        public string powerUpId;

        [Tooltip("Reward table rolled when kind == MysteryBox.")]
        public string rewardTableId;

        [Tooltip("Base pickup radius in metres. Magnet contribution is added by the power-up channel.")]
        [Min(0.05f)] public float pickupRadius = 0.9f;

        [Tooltip("Whether attractor channels may pull this pickup toward the player.")]
        public bool attractable = true;

        [Tooltip("PoolCatalog key for this pickup's prefab.")]
        public string poolKey;

        [Tooltip("Sfx cue id resolved by the audio catalog.")]
        public string sfxId;

        [Tooltip("VFX key resolved by the VFX catalog when M6 lands; optional in M2.")]
        public string vfxKey;

        [Tooltip("Letter symbol (A-Z) for WordCollectible-style events; required when kind == Letter.")]
        public string letterSymbol;

        [Tooltip("Collectible ids a word event may place for this pickup; letter collectibles only.")]
        [Min(0)] public int scoreWeightOverride = 0;

        public bool IsCurrencyKind => kind == CollectibleKind.Coin || kind == CollectibleKind.Key || kind == CollectibleKind.Gem;

        public override void Validate(ValidationReport report)
        {
            base.Validate(report);
            const string t = nameof(CollectibleDefinition);

            if (string.IsNullOrEmpty(poolKey)) report.Error(t, Id, "pool_key", "poolKey is required.");
            if (string.IsNullOrEmpty(prefabAddress)) report.Error(t, Id, "prefab", "prefabAddress is required.");
            if (baseValue < 0) report.Error(t, Id, "base_value", "baseValue must be >= 0.");
            if (pickupRadius <= 0f) report.Error(t, Id, "pickup_radius", "pickupRadius must be > 0.");

            switch (kind)
            {
                case CollectibleKind.Coin:
                case CollectibleKind.Key:
                case CollectibleKind.Gem:
                    if (string.IsNullOrEmpty(currencyId))
                        report.Error(t, Id, "currency", "Currency collectibles need a currencyId.");
                    break;

                case CollectibleKind.PowerUpPickup:
                    if (string.IsNullOrEmpty(powerUpId))
                        report.Error(t, Id, "power_up", "PowerUpPickup collectibles need a powerUpId.");
                    break;

                case CollectibleKind.MysteryBox:
                    if (string.IsNullOrEmpty(rewardTableId))
                        report.Error(t, Id, "reward_table", "MysteryBox collectibles need a rewardTableId.");
                    break;

                case CollectibleKind.Letter:
                    if (string.IsNullOrEmpty(letterSymbol) || letterSymbol.Length != 1)
                        report.Error(t, Id, "letter", "Letter collectibles need a one-character letterSymbol.");
                    break;
            }
        }
    }
}

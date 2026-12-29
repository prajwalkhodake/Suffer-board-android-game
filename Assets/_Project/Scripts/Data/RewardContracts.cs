using System;
using System.Threading;
using System.Threading.Tasks;
using Skyrift.Core;
using Skyrift.Core.Randomization;

namespace Skyrift.Data
{
    /// <summary>Currency ids shipped by the base game. New currencies are new ids, never new code branches.</summary>
    public static class CurrencyIds
    {
        public const string Coins = "coins";
        public const string Keys = "keys";
        public const string Gems = "gems";
    }

    /// <summary>Why a currency was spent. Recorded on every wallet ledger row (§4.13).</summary>
    public enum SpendReason
    {
        Unknown = 0,
        Continue,
        Shop,
        Reroll,
        Upgrade,
        Debug
    }

    /// <summary>Why a currency/item was granted. Recorded on every wallet ledger row (§4.13).</summary>
    public enum GrantReason
    {
        Unknown = 0,
        RunReward,
        Collectible,
        MysteryBox,
        WordEvent,
        Mission,
        MissionSet,
        DailyReward,
        Purchase,
        AdReward,
        Event,
        StarterPack,
        Debug
    }

    [Serializable]
    public struct CurrencyAmount
    {
        public string currencyId;
        public long amount;

        public CurrencyAmount(string currencyId, long amount)
        {
            this.currencyId = currencyId;
            this.amount = amount;
        }
    }

    /// <summary>
    /// A data-described reward (TECH_DOC §4.13). Bundles are the only currency/item payload the reward
    /// path grants, so missions, boxes, daily rewards and shop contents all share it.
    /// </summary>
    [Serializable]
    public sealed class RewardBundle
    {
        public string bundleId;
        public CurrencyAmount[] currencies = Array.Empty<CurrencyAmount>();
        public string[] itemIds = Array.Empty<string>();
        public string[] powerUpIds = Array.Empty<string>();

        public bool HasContent
        {
            get
            {
                if (currencies != null)
                {
                    for (int i = 0; i < currencies.Length; i++)
                        if (currencies[i].amount > 0 && !string.IsNullOrEmpty(currencies[i].currencyId)) return true;
                }
                if (itemIds != null && itemIds.Length > 0) return true;
                if (powerUpIds != null && powerUpIds.Length > 0) return true;
                return false;
            }
        }
    }

    /// <summary>One concrete grant produced by resolving a bundle. Readonly so events never box silently.</summary>
    public readonly struct RewardGrant
    {
        public readonly string currencyId;
        public readonly long amount;
        public readonly string itemId;
        public readonly string powerUpId;

        public RewardGrant(string currencyId, long amount, string itemId = null, string powerUpId = null)
        {
            this.currencyId = currencyId ?? string.Empty;
            this.amount = amount;
            this.itemId = itemId ?? string.Empty;
            this.powerUpId = powerUpId ?? string.Empty;
        }

        public bool IsCurrency => !string.IsNullOrEmpty(currencyId) && amount != 0;
        public bool IsItem => !string.IsNullOrEmpty(itemId);
        public bool IsPowerUp => !string.IsNullOrEmpty(powerUpId);
    }

    /// <summary>
    /// Economy grant seam (TECH_DOC §4.13). Declared in Data, not Economy, because Gameplay awards
    /// collectibles through it and the assembly graph forbids Gameplay → Economy (§3.3).
    /// </summary>
    public interface IRewardGranter
    {
        /// <summary>Asynchronous bundle grant (IAP, ads, missions). Never throws; returns a Result.</summary>
        Task<Result> GrantAsync(RewardBundle bundle, GrantReason reason, CancellationToken ct);

        /// <summary>Single-currency synchronous grant — the collectible hot path, allocation-free on the wallet side.</summary>
        RewardGrant GrantCurrency(string currencyId, long amount, GrantReason reason);

        /// <summary>Resolves and grants every currency/item/power-up in a bundle (mystery boxes, word rewards).</summary>
        RewardGrant[] GrantBundle(RewardBundle bundle, GrantReason reason);
    }

    /// <summary>
    /// Receives non-currency grants (items, power-up unlocks). Implemented by Meta's ownership /
    /// progression systems; declared in Data so Economy never references Meta (§3.3).
    /// </summary>
    public interface IRewardItemSink
    {
        void GrantItem(string itemId, GrantReason reason);
        void GrantPowerUp(string powerUpId, GrantReason reason);
    }

    /// <summary>
    /// Rolls reward tables (TECH_DOC §4.13, §5.9). Implemented in Economy; used by collectibles and Meta,
    /// so the contract lives in Data.
    /// </summary>
    public interface IRewardTableResolver
    {
        /// <summary>Rolls the table and returns the selected entries. Allocation is acceptable (box open).</summary>
        RewardGrant[] RollAndGrant(string tableId, GrantReason reason, IRandomProvider random, out string bundleId);

        /// <summary>Rolls a single entry without granting it (for previews/tests).</summary>
        bool TryRollBundle(string tableId, IRandomProvider random, out string entryId, out RewardBundle bundle);
    }
}

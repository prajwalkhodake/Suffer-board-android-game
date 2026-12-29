using System;
using UnityEngine;

namespace Skyrift.Data
{
    /// <summary>Which store tab offers an item (TECH_DOC §5.10).</summary>
    public enum ShopSurface
    {
        Main = 0,
        Characters,
        Boards,
        PowerUps,
        Offers,
        Event
    }

    /// <summary>How a shop item is paid for (TECH_DOC §5.10).</summary>
    public enum PurchaseKind
    {
        SoftCurrency = 0,
        HardCurrency,
        Iap,
        RewardedAd,
        EventOnly
    }

    /// <summary>Purchase limits; zero means unlimited (TECH_DOC §5.10).</summary>
    [Serializable]
    public struct PurchaseLimit
    {
        [Min(0)] public int perDay;
        [Min(0)] public int perAccount;
        [Min(0)] public int lifetime;
    }

    /// <summary>Optional availability window and requirement gate (TECH_DOC §5.10).</summary>
    [Serializable]
    public struct AvailabilityWindow
    {
        [Tooltip("ISO-8601 UTC start; empty means always open.")]
        public string fromUtc;
        [Tooltip("ISO-8601 UTC end; empty means always open.")]
        public string toUtc;
        [Tooltip("Optional requirement id (event id, achievement id); empty means none.")]
        public string requirementId;
    }

    /// <summary>
    /// A purchasable store entry (TECH_DOC §5.10, §6.4). Price policy, limits, IAP binding and contents are
    /// all data; adding a pack is a new asset on the manifest.
    /// </summary>
    [CreateAssetMenu(fileName = "ShopItemDefinition", menuName = "Skyrift/Shop/Shop Item")]
    public sealed class ShopItemDefinition : DefinitionBase
    {
        public ShopSurface surface = ShopSurface.Main;

        [Tooltip("Localization key for the item description.")]
        public string descriptionKey;

        public string iconAddress;

        public PurchaseKind purchaseKind = PurchaseKind.SoftCurrency;

        [Tooltip("Currency spent for SoftCurrency / HardCurrency / EventOnly; empty for Iap and RewardedAd.")]
        public string priceCurrencyId;

        [Min(0)] public long priceAmount;

        [Tooltip("Store product id; required when purchaseKind is Iap.")]
        public string iapProductId;

        public RewardBundle contents = new RewardBundle();

        public PurchaseLimit limits;

        public AvailabilityWindow availability;

        public int sortOrder;

        [Tooltip("Optional localization key for a corner badge (deal, new, limited).")]
        public string badgeKey;

        [Tooltip("Retired entries stay resolvable for old saves but are never offered.")]
        public bool retired;

        public bool IsCurrencyPriced => purchaseKind == PurchaseKind.SoftCurrency || purchaseKind == PurchaseKind.HardCurrency;

        public override void Validate(ValidationReport report)
        {
            base.Validate(report);
            const string t = nameof(ShopItemDefinition);

            if (string.IsNullOrEmpty(descriptionKey))
                report.Error(t, Id, "description_key", "descriptionKey is required.");
            if (string.IsNullOrEmpty(iconAddress))
                report.Error(t, Id, "icon_address", "iconAddress is required.");
            if (contents == null || !contents.HasContent)
                report.Error(t, Id, "contents", "contents bundle must not be empty.");

            if (limits.perDay < 0 || limits.perAccount < 0 || limits.lifetime < 0)
                report.Error(t, Id, "limits", "Purchase limits must be >= 0 (0 = unlimited).");

            if (!string.IsNullOrEmpty(badgeKey) && string.IsNullOrEmpty(badgeKey.Trim()))
                report.Warn(t, Id, "badge_key", "badgeKey is whitespace only.");

            if (purchaseKind == PurchaseKind.Iap)
            {
                if (string.IsNullOrEmpty(iapProductId))
                    report.Error(t, Id, "iap_product", "An Iap item needs iapProductId.");
                if (priceAmount != 0 || !string.IsNullOrEmpty(priceCurrencyId))
                    report.Error(t, Id, "iap_price", "An Iap item must not carry a currency price.");
            }
            else if (purchaseKind == PurchaseKind.RewardedAd)
            {
                if (priceAmount != 0 || !string.IsNullOrEmpty(priceCurrencyId))
                    report.Warn(t, Id, "rewarded_price", "A RewardedAd item is free to claim; price fields are ignored.");
            }
            else
            {
                if (string.IsNullOrEmpty(priceCurrencyId) || priceAmount <= 0)
                    report.Error(t, Id, "price", "A currency/event item needs priceCurrencyId and a positive priceAmount.");
            }

            bool hasFrom = !string.IsNullOrEmpty(availability.fromUtc);
            bool hasTo = !string.IsNullOrEmpty(availability.toUtc);
            if (hasFrom != hasTo)
                report.Error(t, Id, "availability_window", "availability.fromUtc and toUtc must both be set or both be empty.");
            if (hasFrom && hasTo)
            {
                if (!DateTime.TryParse(availability.fromUtc, null, System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out DateTime from) ||
                    !DateTime.TryParse(availability.toUtc, null, System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out DateTime to))
                    report.Error(t, Id, "availability_window", "availability window must be ISO-8601 UTC dates.");
                else if (from >= to)
                    report.Error(t, Id, "availability_window", "availability.fromUtc must be before toUtc.");
            }
        }
    }
}

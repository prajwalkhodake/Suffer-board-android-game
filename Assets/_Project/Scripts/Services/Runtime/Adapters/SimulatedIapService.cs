using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Skyrift.Core;
using Skyrift.Data;
using Skyrift.Services.Abstractions;

namespace Skyrift.Services.Adapters
{
    /// <summary>
    /// Simulated Play Billing store (TECH_DOC §4.17, §6.4). The product catalog is derived from the catalog's
    /// <see cref="ShopItemDefinition"/> rows of kind <see cref="PurchaseKind.Iap"/>, so a new pack appears in
    /// the store without touching code. Purchases return a unique transaction id; idempotency is enforced by
    /// the shop service from that id.
    /// </summary>
    public sealed class SimulatedIapService : IIapService
    {
        private readonly List<IapProductInfo> _products = new List<IapProductInfo>(4);
        private readonly Dictionary<string, decimal> _prices = new Dictionary<string, decimal>(StringComparer.Ordinal);
        private int _counter;

        public bool IsAvailable { get; set; } = true;
        public bool AlwaysFail { get; set; }
        public IReadOnlyList<IapProductInfo> Products => _products;

        public SimulatedIapService(IGameDatabase database)
        {
            if (database == null) return;
            IRepository<ShopItemDefinition> shop = database.ShopItems;
            decimal[] priceLadder = { 0.99m, 1.99m, 4.99m, 9.99m, 19.99m, 49.99m, 99.99m };
            int index = 0;
            for (int i = 0; i < shop.Count; i++)
            {
                ShopItemDefinition item = shop.All[i];
                if (item == null || item.retired || item.purchaseKind != PurchaseKind.Iap || string.IsNullOrEmpty(item.iapProductId))
                    continue;
                decimal price = priceLadder[Math.Min(index, priceLadder.Length - 1)];
                _prices[item.iapProductId] = price;
                _products.Add(new IapProductInfo
                {
                    ProductId = item.iapProductId,
                    DisplayName = item.Id.Value,
                    Price = price,
                    CurrencyCode = "USD",
                    Available = true
                });
                index++;
            }
        }

        public Task<Result<IapPurchase>> PurchaseAsync(string productId, CancellationToken ct)
        {
            if (ct.IsCancellationRequested) return Task.FromResult(Result<IapPurchase>.Fail(ErrorCodes.Cancelled));
            if (!IsAvailable) return Task.FromResult(Result<IapPurchase>.Fail(ErrorCodes.NotAvailable, "Store is unavailable."));
            if (AlwaysFail) return Task.FromResult(Result<IapPurchase>.Fail(ErrorCodes.NotAvailable, "Purchase cancelled."));

            bool found = false;
            for (int i = 0; i < _products.Count; i++)
                if (_products[i].ProductId == productId && _products[i].Available) { found = true; break; }
            if (!found) return Task.FromResult(Result<IapPurchase>.Fail(ErrorCodes.NotFound, $"Unknown product '{productId}'."));

            _counter++;
            var purchase = new IapPurchase
            {
                ProductId = productId,
                TransactionId = $"sim_{productId}_{_counter}",
                Receipt = $"sim-receipt-{productId}-{_counter}"
            };
            return Task.FromResult(Result<IapPurchase>.Ok(purchase));
        }

        public Task<Result> RestoreAsync(CancellationToken ct)
        {
            if (ct.IsCancellationRequested) return Task.FromResult(Result.Fail(ErrorCodes.Cancelled));
            if (!IsAvailable) return Task.FromResult(Result.Fail(ErrorCodes.NotAvailable));
            return Task.FromResult(Result.Ok());
        }
    }
}

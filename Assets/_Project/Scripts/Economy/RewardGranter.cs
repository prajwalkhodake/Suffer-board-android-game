using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Skyrift.Core;
using Skyrift.Core.Events;
using Skyrift.Data;

namespace Skyrift.Economy
{
    /// <summary>
    /// Resolves <see cref="RewardBundle"/>s into wallet grants and item grants (TECH_DOC §4.13). Every
    /// grant goes through the wallet — nothing mutates a balance directly. Allocates only when a bundle
    /// is resolved (boxes, missions, purchases), never on the per-coin collection path.
    /// </summary>
    public sealed class RewardGranter : IRewardGranter
    {
        private readonly IWallet _wallet;
        private readonly IEventBus _bus;
        private IRewardItemSink _itemSink;

        public RewardGranter(IWallet wallet, IEventBus bus = null, IRewardItemSink itemSink = null)
        {
            _wallet = wallet ?? throw new ArgumentNullException(nameof(wallet));
            _bus = bus;
            _itemSink = itemSink;
        }

        public void SetItemSink(IRewardItemSink sink)
        {
            _itemSink = sink;
        }

        public RewardGrant GrantCurrency(string currencyId, long amount, GrantReason reason)
        {
            if (string.IsNullOrEmpty(currencyId) || amount <= 0)
                return new RewardGrant(string.Empty, 0);

            _wallet.Grant(currencyId, amount, reason);
            return new RewardGrant(currencyId, amount);
        }

        public RewardGrant[] GrantBundle(RewardBundle bundle, GrantReason reason)
        {
            if (bundle == null || !bundle.HasContent) return Array.Empty<RewardGrant>();

            var grants = new List<RewardGrant>(8);

            if (bundle.currencies != null)
            {
                for (int i = 0; i < bundle.currencies.Length; i++)
                {
                    CurrencyAmount row = bundle.currencies[i];
                    if (row.amount <= 0 || string.IsNullOrEmpty(row.currencyId)) continue;
                    _wallet.Grant(row.currencyId, row.amount, reason);
                    grants.Add(new RewardGrant(row.currencyId, row.amount));
                }
            }

            if (bundle.itemIds != null)
            {
                for (int i = 0; i < bundle.itemIds.Length; i++)
                {
                    string itemId = bundle.itemIds[i];
                    if (string.IsNullOrEmpty(itemId)) continue;
                    _itemSink?.GrantItem(itemId, reason);
                    grants.Add(new RewardGrant(null, 0, itemId: itemId));
                }
            }

            if (bundle.powerUpIds != null)
            {
                for (int i = 0; i < bundle.powerUpIds.Length; i++)
                {
                    string powerUpId = bundle.powerUpIds[i];
                    if (string.IsNullOrEmpty(powerUpId)) continue;
                    _itemSink?.GrantPowerUp(powerUpId, reason);
                    grants.Add(new RewardGrant(null, 0, powerUpId: powerUpId));
                }
            }

            string bundleId = string.IsNullOrEmpty(bundle.bundleId) ? reason.ToString().ToLowerInvariant() : bundle.bundleId;
            _bus?.Publish(new RewardGrantedEvent(bundleId, reason.ToString(), grants.Count));
            return grants.ToArray();
        }

        public Task<Result> GrantAsync(RewardBundle bundle, GrantReason reason, CancellationToken ct)
        {
            if (ct.IsCancellationRequested) return Task.FromResult(Result.Fail(ErrorCodes.Cancelled));
            if (bundle == null || !bundle.HasContent) return Task.FromResult(Result.Fail(ErrorCodes.InvalidArgument, "Empty reward bundle."));

            try
            {
                GrantBundle(bundle, reason);
                return Task.FromResult(Result.Ok());
            }
            catch (Exception e)
            {
                return Task.FromResult(Result.Fail(ErrorCodes.SystemError, e.Message));
            }
        }
    }
}

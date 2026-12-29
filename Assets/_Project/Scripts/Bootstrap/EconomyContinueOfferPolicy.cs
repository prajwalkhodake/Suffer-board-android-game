using System;
using System.Threading;
using System.Threading.Tasks;
using Skyrift.Core;
using Skyrift.Data;
using Skyrift.Economy;
using Skyrift.Gameplay;
using UnityEngine;

namespace Skyrift.Bootstrap
{
    /// <summary>
    /// Rewarded-ad seam for a continue (TECH_DOC §4.12, §6.3). M5's ads adapter implements this over
    /// <c>IAdsService</c>; M2 ships without a vendor SDK, so the composition root passes null and the offer
    /// simply shows keys only. Keeping the seam here means the policy never references a vendor SDK and
    /// the future adapter is one small class.
    /// </summary>
    public interface IContinueAdProvider
    {
        /// <summary>True when a rewarded ad is loaded and consent/child-safe gates allow showing one.</summary>
        bool IsReady { get; }

        /// <summary>Shows the rewarded continue ad. Returns true only when the reward should be granted.</summary>
        Task<bool> ShowRewardedContinueAsync(CancellationToken ct);
    }

    /// <summary>
    /// The shipped continue policy (TECH_DOC §4.12, §6.3). Lives in Bootstrap because it needs Economy's
    /// <see cref="IWallet"/> and (later) Services' ads adapter, while Gameplay must never reference either
    /// assembly (§3.2). The controller only sees <see cref="IContinueOfferPolicy"/>.
    ///
    /// <b>Rules.</b> Every price and cap comes from <see cref="ContinueConfig"/>; the optional
    /// <c>costScale</c> delegate is the Remote Config hook (<c>balance.continue_key_cost_scale</c>). Keys are
    /// spent through the wallet with <see cref="SpendReason.Continue"/>, so the ledger records the purchase
    /// and an insufficient balance fails cleanly without mutating anything. A rewarded ad is only granted
    /// when the adapter confirms the reward; a failed or cancelled ad leaves the offer up in the controller.
    ///
    /// <b>DebugFree.</b> Only honoured when <c>allowDebugFree</c> is set, which the composition root wires
    /// from the DEV-only <c>allowFreeContinues</c> scene flag. It never exists in a player build.
    /// </summary>
    public sealed class EconomyContinueOfferPolicy : IContinueOfferPolicy
    {
        private readonly ContinueConfig _config;
        private readonly IWallet _wallet;
        private readonly IContinueAdProvider _ads;
        private readonly Func<float> _costScale;
        private readonly bool _allowDebugFree;

        public EconomyContinueOfferPolicy(ContinueConfig config, IWallet wallet, IContinueAdProvider ads = null,
            Func<float> costScale = null, bool allowDebugFree = false)
        {
            _config = config;
            _wallet = wallet;
            _ads = ads;
            _costScale = costScale;
            _allowDebugFree = allowDebugFree;
        }

        /// <summary>Key price of the continue at <paramref name="continueIndex"/>, with the RC scalar applied.</summary>
        public int KeyCostFor(int continueIndex)
        {
            if (_config == null) return 0;

            int baseCost = _config.KeyCostFor(continueIndex);
            if (baseCost <= 0) return 0;

            // A misbehaving Remote Config value must never make a continue free by accident.
            float scale = _costScale != null ? _costScale() : 1f;
            if (float.IsNaN(scale) || float.IsInfinity(scale) || scale <= 0f) scale = 1f;

            return Mathf.Max(1, Mathf.RoundToInt(baseCost * scale));
        }

        public bool CanOffer(in RunSummary summary, int continuesUsed)
        {
            if (_config == null || !_config.enabled) return false;
            if (continuesUsed < 0 || continuesUsed >= _config.maxContinuesPerRun) return false;

            // A quit or a system error is not a crash the player can buy their way out of.
            if (summary.Reason != EndRunReason.None && summary.Reason != EndRunReason.Crash) return false;

            // Offer only when at least one route can actually pay. Showing an unpayable offer with a
            // countdown would just convert a clean crash into a declined offer.
            if (CanPayWithKeys(continueIndex: continuesUsed)) return true;
            if (IsAdAvailable()) return true;
            return _allowDebugFree;
        }

        public ContinueOffer Build(in RunSummary summary, int continuesUsed)
        {
            if (!CanOffer(in summary, continuesUsed)) return ContinueOffer.NotAvailable;

            return new ContinueOffer(
                true,
                KeyCostFor(continuesUsed),
                continuesUsed,
                IsAdAvailable() || _allowDebugFree,
                _config.offerSeconds);
        }

        public Task<ContinueResult> GrantAsync(ContinueSource source, in ContinueOffer offer, CancellationToken ct)
        {
            // Async methods cannot declare ref/in/out parameters, so copy the immutable offer once and
            // run the actual grant on a normal async helper.
            ContinueOffer local = offer;
            return GrantCoreAsync(source, local, ct);
        }

        private async Task<ContinueResult> GrantCoreAsync(ContinueSource source, ContinueOffer offer, CancellationToken ct)
        {
            if (ct.IsCancellationRequested) return ContinueResult.Fail(ErrorCodes.Cancelled);
            if (!offer.IsAvailable || _config == null || !_config.enabled) return ContinueResult.Fail(ErrorCodes.NotAvailable);

            switch (source)
            {
                case ContinueSource.Keys:
                {
                    if (_wallet == null) return ContinueResult.Fail(ErrorCodes.NotAvailable);

                    int cost = Mathf.Max(1, offer.KeyCost);
                    if (!_wallet.TrySpend(CurrencyIds.Keys, cost, SpendReason.Continue, out _))
                        return ContinueResult.Fail(ErrorCodes.InsufficientFunds);

                    return ContinueResult.Ok(ContinueSource.Keys, cost);
                }

                case ContinueSource.RewardedAd:
                {
                    if (!_config.adContinueEnabled || _ads == null || !_ads.IsReady)
                        return ContinueResult.Fail(ErrorCodes.NotAvailable);

                    bool rewarded;
                    try
                    {
                        rewarded = await _ads.ShowRewardedContinueAsync(ct);
                    }
                    catch (OperationCanceledException)
                    {
                        return ContinueResult.Fail(ErrorCodes.Cancelled);
                    }
                    catch (Exception)
                    {
                        // The run controller logs and reports the failure code; an ad SDK throwing must
                        // never escape into the gameplay stack (§4.0 expected failures are values).
                        return ContinueResult.Fail(ErrorCodes.SystemError);
                    }

                    if (ct.IsCancellationRequested) return ContinueResult.Fail(ErrorCodes.Cancelled);
                    return rewarded
                        ? ContinueResult.Ok(ContinueSource.RewardedAd, 0)
                        : ContinueResult.Fail(ErrorCodes.NotAvailable);
                }

                case ContinueSource.DebugFree:
                    return _allowDebugFree
                        ? ContinueResult.Ok(ContinueSource.DebugFree, 0)
                        : ContinueResult.Fail(ErrorCodes.NotAvailable);

                default:
                    return ContinueResult.Fail(ErrorCodes.InvalidArgument);
            }
        }

        private bool CanPayWithKeys(int continueIndex)
        {
            if (_wallet == null) return false;
            int cost = KeyCostFor(continueIndex);
            return cost > 0 && _wallet.Get(CurrencyIds.Keys) >= cost;
        }

        private bool IsAdAvailable()
        {
            return _config != null && _config.adContinueEnabled && _ads != null && _ads.IsReady;
        }
    }
}

using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using Skyrift.Bootstrap;
using Skyrift.Core;
using Skyrift.Core.Ids;
using Skyrift.Data;
using Skyrift.Economy;
using Skyrift.Gameplay;
using UnityEngine;

namespace Skyrift.Tests.PlayMode
{
    /// <summary>
    /// The shipped continue policy in Bootstrap (TECH_DOC §4.12, §6.3): escalation from data, the Remote
    /// Config cost scalar, key spending through the wallet ledger, the rewarded-ad seam and the
    /// debug-only free route. BootTower references make this test live in the PlayMode assembly, but no
    /// scene is loaded — the policy is pure logic.
    /// </summary>
    [TestFixture]
    public class M2ContinuePolicyTests
    {
        private readonly List<Object> _tracked = new List<Object>(8);

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < _tracked.Count; i++)
                if (_tracked[i] != null) Object.DestroyImmediate(_tracked[i]);
            _tracked.Clear();
        }

        private ContinueConfig Config()
        {
            ContinueConfig config = ScriptableObject.CreateInstance<ContinueConfig>();
            _tracked.Add(config);
            config.enabled = true;
            config.maxContinuesPerRun = 2;
            config.keyCosts = new[] { 1, 2 };
            config.offerSeconds = 8f;
            config.adContinueEnabled = true;
            config.respawnInvulnerabilitySeconds = 2f;
            config.respawnClearanceMetres = 30f;
            return config;
        }

        private static RunSummary CrashSummary()
        {
            return new RunSummary(default, 120f, 10d, 42u, "world_open", StableId.None, EndRunReason.Crash,
                CrashCause.HeadOnObstacle, 0, 0);
        }

        private sealed class StubAdProvider : IContinueAdProvider
        {
            public bool IsReady { get; set; }
            public bool Reward { get; set; } = true;
            public int Calls;

            public Task<bool> ShowRewardedContinueAsync(CancellationToken ct)
            {
                Calls++;
                return Task.FromResult(Reward);
            }
        }

        private static ContinueOffer Offer(EconomyContinueOfferPolicy policy, int continuesUsed = 0)
        {
            RunSummary summary = CrashSummary();
            return policy.Build(in summary, continuesUsed);
        }

        [Test]
        public void Offer_RequiresAnAffordableRoute_And_EscalatesTheKeyCost()
        {
            ContinueConfig config = Config();
            var wallet = new Wallet();
            var policy = new EconomyContinueOfferPolicy(config, wallet);

            RunSummary summary = CrashSummary();
            Assert.That(policy.CanOffer(in summary, 0), Is.False,
                "with no keys, no ads and no debug flag there is no way to pay, so no offer is shown");
            Assert.That(Offer(policy).IsAvailable, Is.False);

            wallet.Grant(CurrencyIds.Keys, 1, GrantReason.Debug);

            ContinueOffer first = Offer(policy, 0);
            Assert.That(first.IsAvailable, Is.True);
            Assert.That(first.KeyCost, Is.EqualTo(1));
            Assert.That(first.ContinueIndex, Is.EqualTo(0));
            Assert.That(first.AdAvailable, Is.False);
            Assert.That(first.SecondsRemaining, Is.EqualTo(8f));

            // After spending the key the second continue costs 2, which one key cannot cover.
            var spend = policy.GrantAsync(ContinueSource.Keys, in first, CancellationToken.None);
            Assert.That(spend.IsCompleted, Is.True);
            Assert.That(spend.Result.IsSuccess, Is.True);
            Assert.That(spend.Result.Source, Is.EqualTo(ContinueSource.Keys));
            Assert.That(spend.Result.KeysSpent, Is.EqualTo(1));
            Assert.That(wallet.Get(CurrencyIds.Keys), Is.EqualTo(0L));

            Assert.That(policy.CanOffer(in summary, 1), Is.False, "the second continue costs 2 keys and the wallet is empty");

            // The run cap also refuses an offer regardless of funds.
            wallet.Grant(CurrencyIds.Keys, 10, GrantReason.Debug);
            Assert.That(policy.CanOffer(in summary, 2), Is.False, "continuesUsed == maxContinuesPerRun is the cap");
            Assert.That(policy.KeyCostFor(99), Is.EqualTo(2), "the last authored cost repeats for higher indices");
        }

        [Test]
        public void NonCrashSummaries_And_DisabledConfigs_AreNeverOffered()
        {
            ContinueConfig config = Config();
            var wallet = new Wallet();
            wallet.Grant(CurrencyIds.Keys, 5, GrantReason.Debug);
            var policy = new EconomyContinueOfferPolicy(config, wallet);

            var quit = new RunSummary(default, 50f, 4d, 1u, "world_open", StableId.None, EndRunReason.PlayerQuit,
                CrashCause.None, 0, 0);
            Assert.That(policy.CanOffer(in quit, 0), Is.False, "a quit is not a crash the player can buy out of");

            config.enabled = false;
            RunSummary crash = CrashSummary();
            Assert.That(policy.CanOffer(in crash, 0), Is.False);
            Assert.That(Offer(policy).IsAvailable, Is.False);
        }

        [Test]
        public void CostScale_AppliesAnd_ClampsMisbehavingRemoteConfigValues()
        {
            ContinueConfig config = Config();
            var wallet = new Wallet();
            wallet.Grant(CurrencyIds.Keys, 10, GrantReason.Debug);

            float scale = 1.5f;
            var policy = new EconomyContinueOfferPolicy(config, wallet, costScale: () => scale);
            Assert.That(policy.KeyCostFor(0), Is.EqualTo(2), "1 * 1.5 rounds to 2");
            Assert.That(policy.KeyCostFor(1), Is.EqualTo(3), "2 * 1.5 = 3");

            scale = 0.01f;
            Assert.That(policy.KeyCostFor(0), Is.EqualTo(1), "a positive scale can never make a continue free");
            scale = 0f;
            Assert.That(policy.KeyCostFor(0), Is.EqualTo(1));
            scale = float.NaN;
            Assert.That(policy.KeyCostFor(0), Is.EqualTo(1));
            scale = float.PositiveInfinity;
            Assert.That(policy.KeyCostFor(0), Is.EqualTo(1), "invalid scale falls back to 1");
        }

        [Test]
        public void InsufficientKeys_FailsWithoutMutatingTheWallet()
        {
            ContinueConfig config = Config();
            var wallet = new Wallet();
            wallet.Grant(CurrencyIds.Keys, 1, GrantReason.Debug);
            var policy = new EconomyContinueOfferPolicy(config, wallet);

            RunSummary summary = CrashSummary();
            Assert.That(policy.CanOffer(in summary, 1), Is.False,
                "the second continue costs 2 keys and the wallet only holds one");

            // A stale offer built while the wallet was fuller must still price-check at grant time.
            var offer = new ContinueOffer(true, 2, 1, false, 8f);
            ContinueResult result = policy.GrantAsync(ContinueSource.Keys, in offer, CancellationToken.None)
                .GetAwaiter().GetResult();
            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.ErrorCode, Is.EqualTo(ErrorCodes.InsufficientFunds));
            Assert.That(result.KeysSpent, Is.EqualTo(0));
            Assert.That(wallet.Get(CurrencyIds.Keys), Is.EqualTo(1L), "a refused purchase leaves the balance untouched");
        }

        [Test]
        public void RewardedAd_Route_RequiresEnablement_And_Readiness_And_GrantsOnlyOnReward()
        {
            ContinueConfig config = Config();
            var wallet = new Wallet();
            var ads = new StubAdProvider { IsReady = false };
            var policy = new EconomyContinueOfferPolicy(config, wallet, ads);

            RunSummary summary = CrashSummary();
            Assert.That(policy.CanOffer(in summary, 0), Is.False, "no keys and an unready ad means no offer");

            ads.IsReady = true;
            ContinueOffer offer = policy.Build(in summary, 0);
            Assert.That(offer.IsAvailable, Is.True);
            Assert.That(offer.AdAvailable, Is.True);
            Assert.That(offer.KeyCost, Is.EqualTo(1), "the key price is still reported alongside the ad route");

            ads.Reward = false;
            ContinueResult failed = policy.GrantAsync(ContinueSource.RewardedAd, in offer, CancellationToken.None)
                .GetAwaiter().GetResult();
            Assert.That(failed.IsSuccess, Is.False, "a dismissed ad grants nothing");
            Assert.That(ads.Calls, Is.EqualTo(1));

            ads.Reward = true;
            ContinueResult ok = policy.GrantAsync(ContinueSource.RewardedAd, in offer, CancellationToken.None)
                .GetAwaiter().GetResult();
            Assert.That(ok.IsSuccess, Is.True);
            Assert.That(ok.Source, Is.EqualTo(ContinueSource.RewardedAd));
            Assert.That(ok.KeysSpent, Is.EqualTo(0));
            Assert.That(wallet.Get(CurrencyIds.Keys), Is.EqualTo(0L), "the ad route never touches keys");

            config.adContinueEnabled = false;
            Assert.That(policy.Build(in summary, 0).IsAvailable, Is.False);
            var crafted = new ContinueOffer(true, 1, 0, true, 8f);
            ContinueResult disabled = policy.GrantAsync(ContinueSource.RewardedAd, in crafted,
                CancellationToken.None).GetAwaiter().GetResult();
            Assert.That(disabled.IsSuccess, Is.False);
        }

        [Test]
        public void DebugFree_IsRefusedUnlessExplicitlyAllowed()
        {
            ContinueConfig config = Config();
            var wallet = new Wallet();
            var strict = new EconomyContinueOfferPolicy(config, wallet);
            var crafted = new ContinueOffer(true, 1, 0, false, 8f);

            ContinueResult refused = strict.GrantAsync(ContinueSource.DebugFree, in crafted, CancellationToken.None)
                .GetAwaiter().GetResult();
            Assert.That(refused.IsSuccess, Is.False);
            Assert.That(refused.ErrorCode, Is.EqualTo(ErrorCodes.NotAvailable));

            var debug = new EconomyContinueOfferPolicy(config, wallet, allowDebugFree: true);
            RunSummary summary = CrashSummary();
            Assert.That(debug.CanOffer(in summary, 0), Is.True, "debug-free makes the offer available without keys");
            ContinueOffer offer = debug.Build(in summary, 0);
            Assert.That(offer.IsAvailable, Is.True);
            Assert.That(offer.AdAvailable, Is.True, "debug-free is surfaced through the ad-available flag to the offer UI");
            Assert.That(offer.SecondsRemaining, Is.EqualTo(8f));

            ContinueResult ok = debug.GrantAsync(ContinueSource.DebugFree, in offer, CancellationToken.None)
                .GetAwaiter().GetResult();
            Assert.That(ok.IsSuccess, Is.True);
            Assert.That(ok.Source, Is.EqualTo(ContinueSource.DebugFree));
            Assert.That(wallet.Get(CurrencyIds.Keys), Is.EqualTo(0L));
        }
    }
}

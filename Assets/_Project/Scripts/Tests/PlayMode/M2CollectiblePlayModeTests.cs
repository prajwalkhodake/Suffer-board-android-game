using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using Skyrift.Bootstrap;
using Skyrift.Core;
using Skyrift.Core.Events;
using Skyrift.Core.Ids;
using Skyrift.Core.Pooling;
using Skyrift.Data;
using Skyrift.Economy;
using Skyrift.Gameplay;
using Skyrift.Track;
using UnityEngine;
using UnityEngine.TestTools;

namespace Skyrift.Tests.PlayMode
{
    /// <summary>
    /// M2 acceptance on the shipped Boot scene (TECH_DOC §12.1): pickups spawn from the authored chunk
    /// patterns, the swept analytic pickup test and magnet attract through the real run tick, power-up
    /// pickups activate and consume charges, word and mystery-box rewards pay through the wallet, and a
    /// continue resumes the same run with its active power-ups intact.
    /// </summary>
    [TestFixture]
    public class M2CollectiblePlayModeTests : GreyboxSceneFixture
    {
        private Task<Result> BeginRun(uint seed)
        {
            if (_run.State == RunState.Running || _run.State == RunState.Paused ||
                _run.State == RunState.ContinueOffer || _run.State == RunState.Crashed)
                _run.EndRun(EndRunReason.PlayerQuit);

            return _run.StartRunAsync(new RunStartContext(seed, _worldId, StableId.None, StableId.None),
                CancellationToken.None);
        }

        private IEnumerator StartFixedRun(uint seed)
        {
            Task<Result> start = BeginRun(seed);
            while (!start.IsCompleted) yield return null;
            Assert.That(start.Result.IsSuccess, Is.True,
                $"fixed-seed run failed to start: {start.Result.ErrorCode} {start.Result.Message}");
            Assert.That(_run.State, Is.EqualTo(RunState.Running));
        }

        private static CollectibleInstance FindActive(CollectibleSpawner spawner, CollectibleKind kind)
        {
            for (int i = 0; i < spawner.ActiveCount; i++)
            {
                CollectibleInstance instance = spawner.GetActive(i);
                if (instance != null && !instance.IsCollected && instance.Definition != null &&
                    instance.Definition.kind == kind)
                    return instance;
            }

            return null;
        }

        private CollectibleInstance TakePickup(string collectibleId)
        {
            Assert.That(_database.Collectibles.TryGet(collectibleId, out CollectibleDefinition def), Is.True,
                $"catalog has no collectible '{collectibleId}'");
            Assert.That(_pools.TryGetPool(def.poolKey, out IObjectPool<PooledEntity> pool), Is.True,
                $"no pool '{def.poolKey}'");

            PooledEntity entity = pool.Get();
            Assert.That(entity, Is.InstanceOf<CollectibleInstance>());
            var instance = (CollectibleInstance)entity;
            instance.Bind(def, null, 0, Vector3.zero, 0d);
            return instance;
        }

        private float PlayerCentreY => _motor.HeightAboveGround + _motor.CurrentHeight * 0.5f;

        private bool TryFindChunkForDistance(double distance, out ChunkHandle chunk)
        {
            for (int c = 0; c < _generator.LiveCount; c++)
            {
                ChunkHandle live = _generator.GetLive(c);
                if (!live.IsValid) continue;
                if (distance < live.StartDistance || distance > live.EndDistance) continue;
                chunk = live;
                return true;
            }

            chunk = default;
            return false;
        }

        private static void Relocate(CollectibleInstance coin, ChunkRoot root, int lane, Vector3 localPosition,
            double spawnDistance)
        {
            // Keep ChunkRoot's child bookkeeping consistent when the test moves a pickup to another chunk.
            if (coin.Chunk != null) coin.Chunk.RemoveChild(coin);
            coin.Bind(coin.Definition, root, lane, localPosition, spawnDistance);
            root.AddChild(coin);
        }

        [UnityTest]
        public IEnumerator BootedRun_SpawnsPickups_AndDirectCollectCreditsWalletScoreAndEvents()
        {
            yield return StartFixedRun(0x1001u);
            _run.Tick(Step);

            var spawner = Require<CollectibleSpawner>();
            Assert.That(spawner.ActiveCount, Is.GreaterThan(0),
                "every authored chunk carries collectible patterns, so live chunks must hold pickups");

            CollectibleInstance coin = FindActive(spawner, CollectibleKind.Coin);
            Assert.That(coin, Is.Not.Null, "the authored patterns must place at least one coin near the start");

            var wallet = Require<IWallet>();
            var score = Require<IScoreCalculator>();
            long coinsBefore = wallet.Get(CurrencyIds.Coins);
            long scoreBefore = score.CurrentScore;
            int activeBefore = spawner.ActiveCount;
            int collectedBefore = spawner.CollectedTotal;
            int expected = coin.Definition.baseValue;
            StableId coinId = coin.Definition.Id;

            var observed = new List<CollectibleCollectedEvent>();
            Action<CollectibleCollectedEvent> handler = e => observed.Add(e);
            _bus.Subscribe(handler);
            try
            {
                spawner.Collect(coin, default);

                Assert.That(wallet.Get(CurrencyIds.Coins), Is.EqualTo(coinsBefore + expected));
                Assert.That(score.CurrentScore, Is.GreaterThan(scoreBefore), "collecting a coin adds score immediately");
                Assert.That(spawner.CollectedTotal, Is.EqualTo(collectedBefore + 1));
                Assert.That(spawner.ActiveCount, Is.EqualTo(activeBefore - 1), "the pickup was returned to its pool");
                Assert.That(observed.Count, Is.EqualTo(1));
                Assert.That(observed[0].Kind, Is.EqualTo(CollectibleKind.Coin));
                Assert.That(observed[0].Amount, Is.EqualTo(expected));
                Assert.That(observed[0].CollectibleId, Is.EqualTo(coinId));
            }
            finally
            {
                _bus.Unsubscribe(handler);
            }
        }

        [UnityTest]
        public IEnumerator RunTick_SweptPickupTest_CollectsAPickupOnThePlayersPath()
        {
            yield return StartFixedRun(0x1002u);
            _run.Tick(Step);

            var spawner = Require<CollectibleSpawner>();
            CollectibleInstance coin = FindActive(spawner, CollectibleKind.Coin);
            Assert.That(coin, Is.Not.Null, "the authored patterns should place a coin to place on the player's path");

            // Put the picked coin right on the player's swept segment for the next tick, inside whichever
            // live chunk covers that distance (the player is not necessarily in the first live chunk).
            double pickupDistance = _motor.DistanceRun + 0.05d;
            Assert.That(TryFindChunkForDistance(pickupDistance, out ChunkHandle chunk), Is.True,
                "a live chunk should cover the distance just ahead of the player");
            float localZ = (float)(pickupDistance - chunk.StartDistance);
            Relocate(coin, chunk.Root, _motor.Lane,
                new Vector3(_motor.LateralPosition, PlayerCentreY, localZ), pickupDistance);

            int before = spawner.CollectedTotal;
            _run.Tick(Step);

            Assert.That(spawner.CollectedTotal, Is.GreaterThan(before),
                "Collectibles.Tick runs after the motor moves and should sweep up the pickup on the path");
            yield break;
        }

        [UnityTest]
        public IEnumerator MagnetPickup_AttractsAndCollectsAPickupOutsideTheBaseRadius()
        {
            yield return StartFixedRun(0x1003u);
            _run.Tick(Step);

            var spawner = Require<CollectibleSpawner>();
            var powerUps = Require<IPowerUpService>();
            CollectibleInstance coin = FindActive(spawner, CollectibleKind.Coin);
            Assert.That(coin, Is.Not.Null, "the authored patterns should place a coin to test the magnet with");
            Assert.That(powerUps.IsActive("powerup_magnet"), Is.False, "a fresh run starts without power-ups");

            double pickupDistance = _motor.DistanceRun + 5.5d;
            Assert.That(TryFindChunkForDistance(pickupDistance, out ChunkHandle chunk), Is.True,
                "a live chunk must cover a pickup 5.5 m ahead of the player");
            float localZ = (float)(pickupDistance - chunk.StartDistance);
            Relocate(coin, chunk.Root, _motor.Lane,
                new Vector3(_motor.LateralPosition, PlayerCentreY, localZ), pickupDistance);

            int collectedBefore = spawner.CollectedTotal;

            // Without a magnet the coin is farther than the base pickup radius and is not pulled.
            _run.Tick(Step);
            Assert.That(coin.IsAttracted, Is.False, "no pickup-radius modifier means no attraction");
            Assert.That(spawner.CollectedTotal, Is.EqualTo(collectedBefore));

            // Collect the real magnet pickup: pickup -> behaviour -> power-up service -> radius seam.
            spawner.Collect(TakePickup("powerup_magnet"), default);
            Assert.That(powerUps.IsActive("powerup_magnet"), Is.True, "collecting the pickup activates the power-up");

            _run.Tick(Step);
            Assert.That(coin.IsAttracted, Is.True,
                "the magnet pulls a pickup inside its attract range even though the pickup radius has not reached it");

            for (int i = 0; i < 30 && spawner.CollectedTotal == collectedBefore; i++) _run.Tick(Step);
            Assert.That(spawner.CollectedTotal, Is.GreaterThan(collectedBefore), "the magnet pulled the coin into range");
            yield break;
        }

        [UnityTest]
        public IEnumerator PowerUpPickups_StackCharges_ConsumeShield_AndExpireMultiplier()
        {
            yield return StartFixedRun(0x1004u);

            var spawner = Require<CollectibleSpawner>();
            var powerUps = Require<IPowerUpService>();
            var service = Require<PowerUpService>();
            var score = Require<IScoreCalculator>();

            spawner.Collect(TakePickup("powerup_shield"), default);
            Assert.That(service.IsActive("powerup_shield"), Is.True);
            Assert.That(service.Charges("powerup_shield"), Is.EqualTo(1));
            Assert.That(service.HasShield, Is.True, "the shield channel satisfies the sensor's shield seam");

            spawner.Collect(TakePickup("powerup_shield"), default);
            Assert.That(service.Charges("powerup_shield"), Is.EqualTo(2), "AddCharges stacks a second shield charge");

            Assert.That(service.TryConsume(), Is.True, "the first graze absorbs one charge");
            Assert.That(service.Charges("powerup_shield"), Is.EqualTo(1));
            Assert.That(service.HasShield, Is.True);

            Assert.That(service.TryConsume(), Is.True, "the second graze absorbs the last charge");
            Assert.That(service.IsActive("powerup_shield"), Is.False);
            Assert.That(service.HasShield, Is.False);
            Assert.That(service.TryConsume(), Is.False, "an empty shield cannot absorb again");

            // 2x multiplier through a real pickup, then expiry returns the score multiplier to baseline.
            spawner.Collect(TakePickup("powerup_2x"), default);
            Assert.That(powerUps.IsActive("powerup_2x"), Is.True);
            Assert.That(score.Multiplier, Is.GreaterThan(1f), "the power-up pushes its multiplier into the score calculator");

            powerUps.Tick(10.5f);
            Assert.That(powerUps.IsActive("powerup_2x"), Is.False);
            Assert.That(score.Multiplier, Is.EqualTo(1f).Within(0.001f));
            yield break;
        }

        [UnityTest]
        public IEnumerator LetterPickups_InOrder_CompleteTheRiftWordAndPayTheRewardTable()
        {
            yield return StartFixedRun(0x1005u);

            var spawner = Require<CollectibleSpawner>();
            var wallet = Require<IWallet>();
            long coinsBefore = wallet.Get(CurrencyIds.Coins);

            var completed = new List<WordCompletedEvent>();
            Action<WordCompletedEvent> handler = e => completed.Add(e);
            _bus.Subscribe(handler);
            try
            {
                var tracker = (CollectionEventTracker)spawner.LetterEvents;
                string[] expectedOrder = { "letter_r", "letter_i", "letter_f", "letter_t" };
                for (int i = 0; i < expectedOrder.Length; i++)
                {
                    StableId expected = tracker.NextExpectedCollectibleId;
                    Assert.That(expected.IsValid, Is.True, $"no letter expected at step {i}");
                    Assert.That(expected.Value, Is.EqualTo(expectedOrder[i]));

                    spawner.Collect(TakePickup(expected.Value), default);
                    Assert.That(tracker.CollectedLetters, Is.EqualTo(i + 1));
                }

                Assert.That(tracker.IsCompleted, Is.True);
                Assert.That(tracker.NextExpectedCollectibleId.IsValid, Is.False);
                Assert.That(completed.Count, Is.EqualTo(1));
                Assert.That(completed[0].WordId, Is.EqualTo((StableId)"event_word_rift"));
                Assert.That(completed[0].Word, Is.EqualTo("RIFT"));
                Assert.That(wallet.Get(CurrencyIds.Coins), Is.EqualTo(coinsBefore + 150L),
                    "the word reward table pays its coins through the wallet");
            }
            finally
            {
                _bus.Unsubscribe(handler);
            }

            yield break;
        }

        [UnityTest]
        public IEnumerator MysteryBoxPickup_RollsItsRewardTable_AndPublishesTheGrants()
        {
            yield return StartFixedRun(0x1006u);

            var spawner = Require<CollectibleSpawner>();
            var wallet = Require<IWallet>();
            long coinsBefore = wallet.Get(CurrencyIds.Coins);
            long keysBefore = wallet.Get(CurrencyIds.Keys);
            long gemsBefore = wallet.Get(CurrencyIds.Gems);

            var opened = new List<MysteryBoxOpenedEvent>();
            Action<MysteryBoxOpenedEvent> handler = e => opened.Add(e);
            _bus.Subscribe(handler);
            try
            {
                spawner.Collect(TakePickup("mystery_box"), default);

                Assert.That(opened.Count, Is.EqualTo(1));
                Assert.That(opened[0].TableId, Is.EqualTo((StableId)"rt_mystery_box"));
                Assert.That(opened[0].GrantCount, Is.GreaterThan(0));

                long expectedCoins = coinsBefore;
                long expectedKeys = keysBefore;
                long expectedGems = gemsBefore;
                for (int i = 0; i < opened[0].GrantCount; i++)
                {
                    RewardGrant grant = opened[0].Grants[i];
                    if (!grant.IsCurrency) continue;
                    if (grant.currencyId == CurrencyIds.Coins) expectedCoins += grant.amount;
                    else if (grant.currencyId == CurrencyIds.Keys) expectedKeys += grant.amount;
                    else if (grant.currencyId == CurrencyIds.Gems) expectedGems += grant.amount;
                }

                Assert.That(wallet.Get(CurrencyIds.Coins), Is.EqualTo(expectedCoins));
                Assert.That(wallet.Get(CurrencyIds.Keys), Is.EqualTo(expectedKeys));
                Assert.That(wallet.Get(CurrencyIds.Gems), Is.EqualTo(expectedGems));
                Assert.That(expectedCoins + expectedKeys * 10 + expectedGems * 100,
                    Is.GreaterThan(coinsBefore + keysBefore * 10 + gemsBefore * 100),
                    "a mystery box must grant at least one currency unit");
            }
            finally
            {
                _bus.Unsubscribe(handler);
            }

            yield break;
        }

        [UnityTest]
        public IEnumerator Continue_ResumesTheSameRun_WithActivePowerUpsIntact()
        {
            yield return StartFixedRun(0x1007u);
            _run.Tick(Step);

            var spawner = Require<CollectibleSpawner>();
            var powerUps = Require<IPowerUpService>();
            spawner.Collect(TakePickup("powerup_2x"), default);
            Assert.That(powerUps.IsActive("powerup_2x"), Is.True);

            _bus.Publish(new PlayerCrashedEvent(CrashCause.HeadOnObstacle, default));
            Assert.That(_run.State, Is.EqualTo(RunState.ContinueOffer),
                "the greybox scene installs the debug continue policy in the editor");

            Task<ContinueResult> grant = _run.TryContinueAsync(ContinueSource.DebugFree, CancellationToken.None);
            while (!grant.IsCompleted) yield return null;

            Assert.That(grant.Result.IsSuccess, Is.True);
            Assert.That(_run.State, Is.EqualTo(RunState.Running), "continue resumes the same run rather than restarting it");
            Assert.That(powerUps.IsActive("powerup_2x"), Is.True,
                "ApplyContinue does not reset power-ups, so the player keeps what they earned before crashing");
        }
    }
}

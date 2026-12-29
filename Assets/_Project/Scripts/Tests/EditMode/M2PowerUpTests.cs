using System;
using System.Collections.Generic;
using NUnit.Framework;
using Skyrift.Core;
using Skyrift.Core.Events;
using Skyrift.Core.Ids;
using Skyrift.Data;
using Skyrift.Gameplay;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Skyrift.Tests.Gameplay
{
    /// <summary>
    /// The power-up engine contracts (TECH_DOC §4.10): every stacking rule, channel priority, shield
    /// consumption, invulnerability, magnet/jump/speed bridges, level scaling and score multiplier pushes.
    /// Pure logic against the real <see cref="PowerUpService"/> built over test definitions.
    /// </summary>
    [TestFixture]
    public class M2PowerUpTests
    {
        private static readonly List<Object> Tracked = new List<Object>(32);

        private static T Create<T>(string id) where T : DefinitionBase
        {
            T definition = ScriptableObject.CreateInstance<T>();
            definition.name = id;

            SerializedObject serialized = new SerializedObject(definition);
            serialized.FindProperty("id").stringValue = id;
            serialized.FindProperty("displayNameKey").stringValue = "skyrift.test." + id;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            Tracked.Add(definition);
            return definition;
        }

        private static T Track<T>(T instance) where T : Object
        {
            if (instance != null) Tracked.Add(instance);
            return instance;
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < Tracked.Count; i++)
                if (Tracked[i] != null) Object.DestroyImmediate(Tracked[i]);
            Tracked.Clear();
        }

        private static PowerUpDefinition PowerUp(string id, StackingRule rule, int priority, float duration,
            int maxCharges, params (PowerUpChannel channel, float magnitude)[] channels)
        {
            PowerUpDefinition def = Create<PowerUpDefinition>(id);
            def.stackingRule = rule;
            def.priority = priority;
            def.baseDurationSeconds = duration;
            def.maxCharges = maxCharges;
            def.levelTable = new PowerUpLevelTable();
            def.channels = new PowerUpChannelContribution[channels.Length];
            for (int i = 0; i < channels.Length; i++)
            {
                def.channels[i] = new PowerUpChannelContribution
                {
                    channel = channels[i].channel,
                    magnitude = channels[i].magnitude
                };
            }
            return def;
        }

        private sealed class RecordingScore : IScoreCalculator
        {
            public readonly List<float> MultiplierPushes = new List<float>(8);
            public long CurrentScore => 0L;
            public float DistanceMetres => 0f;
            public int Combo => 0;
            public float Multiplier => MultiplierPushes.Count > 0 ? MultiplierPushes[MultiplierPushes.Count - 1] : 1f;
            public ScoreBreakdown Breakdown => default;
            public void Tick(float dt, float playerSpeed) { }
            public void OnCollected(int amount, CollectibleKind kind) { }
            public void OnPowerUpMultiplierChanged(float factor) => MultiplierPushes.Add(factor);
            public void SetMissionSetsCompleted(int sets) { }
            public void BreakCombo() { }
            public void ResetForRun() { }
            public void AddContributor(IScoreContributor contributor) { }
            public void RemoveContributor(IScoreContributor contributor) { }
            public void AddModifier(IScoreModifier modifier) { }
            public void RemoveModifier(IScoreModifier modifier) { }
        }

        private static PowerUpService Build(EventBus bus, RecordingScore score, params PowerUpDefinition[] definitions)
        {
            BalanceConfig balance = Create<BalanceConfig>("cfg_balance_test");
            CatalogManifest manifest = Track(ScriptableObject.CreateInstance<CatalogManifest>());
            manifest.balance = balance;
            manifest.powerUps = definitions;
            var database = new GameDatabase(manifest, new ValidationReport());
            return new PowerUpService(database, bus, null, score);
        }

        private static PowerUpDefinition Jetpack()
            => PowerUp("powerup_jetpack", StackingRule.RefreshDuration, 20, 8f, 1,
                (PowerUpChannel.Speed, 0.35f), (PowerUpChannel.Invulnerability, 1f));

        private static PowerUpDefinition Magnet()
            => PowerUp("powerup_magnet", StackingRule.RefreshDuration, 10, 9f, 1,
                (PowerUpChannel.PickupRadius, 3.5f));

        private static PowerUpDefinition Double()
            => PowerUp("powerup_2x", StackingRule.ExtendDuration, 10, 10f, 1,
                (PowerUpChannel.ScoreMultiplier, 2f));

        private static PowerUpDefinition Sneakers()
            => PowerUp("powerup_sneakers", StackingRule.ReplaceWithLonger, 10, 10f, 1,
                (PowerUpChannel.JumpHeight, 0.6f));

        private static PowerUpDefinition Shield()
            => PowerUp("powerup_shield", StackingRule.AddCharges, 30, 20f, 2,
                (PowerUpChannel.CrashAbsorb, 1f));

        // ── Stacking rules ──────────────────────────────────────────────────────────────────────────────

        [TestFixture]
        public class StackingTests
        {
            [TearDown]
            public void TearDown()
            {
                for (int i = 0; i < Tracked.Count; i++)
                    if (Tracked[i] != null) Object.DestroyImmediate(Tracked[i]);
                Tracked.Clear();
            }

            [Test]
            public void RefreshDuration_ResetsRemainingTime_And_PublishesActivationEachTime()
            {
                var bus = new EventBus();
                var score = new RecordingScore();
                PowerUpService service = Build(bus, score, Jetpack());
                var activated = new List<PowerUpActivatedEvent>();
                Action<PowerUpActivatedEvent> handler = e => activated.Add(e);
                bus.Subscribe(handler);

                try
                {
                    StableId id = "powerup_jetpack";
                    Assert.That(service.TryActivate(id, ActivationSource.Pickup), Is.True);
                    Assert.That(service.IsActive(id), Is.True);
                    Assert.That(service.RemainingDuration(id), Is.EqualTo(8f).Within(0.001f));

                    service.Tick(3f);
                    Assert.That(service.RemainingDuration(id), Is.EqualTo(5f).Within(0.001f));

                    Assert.That(service.TryActivate(id, ActivationSource.Ad), Is.True);
                    Assert.That(service.RemainingDuration(id), Is.EqualTo(8f).Within(0.001f),
                        "RefreshDuration resets the timer to the full duration");
                    Assert.That(activated.Count, Is.EqualTo(2));
                    Assert.That(activated[1].Source, Is.EqualTo(ActivationSource.Ad));

                    // Expiry clears the active flag and publishes the reason.
                    var deactivated = new List<PowerUpDeactivatedEvent>();
                    Action<PowerUpDeactivatedEvent> gone = e => deactivated.Add(e);
                    bus.Subscribe(gone);
                    service.Tick(8.1f);
                    Assert.That(service.IsActive(id), Is.False);
                    Assert.That(deactivated.Count, Is.EqualTo(1));
                    Assert.That(deactivated[0].Reason, Is.EqualTo(DeactivationReason.Expired));
                    bus.Unsubscribe(gone);
                }
                finally
                {
                    bus.Unsubscribe(handler);
                    bus.Clear();
                }
            }

            [Test]
            public void ExtendDuration_AddsTheDuration_And_RestoresScoreMultiplierOnExpiry()
            {
                var bus = new EventBus();
                var score = new RecordingScore();
                PowerUpService service = Build(bus, score, Double());
                StableId id = "powerup_2x";

                Assert.That(service.TryActivate(id, ActivationSource.Pickup), Is.True);
                Assert.That(service.ScoreMultiplier, Is.EqualTo(2f).Within(0.001f));
                Assert.That(score.MultiplierPushes[score.MultiplierPushes.Count - 1], Is.EqualTo(2f).Within(0.001f));

                service.Tick(4f);
                Assert.That(service.RemainingDuration(id), Is.EqualTo(6f).Within(0.001f));

                Assert.That(service.TryActivate(id, ActivationSource.Pickup), Is.True);
                Assert.That(service.RemainingDuration(id), Is.EqualTo(16f).Within(0.001f),
                    "ExtendDuration adds a full duration on top of the remaining time");
                PowerUpActivatedEvent activated = default;
                Action<PowerUpActivatedEvent> handler = e => activated = e;
                bus.Subscribe(handler);
                Assert.That(service.TryActivate(id, ActivationSource.Pickup), Is.True);
                bus.Unsubscribe(handler);
                Assert.That(service.RemainingDuration(id), Is.EqualTo(26f).Within(0.001f));

                service.Tick(25f);
                Assert.That(service.IsActive(id), Is.True);
                service.Tick(2f);
                Assert.That(service.IsActive(id), Is.False);
                Assert.That(service.ScoreMultiplier, Is.EqualTo(1f).Within(0.001f));
                Assert.That(score.MultiplierPushes[score.MultiplierPushes.Count - 1], Is.EqualTo(1f).Within(0.001f),
                    "expiry pushes the baseline multiplier back to the score calculator");
            }

            [Test]
            public void ReplaceWithLonger_OnlyReplacesWhenIncomingIsLonger()
            {
                var bus = new EventBus();
                PowerUpDefinition sneakers = Sneakers();
                sneakers.levelTable.levels.Add(new PowerUpLevelEntry
                {
                    level = 2, durationMultiplier = 1.5f, chargeBonus = 0, upgradeCost = 300
                });
                PowerUpService service = Build(bus, new RecordingScore(), sneakers);
                StableId id = "powerup_sneakers";

                service.SetLevel(id, 2);
                Assert.That(service.TryActivate(id, ActivationSource.Pickup), Is.True);
                Assert.That(service.RemainingDuration(id), Is.EqualTo(15f).Within(0.001f));

                // With 14 s left, a shorter (level 1 = 10 s) activation must not shorten or refresh the timer.
                service.Tick(1f);
                service.SetLevel(id, 1);
                Assert.That(service.TryActivate(id, ActivationSource.Pickup), Is.True);
                Assert.That(service.RemainingDuration(id), Is.EqualTo(14f).Within(0.001f));

                // With 9 s left, the shorter 10 s activation replaces it and restarts elapsed time.
                service.Tick(5f);
                Assert.That(service.TryActivate(id, ActivationSource.Pickup), Is.True);
                Assert.That(service.RemainingDuration(id), Is.EqualTo(10f).Within(0.001f));

                // A longer activation always replaces.
                service.Tick(1f);
                service.SetLevel(id, 2);
                Assert.That(service.TryActivate(id, ActivationSource.Pickup), Is.True);
                Assert.That(service.RemainingDuration(id), Is.EqualTo(15f).Within(0.001f));
                bus.Clear();
            }

            [Test]
            public void AddCharges_StacksUpToMax_And_ConsumeDeactivatesAtZero()
            {
                var bus = new EventBus();
                PowerUpService service = Build(bus, new RecordingScore(), Shield());
                StableId id = "powerup_shield";
                var consumed = new List<PowerUpChargeConsumedEvent>();
                Action<PowerUpChargeConsumedEvent> handler = e => consumed.Add(e);
                bus.Subscribe(handler);

                try
                {
                    Assert.That(service.TryActivate(id, ActivationSource.Pickup), Is.True);
                    Assert.That(service.Charges(id), Is.EqualTo(1));
                    Assert.That(service.HasShield, Is.True);

                    Assert.That(service.TryActivate(id, ActivationSource.Pickup), Is.True);
                    Assert.That(service.Charges(id), Is.EqualTo(2));

                    Assert.That(service.TryActivate(id, ActivationSource.Pickup), Is.False,
                        "AddCharges refuses a third charge beyond maxCharges");
                    Assert.That(service.Charges(id), Is.EqualTo(2));

                    Assert.That(service.TryConsume(), Is.True);
                    Assert.That(service.Charges(id), Is.EqualTo(1));
                    Assert.That(service.IsActive(id), Is.True);
                    Assert.That(consumed.Count, Is.EqualTo(1));

                    Assert.That(service.TryConsume(), Is.True);
                    Assert.That(service.IsActive(id), Is.False, "the last charge consumed ends the power-up");
                    Assert.That(service.HasShield, Is.False);
                    Assert.That(consumed.Count, Is.EqualTo(2));

                    Assert.That(service.TryConsume(), Is.False, "no shield left to consume");
                }
                finally
                {
                    bus.Unsubscribe(handler);
                    bus.Clear();
                }
            }

            [Test]
            public void IgnoreWhileActive_RefusesReactivation_UntilExpired()
            {
                var bus = new EventBus();
                PowerUpDefinition ignore = PowerUp("powerup_ignore", StackingRule.IgnoreWhileActive, 10, 5f, 1,
                    (PowerUpChannel.FxIntensity, 0.5f));
                PowerUpService service = Build(bus, new RecordingScore(), ignore);
                StableId id = "powerup_ignore";

                Assert.That(service.TryActivate(id, ActivationSource.Pickup), Is.True);
                service.Tick(2f);
                Assert.That(service.TryActivate(id, ActivationSource.Pickup), Is.False);
                Assert.That(service.RemainingDuration(id), Is.EqualTo(3f).Within(0.001f));

                service.Tick(3.5f);
                Assert.That(service.IsActive(id), Is.False);
                Assert.That(service.TryActivate(id, ActivationSource.Pickup), Is.True);
                bus.Clear();
            }

            [Test]
            public void QueueUntilExpired_StartsTheQueuedActivationTheMomentTheFirstEnds()
            {
                var bus = new EventBus();
                PowerUpDefinition queue = PowerUp("powerup_queue", StackingRule.QueueUntilExpired, 10, 5f, 1,
                    (PowerUpChannel.FxIntensity, 0.5f));
                PowerUpService service = Build(bus, new RecordingScore(), queue);
                StableId id = "powerup_queue";
                int activations = 0;
                Action<PowerUpActivatedEvent> handler = e => { if (e.PowerUpId == id) activations++; };
                bus.Subscribe(handler);

                try
                {
                    Assert.That(service.TryActivate(id, ActivationSource.Pickup), Is.True);
                    Assert.That(service.TryActivate(id, ActivationSource.Shop), Is.True, "queued while active");
                    Assert.That(service.TryActivate(id, ActivationSource.Ad), Is.False, "only one activation queued");
                    Assert.That(service.RemainingDuration(id), Is.EqualTo(5f).Within(0.001f));

                    service.Tick(5.1f);
                    Assert.That(service.IsActive(id), Is.True, "the queued activation begins immediately on expiry");
                    Assert.That(service.RemainingDuration(id), Is.EqualTo(5f).Within(0.001f));
                    Assert.That(activations, Is.EqualTo(2));
                }
                finally
                {
                    bus.Unsubscribe(handler);
                    bus.Clear();
                }
            }
        }

        // ── Channel aggregation and bridges ─────────────────────────────────────────────────────────────

        [TestFixture]
        public class ChannelTests
        {
            [TearDown]
            public void TearDown()
            {
                for (int i = 0; i < Tracked.Count; i++)
                    if (Tracked[i] != null) Object.DestroyImmediate(Tracked[i]);
                Tracked.Clear();
            }

            [Test]
            public void HigherPriority_WinsAConflictingChannel_And_FallsBackWhenDeactivated()
            {
                var bus = new EventBus();
                PowerUpDefinition low = PowerUp("powerup_low_speed", StackingRule.RefreshDuration, 10, 10f, 1,
                    (PowerUpChannel.Speed, 0.2f));
                PowerUpDefinition high = PowerUp("powerup_high_speed", StackingRule.RefreshDuration, 20, 10f, 1,
                    (PowerUpChannel.Speed, 0.5f));
                PowerUpService service = Build(bus, new RecordingScore(), low, high);

                Assert.That(service.TryActivate("powerup_low_speed", ActivationSource.Pickup), Is.True);
                Assert.That(service.SpeedBonus, Is.EqualTo(0.2f).Within(0.001f));
                Assert.That(service.Modify(10f, 0f), Is.EqualTo(12f).Within(0.001f));

                Assert.That(service.TryActivate("powerup_high_speed", ActivationSource.Pickup), Is.True);
                Assert.That(service.SpeedBonus, Is.EqualTo(0.5f).Within(0.001f),
                    "the higher-priority contribution wins the channel even though both are active");
                Assert.That(service.Modify(10f, 0f), Is.EqualTo(15f).Within(0.001f));

                // Deactivating the loser changes nothing; deactivating the winner exposes the remaining one.
                service.Deactivate("powerup_low_speed", DeactivationReason.Manual);
                Assert.That(service.SpeedBonus, Is.EqualTo(0.5f).Within(0.001f));
                service.Deactivate("powerup_high_speed", DeactivationReason.Manual);
                Assert.That(service.SpeedBonus, Is.EqualTo(0f).Within(0.001f));
                Assert.That(service.Modify(10f, 0f), Is.EqualTo(10f).Within(0.001f));
                bus.Clear();
            }

            [Test]
            public void Magnet_ExposesRadius_JumpExposesHeight_And_JetpackExposesInvulnerabilityAndSpeed()
            {
                var bus = new EventBus();
                PowerUpService service = Build(bus, new RecordingScore(), Jetpack(), Magnet(), Sneakers());
                BalanceConfig balance = Create<BalanceConfig>("cfg_balance_assert");

                Assert.That(service.AttractRange, Is.EqualTo(0f), "no magnet, no attraction");
                Assert.That(service.IsInvulnerable, Is.False);

                Assert.That(service.TryActivate("powerup_magnet", ActivationSource.Pickup), Is.True);
                Assert.That(service.BonusRadius, Is.EqualTo(3.5f).Within(0.001f));
                Assert.That(service.AttractRange, Is.EqualTo(3.5f * balance.magnetRangeScale).Within(0.001f));
                Assert.That(service.AttractSpeed, Is.EqualTo(balance.pickupAttractSpeed).Within(0.001f));

                Assert.That(service.TryActivate("powerup_sneakers", ActivationSource.Pickup), Is.True);
                Assert.That(service.HeightBonus, Is.EqualTo(balance.jumpHeight * 0.6f).Within(0.001f));
                Assert.That(service.AirTimeScale, Is.EqualTo(1f).Within(0.001f));

                Assert.That(service.TryActivate("powerup_jetpack", ActivationSource.Pickup), Is.True);
                Assert.That(service.IsInvulnerable, Is.True);
                Assert.That(service.SpeedBonus, Is.EqualTo(0.35f).Within(0.001f));

                service.Tick(8.5f);
                Assert.That(service.IsInvulnerable, Is.False);
                Assert.That(service.IsActive("powerup_jetpack"), Is.False);
                bus.Clear();
            }

            [Test]
            public void LevelTable_ScalesDuration_And_ChargeBonus()
            {
                var bus = new EventBus();
                PowerUpDefinition jetpack = Jetpack();
                jetpack.levelTable.levels.Add(new PowerUpLevelEntry
                {
                    level = 2, durationMultiplier = 1.25f, chargeBonus = 0, upgradeCost = 300
                });
                jetpack.levelTable.levels.Add(new PowerUpLevelEntry
                {
                    level = 3, durationMultiplier = 1.5f, chargeBonus = 0, upgradeCost = 700
                });
                PowerUpDefinition shield = Shield();
                shield.levelTable.levels.Add(new PowerUpLevelEntry
                {
                    level = 2, durationMultiplier = 1f, chargeBonus = 1, upgradeCost = 400
                });
                PowerUpService service = Build(bus, new RecordingScore(), jetpack, shield);

                service.SetLevel("powerup_jetpack", 3);
                Assert.That(service.TryActivate("powerup_jetpack", ActivationSource.Pickup), Is.True);
                Assert.That(service.RemainingDuration("powerup_jetpack"), Is.EqualTo(12f).Within(0.001f));
                Assert.That(service.GetUpgradeCost("powerup_jetpack", 2), Is.EqualTo(300));
                Assert.That(service.GetUpgradeCost("powerup_jetpack", 3), Is.EqualTo(700));

                service.SetLevel("powerup_shield", 2);
                Assert.That(service.TryActivate("powerup_shield", ActivationSource.Pickup), Is.True);
                Assert.That(service.Charges("powerup_shield"), Is.EqualTo(2),
                    "level 2's charge bonus grants both charges immediately");
                bus.Clear();
            }

            [Test]
            public void Snapshot_ListsActiveRows_And_ResetForRun_ClearsAndPublishesBaseline()
            {
                var bus = new EventBus();
                var score = new RecordingScore();
                PowerUpService service = Build(bus, score, Jetpack(), Magnet());
                var deactivated = new List<PowerUpDeactivatedEvent>();
                Action<PowerUpDeactivatedEvent> handler = e => deactivated.Add(e);
                bus.Subscribe(handler);

                try
                {
                    service.TryActivate("powerup_jetpack", ActivationSource.Pickup);
                    service.TryActivate("powerup_magnet", ActivationSource.Shop);
                    service.Tick(2f);

                    ActivePowerUpSnapshot snapshot = service.Snapshot;
                    Assert.That(snapshot.Count, Is.EqualTo(2));
                    Assert.That(snapshot.TryGet("powerup_jetpack", out ActivePowerUpEntry jetpack), Is.True);
                    Assert.That(jetpack.RemainingSeconds, Is.EqualTo(6f).Within(0.001f));
                    Assert.That(jetpack.DurationSeconds, Is.EqualTo(8f).Within(0.001f));
                    Assert.That(jetpack.Source, Is.EqualTo(ActivationSource.Pickup));

                    service.ResetForRun();
                    Assert.That(service.Snapshot.Count, Is.EqualTo(0));
                    Assert.That(service.IsActive("powerup_jetpack"), Is.False);
                    Assert.That(service.IsActive("powerup_magnet"), Is.False);
                    Assert.That(deactivated.Count, Is.EqualTo(2));
                    Assert.That(deactivated[0].Reason, Is.EqualTo(DeactivationReason.Reset));
                    Assert.That(score.MultiplierPushes[score.MultiplierPushes.Count - 1], Is.EqualTo(1f).Within(0.001f),
                        "ResetForRun forces a baseline multiplier push even if none was active");
                }
                finally
                {
                    bus.Unsubscribe(handler);
                    bus.Clear();
                }
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using Skyrift.Core;
using Skyrift.Core.Events;
using Skyrift.Core.Randomization;
using Skyrift.Data;
using Skyrift.Economy;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Skyrift.Tests.Economy
{
    /// <summary>
    /// The M2 economy contracts: the wallet ledger (TECH_DOC §4.13), reward bundle granting, and the
    /// weighted reward table resolver with guarantees, caps and pity (§5.9). All pure logic — no scene.
    /// </summary>
    [TestFixture]
    public class M2EconomyTests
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

        /// <summary>Deterministic RNG: Range returns the minimum unless overridden, Value01 drains a script.</summary>
        private sealed class ScriptedRandom : IRandomProvider
        {
            private readonly Queue<float> _values = new Queue<float>();
            public int ForcedRange = -1;
            public int RangeCalls;

            public ScriptedRandom(params float[] values)
            {
                if (values != null)
                    for (int i = 0; i < values.Length; i++) _values.Enqueue(values[i]);
            }

            public uint NextUInt() => 0u;
            public int Range(int minInclusive, int maxExclusive)
            {
                RangeCalls++;
                if (ForcedRange >= 0) return Mathf.Clamp(ForcedRange, minInclusive, Mathf.Max(minInclusive, maxExclusive - 1));
                return minInclusive;
            }
            public float Value01() => _values.Count > 0 ? _values.Dequeue() : 0f;
            public IRandomProvider Fork(string streamName) => this;
        }

        private sealed class RecordingItemSink : IRewardItemSink
        {
            public readonly List<string> Items = new List<string>();
            public readonly List<string> PowerUps = new List<string>();

            public void GrantItem(string itemId, GrantReason reason) => Items.Add(itemId);
            public void GrantPowerUp(string powerUpId, GrantReason reason) => PowerUps.Add(powerUpId);
        }

        private static RewardEntry Entry(string id, float weight, string bundleId, string currency, long amount,
            int minLevel = 0, int maxPerSession = 0)
        {
            return new RewardEntry
            {
                entryId = id,
                weight = weight,
                minPlayerLevel = minLevel,
                maxPerSession = maxPerSession,
                bundle = new RewardBundle
                {
                    bundleId = bundleId,
                    currencies = string.IsNullOrEmpty(currency)
                        ? Array.Empty<CurrencyAmount>()
                        : new[] { new CurrencyAmount(currency, amount) }
                }
            };
        }

        private static GameDatabase DatabaseWithTables(params RewardTableDefinition[] tables)
        {
            CatalogManifest manifest = Track(ScriptableObject.CreateInstance<CatalogManifest>());
            manifest.rewardTables = tables;
            return new GameDatabase(manifest, new ValidationReport());
        }

        // ── Wallet ──────────────────────────────────────────────────────────────────────────────────────

        [TestFixture]
        public class WalletTests
        {
            [TearDown]
            public void TearDown()
            {
                for (int i = 0; i < Tracked.Count; i++)
                    if (Tracked[i] != null) Object.DestroyImmediate(Tracked[i]);
                Tracked.Clear();
            }

            [Test]
            public void Grant_And_Spend_WriteLedgerRows_And_PublishEvents()
            {
                var bus = new EventBus();
                var wallet = new Wallet(bus);
                var observed = new List<CurrencyChangedEvent>();
                wallet.Changed += observed.Add;
                Action<CurrencyChangedEvent> handler = observed.Add;
                bus.Subscribe(handler);

                try
                {
                    Assert.That(wallet.Get(CurrencyIds.Coins), Is.EqualTo(0L));

                    TransactionId first = wallet.Grant(CurrencyIds.Coins, 100, GrantReason.RunReward);
                    Assert.That(first.IsValid, Is.True);
                    Assert.That(wallet.Get(CurrencyIds.Coins), Is.EqualTo(100L));
                    Assert.That(wallet.Ledger.Count, Is.EqualTo(1));
                    Assert.That(wallet.Ledger[0].Delta, Is.EqualTo(100L));
                    Assert.That(wallet.Ledger[0].BalanceAfter, Is.EqualTo(100L));
                    Assert.That(wallet.Ledger[0].IsGrant, Is.True);
                    Assert.That(wallet.Ledger[0].GrantReason, Is.EqualTo(GrantReason.RunReward));

                    Assert.That(wallet.TrySpend(CurrencyIds.Coins, 30, SpendReason.Continue, out TransactionId spend), Is.True);
                    Assert.That(spend.Value, Is.EqualTo(2L));
                    Assert.That(wallet.Get(CurrencyIds.Coins), Is.EqualTo(70L));
                    Assert.That(wallet.Ledger.Count, Is.EqualTo(2));
                    Assert.That(wallet.Ledger[1].Delta, Is.EqualTo(-30L));
                    Assert.That(wallet.Ledger[1].SpendReason, Is.EqualTo(SpendReason.Continue));
                    Assert.That(wallet.LedgerCursor, Is.EqualTo(2L));

                    // Each mutation reaches both the bus and the Changed event: [grant,bus], [grant,Changed], [spend,bus], [spend,Changed].
                    Assert.That(observed.Count, Is.EqualTo(4), "each mutation reaches both the Changed event and the bus");
                    Assert.That(observed[0].Balance, Is.EqualTo(100L));
                    Assert.That(observed[2].Balance, Is.EqualTo(70L));
                    Assert.That(observed[2].Delta, Is.EqualTo(-30L));
                    Assert.That(observed[3].Balance, Is.EqualTo(70L));
                    Assert.That(observed[3].Delta, Is.EqualTo(-30L));

                    // An overspend changes nothing and returns a non-valid transaction id.
                    Assert.That(wallet.TrySpend(CurrencyIds.Coins, 71, SpendReason.Shop, out TransactionId rejected), Is.False);
                    Assert.That(rejected.IsValid, Is.False);
                    Assert.That(wallet.Get(CurrencyIds.Coins), Is.EqualTo(70L));
                    Assert.That(wallet.Ledger.Count, Is.EqualTo(2));

                    // Non-positive grants and spends are rejected without ledger rows.
                    Assert.That(wallet.Grant(CurrencyIds.Coins, 0, GrantReason.Debug).IsValid, Is.False);
                    Assert.That(wallet.Grant(CurrencyIds.Coins, -5, GrantReason.Debug).IsValid, Is.False);
                    Assert.That(wallet.TrySpend(CurrencyIds.Coins, 0, SpendReason.Debug, out _), Is.False);
                    Assert.That(wallet.Ledger.Count, Is.EqualTo(2));
                }
                finally
                {
                    bus.Unsubscribe(handler);
                    bus.Clear();
                }
            }

            [Test]
            public void Snapshot_IsSorted_And_Restore_HydratesWithoutGrantEvents()
            {
                var bus = new EventBus();
                var wallet = new Wallet(bus);
                int events = 0;
                wallet.Changed += _ => events++;

                try
                {
                    wallet.Grant(CurrencyIds.Keys, 3, GrantReason.MysteryBox);
                    wallet.Grant(CurrencyIds.Coins, 40, GrantReason.Collectible);
                    wallet.Grant(CurrencyIds.Gems, 2, GrantReason.Purchase);

                    IReadOnlyList<CurrencyBalance> snapshot = wallet.Snapshot();
                    Assert.That(snapshot.Count, Is.EqualTo(3));
                    Assert.That(snapshot[0].CurrencyId, Is.EqualTo(CurrencyIds.Coins));
                    Assert.That(snapshot[1].CurrencyId, Is.EqualTo(CurrencyIds.Gems));
                    Assert.That(snapshot[2].CurrencyId, Is.EqualTo(CurrencyIds.Keys));

                    events = 0;
                    var restored = new Wallet();
                    int restoredEvents = 0;
                    restored.Changed += _ => restoredEvents++;

                    restored.Restore(new[]
                    {
                        new CurrencyAmount(CurrencyIds.Coins, 77),
                        new CurrencyAmount(CurrencyIds.Keys, 4),
                        new CurrencyAmount(CurrencyIds.Coins, 0)   // non-positive rows are ignored
                    }, 12);

                    Assert.That(restored.Get(CurrencyIds.Coins), Is.EqualTo(77L));
                    Assert.That(restored.Get(CurrencyIds.Keys), Is.EqualTo(4L));
                    Assert.That(restored.Get(CurrencyIds.Gems), Is.EqualTo(0L));
                    Assert.That(restored.LedgerCursor, Is.EqualTo(12L));
                    Assert.That(restoredEvents, Is.EqualTo(0), "restore is hydration, not a gameplay grant");

                    // The next mutation continues from the restored cursor.
                    TransactionId next = restored.Grant(CurrencyIds.Coins, 3, GrantReason.AdReward);
                    Assert.That(next.Value, Is.EqualTo(13L));
                    Assert.That(restoredEvents, Is.EqualTo(1));
                    Assert.That(events, Is.EqualTo(0), "a separate wallet must not emit on the first wallet's bus");
                }
                finally
                {
                    bus.Clear();
                }
            }
        }

        // ── Reward granter ──────────────────────────────────────────────────────────────────────────────

        [TestFixture]
        public class RewardGranterTests
        {
            [TearDown]
            public void TearDown()
            {
                for (int i = 0; i < Tracked.Count; i++)
                    if (Tracked[i] != null) Object.DestroyImmediate(Tracked[i]);
                Tracked.Clear();
            }

            [Test]
            public void Bundle_Grants_Currencies_Items_And_PowerUps_And_PublishesOneEvent()
            {
                var bus = new EventBus();
                var wallet = new Wallet(bus);
                var sink = new RecordingItemSink();
                var granter = new RewardGranter(wallet, bus, sink);

                var granted = new List<RewardGrantedEvent>();
                Action<RewardGrantedEvent> handler = e => granted.Add(e);
                bus.Subscribe(handler);

                try
                {
                    var bundle = new RewardBundle
                    {
                        bundleId = "test_bundle",
                        currencies = new[] { new CurrencyAmount(CurrencyIds.Coins, 50), new CurrencyAmount(CurrencyIds.Keys, 1) },
                        itemIds = new[] { "trail_default" },
                        powerUpIds = new[] { "powerup_magnet" }
                    };

                    RewardGrant[] grants = granter.GrantBundle(bundle, GrantReason.Mission);
                    Assert.That(wallet.Get(CurrencyIds.Coins), Is.EqualTo(50L));
                    Assert.That(wallet.Get(CurrencyIds.Keys), Is.EqualTo(1L));
                    Assert.That(sink.Items, Is.EqualTo(new[] { "trail_default" }));
                    Assert.That(sink.PowerUps, Is.EqualTo(new[] { "powerup_magnet" }));
                    Assert.That(grants.Length, Is.EqualTo(4));
                    Assert.That(grants[0].IsCurrency, Is.True);
                    Assert.That(grants[2].IsItem, Is.True);
                    Assert.That(grants[3].IsPowerUp, Is.True);

                    Assert.That(granted.Count, Is.EqualTo(1));
                    Assert.That(granted[0].BundleId, Is.EqualTo("test_bundle"));
                    Assert.That(granted[0].GrantCount, Is.EqualTo(4));
                    Assert.That(granted[0].Source, Is.EqualTo("Mission"));

                    // An empty bundle is a no-op, not a publish.
                    Assert.That(granter.GrantBundle(new RewardBundle(), GrantReason.Mission).Length, Is.EqualTo(0));
                    Assert.That(granted.Count, Is.EqualTo(1));

                    RewardGrant single = granter.GrantCurrency(CurrencyIds.Coins, 12, GrantReason.Collectible);
                    Assert.That(single.amount, Is.EqualTo(12));
                    Assert.That(wallet.Get(CurrencyIds.Coins), Is.EqualTo(62L));
                }
                finally
                {
                    bus.Unsubscribe(handler);
                    bus.Clear();
                }
            }

            [Test]
            public void GrantAsync_RejectsEmpty_Cancelled_And_SucceedsForContent()
            {
                var wallet = new Wallet();
                var granter = new RewardGranter(wallet);
                var bundle = new RewardBundle
                {
                    bundleId = "async_bundle",
                    currencies = new[] { new CurrencyAmount(CurrencyIds.Gems, 5) }
                };

                Assert.That(granter.GrantAsync(new RewardBundle(), GrantReason.Purchase, CancellationToken.None)
                    .GetAwaiter().GetResult().IsSuccess, Is.False);

                using (var cts = new CancellationTokenSource())
                {
                    cts.Cancel();
                    Result cancelled = granter.GrantAsync(bundle, GrantReason.Purchase, cts.Token).GetAwaiter().GetResult();
                    Assert.That(cancelled.IsSuccess, Is.False);
                    Assert.That(cancelled.ErrorCode, Is.EqualTo(ErrorCodes.Cancelled));
                    Assert.That(wallet.Get(CurrencyIds.Gems), Is.EqualTo(0L));
                }

                Result ok = granter.GrantAsync(bundle, GrantReason.Purchase, CancellationToken.None).GetAwaiter().GetResult();
                Assert.That(ok.IsSuccess, Is.True);
                Assert.That(wallet.Get(CurrencyIds.Gems), Is.EqualTo(5L));
            }
        }

        // ── Reward table resolver ───────────────────────────────────────────────────────────────────────

        [TestFixture]
        public class RewardTableResolverTests
        {
            [TearDown]
            public void TearDown()
            {
                for (int i = 0; i < Tracked.Count; i++)
                    if (Tracked[i] != null) Object.DestroyImmediate(Tracked[i]);
                Tracked.Clear();
            }

            private static RewardTableDefinition Table(string id, RewardEntry[] entries, string[] guaranteed = null,
                PityRule[] pity = null, Vector2Int? rolls = null)
            {
                RewardTableDefinition table = Create<RewardTableDefinition>(id);
                table.entries = entries;
                table.guaranteedEntryIds = guaranteed ?? Array.Empty<string>();
                table.pityRules = pity ?? Array.Empty<PityRule>();
                table.rolls = rolls ?? new Vector2Int(1, 1);
                return table;
            }

            [Test]
            public void WeightedPick_FollowsTheRollValue_RangeAndWeights()
            {
                RewardTableDefinition table = Table("table_weighted", new[]
                {
                    Entry("common", 3f, "b_common", CurrencyIds.Coins, 10),
                    Entry("rare", 1f, "b_rare", CurrencyIds.Keys, 1)
                });
                var wallet = new Wallet();
                var resolver = new RewardTableResolver(DatabaseWithTables(table), new RewardGranter(wallet));

                // total weight 4: roll 0.1 -> 0.4 -> common; roll 0.8 -> 3.2 -> rare.
                Assert.That(resolver.TryRollBundle("table_weighted", new ScriptedRandom(0.1f), out string first, out _), Is.True);
                Assert.That(first, Is.EqualTo("common"));
                Assert.That(resolver.TryRollBundle("table_weighted", new ScriptedRandom(0.8f), out string second, out _), Is.True);
                Assert.That(second, Is.EqualTo("rare"));

                // RollAndGrant with the rare roll credits the rare bundle; the bundleId returns the table id.
                RewardGrant[] grants = resolver.RollAndGrant("table_weighted", GrantReason.MysteryBox,
                    new ScriptedRandom(0.8f), out string bundleId);
                Assert.That(bundleId, Is.EqualTo("table_weighted"));
                Assert.That(grants.Length, Is.EqualTo(1));
                Assert.That(wallet.Get(CurrencyIds.Keys), Is.EqualTo(1L));
                Assert.That(wallet.Get(CurrencyIds.Coins), Is.EqualTo(0L));

                // Unknown table ids are empty results, never exceptions.
                Assert.That(resolver.RollAndGrant("missing", GrantReason.MysteryBox, new ScriptedRandom(), out _).Length, Is.EqualTo(0));
                Assert.That(resolver.TryRollBundle("missing", new ScriptedRandom(), out _, out _), Is.False);
            }

            [Test]
            public void GuaranteedEntries_AreAlwaysGranted_InAdditionToTheRoll()
            {
                RewardTableDefinition table = Table("table_guaranteed", new[]
                {
                    Entry("roll", 1f, "b_roll", CurrencyIds.Coins, 5),
                    Entry("bonus", 0f, "b_bonus", CurrencyIds.Keys, 1)
                }, guaranteed: new[] { "bonus" });
                var wallet = new Wallet();
                var resolver = new RewardTableResolver(DatabaseWithTables(table), new RewardGranter(wallet));

                RewardGrant[] grants = resolver.RollAndGrant("table_guaranteed", GrantReason.MysteryBox,
                    new ScriptedRandom(0f), out _);

                Assert.That(grants.Length, Is.EqualTo(2), "one weighted roll plus the guaranteed entry");
                Assert.That(wallet.Get(CurrencyIds.Coins), Is.EqualTo(5L));
                Assert.That(wallet.Get(CurrencyIds.Keys), Is.EqualTo(1L));
            }

            [Test]
            public void MinPlayerLevel_And_MaxPerSession_FilterEligibility()
            {
                RewardTableDefinition table = Table("table_gates", new[]
                {
                    Entry("basic", 1f, "b_basic", CurrencyIds.Coins, 1),
                    Entry("veteran", 1f, "b_veteran", CurrencyIds.Keys, 1, minLevel: 5, maxPerSession: 1)
                });
                int level = 1;
                var wallet = new Wallet();
                var resolver = new RewardTableResolver(DatabaseWithTables(table), new RewardGranter(wallet),
                    playerLevel: () => level);

                // Level 1: the veteran entry is ineligible, so every roll lands on basic.
                for (int i = 0; i < 3; i++)
                    resolver.RollAndGrant("table_gates", GrantReason.MysteryBox, new ScriptedRandom(0.9f), out _);
                Assert.That(wallet.Get(CurrencyIds.Keys), Is.EqualTo(0L));
                Assert.That(wallet.Get(CurrencyIds.Coins), Is.EqualTo(3L));

                // Level 5: veteran is eligible once, then its per-session cap forces basic again.
                level = 5;
                resolver.RollAndGrant("table_gates", GrantReason.MysteryBox, new ScriptedRandom(0.9f), out _);
                resolver.RollAndGrant("table_gates", GrantReason.MysteryBox, new ScriptedRandom(0.9f), out _);
                Assert.That(wallet.Get(CurrencyIds.Keys), Is.EqualTo(1L), "maxPerSession caps the veteran entry at one");
                Assert.That(wallet.Get(CurrencyIds.Coins), Is.EqualTo(4L),
                    "three level-1 rolls plus the single level-5 roll that lost the veteran entry");
            }

            [Test]
            public void Pity_ForcesEntryAtThreshold_ResetsCounter_AndPreviewDoesNotAdvanceIt()
            {
                RewardTableDefinition table = Table("table_pity", new[]
                {
                    Entry("common", 1f, "b_common", CurrencyIds.Coins, 1),
                    Entry("pity", 0f, "b_pity", CurrencyIds.Keys, 1)
                }, pity: new[]
                {
                    new PityRule { tableId = string.Empty, threshold = 3, forcedEntryId = "pity" }
                });
                var wallet = new Wallet();
                var closed = new List<RewardTableRolledEvent>();
                var bus = new EventBus();
                Action<RewardTableRolledEvent> handler = e => closed.Add(e);
                bus.Subscribe(handler);
                var resolver = new RewardTableResolver(DatabaseWithTables(table), new RewardGranter(wallet, bus), bus);

                try
                {
                    // Previews inside the resolver never touch pity counters.
                    var preview = new ScriptedRandom(0f);
                    for (int i = 0; i < 5; i++) resolver.TryRollBundle("table_pity", preview, out _, out _);

                    // Rolls 1 and 2 are normal pulls: counter runs 0 -> 1 -> 2.
                    resolver.RollAndGrant("table_pity", GrantReason.MysteryBox, new ScriptedRandom(0f), out _);
                    resolver.RollAndGrant("table_pity", GrantReason.MysteryBox, new ScriptedRandom(0f), out _);
                    Assert.That(wallet.Get(CurrencyIds.Keys), Is.EqualTo(0L));
                    Assert.That(closed.Count, Is.EqualTo(2));
                    Assert.That(closed[0].TableId, Is.EqualTo("table_pity"));
                    Assert.That(closed[0].EntryId, Is.EqualTo("common"));

                    // Roll 3: counter + 1 reaches the threshold of 3, so the forced entry replaces the weighted pick.
                    resolver.RollAndGrant("table_pity", GrantReason.MysteryBox, new ScriptedRandom(0f), out _);
                    Assert.That(wallet.Get(CurrencyIds.Keys), Is.EqualTo(1L), "the third open is forced to the pity entry");
                    Assert.That(closed[2].EntryId, Is.EqualTo("pity"));

                    // The forced roll resets the counter, so roll 4 is a normal pull again.
                    resolver.RollAndGrant("table_pity", GrantReason.MysteryBox, new ScriptedRandom(0f), out _);
                    Assert.That(wallet.Get(CurrencyIds.Keys), Is.EqualTo(1L));
                    Assert.That(closed[3].EntryId, Is.EqualTo("common"));
                }
                finally
                {
                    bus.Unsubscribe(handler);
                    bus.Clear();
                }
            }

            [Test]
            public void RollsRange_ProducesAtLeastTheMinimumEntries()
            {
                RewardTableDefinition table = Table("table_rolls", new[]
                {
                    Entry("a", 1f, "b_a", CurrencyIds.Coins, 2),
                    Entry("b", 1f, "b_b", CurrencyIds.Gems, 1)
                }, rolls: new Vector2Int(2, 3));
                var wallet = new Wallet();
                var resolver = new RewardTableResolver(DatabaseWithTables(table), new RewardGranter(wallet));

                // Range default returns the minimum (2); Value01 always picks the first entry.
                RewardGrant[] grants = resolver.RollAndGrant("table_rolls", GrantReason.MysteryBox, new ScriptedRandom(0f), out _);
                Assert.That(grants.Length, Is.EqualTo(2));
                Assert.That(wallet.Get(CurrencyIds.Coins), Is.EqualTo(4L));

                // Forcing the range to the maximum (3) yields 3 grants.
                var maxRoll = new ScriptedRandom(0f, 0f, 0f) { ForcedRange = 3 };
                RewardGrant[] maxGrants = resolver.RollAndGrant("table_rolls", GrantReason.MysteryBox, maxRoll, out _);
                Assert.That(maxGrants.Length, Is.EqualTo(3));
                Assert.That(maxRoll.RangeCalls, Is.EqualTo(1));
            }
        }
    }
}

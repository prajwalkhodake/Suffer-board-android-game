using System;
using System.Collections.Generic;
using NUnit.Framework;
using Skyrift.Core;
using Skyrift.Core.Events;
using Skyrift.Core.Ids;
using Skyrift.Core.Randomization;
using Skyrift.Data;
using Skyrift.Economy;
using Skyrift.Gameplay;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Skyrift.Tests.Gameplay
{
    /// <summary>
    /// M2 collectible contracts (TECH_DOC §4.9, §5.6, §5.7): every shipped pattern shape, weighted
    /// selection, chunk bounds, the sequential word tracker, award routing for each kind and the
    /// cross-reference validation the catalog enforces.
    /// </summary>
    [TestFixture]
    public class M2CollectibleTests
    {
        private static readonly List<Object> Tracked = new List<Object>(32);
        private static readonly List<GameObject> Spawned = new List<GameObject>(16);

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

            for (int i = 0; i < Spawned.Count; i++)
                if (Spawned[i] != null) Object.DestroyImmediate(Spawned[i]);
            Spawned.Clear();
        }

        private sealed class ScriptedRandom : IRandomProvider
        {
            private readonly Queue<float> _values = new Queue<float>();
            public int ForcedRange = -1;

            public ScriptedRandom(params float[] values)
            {
                if (values != null)
                    for (int i = 0; i < values.Length; i++) _values.Enqueue(values[i]);
            }

            public uint NextUInt() => 0u;

            public int Range(int minInclusive, int maxExclusive)
            {
                if (maxExclusive <= minInclusive) return minInclusive;
                if (ForcedRange >= 0) return Mathf.Clamp(ForcedRange, minInclusive, maxExclusive - 1);
                return minInclusive;
            }

            public float Value01() => _values.Count > 0 ? _values.Dequeue() : 0f;
            public IRandomProvider Fork(string streamName) => this;
        }

        private sealed class RecordingSink : ICollectibleEmit
        {
            public readonly List<(StableId Id, int Lane, float Z, float Y)> Emits =
                new List<(StableId, int, float, float)>();

            public void Emit(StableId collectibleId, int lane, float localZ, float localY)
                => Emits.Add((collectibleId, lane, localZ, localY));
        }

        private static CollectiblePatternDefinition Pattern(string id, string patternId, CollectibleLaneMode laneMode,
            string[] collectibleIds, string paramsJson)
        {
            CollectiblePatternDefinition def = Create<CollectiblePatternDefinition>(id);
            def.patternId = patternId;
            def.laneMode = laneMode;
            def.collectibleIds = collectibleIds;
            def.minSpacingMetres = 1f;
            def.paramsJson = paramsJson;
            return def;
        }

        private static PatternContext Context(CollectiblePatternDefinition pattern, CollectibleLaneMode laneMode,
            int baseLane, int laneCount, float chunkLength, float zOffset, IRandomProvider random)
        {
            return new PatternContext(pattern, CollectiblePatternParams.Parse(pattern.paramsJson), laneMode, baseLane,
                laneCount, 2.4f, chunkLength, zOffset, random, null);
        }

        // ── Patterns ────────────────────────────────────────────────────────────────────────────────────

        [TestFixture]
        public class PatternTests
        {
            [TearDown]
            public void TearDown()
            {
                for (int i = 0; i < Tracked.Count; i++)
                    if (Tracked[i] != null) Object.DestroyImmediate(Tracked[i]);
                Tracked.Clear();
            }

            [Test]
            public void Line_EmitsCountItemsAtSpacing_OffsetByZOffset_AndUsesHeight()
            {
                CollectiblePatternDefinition def = Pattern("pat_line", CollectiblePatternIds.Line,
                    CollectibleLaneMode.SingleLane, new[] { "coin" },
                    "{\"count\":4,\"zStart\":5,\"spacing\":2,\"height\":1.5}");
                var ctx = Context(def, CollectibleLaneMode.SingleLane, 1, 3, 40f, 1f, new ScriptedRandom());
                var sink = new RecordingSink();

                new LineCollectiblePattern().Emit(in ctx, sink);

                Assert.That(sink.Emits.Count, Is.EqualTo(4));
                for (int i = 0; i < sink.Emits.Count; i++)
                {
                    Assert.That(sink.Emits[i].Id, Is.EqualTo((StableId)"coin"));
                    Assert.That(sink.Emits[i].Lane, Is.EqualTo(1));
                    Assert.That(sink.Emits[i].Z, Is.EqualTo(6f + i * 2f).Within(0.001f));
                    Assert.That(sink.Emits[i].Y, Is.EqualTo(1.5f).Within(0.001f));
                }
            }

            [Test]
            public void AllLanes_FansEachLaneOut_AndStopsAtTheChunkEnd()
            {
                CollectiblePatternDefinition def = Pattern("pat_all", CollectiblePatternIds.Line,
                    CollectibleLaneMode.AllLanes, new[] { "coin" },
                    "{\"count\":10,\"zStart\":36,\"spacing\":2,\"height\":0}");
                var ctx = Context(def, CollectibleLaneMode.AllLanes, 1, 3, 40f, 0f, new ScriptedRandom());
                var sink = new RecordingSink();

                new LineCollectiblePattern().Emit(in ctx, sink);

                // z = 36, 38 are inside 0.5..39.5; z = 40 breaks the lane loop. Three lanes => 6 pickups.
                Assert.That(sink.Emits.Count, Is.EqualTo(6));
                for (int i = 0; i < sink.Emits.Count; i++)
                    Assert.That(sink.Emits[i].Z, Is.LessThanOrEqualTo(39.5f));
            }

            [Test]
            public void RandomLane_ConsumesRange_AndUsesOneLanePerEmission()
            {
                CollectiblePatternDefinition def = Pattern("pat_random", CollectiblePatternIds.Line,
                    CollectibleLaneMode.RandomLane, new[] { "coin" },
                    "{\"count\":3,\"zStart\":5,\"spacing\":2,\"height\":0}");
                var ctx = Context(def, CollectibleLaneMode.RandomLane, 0, 3, 40f, 0f,
                    new ScriptedRandom { ForcedRange = 2 });
                var sink = new RecordingSink();

                new LineCollectiblePattern().Emit(in ctx, sink);

                Assert.That(sink.Emits.Count, Is.EqualTo(3));
                for (int i = 0; i < sink.Emits.Count; i++) Assert.That(sink.Emits[i].Lane, Is.EqualTo(2));
            }

            [Test]
            public void Arc_And_OverObstacle_ProduceTheirDistinctHeightProfiles()
            {
                string json = "{\"count\":5,\"zStart\":5,\"spacing\":2,\"height\":3}";
                CollectiblePatternDefinition arcDef = Pattern("pat_arc", CollectiblePatternIds.Arc,
                    CollectibleLaneMode.SingleLane, new[] { "coin" }, json);
                CollectiblePatternDefinition overDef = Pattern("pat_over", CollectiblePatternIds.OverObstacle,
                    CollectibleLaneMode.SingleLane, new[] { "coin" }, json);

                var arcCtx = Context(arcDef, CollectibleLaneMode.SingleLane, 1, 3, 40f, 0f, new ScriptedRandom());
                var arcSink = new RecordingSink();
                new ArcCollectiblePattern().Emit(in arcCtx, arcSink);

                var overCtx = Context(overDef, CollectibleLaneMode.SingleLane, 1, 3, 40f, 0f, new ScriptedRandom());
                var overSink = new RecordingSink();
                new OverObstacleCollectiblePattern().Emit(in overCtx, overSink);

                Assert.That(arcSink.Emits.Count, Is.EqualTo(5));
                Assert.That(overSink.Emits.Count, Is.EqualTo(5));
                Assert.That(arcSink.Emits[0].Y, Is.EqualTo(0f).Within(0.001f));
                Assert.That(arcSink.Emits[2].Y, Is.EqualTo(3f).Within(0.001f));
                Assert.That(arcSink.Emits[4].Y, Is.EqualTo(0f).Within(0.001f));

                Assert.That(overSink.Emits[2].Y, Is.EqualTo(3f).Within(0.001f));
                // sqrt(sin(pi/4)) = 0.8409 vs sin(pi/4) = 0.7071: the flat-topped arch sits higher.
                Assert.That(overSink.Emits[1].Y, Is.GreaterThan(arcSink.Emits[1].Y));
            }

            [Test]
            public void Zigzag_AlternatesAroundTheBaseLane_ClampingToTheTrack()
            {
                CollectiblePatternDefinition def = Pattern("pat_zigzag", CollectiblePatternIds.Zigzag,
                    CollectibleLaneMode.SingleLane, new[] { "coin" },
                    "{\"count\":4,\"zStart\":5,\"spacing\":2,\"laneSpan\":1}");
                var ctx = Context(def, CollectibleLaneMode.SingleLane, 1, 3, 40f, 0f, new ScriptedRandom());
                var sink = new RecordingSink();

                new ZigzagCollectiblePattern().Emit(in ctx, sink);

                Assert.That(sink.Emits.Count, Is.EqualTo(4));
                Assert.That(sink.Emits[0].Lane, Is.EqualTo(0));
                Assert.That(sink.Emits[1].Lane, Is.EqualTo(2));
                Assert.That(sink.Emits[2].Lane, Is.EqualTo(0));
                Assert.That(sink.Emits[3].Lane, Is.EqualTo(2));
            }

            [Test]
            public void Cluster_LaysOutColumnsByRows_WithinLanesAndZBounds()
            {
                CollectiblePatternDefinition def = Pattern("pat_cluster", CollectiblePatternIds.Cluster,
                    CollectibleLaneMode.SingleLane, new[] { "coin" },
                    "{\"count\":9,\"zStart\":4,\"spacing\":2,\"columns\":3}");
                var ctx = Context(def, CollectibleLaneMode.SingleLane, 1, 3, 40f, 0f, new ScriptedRandom());
                var sink = new RecordingSink();

                new ClusterCollectiblePattern().Emit(in ctx, sink);

                Assert.That(sink.Emits.Count, Is.EqualTo(9));
                var lanes = new HashSet<int>();
                var zs = new HashSet<float>();
                for (int i = 0; i < sink.Emits.Count; i++)
                {
                    lanes.Add(sink.Emits[i].Lane);
                    zs.Add(sink.Emits[i].Z);
                    Assert.That(sink.Emits[i].Lane, Is.InRange(0, 2));
                }

                Assert.That(lanes.Count, Is.EqualTo(3), "three columns cover every lane");
                Assert.That(zs.Count, Is.EqualTo(3), "nine pickups in rows of three make three depths");
                Assert.That(zs, Does.Contain(4f));
                Assert.That(zs, Does.Contain(8f));
            }

            [Test]
            public void WeightedPick_FollowsWeights_AndClampsCount()
            {
                CollectiblePatternDefinition def = Pattern("pat_weighted", CollectiblePatternIds.Line,
                    CollectibleLaneMode.SingleLane, new[] { "common", "rare" },
                    "{\"count\":100,\"zStart\":1,\"spacing\":1,\"weights\":[1,3]}");

                var lowCtx = new PatternContext(def, CollectiblePatternParams.Parse(def.paramsJson),
                    CollectibleLaneMode.SingleLane, 1, 3, 2.4f, 200f, 0f, new ScriptedRandom(0.1f), null);
                var lowSink = new RecordingSink();
                new LineCollectiblePattern().Emit(in lowCtx, lowSink);
                Assert.That(lowSink.Emits[0].Id, Is.EqualTo((StableId)"common"));
                Assert.That(lowSink.Emits.Count, Is.EqualTo(CollectiblePatternUtil.MaxItemsPerLane),
                    "a huge authored count is clamped so it cannot flood the chunk");

                var highCtx = new PatternContext(def, CollectiblePatternParams.Parse(def.paramsJson),
                    CollectibleLaneMode.SingleLane, 1, 3, 2.4f, 200f, 0f, new ScriptedRandom(0.8f), null);
                var highSink = new RecordingSink();
                new LineCollectiblePattern().Emit(in highCtx, highSink);
                Assert.That(highSink.Emits[0].Id, Is.EqualTo((StableId)"rare"));
            }

            [Test]
            public void Spacing_NeverDropsBelowTheDefinitionMinimum()
            {
                CollectiblePatternDefinition def = Pattern("pat_spacing", CollectiblePatternIds.Line,
                    CollectibleLaneMode.SingleLane, new[] { "coin" },
                    "{\"count\":3,\"zStart\":2,\"spacing\":0.2}");
                def.minSpacingMetres = 1.6f;
                var ctx = Context(def, CollectibleLaneMode.SingleLane, 1, 3, 40f, 0f, new ScriptedRandom());
                var sink = new RecordingSink();

                new LineCollectiblePattern().Emit(in ctx, sink);

                Assert.That(sink.Emits.Count, Is.EqualTo(3));
                Assert.That(sink.Emits[1].Z - sink.Emits[0].Z, Is.EqualTo(1.6f).Within(0.001f));
            }
        }

        // ── Collection events and kind behaviours ────────────────────────────────────────────────────────

        [TestFixture]
        public class CollectionTests
        {
            [TearDown]
            public void TearDown()
            {
                for (int i = 0; i < Tracked.Count; i++)
                    if (Tracked[i] != null) Object.DestroyImmediate(Tracked[i]);
                Tracked.Clear();

                for (int i = 0; i < Spawned.Count; i++)
                    if (Spawned[i] != null) Object.DestroyImmediate(Spawned[i]);
                Spawned.Clear();
            }

            private static CollectibleDefinition Letter(string id, string symbol)
            {
                CollectibleDefinition def = Create<CollectibleDefinition>(id);
                def.kind = CollectibleKind.Letter;
                def.letterSymbol = symbol;
                def.poolKey = "gb_pickup_letter";
                def.prefabAddress = "prefab/" + id;
                def.baseValue = 0;
                return def;
            }

            private static CollectibleDefinition Currency(string id, CollectibleKind kind, string currencyId, int value)
            {
                CollectibleDefinition def = Create<CollectibleDefinition>(id);
                def.kind = kind;
                def.currencyId = currencyId;
                def.baseValue = value;
                def.poolKey = "pool_" + id;
                def.prefabAddress = "prefab/" + id;
                return def;
            }

            private static RewardTableDefinition RewardTable(string id, string currencyId, long amount)
            {
                RewardTableDefinition table = Create<RewardTableDefinition>(id);
                table.entries = new[]
                {
                    new RewardEntry
                    {
                        entryId = "main",
                        weight = 1f,
                        bundle = new RewardBundle
                        {
                            bundleId = "b_" + id,
                            currencies = new[] { new CurrencyAmount(currencyId, amount) }
                        }
                    }
                };
                return table;
            }

            private static CollectibleInstance Instance(CollectibleDefinition def)
            {
                var go = new GameObject("pickup_" + def.Id.Value);
                Spawned.Add(go);
                CollectibleInstance instance = go.AddComponent<CollectibleInstance>();
                instance.Bind(def, null, 0, Vector3.zero, 0d);
                return instance;
            }

            private static GameDatabase Database(params Object[] assets)
            {
                CatalogManifest manifest = Track(ScriptableObject.CreateInstance<CatalogManifest>());
                var definitions = new List<CollectibleDefinition>();
                var tables = new List<RewardTableDefinition>();
                var events = new List<CollectionEventDefinition>();
                for (int i = 0; i < assets.Length; i++)
                {
                    if (assets[i] is CollectibleDefinition c) definitions.Add(c);
                    else if (assets[i] is RewardTableDefinition t) tables.Add(t);
                    else if (assets[i] is CollectionEventDefinition e) events.Add(e);
                }

                manifest.collectibles = definitions.ToArray();
                manifest.rewardTables = tables.ToArray();
                manifest.collectionEvents = events.ToArray();
                return new GameDatabase(manifest, new ValidationReport());
            }

            [Test]
            public void Tracker_RequiresLettersInOrder_AndCompletesOnceWithTheReward()
            {
                CollectibleDefinition r = Letter("letter_r", "R");
                CollectibleDefinition i = Letter("letter_i", "I");
                CollectibleDefinition f = Letter("letter_f", "F");
                CollectibleDefinition t = Letter("letter_t", "T");
                RewardTableDefinition reward = RewardTable("rt_word", CurrencyIds.Coins, 150);

                CollectionEventDefinition ev = Create<CollectionEventDefinition>("event_word_rift");
                ev.word = "RIFT";
                ev.letterCollectibleIds = new[] { "letter_r", "letter_i", "letter_f", "letter_t" };
                ev.rewardTableId = "rt_word";
                ev.enabled = true;
                ev.selectionWeight = 1f;

                GameDatabase db = Database(r, i, f, t, reward, ev);
                var bus = new EventBus();
                var wallet = new Wallet(bus);
                var granter = new RewardGranter(wallet, bus);
                var resolver = new RewardTableResolver(db, granter, bus);
                var tracker = new CollectionEventTracker(db);
                var completed = new List<WordCompletedEvent>();
                Action<WordCompletedEvent> handler = e => completed.Add(e);
                bus.Subscribe(handler);

                try
                {
                    tracker.SelectForRun(new ScriptedRandom(0f));
                    Assert.That(tracker.ActiveEvent, Is.SameAs(ev));
                    Assert.That(tracker.NextExpectedCollectibleId, Is.EqualTo((StableId)"letter_r"));
                    Assert.That(tracker.IsCompleted, Is.False);

                    var ctx = new CollectContext(rewards: granter, rewardTables: resolver, bus: bus,
                        random: new ScriptedRandom(0f), letterEvents: tracker);

                    // A wrong letter does not advance the tracker.
                    Assert.That(tracker.TryCollectLetter(Instance(i), in ctx), Is.False);
                    Assert.That(tracker.CollectedLetters, Is.EqualTo(0));

                    Assert.That(tracker.TryCollectLetter(Instance(r), in ctx), Is.True);
                    Assert.That(tracker.NextExpectedCollectibleId, Is.EqualTo((StableId)"letter_i"));
                    Assert.That(tracker.TryCollectLetter(Instance(i), in ctx), Is.True);
                    Assert.That(tracker.TryCollectLetter(Instance(f), in ctx), Is.True);
                    Assert.That(completed.Count, Is.EqualTo(0), "the word is not complete until the last letter");

                    Assert.That(tracker.TryCollectLetter(Instance(t), in ctx), Is.True);
                    Assert.That(tracker.IsCompleted, Is.True);
                    Assert.That(tracker.NextExpectedCollectibleId, Is.EqualTo(StableId.None));
                    Assert.That(completed.Count, Is.EqualTo(1));
                    Assert.That(completed[0].WordId, Is.EqualTo((StableId)"event_word_rift"));
                    Assert.That(completed[0].Word, Is.EqualTo("RIFT"));
                    Assert.That(wallet.Get(CurrencyIds.Coins), Is.EqualTo(150L));

                    // Completed words never pay twice.
                    Assert.That(tracker.TryCollectLetter(Instance(t), in ctx), Is.False);
                    Assert.That(completed.Count, Is.EqualTo(1));
                    Assert.That(wallet.Get(CurrencyIds.Coins), Is.EqualTo(150L));
                }
                finally
                {
                    bus.Unsubscribe(handler);
                    bus.Clear();
                }
            }

            [Test]
            public void Tracker_SelectsByWeight_SkippingDisabledEvents()
            {
                CollectionEventDefinition disabled = Create<CollectionEventDefinition>("event_disabled");
                disabled.word = "NO";
                disabled.letterCollectibleIds = new[] { "letter_n", "letter_o" };
                disabled.rewardTableId = "rt_word";
                disabled.enabled = false;
                disabled.selectionWeight = 100f;

                CollectionEventDefinition light = Create<CollectionEventDefinition>("event_light");
                light.word = "A";
                light.letterCollectibleIds = new[] { "letter_a" };
                light.rewardTableId = "rt_word";
                light.selectionWeight = 1f;

                CollectionEventDefinition heavy = Create<CollectionEventDefinition>("event_heavy");
                heavy.word = "B";
                heavy.letterCollectibleIds = new[] { "letter_b" };
                heavy.rewardTableId = "rt_word";
                heavy.selectionWeight = 3f;

                GameDatabase db = Database(disabled, light, heavy);
                var tracker = new CollectionEventTracker(db);

                tracker.SelectForRun(new ScriptedRandom(0.1f));
                Assert.That(tracker.ActiveEvent, Is.SameAs(light), "0.1 * 4 = 0.4 lands in the first eligible weight");

                tracker.SelectForRun(new ScriptedRandom(0.5f));
                Assert.That(tracker.ActiveEvent, Is.SameAs(heavy), "0.5 * 4 = 2.0 lands in the heavier event");

                tracker.Clear();
                Assert.That(tracker.ActiveEvent, Is.Null);
                Assert.That(tracker.NextExpectedCollectibleId, Is.EqualTo(StableId.None));
            }

            [Test]
            public void Tracker_WithNoEligibleEvents_StaysEmpty()
            {
                GameDatabase db = Database();
                var tracker = new CollectionEventTracker(db);
                tracker.SelectForRun(new ScriptedRandom(0f));
                Assert.That(tracker.ActiveEvent, Is.Null);
                Assert.That(tracker.IsCompleted, Is.False);

                var ctx = new CollectContext(letterEvents: tracker);
                Assert.That(tracker.TryCollectLetter(Instance(Letter("letter_x", "X")), in ctx), Is.False);
            }

            [Test]
            public void CurrencyBehaviour_GrantsThroughTheWallet_And_DefaultAwardPolicyUsesBaseValue()
            {
                CollectibleDefinition coin = Currency("coin", CollectibleKind.Coin, CurrencyIds.Coins, 7);
                var bus = new EventBus();
                var wallet = new Wallet(bus);
                var granter = new RewardGranter(wallet, bus);
                var instance = Instance(coin);

                var ctx = new CollectContext(rewards: granter, bus: bus);
                int amount = DefaultCollectibleAwardPolicy.Instance.ResolveAmount(coin, in ctx);
                Assert.That(amount, Is.EqualTo(7));
                ctx = ctx.WithAwardAmount(amount);

                var behaviour = new CurrencyCollectibleBehaviour();
                Assert.That(behaviour.CanHandle(coin), Is.True);
                behaviour.OnCollected(instance, in ctx);

                Assert.That(wallet.Get(CurrencyIds.Coins), Is.EqualTo(7L));
                Assert.That(wallet.Ledger.Count, Is.EqualTo(1));
                Assert.That(wallet.Ledger[0].GrantReason, Is.EqualTo(GrantReason.Collectible));
                bus.Clear();
            }

            [Test]
            public void MysteryBoxBehaviour_RollsItsTable_And_PublishesTheResult()
            {
                CollectibleDefinition box = Create<CollectibleDefinition>("mystery_box");
                box.kind = CollectibleKind.MysteryBox;
                box.rewardTableId = "rt_box";
                box.poolKey = "gb_pickup_mystery_box";
                box.prefabAddress = "prefab/mystery_box";
                RewardTableDefinition table = RewardTable("rt_box", CurrencyIds.Gems, 3);

                GameDatabase db = Database(box, table);
                var bus = new EventBus();
                var wallet = new Wallet(bus);
                var granter = new RewardGranter(wallet, bus);
                var resolver = new RewardTableResolver(db, granter, bus);
                var opened = new List<MysteryBoxOpenedEvent>();
                Action<MysteryBoxOpenedEvent> handler = e => opened.Add(e);
                bus.Subscribe(handler);

                try
                {
                    var ctx = new CollectContext(rewards: granter, rewardTables: resolver, bus: bus,
                        random: new ScriptedRandom(0f));
                    var behaviour = new MysteryBoxCollectibleBehaviour();
                    Assert.That(behaviour.CanHandle(box), Is.True);
                    behaviour.OnCollected(Instance(box), in ctx);

                    Assert.That(opened.Count, Is.EqualTo(1));
                    Assert.That(opened[0].TableId, Is.EqualTo((StableId)"rt_box"));
                    Assert.That(opened[0].GrantCount, Is.EqualTo(1));
                    Assert.That(wallet.Get(CurrencyIds.Gems), Is.EqualTo(3L));
                }
                finally
                {
                    bus.Unsubscribe(handler);
                    bus.Clear();
                }
            }

            [Test]
            public void PowerUpBehaviour_ActivatesTheConfiguredPowerUp()
            {
                CollectibleDefinition pickup = Create<CollectibleDefinition>("pickup_magnet");
                pickup.kind = CollectibleKind.PowerUpPickup;
                pickup.powerUpId = "powerup_magnet";
                pickup.poolKey = "gb_pickup_magnet";
                pickup.prefabAddress = "prefab/pickup_magnet";

                var powerUps = new RecordingPowerUpService();
                var ctx = new CollectContext(powerUps: powerUps);
                var behaviour = new PowerUpCollectibleBehaviour();

                Assert.That(behaviour.CanHandle(pickup), Is.True);
                behaviour.OnCollected(Instance(pickup), in ctx);

                Assert.That(powerUps.LastId, Is.EqualTo((StableId)"powerup_magnet"));
                Assert.That(powerUps.LastSource, Is.EqualTo(ActivationSource.Pickup));
            }

            private sealed class RecordingPowerUpService : IPowerUpService
            {
                public StableId LastId;
                public ActivationSource LastSource;

                public bool TryActivate(StableId powerUpId, ActivationSource source)
                {
                    LastId = powerUpId;
                    LastSource = source;
                    return true;
                }

                public void Deactivate(StableId powerUpId, DeactivationReason reason) { }
                public bool IsActive(StableId powerUpId) => false;
                public float RemainingDuration(StableId powerUpId) => 0f;
                public int Charges(StableId powerUpId) => 0;
                public void Tick(float dt) { }
                public void ResetForRun() { }
                public ActivePowerUpSnapshot Snapshot => default;
            }
        }

        // ── Catalog cross-references ─────────────────────────────────────────────────────────────────────

        [TestFixture]
        public class CrossReferenceTests
        {
            [TearDown]
            public void TearDown()
            {
                for (int i = 0; i < Tracked.Count; i++)
                    if (Tracked[i] != null) Object.DestroyImmediate(Tracked[i]);
                Tracked.Clear();
            }

            private static bool HasIssue(ValidationReport report, string rule, string id = null)
            {
                for (int i = 0; i < report.Issues.Count; i++)
                {
                    ValidationIssue issue = report.Issues[i];
                    if (!issue.IsError || issue.Rule != rule) continue;
                    if (id == null || issue.Id == id) return true;
                }

                return false;
            }

            [Test]
            public void ValidateCrossReferences_ReportsEveryDanglingM2Reference()
            {
                CatalogManifest manifest = Track(ScriptableObject.CreateInstance<CatalogManifest>());

                CollectibleDefinition coin = Create<CollectibleDefinition>("col_coin");
                coin.kind = CollectibleKind.Coin;
                coin.currencyId = CurrencyIds.Coins;
                coin.poolKey = "missing_coin_pool";
                coin.prefabAddress = "prefab/coin";

                CollectibleDefinition capsule = Create<CollectibleDefinition>("col_capsule");
                capsule.kind = CollectibleKind.PowerUpPickup;
                capsule.powerUpId = "missing_powerup";
                capsule.poolKey = "capsule_pool";
                capsule.prefabAddress = "prefab/capsule";

                CollectibleDefinition box = Create<CollectibleDefinition>("col_box");
                box.kind = CollectibleKind.MysteryBox;
                box.rewardTableId = "missing_box_table";
                box.poolKey = "box_pool";
                box.prefabAddress = "prefab/box";

                CollectiblePatternDefinition pattern = Pattern("pat_bad", CollectiblePatternIds.Line,
                    CollectibleLaneMode.SingleLane, new[] { "missing_collectible" },
                    "{\"count\":3,\"zStart\":5,\"spacing\":2}");

                PowerUpDefinition powerA = Create<PowerUpDefinition>("powerup_a");
                powerA.priority = 10;
                powerA.pickupCollectibleId = "missing_pickup";
                powerA.channels = new[]
                {
                    new PowerUpChannelContribution { channel = PowerUpChannel.Speed, magnitude = 0.2f }
                };

                PowerUpDefinition powerB = Create<PowerUpDefinition>("powerup_b");
                powerB.priority = 10;
                powerB.channels = new[]
                {
                    new PowerUpChannelContribution { channel = PowerUpChannel.Speed, magnitude = 0.3f }
                };

                CollectionEventDefinition ev = Create<CollectionEventDefinition>("event_bad");
                ev.word = "AB";
                ev.letterCollectibleIds = new[] { "missing_letter_a", "missing_letter_b" };
                ev.rewardTableId = "missing_event_table";
                ev.selectionWeight = 1f;

                manifest.collectibles = new[] { coin, capsule, box };
                manifest.collectiblePatterns = new[] { pattern };
                manifest.powerUps = new[] { powerA, powerB };
                manifest.collectionEvents = new[] { ev };

                var report = new ValidationReport();
                var db = new GameDatabase(manifest, report);
                Result result = db.ValidateCrossReferences(report);

                Assert.That(result.IsSuccess, Is.False);
                Assert.That(HasIssue(report, "pool_ref", "col_coin"), Is.True);
                Assert.That(HasIssue(report, "powerup_ref", "col_capsule"), Is.True);
                Assert.That(HasIssue(report, "reward_table_ref", "col_box"), Is.True);
                Assert.That(HasIssue(report, "collectible_ref", "pat_bad"), Is.True);
                Assert.That(HasIssue(report, "collectible_ref", "powerup_a"), Is.True);
                Assert.That(HasIssue(report, "priority_unique", "powerup_a"), Is.True);
                Assert.That(HasIssue(report, "reward_table_ref", "event_bad"), Is.True);
                Assert.That(HasIssue(report, "letter_ref", "event_bad"), Is.True);
            }
        }
    }
}

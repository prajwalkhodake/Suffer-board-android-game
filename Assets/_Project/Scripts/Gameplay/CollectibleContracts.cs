using System;
using Skyrift.Core.Diagnostics;
using Skyrift.Core.Events;
using Skyrift.Core.Ids;
using Skyrift.Core.Randomization;
using Skyrift.Data;
using Skyrift.Track;
using UnityEngine;

namespace Skyrift.Gameplay
{
    // ── Events (TECH_DOC §4.9) ──────────────────────────────────────────────────────────────────────────

    /// <summary>One pickup was collected. Carries the display kind and the resolved award amount.</summary>
    public readonly struct CollectibleCollectedEvent : IGameEvent
    {
        public readonly CollectibleKind Kind;
        public readonly int Amount;
        public readonly StableId CollectibleId;

        public CollectibleCollectedEvent(CollectibleKind kind, int amount)
            : this(kind, amount, StableId.None)
        {
        }

        public CollectibleCollectedEvent(CollectibleKind kind, int amount, StableId collectibleId)
        {
            Kind = kind;
            Amount = amount;
            CollectibleId = collectibleId;
        }
    }

    /// <summary>A letter/word collection event completed. <see cref="WordId"/> is the event definition id.</summary>
    public readonly struct WordCompletedEvent : IGameEvent
    {
        public readonly StableId WordId;
        public readonly string Word;

        public WordCompletedEvent(StableId wordId, string word = null)
        {
            WordId = wordId;
            Word = word ?? string.Empty;
        }
    }

    /// <summary>A mystery box rolled its reward table and granted the results.</summary>
    public readonly struct MysteryBoxOpenedEvent : IGameEvent
    {
        public readonly StableId TableId;
        public readonly RewardGrant[] Grants;

        public MysteryBoxOpenedEvent(StableId tableId, RewardGrant[] grants)
        {
            TableId = tableId;
            Grants = grants ?? Array.Empty<RewardGrant>();
        }

        public int GrantCount => Grants != null ? Grants.Length : 0;
    }

    // ── Seams consumed by power-up / collectible systems ───────────────────────────────────────────────

    /// <summary>
    /// Pickup radius contribution seam (TECH_DOC §4.9, §4.10). The magnet power-up implements this and is
    /// injected; the collectible spawner never reaches into the power-up service.
    /// </summary>
    public interface IPickupRadiusModifier
    {
        /// <summary>Extra pickup radius in metres (0 when no such power-up is active).</summary>
        float BonusRadius { get; }

        /// <summary>Magnet attraction range in metres (0 disables attraction).</summary>
        float AttractRange { get; }

        /// <summary>Magnet pull speed in metres per second.</summary>
        float AttractSpeed { get; }
    }

    /// <summary>Invulnerability contribution seam (TECH_DOC §4.10). Checked by the contact sensor.</summary>
    public interface IInvulnerabilityProvider
    {
        bool IsInvulnerable { get; }
    }

    /// <summary>Any pickup that can be pulled toward a target by a magnet effect (TECH_DOC §4.9).</summary>
    public interface IAttractorSink
    {
        void AttractTo(Vector3 target, float strength);
    }

    // ── Collectible pipeline contracts ─────────────────────────────────────────────────────────────────

    /// <summary>Context passed through the collection pipeline. Built by the spawner; readonly so it never allocates.</summary>
    public readonly struct CollectContext
    {
        public readonly IPowerUpService PowerUps;
        public readonly IRewardGranter Rewards;
        public readonly IRewardTableResolver RewardTables;
        public readonly IEventBus Bus;
        public readonly IRandomProvider Random;
        public readonly ICollectibleSpawner Spawner;
        public readonly ICollectionEventTracker LetterEvents;
        public readonly ILog Log;

        /// <summary>Resolved award amount for this collection (see <see cref="ICollectibleAwardPolicy"/>).</summary>
        public readonly int AwardAmount;

        public CollectContext(IPowerUpService powerUps = null, IRewardGranter rewards = null,
            IRewardTableResolver rewardTables = null, IEventBus bus = null, IRandomProvider random = null,
            ICollectibleSpawner spawner = null, ICollectionEventTracker letterEvents = null, ILog log = null,
            int awardAmount = 0)
        {
            PowerUps = powerUps;
            Rewards = rewards;
            RewardTables = rewardTables;
            Bus = bus;
            Random = random;
            Spawner = spawner;
            LetterEvents = letterEvents;
            Log = log;
            AwardAmount = awardAmount;
        }

        public CollectContext WithAwardAmount(int amount)
        {
            return new CollectContext(PowerUps, Rewards, RewardTables, Bus, Random, Spawner, LetterEvents, Log, amount);
        }
    }

    /// <summary>
    /// Award routing for one pickup kind (TECH_DOC §4.9 extension point). The spawner publishes
    /// <see cref="CollectibleCollectedEvent"/> once itself; a behaviour performs the kind-specific grant.
    /// </summary>
    public interface ICollectibleKindBehaviour
    {
        bool CanHandle(CollectibleDefinition definition);
        void OnCollected(CollectibleInstance instance, in CollectContext context);
    }

    /// <summary>Computes how many units one pickup awards (TECH_DOC §4.9 extension point).</summary>
    public interface ICollectibleAwardPolicy
    {
        int ResolveAmount(CollectibleDefinition definition, in CollectContext context);
    }

    /// <summary>Tracks the active letter/word event for a run (TECH_DOC §4.9).</summary>
    public interface ICollectionEventTracker
    {
        CollectionEventDefinition ActiveEvent { get; }
        StableId NextExpectedCollectibleId { get; }
        bool IsCompleted { get; }
        bool TryCollectLetter(CollectibleInstance instance, in CollectContext context);
    }

    /// <summary>Spawns and awards collectibles along the track (TECH_DOC §4.9).</summary>
    public interface ICollectibleSpawner
    {
        void SpawnOnChunk(ChunkHandle chunk);
        void Collect(CollectibleInstance instance, CollectContext ctx);
    }

    /// <summary>Sink a pattern emits pickup positions into. Coordinates are chunk-local.</summary>
    public interface ICollectibleEmit
    {
        /// <summary>
        /// Places one pickup at <paramref name="lane"/> and chunk-local Z, with
        /// <paramref name="localY"/> metres above the configured pickup height.
        /// </summary>
        void Emit(StableId collectibleId, int lane, float localZ, float localY);
    }

    /// <summary>
    /// A reusable arrangement of pickups (TECH_DOC §4.9 extension point). Implementations read only
    /// <see cref="PatternContext"/> and emit through the sink; they must be allocation-free and deterministic
    /// for a given RNG state.
    /// </summary>
    public interface ICollectiblePattern
    {
        void Emit(in PatternContext ctx, ICollectibleEmit sink);
    }

    /// <summary>Everything a pattern may read: the authored parameters, lane geometry and the run RNG.</summary>
    public readonly struct PatternContext
    {
        public readonly CollectiblePatternDefinition Pattern;
        public readonly CollectiblePatternParams Params;
        public readonly CollectibleLaneMode LaneMode;
        public readonly int BaseLane;
        public readonly int LaneCount;
        public readonly float LaneWidth;
        public readonly float ChunkLength;
        public readonly float ZOffset;
        public readonly IRandomProvider Random;
        public readonly IGameDatabase Database;

        public PatternContext(CollectiblePatternDefinition pattern, CollectiblePatternParams parameters,
            CollectibleLaneMode laneMode, int baseLane, int laneCount, float laneWidth, float chunkLength,
            float zOffset, IRandomProvider random, IGameDatabase database)
        {
            Pattern = pattern;
            Params = parameters ?? new CollectiblePatternParams();
            LaneMode = laneMode;
            BaseLane = baseLane;
            LaneCount = laneCount > 0 ? laneCount : 3;
            LaneWidth = laneWidth > 0f ? laneWidth : 2.4f;
            ChunkLength = chunkLength > 0f ? chunkLength : 40f;
            ZOffset = zOffset;
            Random = random;
            Database = database;
        }

        public int ClampLane(int lane) => Mathf.Clamp(lane, 0, Mathf.Max(0, LaneCount - 1));

        public float LaneX(int lane) => (ClampLane(lane) - (LaneCount - 1) * 0.5f) * LaneWidth;
    }
}

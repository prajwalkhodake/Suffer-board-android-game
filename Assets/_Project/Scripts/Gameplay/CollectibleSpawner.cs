using System;
using System.Collections.Generic;
using Skyrift.Core.Diagnostics;
using Skyrift.Core.Events;
using Skyrift.Core.Ids;
using Skyrift.Core.Pooling;
using Skyrift.Core.Randomization;
using Skyrift.Data;
using Skyrift.Track;
using UnityEngine;

namespace Skyrift.Gameplay
{
    /// <summary>
    /// Spawns, animates and awards collectibles (TECH_DOC §4.9). It is both the <see cref="ICollectibleSpawner"/>
    /// contract and an <see cref="IChunkPopulator"/>, so one composite populator in the composition root
    /// drives obstacles and pickups through the same Track seam without Track knowing what a pickup is.
    ///
    /// <b>RNG.</b> The spawner owns a dedicated forked stream supplied by the run controller
    /// (<c>runRandom.Fork("collectibles")</c>), so adding or removing a pickup pattern never changes the
    /// obstacle layout of an existing seed (ADR-0005).
    ///
    /// <b>Pickup detection.</b> Analytic and allocation-free: a swept cylinder/sphere test between the
    /// player's previous and current run distance, plus optional magnet attraction from the
    /// <see cref="IPickupRadiusModifier"/> seam. No physics colliders are needed for pickups.
    /// </summary>
    public sealed class CollectibleSpawner : ICollectibleSpawner, IChunkPopulator, ICollectibleEmit
    {
        private readonly List<CollectibleInstance> _active = new List<CollectibleInstance>(64);
        private readonly Dictionary<string, ICollectiblePattern> _patterns =
            new Dictionary<string, ICollectiblePattern>(8, StringComparer.Ordinal);
        private readonly Dictionary<StableId, CollectiblePatternParams> _patternParams =
            new Dictionary<StableId, CollectiblePatternParams>(16);
        private readonly List<ICollectibleKindBehaviour> _behaviours = new List<ICollectibleKindBehaviour>(8);
        private readonly HashSet<string> _missingReported = new HashSet<string>(StringComparer.Ordinal);

        private readonly CollectiblePatternParams _defaultPatternParams = new CollectiblePatternParams();

        private IGameDatabase _database;
        private IPoolRegistry _pools;
        private IScoreCalculator _score;
        private IPowerUpService _powerUps;
        private IRewardGranter _rewards;
        private IRewardTableResolver _rewardTables;
        private IEventBus _bus;
        private ILog _log;
        private Transform _poolParent;
        private IPlayerMotor _motor;
        private IPickupRadiusModifier _radiusModifier;
        private ICollectibleAwardPolicy _awardPolicy = DefaultCollectibleAwardPolicy.Instance;
        private CollectionEventTracker _letterTracker;
        private IRandomProvider _random;

        private ChunkRoot _emitRoot;
        private double _emitChunkStart;
        private float _emitChunkLength;
        private int _emitLaneCount;
        private bool _emitting;

        private int _spawnedTotal;
        private int _collectedTotal;

        public int ActiveCount => _active.Count;
        public int SpawnedTotal => _spawnedTotal;
        public int CollectedTotal => _collectedTotal;
        public ICollectionEventTracker LetterEvents => _letterTracker;
        public ICollectibleAwardPolicy AwardPolicy
        {
            get => _awardPolicy;
            set => _awardPolicy = value ?? DefaultCollectibleAwardPolicy.Instance;
        }

        public CollectibleInstance GetActive(int index) => _active[index];

        // ── Composition ───────────────────────────────────────────────────────────────────────────────

        public void Construct(IGameDatabase database, IPoolRegistry pools, IScoreCalculator score,
            IPowerUpService powerUps, IRewardGranter rewards, IRewardTableResolver rewardTables, IEventBus bus,
            ILog log, Transform poolParent, IPlayerMotor motor = null, IPickupRadiusModifier radiusModifier = null,
            ICollectibleAwardPolicy awardPolicy = null)
        {
            _database = database;
            _pools = pools;
            _score = score;
            _powerUps = powerUps;
            _rewards = rewards;
            _rewardTables = rewardTables;
            _bus = bus;
            _log = log;
            _poolParent = poolParent;
            _motor = motor;
            _radiusModifier = radiusModifier;
            _awardPolicy = awardPolicy ?? DefaultCollectibleAwardPolicy.Instance;

            _patterns.Clear();
            _patterns[CollectiblePatternIds.Line] = new LineCollectiblePattern();
            _patterns[CollectiblePatternIds.Arc] = new ArcCollectiblePattern();
            _patterns[CollectiblePatternIds.OverObstacle] = new OverObstacleCollectiblePattern();
            _patterns[CollectiblePatternIds.OverObstacleAlias] = new OverObstacleCollectiblePattern();
            _patterns[CollectiblePatternIds.Zigzag] = new ZigzagCollectiblePattern();
            _patterns[CollectiblePatternIds.Cluster] = new ClusterCollectiblePattern();

            _patternParams.Clear();
            if (database != null && database.CollectiblePatterns != null)
            {
                for (int i = 0; i < database.CollectiblePatterns.Count; i++)
                {
                    CollectiblePatternDefinition def = database.CollectiblePatterns.All[i];
                    if (def == null) continue;
                    _patternParams[def.Id] = CollectiblePatternParams.Parse(def.paramsJson);
                }
            }

            _behaviours.Clear();
            // Built-ins sit at the end so a custom behaviour registered through RegisterBehaviour always
            // takes precedence without editing this class.
            _behaviours.Add(new CurrencyCollectibleBehaviour());
            _behaviours.Add(new PowerUpCollectibleBehaviour());
            _behaviours.Add(new MysteryBoxCollectibleBehaviour());
            _behaviours.Add(new LetterCollectibleBehaviour());

            _letterTracker = new CollectionEventTracker(database ?? new EmptyDatabase());
        }

        public void SetMotor(IPlayerMotor motor) => _motor = motor;
        public void SetPickupRadiusModifier(IPickupRadiusModifier modifier) => _radiusModifier = modifier;

        /// <summary>Registers a custom pattern implementation; overrides a built-in with the same id.</summary>
        public void RegisterPattern(string patternId, ICollectiblePattern pattern)
        {
            if (string.IsNullOrEmpty(patternId) || pattern == null) return;
            _patterns[patternId] = pattern;
        }

        /// <summary>Registers a custom kind behaviour ahead of the shipped built-ins (extension point §4.9).</summary>
        public void RegisterBehaviour(ICollectibleKindBehaviour behaviour)
        {
            if (behaviour == null) return;
            _behaviours.Insert(0, behaviour);
        }

        // ── Run lifecycle ─────────────────────────────────────────────────────────────────────────────

        /// <summary>Starts a run's collectible state with the forked collectible RNG stream.</summary>
        public void BeginRun(IRandomProvider random)
        {
            ResetForRun();
            _random = random ?? new XorshiftRandom(0x9E3779B9u);
            _spawnedTotal = 0;
            _collectedTotal = 0;
            _letterTracker?.SelectForRun(_random);
        }

        /// <summary>Releases every live pickup and clears run-scoped tracking.</summary>
        public void ResetForRun()
        {
            // Forward-indexed removal, not `while (_active.Count > 0) Release(top)`: during scene unload a
            // pooled instance can already be a destroyed UnityEngine.Object (fake-null), and ReleaseInstance
            // would skip it without removing it, spinning forever. Removing by index always makes progress.
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                CollectibleInstance instance = _active[i];
                _active.RemoveAt(i);
                if (instance != null) ReleaseInstance(instance);
            }

            _emitting = false;
            _emitRoot = null;
            _letterTracker?.Clear();
        }

        // ── IChunkPopulator / ICollectibleSpawner ─────────────────────────────────────────────────────

        // Track calls this with its own generator stream; the spawner deliberately ignores it in favour of
        // its dedicated collectible stream so obstacle and pattern draws cannot perturb one another.
        public void Populate(in ChunkHandle chunk, IRandomProvider random) => SpawnOnChunk(chunk);

        public void SpawnOnChunk(ChunkHandle chunk)
        {
            ChunkRoot root = chunk.Root;
            ChunkDefinition definition = chunk.Definition;
            if (root == null || definition == null || _database == null) return;

            CollectiblePatternRef[] refs = definition.collectiblePatterns;
            if (refs == null || refs.Length == 0) return;
            if (_random == null) _random = new XorshiftRandom(0x9E3779B9u);

            BalanceConfig balance = _database.Balance;
            int laneCount = balance != null ? Mathf.Max(1, balance.laneCount) : 3;
            float laneWidth = balance != null ? Mathf.Max(0.01f, balance.laneWidth) : 2.4f;

            for (int i = 0; i < refs.Length; i++)
            {
                CollectiblePatternRef reference = refs[i];
                if (reference == null || string.IsNullOrEmpty(reference.patternId)) continue;

                // Optional refs roll first; a skipped ref consumes its one draw and nothing else.
                if (!reference.required && _random.Value01() > reference.spawnChance) continue;

                if (!_database.CollectiblePatterns.TryGet(reference.patternId, out CollectiblePatternDefinition patternDef)
                    || patternDef == null)
                {
                    ReportOnce("pattern:" + reference.patternId,
                        $"Collectible pattern '{reference.patternId}' does not resolve; pattern skipped.");
                    continue;
                }

                if (!_patterns.TryGetValue(patternDef.patternId ?? string.Empty, out ICollectiblePattern pattern))
                {
                    ReportOnce("pattern_impl:" + patternDef.patternId,
                        $"No ICollectiblePattern implementation for patternId '{patternDef.patternId}'.");
                    continue;
                }

                if (!_patternParams.TryGetValue(patternDef.Id, out CollectiblePatternParams parameters) || parameters == null)
                    parameters = _defaultPatternParams;

                var ctx = new PatternContext(
                    patternDef, parameters, patternDef.laneMode, reference.lane, laneCount, laneWidth,
                    definition.lengthMetres, reference.zOffset, _random, _database);

                _emitRoot = root;
                _emitChunkStart = chunk.StartDistance;
                _emitChunkLength = definition.lengthMetres;
                _emitLaneCount = laneCount;
                _emitting = true;
                try
                {
                    pattern.Emit(in ctx, this);
                }
                catch (Exception e)
                {
                    _log?.Error(LogChannel.Gameplay,
                        $"Collectible pattern '{patternDef.Id.Value}' threw while populating chunk '{definition.Id.Value}': {e.Message}");
                }
                finally
                {
                    _emitting = false;
                    _emitRoot = null;
                }
            }
        }

        public void Emit(StableId collectibleId, int lane, float localZ, float localY)
        {
            if (!_emitting || _emitRoot == null || _database == null) return;

            if (!_database.Collectibles.TryGet(collectibleId, out CollectibleDefinition def) || def == null)
            {
                ReportOnce("collectible:" + collectibleId.Value,
                    $"Collectible id '{collectibleId.Value}' does not resolve; pickup skipped.");
                return;
            }

            // Letter/word events: a pattern places whichever letter token it lists; the spawner substitutes
            // the next letter the active event expects. Once the word is complete (or when no event is
            // active) letters stop spawning, so the track never fills with dead pickups.
            if (def.kind == CollectibleKind.Letter)
            {
                StableId expected = _letterTracker != null ? _letterTracker.NextExpectedCollectibleId : StableId.None;
                if (!expected.IsValid) return;
                if (expected != def.Id)
                {
                    if (!_database.Collectibles.TryGet(expected, out CollectibleDefinition expectedDef)
                        || expectedDef == null)
                    {
                        ReportOnce("collectible:" + expected.Value,
                            $"Expected word letter '{expected.Value}' does not resolve; pickup skipped.");
                        return;
                    }

                    def = expectedDef;
                }
            }

            if (_pools == null || !_pools.TryGetPool(def.poolKey, out IObjectPool<PooledEntity> pool))
            {
                ReportOnce("pool:" + def.poolKey,
                    $"Collectible '{def.Id.Value}' references unregistered pool '{def.poolKey}'.");
                return;
            }

            BalanceConfig balance = _database.Balance;
            int clampedLane = Mathf.Clamp(lane, 0, Mathf.Max(0, _emitLaneCount - 1));
            float x = balance != null
                ? balance.LaneX(clampedLane)
                : (clampedLane - (_emitLaneCount - 1) * 0.5f) * 2.4f;
            float baseY = balance != null ? balance.playerStandHeight * 0.5f : 0.9f;
            float z = Mathf.Clamp(localZ, 0f, _emitChunkLength);
            var localPosition = new Vector3(x, baseY + localY, z);

            PooledEntity entity = pool.Get();
            if (!(entity is CollectibleInstance instance))
            {
                if (entity != null) pool.Release(entity);
                ReportOnce("prefab:" + def.poolKey,
                    $"Pool '{def.poolKey}' prefab root is not a CollectibleInstance.");
                return;
            }

            instance.CachedTransform.SetParent(_emitRoot.CachedTransform, false);
            instance.Bind(def, _emitRoot, clampedLane, localPosition, _emitChunkStart + z);
            _emitRoot.AddChild(instance);
            _active.Add(instance);
            _spawnedTotal++;
        }

        public void Clear(in ChunkHandle chunk)
        {
            ChunkRoot root = chunk.Root;
            if (root == null) return;

            for (int i = _active.Count - 1; i >= 0; i--)
            {
                CollectibleInstance instance = _active[i];
                if (instance == null)
                {
                    _active.RemoveAt(i);
                    continue;
                }

                if (instance.Chunk == root) ReleaseInstance(instance);
            }
        }

        /// <summary>
        /// Releases pickups whose absolute run distance falls in a window. Used on a continue so the player
        /// does not immediately re-collect the line they just flew through; mirrors the obstacle populator.
        /// </summary>
        public int ClearRange(double fromDistance, double toDistance)
        {
            if (toDistance <= fromDistance) return 0;

            int removed = 0;
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                CollectibleInstance instance = _active[i];
                if (instance == null)
                {
                    _active.RemoveAt(i);
                    continue;
                }

                double distance = instance.SpawnDistance;
                if (distance < fromDistance || distance > toDistance) continue;

                ReleaseInstance(instance);
                removed++;
            }

            return removed;
        }

        // ── Collection pipeline ───────────────────────────────────────────────────────────────────────

        public void Collect(CollectibleInstance instance, CollectContext ctx)
        {
            if (instance == null || instance.IsCollected) return;

            CollectibleDefinition def = instance.Definition;
            if (def == null)
            {
                ReleaseInstance(instance);
                return;
            }

            instance.MarkCollected();

            CollectContext context = CompleteContext(ctx);
            int amount = context.AwardAmount > 0
                ? context.AwardAmount
                : Mathf.Max(0, _awardPolicy.ResolveAmount(def, in context));
            context = context.WithAwardAmount(amount);

            _collectedTotal++;
            if (amount > 0) _score?.OnCollected(amount, def.kind);

            ICollectibleKindBehaviour behaviour = FindBehaviour(def);
            if (behaviour != null)
            {
                try
                {
                    behaviour.OnCollected(instance, in context);
                }
                catch (Exception e)
                {
                    _log?.Error(LogChannel.Gameplay,
                        $"Collectible behaviour for '{def.Id.Value}' threw: {e.GetType().Name}: {e.Message}");
                }
            }

            context.Bus?.Publish(new CollectibleCollectedEvent(def.kind, amount, def.Id));

            // Release after the behaviour so a custom behaviour can still read the instance's chunk/position.
            ReleaseInstance(instance);
        }

        private CollectContext CompleteContext(CollectContext ctx)
        {
            return new CollectContext(
                ctx.PowerUps ?? _powerUps,
                ctx.Rewards ?? _rewards,
                ctx.RewardTables ?? _rewardTables,
                ctx.Bus ?? _bus,
                ctx.Random ?? _random,
                ctx.Spawner ?? this,
                ctx.LetterEvents ?? _letterTracker,
                ctx.Log ?? _log,
                ctx.AwardAmount);
        }

        private CollectContext BuildContext()
        {
            return new CollectContext(_powerUps, _rewards, _rewardTables, _bus, _random, this, _letterTracker, _log);
        }

        private ICollectibleKindBehaviour FindBehaviour(CollectibleDefinition definition)
        {
            for (int i = 0; i < _behaviours.Count; i++)
            {
                ICollectibleKindBehaviour behaviour = _behaviours[i];
                if (behaviour != null && behaviour.CanHandle(definition)) return behaviour;
            }

            return null;
        }

        // ── Per-frame pickup + magnet ─────────────────────────────────────────────────────────────────

        /// <summary>
        /// Advances pickup collection and magnet attraction. Called by <see cref="RunController"/> after the
        /// track streams and the motor has moved, so the swept segment matches the distance the player
        /// actually covered this frame. Allocation-free.
        /// </summary>
        public void Tick(float dt)
        {
            if (dt <= 0f || _motor == null || _active.Count == 0) return;

            float playerX = _motor.LateralPosition;
            float playerY = _motor.HeightAboveGround + _motor.CurrentHeight * 0.5f;
            float playerDistance = _motor.DistanceRun;
            float previousDistance = playerDistance - Mathf.Max(0f, _motor.CurrentSpeed) * dt;

            float bonusRadius = _radiusModifier != null ? Mathf.Max(0f, _radiusModifier.BonusRadius) : 0f;
            float attractRange = _radiusModifier != null ? Mathf.Max(0f, _radiusModifier.AttractRange) : 0f;
            float attractSpeed = _radiusModifier != null ? Mathf.Max(0f, _radiusModifier.AttractSpeed) : 0f;

            for (int i = _active.Count - 1; i >= 0; i--)
            {
                CollectibleInstance instance = _active[i];
                if (instance == null)
                {
                    _active.RemoveAt(i);
                    continue;
                }

                CollectibleDefinition def = instance.Definition;
                ChunkRoot chunk = instance.Chunk;
                Transform t = instance.CachedTransform;
                if (def == null || chunk == null || t == null)
                {
                    ReleaseInstance(instance);
                    continue;
                }

                Vector3 local = t.localPosition;
                float pickupDistance = (float)(chunk.StartDistance + local.z);

                if (attractRange > 0f && attractSpeed > 0f && def.attractable && pickupDistance >= previousDistance - 1f)
                {
                    float adx = local.x - playerX;
                    float ady = local.y - playerY;
                    float adz = pickupDistance - playerDistance;
                    if (adx * adx + ady * ady + adz * adz <= attractRange * attractRange)
                    {
                        // Target is the player's position expressed in the chunk's local space, converted to
                        // world so AttractTo can re-project it into the pickup's parent (the chunk root).
                        float targetLocalZ = playerDistance - (float)chunk.StartDistance;
                        var targetLocal = new Vector3(playerX, playerY, targetLocalZ);
                        Vector3 targetWorld = chunk.CachedTransform.TransformPoint(targetLocal);
                        instance.AttractTo(targetWorld, attractSpeed * dt);
                        local = t.localPosition;
                        pickupDistance = (float)(chunk.StartDistance + local.z);
                    }
                }

                float radius = def.pickupRadius + bonusRadius;
                float dx = local.x - playerX;
                float dy = local.y - playerY;

                // Swept along Z between the previous and current player distance so a pickup cannot be
                // tunnelled through at 30 m/s on a low frame rate.
                float dz;
                if (pickupDistance > playerDistance) dz = pickupDistance - playerDistance;
                else if (pickupDistance < previousDistance) dz = previousDistance - pickupDistance;
                else dz = 0f;

                if (dx * dx + dy * dy + dz * dz <= radius * radius)
                {
                    Collect(instance, BuildContext());
                }
            }
        }

        // ── Release helpers ───────────────────────────────────────────────────────────────────────────

        private void ReleaseInstance(CollectibleInstance instance)
        {
            if (instance == null) return;

            // Callers may already have removed this entry (ResetForRun does); List.Remove is a no-op then.
            _active.Remove(instance);

            ChunkRoot chunk = instance.Chunk;
            if (chunk != null) chunk.RemoveChild(instance);

            Transform t = instance.CachedTransform;
            if (t != null && _poolParent != null) t.SetParent(_poolParent, false);

            if (_pools != null && !string.IsNullOrEmpty(instance.PoolKey)
                && _pools.TryGetPool(instance.PoolKey, out IObjectPool<PooledEntity> pool))
            {
                pool.Release(instance);
            }
        }

        private void ReportOnce(string key, string message)
        {
            if (!_missingReported.Add(key)) return;
            _log?.Warn(LogChannel.Gameplay, message);
        }

        /// <summary>
        /// Placeholder database used only when a test constructs the spawner without a catalog. It has no
        /// events, so the letter tracker stays idle; every other lookup is null-checked before use.
        /// </summary>
        private sealed class EmptyDatabase : IGameDatabase
        {
            private static readonly Repository<WorldDefinition> EmptyWorlds = new Repository<WorldDefinition>(null, null);
            private static readonly Repository<ChunkDefinition> EmptyChunks = new Repository<ChunkDefinition>(null, null);
            private static readonly Repository<ObstacleDefinition> EmptyObstacles = new Repository<ObstacleDefinition>(null, null);
            private static readonly Repository<CollectibleDefinition> EmptyCollectibles = new Repository<CollectibleDefinition>(null, null);
            private static readonly Repository<CollectiblePatternDefinition> EmptyPatterns = new Repository<CollectiblePatternDefinition>(null, null);
            private static readonly Repository<PowerUpDefinition> EmptyPowerUps = new Repository<PowerUpDefinition>(null, null);
            private static readonly Repository<RewardTableDefinition> EmptyRewardTables = new Repository<RewardTableDefinition>(null, null);
            private static readonly Repository<CollectionEventDefinition> EmptyEvents = new Repository<CollectionEventDefinition>(null, null);
            private static readonly Repository<CharacterDefinition> EmptyCharacters = new Repository<CharacterDefinition>(null, null);
            private static readonly Repository<OutfitDefinition> EmptyOutfits = new Repository<OutfitDefinition>(null, null);
            private static readonly Repository<BoardDefinition> EmptyBoards = new Repository<BoardDefinition>(null, null);
            private static readonly Repository<TrailDefinition> EmptyTrails = new Repository<TrailDefinition>(null, null);
            private static readonly Repository<PerkDefinition> EmptyPerks = new Repository<PerkDefinition>(null, null);
            private static readonly Repository<ShopItemDefinition> EmptyShopItems = new Repository<ShopItemDefinition>(null, null);
            private static readonly Repository<TutorialDefinition> EmptyTutorials = new Repository<TutorialDefinition>(null, null);

            public IRepository<WorldDefinition> Worlds => EmptyWorlds;
            public IRepository<ChunkDefinition> Chunks => EmptyChunks;
            public IRepository<ObstacleDefinition> Obstacles => EmptyObstacles;
            public IRepository<CollectibleDefinition> Collectibles => EmptyCollectibles;
            public IRepository<CollectiblePatternDefinition> CollectiblePatterns => EmptyPatterns;
            public IRepository<PowerUpDefinition> PowerUps => EmptyPowerUps;
            public IRepository<RewardTableDefinition> RewardTables => EmptyRewardTables;
            public IRepository<CollectionEventDefinition> CollectionEvents => EmptyEvents;
            public IRepository<CharacterDefinition> Characters => EmptyCharacters;
            public IRepository<OutfitDefinition> Outfits => EmptyOutfits;
            public IRepository<BoardDefinition> Boards => EmptyBoards;
            public IRepository<TrailDefinition> Trails => EmptyTrails;
            public IRepository<PerkDefinition> Perks => EmptyPerks;
            public IRepository<ShopItemDefinition> ShopItems => EmptyShopItems;
            public IRepository<TutorialDefinition> Tutorials => EmptyTutorials;
            public CatalogManifest Manifest => null;
            public BalanceConfig Balance => null;
            public TrackGenerationConfig TrackGeneration => null;
            public InputConfig Input => null;
            public ScoringConfig Scoring => null;
            public PoolCatalog Pools => null;
            public ContinueConfig Continue => null;
            public AudioConfig Audio => null;
            public AdsConfig Ads => null;
            public EconomyConfig Economy => null;
            public UILocalizationConfig Localization => null;
            public RemoteConfigDefaults RemoteConfigDefaults => null;
            public bool IsValid => false;
        }
    }

    /// <summary>
    /// Fans a chunk population/clear call out to several <see cref="IChunkPopulator"/>s in order (obstacles,
    /// collectibles, and later event decoration). Track keeps its single-populator seam (§4.5, §4.9).
    /// </summary>
    public sealed class CompositeChunkPopulator : IChunkPopulator
    {
        private readonly IChunkPopulator[] _populators;

        public CompositeChunkPopulator(params IChunkPopulator[] populators)
        {
            if (populators == null || populators.Length == 0)
            {
                _populators = Array.Empty<IChunkPopulator>();
                return;
            }

            int count = 0;
            for (int i = 0; i < populators.Length; i++) if (populators[i] != null) count++;
            _populators = new IChunkPopulator[count];
            int index = 0;
            for (int i = 0; i < populators.Length; i++)
                if (populators[i] != null) _populators[index++] = populators[i];
        }

        public int Count => _populators.Length;

        public void Populate(in ChunkHandle chunk, IRandomProvider random)
        {
            for (int i = 0; i < _populators.Length; i++) _populators[i].Populate(in chunk, random);
        }

        public void Clear(in ChunkHandle chunk)
        {
            // Reverse order for symmetry: content spawned last is cleared first.
            for (int i = _populators.Length - 1; i >= 0; i--) _populators[i].Clear(in chunk);
        }
    }
}

using System;
using System.Collections.Generic;
using Skyrift.Core;
using Skyrift.Core.Ids;

namespace Skyrift.Data
{
    /// <summary>Read-only, id-indexed access to one content type (TECH_DOC §4.20).</summary>
    public interface IRepository<TDefinition> where TDefinition : class, IIdentifiable
    {
        bool TryGet(StableId id, out TDefinition definition);
        IReadOnlyList<TDefinition> All { get; }
        int Count { get; }
    }

    /// <summary>Dictionary-backed repository. Built once at boot; lookups are allocation-free.</summary>
    public sealed class Repository<TDefinition> : IRepository<TDefinition> where TDefinition : class, IIdentifiable
    {
        private readonly Dictionary<StableId, TDefinition> _byId = new Dictionary<StableId, TDefinition>();
        private readonly List<TDefinition> _all = new List<TDefinition>();

        public IReadOnlyList<TDefinition> All => _all;
        public int Count => _all.Count;

        public Repository(IEnumerable<TDefinition> definitions, ValidationReport report)
        {
            if (definitions == null) return;

            foreach (TDefinition def in definitions)
            {
                if (def == null)
                {
                    report?.Warn(typeof(TDefinition).Name, "-", "null_entry", "Null definition skipped.");
                    continue;
                }

                if (!def.Id.IsValid)
                {
                    report?.Error(typeof(TDefinition).Name, def.Id.Value, "id_format", "Invalid id; entry dropped.");
                    continue;
                }

                if (_byId.ContainsKey(def.Id))
                {
                    report?.Error(typeof(TDefinition).Name, def.Id.Value, "id_unique", "Duplicate id; second entry dropped.");
                    continue;
                }

                if (def is IValidatable validatable) validatable.Validate(report);
                _byId.Add(def.Id, def);
                _all.Add(def);
            }
        }

        public bool TryGet(StableId id, out TDefinition definition) => _byId.TryGetValue(id, out definition);
    }

    /// <summary>
    /// The validated index of all content. Consumers ask for a repository, never for an asset path.
    /// In PROD an invalid entry is dropped and reported; in DEV the editor build script blocks first.
    /// </summary>
    public interface IGameDatabase
    {
        IRepository<WorldDefinition> Worlds { get; }
        IRepository<ChunkDefinition> Chunks { get; }
        IRepository<ObstacleDefinition> Obstacles { get; }
        IRepository<CollectibleDefinition> Collectibles { get; }
        IRepository<CollectiblePatternDefinition> CollectiblePatterns { get; }
        IRepository<PowerUpDefinition> PowerUps { get; }
        IRepository<RewardTableDefinition> RewardTables { get; }
        IRepository<CollectionEventDefinition> CollectionEvents { get; }
        IRepository<CharacterDefinition> Characters { get; }
        IRepository<OutfitDefinition> Outfits { get; }
        IRepository<BoardDefinition> Boards { get; }
        IRepository<TrailDefinition> Trails { get; }
        IRepository<PerkDefinition> Perks { get; }
        IRepository<ShopItemDefinition> ShopItems { get; }
        IRepository<TutorialDefinition> Tutorials { get; }
        CatalogManifest Manifest { get; }
        BalanceConfig Balance { get; }
        TrackGenerationConfig TrackGeneration { get; }
        InputConfig Input { get; }
        ScoringConfig Scoring { get; }
        PoolCatalog Pools { get; }
        ContinueConfig Continue { get; }
        AudioConfig Audio { get; }
        AdsConfig Ads { get; }
        EconomyConfig Economy { get; }
        UILocalizationConfig Localization { get; }
        RemoteConfigDefaults RemoteConfigDefaults { get; }
        bool IsValid { get; }
    }

    /// <inheritdoc cref="IGameDatabase"/>
    public sealed class GameDatabase : IGameDatabase
    {
        public IRepository<WorldDefinition> Worlds { get; }
        public IRepository<ChunkDefinition> Chunks { get; }
        public IRepository<ObstacleDefinition> Obstacles { get; }
        public IRepository<CollectibleDefinition> Collectibles { get; }
        public IRepository<CollectiblePatternDefinition> CollectiblePatterns { get; }
        public IRepository<PowerUpDefinition> PowerUps { get; }
        public IRepository<RewardTableDefinition> RewardTables { get; }
        public IRepository<CollectionEventDefinition> CollectionEvents { get; }
        public IRepository<CharacterDefinition> Characters { get; }
        public IRepository<OutfitDefinition> Outfits { get; }
        public IRepository<BoardDefinition> Boards { get; }
        public IRepository<TrailDefinition> Trails { get; }
        public IRepository<PerkDefinition> Perks { get; }
        public IRepository<ShopItemDefinition> ShopItems { get; }
        public IRepository<TutorialDefinition> Tutorials { get; }
        public CatalogManifest Manifest { get; }
        public BalanceConfig Balance => Manifest.balance;
        public TrackGenerationConfig TrackGeneration => Manifest.trackGeneration;
        public InputConfig Input => Manifest.input;
        public ScoringConfig Scoring => Manifest.scoring;
        public PoolCatalog Pools => Manifest.poolCatalog;
        public ContinueConfig Continue => Manifest.continueConfig;
        public AudioConfig Audio => Manifest.audio;
        public AdsConfig Ads => Manifest?.adsConfig;
        public EconomyConfig Economy => Manifest?.economyConfig;
        public UILocalizationConfig Localization => Manifest?.localizationConfig;
        public RemoteConfigDefaults RemoteConfigDefaults => Manifest?.remoteConfigDefaults;
        public bool IsValid { get; }

        public GameDatabase(CatalogManifest manifest, ValidationReport report)
        {
            Manifest = manifest;
            Worlds = new Repository<WorldDefinition>(manifest?.worlds, report);
            Chunks = new Repository<ChunkDefinition>(manifest?.chunks, report);
            Obstacles = new Repository<ObstacleDefinition>(manifest?.obstacles, report);
            Collectibles = new Repository<CollectibleDefinition>(manifest?.collectibles, report);
            CollectiblePatterns = new Repository<CollectiblePatternDefinition>(manifest?.collectiblePatterns, report);
            PowerUps = new Repository<PowerUpDefinition>(manifest?.powerUps, report);
            RewardTables = new Repository<RewardTableDefinition>(manifest?.rewardTables, report);
            CollectionEvents = new Repository<CollectionEventDefinition>(manifest?.collectionEvents, report);
            Characters = new Repository<CharacterDefinition>(manifest?.characters, report);
            Outfits = new Repository<OutfitDefinition>(manifest?.outfits, report);
            Boards = new Repository<BoardDefinition>(manifest?.boards, report);
            Trails = new Repository<TrailDefinition>(manifest?.trails, report);
            Perks = new Repository<PerkDefinition>(manifest?.perks, report);
            ShopItems = new Repository<ShopItemDefinition>(manifest?.shopItems, report);
            Tutorials = new Repository<TutorialDefinition>(manifest?.tutorials, report);

            manifest?.Validate(report);
            IsValid = report != null && report.IsValid;
        }

        /// <summary>Cross-reference rules from TECH_DOC §5.14 that need more than one repository.</summary>
        public Result ValidateCrossReferences(ValidationReport report)
        {
            const string t = nameof(GameDatabase);

            for (int w = 0; w < Worlds.Count; w++)
            {
                WorldDefinition world = Worlds.All[w];
                bool hasFallback = false;
                bool hasAnyChunk = false;

                for (int c = 0; c < Chunks.Count; c++)
                {
                    ChunkDefinition chunk = Chunks.All[c];
                    if (!SharesTag(world.chunkTagFilter, chunk.worldTags)) continue;

                    hasAnyChunk = true;
                    if (chunk.safeFallback) hasFallback = true;

                    if (!string.IsNullOrEmpty(chunk.poolKey) && !PoolHasKey(chunk.poolKey))
                        report.Error(t, chunk.Id, "pool_ref", $"Chunk pool key '{chunk.poolKey}' is not in the PoolCatalog.");

                    if (chunk.obstacleSlots != null)
                    {
                        for (int s = 0; s < chunk.obstacleSlots.Length; s++)
                        {
                            ObstacleSlotData slot = chunk.obstacleSlots[s];
                            if (slot == null || string.IsNullOrEmpty(slot.obstacleTag)) continue;
                            if (!AnyObstacleWithTag(slot.obstacleTag))
                                report.Error(t, chunk.Id, "obstacle_ref", $"No obstacle matches tag '{slot.obstacleTag}'.");
                        }
                    }

                    if (chunk.collectiblePatterns != null)
                    {
                        for (int p = 0; p < chunk.collectiblePatterns.Length; p++)
                        {
                            CollectiblePatternRef patternRef = chunk.collectiblePatterns[p];
                            if (patternRef == null || string.IsNullOrEmpty(patternRef.patternId)) continue;
                            if (!CollectiblePatterns.TryGet(patternRef.patternId, out _))
                                report.Error(t, chunk.Id, "pattern_ref", $"No collectible pattern matches id '{patternRef.patternId}'.");
                        }
                    }
                }

                if (!hasAnyChunk) report.Error(t, world.Id, "world_chunks", "World has no eligible chunks.");
                if (!hasFallback) report.Error(t, world.Id, "world_fallback", "World has no safeFallback chunk.");
            }

            // Obstacle → pool references are checked here rather than in ObstacleDefinition.Validate,
            // because a single definition cannot see the PoolCatalog.
            for (int o = 0; o < Obstacles.Count; o++)
            {
                ObstacleDefinition obstacle = Obstacles.All[o];
                if (!string.IsNullOrEmpty(obstacle.poolKey) && !PoolHasKey(obstacle.poolKey))
                    report.Error(t, obstacle.Id, "pool_ref", $"Obstacle pool key '{obstacle.poolKey}' is not in the PoolCatalog.");
            }

            if (Audio != null && !PoolHasKey(Audio.voicePoolKey))
                report.Error(t, Audio.Id, "pool_ref", $"Audio voice pool '{Audio.voicePoolKey}' is not in the PoolCatalog.");

            ValidateCollectibleCrossReferences(report);
            ValidateMetaCrossReferences(report);

            return report.IsValid ? Result.Ok() : Result.Fail(ErrorCodes.CatalogInvalid, $"{report.ErrorCount} catalog error(s).");
        }

        private void ValidateCollectibleCrossReferences(ValidationReport report)
        {
            const string t = nameof(GameDatabase);

            // Collectibles → pools, power-ups, reward tables.
            for (int i = 0; i < Collectibles.Count; i++)
            {
                CollectibleDefinition c = Collectibles.All[i];
                if (!string.IsNullOrEmpty(c.poolKey) && !PoolHasKey(c.poolKey))
                    report.Error(t, c.Id, "pool_ref", $"Collectible pool key '{c.poolKey}' is not in the PoolCatalog.");

                if (c.kind == CollectibleKind.PowerUpPickup && !string.IsNullOrEmpty(c.powerUpId)
                    && !PowerUps.TryGet(c.powerUpId, out _))
                    report.Error(t, c.Id, "powerup_ref", $"No power-up matches id '{c.powerUpId}'.");

                if (c.kind == CollectibleKind.MysteryBox && !string.IsNullOrEmpty(c.rewardTableId)
                    && !RewardTables.TryGet(c.rewardTableId, out _))
                    report.Error(t, c.Id, "reward_table_ref", $"No reward table matches id '{c.rewardTableId}'.");
            }

            // Patterns → collectibles.
            for (int i = 0; i < CollectiblePatterns.Count; i++)
            {
                CollectiblePatternDefinition p = CollectiblePatterns.All[i];
                if (p.collectibleIds == null) continue;
                for (int j = 0; j < p.collectibleIds.Length; j++)
                {
                    if (!Collectibles.TryGet(p.collectibleIds[j], out _))
                        report.Error(t, p.Id, "collectible_ref", $"Collectible id '{p.collectibleIds[j]}' does not resolve.");
                }
            }

            // Power-ups → pickup collectible, priority uniqueness per shared channel.
            for (int i = 0; i < PowerUps.Count; i++)
            {
                PowerUpDefinition p = PowerUps.All[i];
                if (!string.IsNullOrEmpty(p.pickupCollectibleId) && !Collectibles.TryGet(p.pickupCollectibleId, out _))
                    report.Error(t, p.Id, "collectible_ref", $"pickupCollectibleId '{p.pickupCollectibleId}' does not resolve.");

                if (p.channels == null) continue;
                for (int ci = 0; ci < p.channels.Length; ci++)
                {
                    PowerUpChannelContribution channel = p.channels[ci];
                    if (channel == null) continue;
                    for (int j = i + 1; j < PowerUps.Count; j++)
                    {
                        PowerUpDefinition other = PowerUps.All[j];
                        if (other == null || other.priority != p.priority || other.channels == null) continue;
                        for (int cj = 0; cj < other.channels.Length; cj++)
                        {
                            if (other.channels[cj] != null && other.channels[cj].channel == channel.channel)
                            {
                                report.Error(t, p.Id, "priority_unique",
                                    $"Priority {p.priority} conflicts with '{other.Id.Value}' on channel {channel.channel}.");
                            }
                        }
                    }
                }
            }

            // Collection events → letter collectibles, reward table.
            for (int i = 0; i < CollectionEvents.Count; i++)
            {
                CollectionEventDefinition e = CollectionEvents.All[i];
                if (!string.IsNullOrEmpty(e.rewardTableId) && !RewardTables.TryGet(e.rewardTableId, out _))
                    report.Error(t, e.Id, "reward_table_ref", $"No reward table matches id '{e.rewardTableId}'.");

                if (e.letterCollectibleIds == null) continue;
                for (int j = 0; j < e.letterCollectibleIds.Length; j++)
                {
                    if (!Collectibles.TryGet(e.letterCollectibleIds[j], out _))
                        report.Error(t, e.Id, "letter_ref", $"Letter collectible '{e.letterCollectibleIds[j]}' does not resolve.");
                }
            }
        }

        /// <summary>
        /// M3 cross-references (TECH_DOC §5.1, §5.2, §5.10, §5.11): character perks and default outfits,
        /// one default cosmetic per owner, shop contents and IAP product ids, and currency ids.
        /// </summary>
        private void ValidateMetaCrossReferences(ValidationReport report)
        {
            const string t = nameof(GameDatabase);

            // Characters → perks and default outfit.
            for (int i = 0; i < Characters.Count; i++)
            {
                CharacterDefinition c = Characters.All[i];
                if (!string.IsNullOrEmpty(c.perkId) && !Perks.TryGet(c.perkId, out _))
                    report.Error(t, c.Id, "perk_ref", $"Perk '{c.perkId}' does not resolve.");

                if (!string.IsNullOrEmpty(c.defaultOutfitId))
                {
                    if (!Outfits.TryGet(c.defaultOutfitId, out OutfitDefinition outfit))
                        report.Error(t, c.Id, "outfit_ref", $"defaultOutfitId '{c.defaultOutfitId}' does not resolve.");
                    else if (outfit.ownerCharacterId != c.Id.Value)
                        report.Error(t, c.Id, "outfit_owner", $"defaultOutfitId '{c.defaultOutfitId}' belongs to '{outfit.ownerCharacterId}', not this character.");
                }
            }

            // Exactly one default outfit per character; exactly one default board and trail overall.
            var outfitDefaults = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < Outfits.Count; i++)
            {
                OutfitDefinition o = Outfits.All[i];
                if (string.IsNullOrEmpty(o.ownerCharacterId) || !Characters.TryGet(o.ownerCharacterId, out _))
                    report.Error(t, o.Id, "owner_ref", $"ownerCharacterId '{o.ownerCharacterId}' does not resolve.");
                if (o.isDefault && !o.retired)
                {
                    outfitDefaults.TryGetValue(o.ownerCharacterId ?? string.Empty, out int count);
                    outfitDefaults[o.ownerCharacterId ?? string.Empty] = count + 1;
                }
            }
            for (int i = 0; i < Characters.Count; i++)
            {
                CharacterDefinition c = Characters.All[i];
                outfitDefaults.TryGetValue(c.Id.Value, out int count);
                if (count != 1)
                    report.Error(t, c.Id, "outfit_default", $"Character must have exactly one default outfit (found {count}).");
            }
            ValidateSingleDefault(t, "board", Boards.Count, i => Boards.All[i].isDefault && !Boards.All[i].retired, report);
            ValidateSingleDefault(t, "trail", Trails.Count, i => Trails.All[i].isDefault && !Trails.All[i].retired, report);

            // Shop items → contents, currencies, unique product ids.
            var productIds = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < ShopItems.Count; i++)
            {
                ShopItemDefinition item = ShopItems.All[i];
                if (item.purchaseKind == PurchaseKind.Iap && !string.IsNullOrEmpty(item.iapProductId)
                    && !productIds.Add(item.iapProductId))
                    report.Error(t, item.Id, "iap_product_unique", $"Duplicate Iap product id '{item.iapProductId}'.");

                RewardBundle bundle = item.contents;
                if (bundle == null) continue;

                if (bundle.currencies != null)
                {
                    for (int b = 0; b < bundle.currencies.Length; b++)
                    {
                        CurrencyAmount amount = bundle.currencies[b];
                        if (amount.amount <= 0 || string.IsNullOrEmpty(amount.currencyId)) continue;
                        if (Economy != null && Economy.currencyIds != null && Array.IndexOf(Economy.currencyIds, amount.currencyId) < 0)
                            report.Error(t, item.Id, "currency_ref", $"Currency '{amount.currencyId}' is not declared in EconomyConfig.currencyIds.");
                    }
                }

                if (bundle.itemIds != null)
                {
                    for (int b = 0; b < bundle.itemIds.Length; b++)
                    {
                        string id = bundle.itemIds[b];
                        if (string.IsNullOrEmpty(id)) continue;
                        if (!IsOwnableContentId(id))
                            report.Error(t, item.Id, "item_ref", $"Shop item contents reference unknown item '{id}'.");
                    }
                }

                if (bundle.powerUpIds != null)
                {
                    for (int b = 0; b < bundle.powerUpIds.Length; b++)
                    {
                        string id = bundle.powerUpIds[b];
                        if (!string.IsNullOrEmpty(id) && !PowerUps.TryGet(id, out _))
                            report.Error(t, item.Id, "powerup_ref", $"Shop item contents reference unknown power-up '{id}'.");
                    }
                }
            }
        }

        private static void ValidateSingleDefault(string type, string what, int count, Func<int, bool> isDefault, ValidationReport report)
        {
            int defaults = 0;
            for (int i = 0; i < count; i++) if (isDefault(i)) defaults++;
            if (defaults != 1)
                report.Error(type, what, "default_unique", $"Expected exactly one default {what} (found {defaults}).");
        }

        private bool IsOwnableContentId(string id)
        {
            return Characters.TryGet(id, out _) || Outfits.TryGet(id, out _)
                   || Boards.TryGet(id, out _) || Trails.TryGet(id, out _);
        }

        private bool PoolHasKey(string key)
        {
            if (Pools == null) return false;
            for (int i = 0; i < Pools.entries.Count; i++)
                if (Pools.entries[i] != null && Pools.entries[i].key == key) return true;
            return false;
        }

        private bool AnyObstacleWithTag(string tag)
        {
            for (int i = 0; i < Obstacles.Count; i++)
            {
                string[] tags = Obstacles.All[i].tagSet;
                if (tags == null) continue;
                for (int j = 0; j < tags.Length; j++) if (tags[j] == tag) return true;
            }
            return false;
        }

        private static bool SharesTag(string[] a, string[] b)
        {
            if (a == null || b == null) return false;
            for (int i = 0; i < a.Length; i++)
                for (int j = 0; j < b.Length; j++)
                    if (a[i] == b[j]) return true;
            return false;
        }
    }
}

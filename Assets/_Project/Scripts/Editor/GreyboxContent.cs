using Skyrift.Audio;
using Skyrift.Data;
using UnityEngine;

namespace Skyrift.Editor
{
    /// <summary>
    /// One greybox obstacle archetype. The same row drives the prefab (<see cref="GreyboxPrefabs"/>) and the
    /// <see cref="ObstacleDefinition"/> (<see cref="GreyboxData"/>), so geometry and clearance data cannot
    /// drift apart — which is the failure mode that makes a greybox feel wrong for reasons nobody can find.
    /// </summary>
    internal sealed class ObstacleSpec
    {
        public string id;
        public string poolKey;
        public string behaviourId;
        public string[] tags;
        public string displayNameKey;

        /// <summary>X = length along the track, Y = height of the top surface above the ground plane.</summary>
        public Vector2 footprint;

        public ClearanceProfile clearance;
        public bool isMoving;
        public ObstacleMotion motion;
        public float launchHeightMultiplier;
        public string impactSfxId;
        public float spawnWeightMultiplier = 1f;
        public int prewarm = 8;

        /// <summary>Placeholder albedo. Encodes the action the archetype demands, not the world's theme.</summary>
        public Color color;
    }

    /// <summary>One authored obstacle placement inside a chunk, before it becomes an <see cref="ObstacleSlotData"/>.</summary>
    internal struct SlotSpec
    {
        public int lane;

        /// <summary>
        /// Metres from the chunk's start edge. The obstacle is placed <b>centred</b> on this point, not starting
        /// at it: the populator sets the root to (laneX, 0, zOffset) and the trigger box is centred on its own
        /// root with size z = footprint.x, so the volume spans z ± footprint.x/2. Every placement number below
        /// and every geometric rule in <see cref="CatalogValidator"/> uses that convention — reading it the other
        /// way shifts a long body by half its length, which is how a rooftop ends up overlapping its own ramp.
        /// </summary>
        public float z;
        public string tag;
        public bool required;
        public float chance;

        public SlotSpec(int lane, float z, string tag, bool required = true, float chance = 1f)
        {
            this.lane = lane;
            this.z = z;
            this.tag = tag;
            this.required = required;
            this.chance = chance;
        }
    }

    /// <summary>One collectible placement pattern referenced by a chunk (TECH_DOC §5.4 <c>collectiblePatterns</c>).</summary>
    internal struct PatternRefSpec
    {
        public string patternId;
        public int lane;
        public float zOffset;
        public bool required;
        public float chance;

        public PatternRefSpec(string patternId, int lane, float zOffset, bool required = true, float chance = 1f)
        {
            this.patternId = patternId;
            this.lane = lane;
            this.zOffset = zOffset;
            this.required = required;
            this.chance = chance;
        }
    }

    /// <summary>One hand-authored track segment (TECH_DOC §5.4, ADR-0005).</summary>
    internal sealed class ChunkSpec
    {
        public string id;
        public string poolKey;
        public string displayNameKey;
        public float length;
        public Vector2 difficultyBand;
        public float baseWeight = 1f;
        public int cooldownChunks;
        public bool safeFallback;
        public int prewarm = 5;
        public SlotSpec[] slots;
        public PatternRefSpec[] patterns;

        /// <summary>Side rails and lane stripes. The fallback chunk keeps them so an empty run still reads.</summary>
        public bool dressed = true;
    }

    /// <summary>One authored collectible archetype (TECH_DOC §5.6). Drives both its definition and its placeholder prefab.</summary>
    internal sealed class CollectibleSpec
    {
        public string id;
        public string poolKey;
        public string displayNameKey;
        public CollectibleKind kind = CollectibleKind.Coin;
        public int baseValue = 1;
        public string currencyId = CurrencyIds.Coins;
        public string powerUpId;
        public string rewardTableId;
        public string letterSymbol;
        public float pickupRadius = 0.9f;
        public bool attractable = true;
        public string sfxId;
        public int prewarm = 8;

        // Prefab placeholder visuals. One prefab per poolKey: definitions that share a pool share these.
        public PrimitiveType shape = PrimitiveType.Sphere;
        public Vector3 visualScale = new Vector3(0.42f, 0.42f, 0.42f);
        public Vector3 visualEuler;
        public Color color = Color.white;
    }

    internal struct PowerUpChannelSpec
    {
        public PowerUpChannel channel;
        public float magnitude;

        public PowerUpChannelSpec(PowerUpChannel channel, float magnitude)
        {
            this.channel = channel;
            this.magnitude = magnitude;
        }
    }

    /// <summary>One row of a power-up's upgrade table (TECH_DOC §5.8).</summary>
    internal sealed class PowerUpLevelSpec
    {
        public float durationMultiplier = 1f;
        public int chargeBonus;
        public int upgradeCost;

        public PowerUpLevelSpec(float durationMultiplier, int chargeBonus, int upgradeCost)
        {
            this.durationMultiplier = durationMultiplier;
            this.chargeBonus = chargeBonus;
            this.upgradeCost = upgradeCost;
        }
    }

    /// <summary>One authored power-up archetype (TECH_DOC §5.8).</summary>
    internal sealed class PowerUpSpec
    {
        public string id;
        public string displayNameKey;
        public StackingRule stackingRule = StackingRule.RefreshDuration;
        public int priority;
        public float baseDurationSeconds = 10f;
        public int maxCharges = 1;
        public PowerUpChannelSpec[] channels;
        public PowerUpLevelSpec[] levels;
        public string pickupCollectibleId;
        public string sfxId;
        public string vfxKey;
    }

    /// <summary>One authored collectible pattern (TECH_DOC §5.7).</summary>
    internal sealed class PatternSpec
    {
        public string id;
        public string displayNameKey;
        public string patternId;
        public string[] collectibleIds;
        public CollectibleLaneMode laneMode = CollectibleLaneMode.SingleLane;
        public float minSpacingMetres = 1.8f;
        public string paramsJson;
    }

    internal sealed class RewardEntrySpec
    {
        public string entryId;
        public float weight = 1f;
        public string bundleId;
        public CurrencyAmount[] currencies;
        public string[] itemIds;
        public string[] powerUpIds;
        public int minPlayerLevel;
        public int maxPerSession;
    }

    internal sealed class PitySpec
    {
        public string tableId;
        public int threshold = 10;
        public string forcedEntryId;
    }

    /// <summary>One authored reward table (TECH_DOC §5.9).</summary>
    internal sealed class RewardTableSpec
    {
        public string id;
        public string displayNameKey;
        public RewardEntrySpec[] entries;
        public Vector2Int rolls = new Vector2Int(1, 1);
        public string[] guaranteedEntryIds;
        public PitySpec[] pityRules;
    }

    /// <summary>One authored letter/word collection event (TECH_DOC §4.9).</summary>
    internal sealed class CollectionEventSpec
    {
        public string id;
        public string displayNameKey;
        public string word;
        public string[] letterCollectibleIds;
        public string rewardTableId;
        public bool enabled = true;
        public float selectionWeight = 1f;
    }

    /// <summary>
    /// The M1 greybox content table — placeholder level design, entirely original, and the single source of
    /// truth for both the prefab builder and the data builder.
    ///
    /// <b>Everything here is replaceable content, not architecture.</b> Adding an archetype is a row plus a
    /// prefab; adding a chunk is a row. No core system reads this file (it is Editor-only), which is the
    /// property §7.3 and §15 are about: the shipped game reads <see cref="ObstacleDefinition"/> and
    /// <see cref="ChunkDefinition"/> assets, and these rows exist only to author the first set of them.
    ///
    /// <b>Traversability.</b> Every row of placements leaves at least one lane free, and consecutive rows are
    /// at least 12 m apart. At the slowest authored speed (12 m/s) that is a full second, and a lane change
    /// takes <c>BalanceConfig.laneChangeDuration</c> (0.14 s), so even a two-lane shift between rows is
    /// comfortably inside the window. The validator re-checks this from the assets rather than trusting it.
    /// </summary>
    internal static class GreyboxContent
    {
        // ── Identity ────────────────────────────────────────────────────────────────────────────────────
        public const string WorldId = "world_skyrift";
        public const string WorldTag = "skyrift";
        public const string WorldPackLabel = "world.skyrift";

        public const string BehaviourStandard = "standard";
        public const string BehaviourMoving = "moving";
        public const string BehaviourRamp = "ramp";

        public const string PlayerPrefabName = "gb_player";
        public const string ChaserPrefabName = "gb_chaser";

        // The player and chaser rigs are deliberately absent from the PoolCatalog. PoolEntry.prefab is typed
        // PooledEntity, and neither is one: PlayerMotor and ChaserSystem are constructed once by the boot
        // pipeline and reset in place per run (§4.12), so pooling them would discard the injected references
        // that OnSpawned would then have to re-acquire. They live in the scene, not in a pool.

        // ── World palette ───────────────────────────────────────────────────────────────────────────────
        // These are the same values WorldDefinition defaults to. Keeping one copy here means the materials,
        // the world asset and the camera clear colour cannot disagree about what the horizon looks like.
        public static readonly Color Fog = new Color(0.05f, 0.07f, 0.12f);
        public static readonly Color Ground = new Color(0.16f, 0.18f, 0.24f);
        public static readonly Color Accent = new Color(0.25f, 0.85f, 0.95f);
        public static readonly Color Ambient = new Color(0.35f, 0.4f, 0.5f);

        // ── Track geometry ──────────────────────────────────────────────────────────────────────────────
        /// <summary>Ground beyond the outer lane centres, so a lane change never looks like it leaves the world.</summary>
        public const float ShoulderMetres = 1.2f;

        /// <summary>The ground slab's top face is y = 0, which is the plane the motor measures feet from.</summary>
        public const float GroundThickness = 0.5f;

        public const float RailHeight = 1.1f;
        public const float RailThickness = 0.35f;
        public const float LaneStripeWidth = 0.12f;

        /// <summary>
        /// Obstacle trigger width as a fraction of a lane. 0.9 rather than 1.0 is deliberate: overlap starts
        /// at |dx| &lt; laneWidth·0.45 + playerRadius = 1.53 m = 0.6375 lanes, which leaves a 21 cm band above
        /// <c>grazeLateralThreshold</c> (0.55) where a contact is a side scrape rather than a head-on crash.
        /// At 0.8 that band would be 9 cm — thinner than one frame of lateral motion at speed, so scrapes
        /// would almost never happen and the two-hit stumble model would be unreachable (§4.7).
        /// </summary>
        public const float ObstacleWidthFactor = 0.9f;

        // ── Archetypes ──────────────────────────────────────────────────────────────────────────────────
        // Clearance heights are chosen against the authored jump: apex 2.6 m, so anything a player must jump
        // is ≤ 1.0 m (cleared for most of the arc) and anything they must NOT jump is ≥ 2.4 m.
        private static readonly Color JumpAmber = new Color(0.95f, 0.65f, 0.15f);
        private static readonly Color RollCyan = new Color(0.25f, 0.85f, 0.95f);
        private static readonly Color BlockerRed = new Color(0.85f, 0.20f, 0.25f);
        private static readonly Color TrainSteel = new Color(0.35f, 0.45f, 0.60f);
        private static readonly Color RampGreen = new Color(0.30f, 0.80f, 0.40f);
        private static readonly Color RoofViolet = new Color(0.55f, 0.45f, 0.70f);

        /// <summary>
        /// The six archetypes the brief asks for: low barrier (jump), high gate (roll), full blocker (lane
        /// change), moving train, ramp, and a rooftop platform. The first three are one behaviour class with
        /// three clearance rows — that is the data-driven collision model doing its job (§4.7, §7.3).
        ///
        /// <b>Prewarm is the worst-case concurrent count, not a guess.</b> The live window is
        /// <c>chunksAhead + chunksBehind + 1</c> = 9 chunk instances, and a chunk with cooldown c can occupy at
        /// most <c>ceil(9 / (c + 1))</c> of them. An obstacle pool's bound is then the allocation of those 9
        /// instances that maximises its own tag — which is <i>per pool</i>, because a different allocation
        /// stresses each one, and the pools are not competing for the same slots. <see cref="CatalogValidator"/>
        /// recomputes both that per-pool bound and the joint collider budget on every setup run (§5.14 rule 10),
        /// so these six numbers are checked rather than trusted.
        /// </summary>
        public static ObstacleSpec[] Obstacles()
        {
            return new[]
            {
                new ObstacleSpec
                {
                    id = "obs_low_barrier",
                    poolKey = "gb_obs_low_barrier",
                    behaviourId = BehaviourStandard,
                    tags = new[] { "low", "jumpable" },
                    displayNameKey = "obstacle.low_barrier.name",
                    footprint = new Vector2(1.2f, 1.0f),
                    clearance = new ClearanceProfile
                    {
                        jumpable = true,
                        clearanceHeight = 1.0f,
                        laneOccupancyMask = 0b001
                    },
                    impactSfxId = SfxIds.Graze,
                    prewarm = 18,      // 5 hurdle_line + 4 mixed_run instances, 2 low slots each
                    color = JumpAmber
                },
                new ObstacleSpec
                {
                    id = "obs_high_gate",
                    poolKey = "gb_obs_high_gate",
                    behaviourId = BehaviourStandard,
                    tags = new[] { "high", "rollable" },
                    displayNameKey = "obstacle.high_gate.name",
                    footprint = new Vector2(1.2f, 3.0f),
                    clearance = new ClearanceProfile
                    {
                        rollable = true,
                        // playerRollHeight is 0.9, so a rolling rig passes and a standing one (1.8) does not.
                        underClearance = 1.0f,
                        laneOccupancyMask = 0b001
                    },
                    impactSfxId = SfxIds.Graze,
                    prewarm = 19,      // 5 gate_alley instances (3 each) + 4 mixed_run instances (1 each)
                    color = RollCyan
                },
                new ObstacleSpec
                {
                    id = "obs_full_blocker",
                    poolKey = "gb_obs_full_blocker",
                    behaviourId = BehaviourStandard,
                    tags = new[] { "blocker", "full" },
                    displayNameKey = "obstacle.full_blocker.name",
                    footprint = new Vector2(1.6f, 2.4f),
                    // No clearance route at all: 2.4 m is above the jump apex once forgiveness is spent, so
                    // the only answer is a lane change. Validate() reports this as an intentional WARN.
                    clearance = new ClearanceProfile { laneOccupancyMask = 0b001 },
                    impactSfxId = SfxIds.Crash,
                    prewarm = 22,      // 5 blocker_shift (3) + 3 sweep_cross (2) + 1 mixed_run (1)
                    color = BlockerRed
                },
                new ObstacleSpec
                {
                    id = "obs_train",
                    poolKey = "gb_obs_train",
                    behaviourId = BehaviourMoving,
                    tags = new[] { "train", "moving", "mountable" },
                    displayNameKey = "obstacle.train.name",
                    footprint = new Vector2(14f, 3.2f),
                    clearance = new ClearanceProfile
                    {
                        mountable = true,
                        laneOccupancyMask = 0b001
                    },
                    isMoving = true,
                    // Longitudinal sweep, amplitude 3 m about the slot: a 14 m body centred at z 30 spans
                    // 20..40 m, which is what chunk_train_yard is authored around. Peak closing speed is
                    // amplitude·2π/period = 3.77 m/s, always below the player's 12 m/s floor, so the moving
                    // behaviour's "outrunning the player" guard never makes a train free (§4.7).
                    motion = new ObstacleMotion
                    {
                        axis = ObstacleMotion.MotionAxis.Longitudinal,
                        amplitude = 3f,
                        period = 5f,
                        phase = 0f
                    },
                    impactSfxId = SfxIds.Crash,
                    spawnWeightMultiplier = 0.9f,
                    prewarm = 6,       // 3 train_yard instances × 2 slots (the centre one is optional)
                    color = TrainSteel
                },
                new ObstacleSpec
                {
                    id = "obs_ramp",
                    poolKey = "gb_obs_ramp",
                    behaviourId = BehaviourRamp,
                    tags = new[] { "ramp", "launch" },
                    displayNameKey = "obstacle.ramp.name",
                    footprint = new Vector2(4.0f, 1.4f),
                    clearance = new ClearanceProfile
                    {
                        mountable = true,
                        laneOccupancyMask = 0b001
                    },
                    // 1.35 × JumpVelocity (15.76) = 21.3 m/s ⇒ apex v²/2g = 4.75 m, air time 0.89 s. That
                    // clears the 3.2 m roof with margin at every authored speed, and stays far below the
                    // 9.4 m apex a 1.9 multiplier would produce (which would lose the player off-screen).
                    launchHeightMultiplier = 1.35f,
                    impactSfxId = SfxIds.RampLaunch,
                    prewarm = 3,       // 3 ramp_roof instances, the only chunk that places one
                    color = RampGreen
                },
                new ObstacleSpec
                {
                    id = "obs_rooftop",
                    poolKey = "gb_obs_rooftop",
                    behaviourId = BehaviourStandard,
                    tags = new[] { "rooftop", "mountable" },
                    displayNameKey = "obstacle.rooftop.name",
                    // 18 m of roof, not 10: the ramp's landing point moves with speed (z≈21 at 12 m/s, z≈32
                    // at 28 m/s), so a short platform would be landable at one end of the ramp and not the
                    // other. chunk_ramp_roof places it centred at z 27, spanning 18..36, which covers both.
                    footprint = new Vector2(18f, 3.2f),
                    clearance = new ClearanceProfile
                    {
                        mountable = true,
                        laneOccupancyMask = 0b001
                    },
                    impactSfxId = SfxIds.Crash,
                    prewarm = 3,       // 3 ramp_roof instances, the only chunk that places one
                    color = RoofViolet
                }
            };
        }

        /// <summary>
        /// Eight hand-authored chunks. Difficulty bands overlap on purpose so the generator always has a
        /// weighted choice rather than a single eligible row, and <c>chunk_open_run</c> is the mandatory
        /// safe fallback (§5.4). No chunk places more than four obstacles, which keeps the conservative
        /// active-collider bound at 4 × 9 + 1 = 37, inside §11.1's 40.
        /// </summary>
        public static ChunkSpec[] Chunks()
        {
            return new[]
            {
                new ChunkSpec
                {
                    id = "chunk_open_run",
                    poolKey = "gb_chunk_open_run",
                    displayNameKey = "chunk.open_run.name",
                    length = 40f,
                    difficultyBand = new Vector2(0f, 1f),
                    baseWeight = 0.8f,
                    safeFallback = true,
                    // The fallback may repeat freely, so it needs the whole live window to itself.
                    prewarm = 10,
                    slots = new SlotSpec[0],
                    patterns = new[]
                    {
                        new PatternRefSpec("pat_line_coins", 1, 0f),
                        new PatternRefSpec("pat_zigzag_coins", 1, 20f, false, 0.4f),
                        new PatternRefSpec("pat_letter_run", 1, 20f, false, 0.25f),
                        new PatternRefSpec("pat_powerup_pickup", 1, 12f, false, 0.15f),
                        new PatternRefSpec("pat_mystery_box", 1, 8f, false, 0.08f)
                    }
                },
                new ChunkSpec
                {
                    id = "chunk_hurdle_line",
                    poolKey = "gb_chunk_hurdle_line",
                    displayNameKey = "chunk.hurdle_line.name",
                    length = 40f,
                    difficultyBand = new Vector2(0f, 0.5f),
                    baseWeight = 1.2f,
                    cooldownChunks = 1,
                    // Two single-lane hurdles 14 m apart: the first jump can be taken from any lane, and the
                    // second only punishes a player who drifted left. The gentlest teaching chunk.
                    slots = new[]
                    {
                        new SlotSpec(1, 14f, "low"),
                        new SlotSpec(0, 28f, "low")
                    },
                    patterns = new[]
                    {
                        new PatternRefSpec("pat_over_obstacle", 1, 6.4f),
                        new PatternRefSpec("pat_line_short", 2, 20f),
                        new PatternRefSpec("pat_letter_run", 1, 22f, false, 0.3f),
                        new PatternRefSpec("pat_gem_line", 0, 16f, false, 0.25f)
                    }
                },
                new ChunkSpec
                {
                    id = "chunk_gate_alley",
                    poolKey = "gb_chunk_gate_alley",
                    displayNameKey = "chunk.gate_alley.name",
                    length = 40f,
                    difficultyBand = new Vector2(0.1f, 0.6f),
                    baseWeight = 1.1f,
                    cooldownChunks = 1,
                    // Outer lanes gated at 12 m ⇒ the centre is the only free lane; the centre is then gated
                    // at 28 m ⇒ roll, or shift out. Both rows are survivable without a roll, which is what
                    // keeps this in the low difficulty band.
                    slots = new[]
                    {
                        new SlotSpec(0, 12f, "high"),
                        new SlotSpec(2, 12f, "high"),
                        new SlotSpec(1, 28f, "high")
                    },
                    patterns = new[]
                    {
                        new PatternRefSpec("pat_line_coins", 1, 2f),
                        new PatternRefSpec("pat_line_short", 1, 28f),
                        new PatternRefSpec("pat_key_line", 0, 20f, false, 0.3f),
                        new PatternRefSpec("pat_letter_run", 1, 20f, false, 0.3f)
                    }
                },
                new ChunkSpec
                {
                    id = "chunk_blocker_shift",
                    poolKey = "gb_chunk_blocker_shift",
                    displayNameKey = "chunk.blocker_shift.name",
                    length = 40f,
                    difficultyBand = new Vector2(0.2f, 0.75f),
                    baseWeight = 1.0f,
                    cooldownChunks = 1,
                    // Left and centre blocked at 10 m ⇒ move right; right blocked at 26 m ⇒ move back. A
                    // two-lane round trip with 16 m between decisions, so it is readable at every speed.
                    slots = new[]
                    {
                        new SlotSpec(0, 10f, "blocker"),
                        new SlotSpec(1, 10f, "blocker"),
                        new SlotSpec(2, 26f, "blocker")
                    },
                    patterns = new[]
                    {
                        new PatternRefSpec("pat_arc_coins", 2, 0f),
                        new PatternRefSpec("pat_line_short", 0, 28f),
                        new PatternRefSpec("pat_gem_line", 1, 4f, false, 0.2f),
                        new PatternRefSpec("pat_letter_run", 1, 22f, false, 0.3f)
                    }
                },
                new ChunkSpec
                {
                    id = "chunk_mixed_run",
                    poolKey = "gb_chunk_mixed_run",
                    displayNameKey = "chunk.mixed_run.name",
                    length = 48f,
                    difficultyBand = new Vector2(0.25f, 0.85f),
                    baseWeight = 1.15f,
                    cooldownChunks = 1,
                    // One of each answer in sequence: jump at 10, then at 24 roll the left lane or take the
                    // centre (the right is a hard blocker), then an optional jump at 38.
                    slots = new[]
                    {
                        new SlotSpec(1, 10f, "low"),
                        new SlotSpec(0, 24f, "high"),
                        new SlotSpec(2, 24f, "blocker"),
                        new SlotSpec(1, 38f, "low", false, 0.7f)
                    },
                    patterns = new[]
                    {
                        new PatternRefSpec("pat_over_obstacle", 1, 2.4f),
                        new PatternRefSpec("pat_arc_coins", 1, 22f),
                        new PatternRefSpec("pat_line_short", 0, 30f),
                        new PatternRefSpec("pat_letter_run", 1, 28f, false, 0.3f),
                        new PatternRefSpec("pat_powerup_pickup", 1, 28f, false, 0.3f),
                        new PatternRefSpec("pat_mystery_box", 1, 28f, false, 0.12f),
                        new PatternRefSpec("pat_key_line", 0, 12f, false, 0.3f)
                    }
                },
                new ChunkSpec
                {
                    id = "chunk_train_yard",
                    poolKey = "gb_chunk_train_yard",
                    displayNameKey = "chunk.train_yard.name",
                    length = 56f,
                    difficultyBand = new Vector2(0.35f, 1f),
                    baseWeight = 0.9f,
                    cooldownChunks = 2,
                    // A gate in the right lane at 14 m, then sweeping trains from 30 m (a 14 m body is centred
                    // there, so it reaches 23..37, and its ±3 m sweep puts it between 20 and 40 m), then a
                    // hurdle in the right lane at 48 m. The right lane is the thread through the whole chunk:
                    // roll, stay right, jump.
                    // Taking a train roof instead is the greedy line and needs a ramp, which this chunk does
                    // not offer.
                    slots = new[]
                    {
                        new SlotSpec(2, 14f, "high"),
                        new SlotSpec(0, 30f, "train"),
                        new SlotSpec(1, 30f, "train", false, 0.6f),
                        new SlotSpec(2, 48f, "low")
                    },
                    patterns = new[]
                    {
                        new PatternRefSpec("pat_line_coins", 2, 0f),
                        new PatternRefSpec("pat_arc_coins", 2, 20f),
                        new PatternRefSpec("pat_cluster_coins", 2, 40f, false, 0.25f),
                        new PatternRefSpec("pat_gem_line", 2, 34f, false, 0.25f),
                        new PatternRefSpec("pat_letter_run", 1, 34f, false, 0.3f),
                        new PatternRefSpec("pat_powerup_pickup", 1, 38f, false, 0.35f),
                        new PatternRefSpec("pat_mystery_box", 1, 36f, false, 0.15f)
                    }
                },
                new ChunkSpec
                {
                    id = "chunk_ramp_roof",
                    poolKey = "gb_chunk_ramp_roof",
                    displayNameKey = "chunk.ramp_roof.name",
                    length = 60f,
                    difficultyBand = new Vector2(0.3f, 1f),
                    baseWeight = 0.85f,
                    cooldownChunks = 2,
                    // The rooftop line: ramp centred at 10 m (crest at 12), roof centred at 27 m (spanning
                    // 18..36), run off the far edge and drop 3.2 m (0.37 s ⇒ 4.4 m at 12 m/s, 10.2 m at
                    // 28 m/s), then an optional hurdle at 54 m.
                    //
                    // The 6 m between the crest and the roof's near edge is derived, not tuned. A 1.35 × jump
                    // velocity launch (v₀ = 15.76 m/s ⇒ 21.3 m/s at g = 47.75) puts the feet above the 3.2 m
                    // roof between t = 0.17 s and t = 0.72 s, so:
                    //   gap ≥ 0.17·vMax(28) = 4.8 m, or the player is still rising when they reach the volume
                    //     and the analytic model reads it as a side contact — an instant crash into the roof;
                    //   gap ≤ 0.72·vMin(12) = 8.6 m, or they land on the ground first and then hit that side.
                    // The roof's far edge must also be beyond 0.72·vMax from the crest (32.2 m ⇒ z 36 or
                    // later), which is what the 18 m length buys. CatalogValidator recomputes all three
                    // bounds from the assets on every setup run (§4.7).
                    //
                    // A z of 16 fails the first bound: centred, the roof would span 7..25 and swallow the ramp.
                    //
                    // Missing the ramp is not fatal — the roof is in the centre lane, so the outer lanes
                    // bypass it.
                    slots = new[]
                    {
                        new SlotSpec(1, 10f, "ramp"),
                        new SlotSpec(1, 27f, "rooftop"),
                        new SlotSpec(1, 54f, "low", false, 0.7f)
                    },
                    patterns = new[]
                    {
                        new PatternRefSpec("pat_roof_coins", 1, 18f),
                        new PatternRefSpec("pat_gem_line", 0, 2f),
                        new PatternRefSpec("pat_letter_run", 1, 36f, false, 0.3f),
                        new PatternRefSpec("pat_mystery_box", 1, 34f, false, 0.2f),
                        new PatternRefSpec("pat_key_line", 0, 38f, false, 0.3f),
                        new PatternRefSpec("pat_powerup_pickup", 1, 38f, false, 0.35f)
                    }
                },
                new ChunkSpec
                {
                    id = "chunk_sweep_cross",
                    poolKey = "gb_chunk_sweep_cross",
                    displayNameKey = "chunk.sweep_cross.name",
                    length = 48f,
                    difficultyBand = new Vector2(0.5f, 1f),
                    baseWeight = 0.8f,
                    cooldownChunks = 2,
                    // The hardest M1 chunk: outers blocked at 12 m ⇒ centre, centre gated at 26 m ⇒ roll or
                    // shift, then hurdles on both outers at 40 m ⇒ the centre is the safe lane again. Three
                    // decisions in 28 m, which is why it only appears above difficulty 0.5.
                    slots = new[]
                    {
                        new SlotSpec(0, 12f, "blocker"),
                        new SlotSpec(2, 12f, "blocker"),
                        new SlotSpec(1, 26f, "high"),
                        new SlotSpec(0, 40f, "low")
                    },
                    patterns = new[]
                    {
                        new PatternRefSpec("pat_line_coins", 1, 0f),
                        new PatternRefSpec("pat_line_short", 1, 28f),
                        new PatternRefSpec("pat_arc_coins", 2, 26f),
                        new PatternRefSpec("pat_letter_run", 1, 28f, false, 0.3f),
                        new PatternRefSpec("pat_powerup_pickup", 1, 22f, false, 0.35f),
                        new PatternRefSpec("pat_mystery_box", 1, 28f, false, 0.15f),
                        new PatternRefSpec("pat_gem_line", 2, 32f, false, 0.25f)
                    }
                }
            };
        }

        // ── M2 collectibles and power-ups ───────────────────────────────────────────────────────────────

        /// <summary>
        /// All pickup archetypes: currency, the four RIFT letters, the five power-up capsules and the
        /// mystery box. Shared pool keys are intentional — the four letter definitions reuse one prefab and
        /// one pool, because the spawner substitutes whichever letter the active word event expects.
        /// </summary>
        public static CollectibleSpec[] Collectibles()
        {
            return new[]
            {
                new CollectibleSpec
                {
                    id = "coin", poolKey = "gb_pickup_coin", displayNameKey = "collectible.coin.name",
                    kind = CollectibleKind.Coin, baseValue = 1, currencyId = CurrencyIds.Coins,
                    pickupRadius = 0.9f, sfxId = SfxIds.Coin, prewarm = 160,
                    shape = PrimitiveType.Cylinder, visualScale = new Vector3(0.38f, 0.06f, 0.38f),
                    visualEuler = new Vector3(90f, 0f, 0f), color = new Color(1.00f, 0.78f, 0.18f)
                },
                new CollectibleSpec
                {
                    id = "key", poolKey = "gb_pickup_key", displayNameKey = "collectible.key.name",
                    kind = CollectibleKind.Key, baseValue = 1, currencyId = CurrencyIds.Keys,
                    pickupRadius = 1.0f, sfxId = SfxIds.Key, prewarm = 12,
                    shape = PrimitiveType.Cube, visualScale = new Vector3(0.28f, 0.52f, 0.20f),
                    visualEuler = new Vector3(0f, 0f, 20f), color = new Color(0.95f, 0.86f, 0.36f)
                },
                new CollectibleSpec
                {
                    id = "gem", poolKey = "gb_pickup_gem", displayNameKey = "collectible.gem.name",
                    kind = CollectibleKind.Gem, baseValue = 1, currencyId = CurrencyIds.Gems,
                    pickupRadius = 1.0f, sfxId = SfxIds.Gem, prewarm = 40,
                    shape = PrimitiveType.Cube, visualScale = new Vector3(0.36f, 0.36f, 0.36f),
                    visualEuler = new Vector3(45f, 45f, 0f), color = new Color(0.25f, 0.85f, 0.95f)
                },
                new CollectibleSpec
                {
                    id = "letter_r", poolKey = "gb_pickup_letter", displayNameKey = "collectible.letter_r.name",
                    kind = CollectibleKind.Letter, letterSymbol = "R", baseValue = 1, pickupRadius = 0.95f,
                    sfxId = SfxIds.Letter, prewarm = 40, shape = PrimitiveType.Cube,
                    visualScale = new Vector3(0.50f, 0.50f, 0.18f), color = new Color(0.80f, 0.35f, 0.95f)
                },
                new CollectibleSpec
                {
                    id = "letter_i", poolKey = "gb_pickup_letter", displayNameKey = "collectible.letter_i.name",
                    kind = CollectibleKind.Letter, letterSymbol = "I", baseValue = 1, pickupRadius = 0.95f,
                    sfxId = SfxIds.Letter, prewarm = 40, shape = PrimitiveType.Cube,
                    visualScale = new Vector3(0.50f, 0.50f, 0.18f), color = new Color(0.80f, 0.35f, 0.95f)
                },
                new CollectibleSpec
                {
                    id = "letter_f", poolKey = "gb_pickup_letter", displayNameKey = "collectible.letter_f.name",
                    kind = CollectibleKind.Letter, letterSymbol = "F", baseValue = 1, pickupRadius = 0.95f,
                    sfxId = SfxIds.Letter, prewarm = 40, shape = PrimitiveType.Cube,
                    visualScale = new Vector3(0.50f, 0.50f, 0.18f), color = new Color(0.80f, 0.35f, 0.95f)
                },
                new CollectibleSpec
                {
                    id = "letter_t", poolKey = "gb_pickup_letter", displayNameKey = "collectible.letter_t.name",
                    kind = CollectibleKind.Letter, letterSymbol = "T", baseValue = 1, pickupRadius = 0.95f,
                    sfxId = SfxIds.Letter, prewarm = 40, shape = PrimitiveType.Cube,
                    visualScale = new Vector3(0.50f, 0.50f, 0.18f), color = new Color(0.80f, 0.35f, 0.95f)
                },
                new CollectibleSpec
                {
                    id = "powerup_jetpack", poolKey = "gb_pickup_jetpack",
                    displayNameKey = "collectible.powerup_jetpack.name", kind = CollectibleKind.PowerUpPickup,
                    powerUpId = "powerup_jetpack", baseValue = 0, pickupRadius = 1.0f,
                    sfxId = SfxIds.PowerUp, prewarm = 12, shape = PrimitiveType.Sphere,
                    visualScale = new Vector3(0.48f, 0.56f, 0.48f), color = new Color(1.0f, 0.45f, 0.20f)
                },
                new CollectibleSpec
                {
                    id = "powerup_magnet", poolKey = "gb_pickup_magnet",
                    displayNameKey = "collectible.powerup_magnet.name", kind = CollectibleKind.PowerUpPickup,
                    powerUpId = "powerup_magnet", baseValue = 0, pickupRadius = 1.0f,
                    sfxId = SfxIds.PowerUp, prewarm = 12, shape = PrimitiveType.Sphere,
                    visualScale = new Vector3(0.48f, 0.48f, 0.48f), color = new Color(0.25f, 0.55f, 1.0f)
                },
                new CollectibleSpec
                {
                    id = "powerup_2x", poolKey = "gb_pickup_2x",
                    displayNameKey = "collectible.powerup_2x.name", kind = CollectibleKind.PowerUpPickup,
                    powerUpId = "powerup_2x", baseValue = 0, pickupRadius = 1.0f,
                    sfxId = SfxIds.PowerUp, prewarm = 12, shape = PrimitiveType.Cube,
                    visualScale = new Vector3(0.46f, 0.46f, 0.46f), color = new Color(0.30f, 0.95f, 0.55f)
                },
                new CollectibleSpec
                {
                    id = "powerup_sneakers", poolKey = "gb_pickup_sneakers",
                    displayNameKey = "collectible.powerup_sneakers.name", kind = CollectibleKind.PowerUpPickup,
                    powerUpId = "powerup_sneakers", baseValue = 0, pickupRadius = 1.0f,
                    sfxId = SfxIds.PowerUp, prewarm = 12, shape = PrimitiveType.Cube,
                    visualScale = new Vector3(0.52f, 0.32f, 0.52f), color = new Color(0.95f, 0.95f, 0.40f)
                },
                new CollectibleSpec
                {
                    id = "powerup_shield", poolKey = "gb_pickup_shield",
                    displayNameKey = "collectible.powerup_shield.name", kind = CollectibleKind.PowerUpPickup,
                    powerUpId = "powerup_shield", baseValue = 0, pickupRadius = 1.0f,
                    sfxId = SfxIds.PowerUp, prewarm = 12, shape = PrimitiveType.Sphere,
                    visualScale = new Vector3(0.52f, 0.52f, 0.52f), color = new Color(0.25f, 0.95f, 0.90f)
                },
                new CollectibleSpec
                {
                    id = "mystery_box", poolKey = "gb_pickup_mystery_box",
                    displayNameKey = "collectible.mystery_box.name", kind = CollectibleKind.MysteryBox,
                    rewardTableId = "rt_mystery_box", baseValue = 0, pickupRadius = 1.1f,
                    sfxId = SfxIds.MysteryBox, prewarm = 12, shape = PrimitiveType.Cube,
                    visualScale = new Vector3(0.55f, 0.55f, 0.55f), visualEuler = new Vector3(0f, 45f, 0f),
                    color = new Color(1.0f, 0.35f, 0.65f)
                }
            };
        }

        /// <summary>The five upgradeable power-ups (TECH_DOC §4.10, §5.8).</summary>
        public static PowerUpSpec[] PowerUps()
        {
            return new[]
            {
                new PowerUpSpec
                {
                    id = "powerup_jetpack", displayNameKey = "powerup.jetpack.name",
                    stackingRule = StackingRule.RefreshDuration, priority = 20, baseDurationSeconds = 8f,
                    maxCharges = 1,
                    channels = new[]
                    {
                        new PowerUpChannelSpec(PowerUpChannel.Speed, 0.35f),
                        new PowerUpChannelSpec(PowerUpChannel.Invulnerability, 1f)
                    },
                    levels = new[]
                    {
                        new PowerUpLevelSpec(1.0f, 0, 0),
                        new PowerUpLevelSpec(1.15f, 0, 300),
                        new PowerUpLevelSpec(1.3f, 0, 700)
                    },
                    pickupCollectibleId = "powerup_jetpack", sfxId = SfxIds.PowerUp, vfxKey = "vfx_powerup_jetpack"
                },
                new PowerUpSpec
                {
                    id = "powerup_magnet", displayNameKey = "powerup.magnet.name",
                    stackingRule = StackingRule.RefreshDuration, priority = 10, baseDurationSeconds = 9f,
                    maxCharges = 1,
                    channels = new[] { new PowerUpChannelSpec(PowerUpChannel.PickupRadius, 3.5f) },
                    levels = new[]
                    {
                        new PowerUpLevelSpec(1.0f, 0, 0),
                        new PowerUpLevelSpec(1.15f, 0, 250),
                        new PowerUpLevelSpec(1.3f, 0, 600)
                    },
                    pickupCollectibleId = "powerup_magnet", sfxId = SfxIds.PowerUp, vfxKey = "vfx_powerup_magnet"
                },
                new PowerUpSpec
                {
                    id = "powerup_2x", displayNameKey = "powerup.2x.name",
                    stackingRule = StackingRule.ExtendDuration, priority = 10, baseDurationSeconds = 10f,
                    maxCharges = 1,
                    channels = new[] { new PowerUpChannelSpec(PowerUpChannel.ScoreMultiplier, 2f) },
                    levels = new[]
                    {
                        new PowerUpLevelSpec(1.0f, 0, 0),
                        new PowerUpLevelSpec(1.15f, 0, 300),
                        new PowerUpLevelSpec(1.3f, 0, 750)
                    },
                    pickupCollectibleId = "powerup_2x", sfxId = SfxIds.PowerUp, vfxKey = "vfx_powerup_2x"
                },
                new PowerUpSpec
                {
                    id = "powerup_sneakers", displayNameKey = "powerup.sneakers.name",
                    stackingRule = StackingRule.ReplaceWithLonger, priority = 10, baseDurationSeconds = 10f,
                    maxCharges = 1,
                    channels = new[] { new PowerUpChannelSpec(PowerUpChannel.JumpHeight, 0.6f) },
                    levels = new[]
                    {
                        new PowerUpLevelSpec(1.0f, 0, 0),
                        new PowerUpLevelSpec(1.15f, 0, 300),
                        new PowerUpLevelSpec(1.3f, 0, 800)
                    },
                    pickupCollectibleId = "powerup_sneakers", sfxId = SfxIds.PowerUp, vfxKey = "vfx_powerup_sneakers"
                },
                new PowerUpSpec
                {
                    id = "powerup_shield", displayNameKey = "powerup.shield.name",
                    stackingRule = StackingRule.AddCharges, priority = 30, baseDurationSeconds = 20f,
                    maxCharges = 2,
                    channels = new[] { new PowerUpChannelSpec(PowerUpChannel.CrashAbsorb, 1f) },
                    levels = new[]
                    {
                        new PowerUpLevelSpec(1.0f, 0, 0),
                        new PowerUpLevelSpec(1.0f, 1, 400)
                    },
                    pickupCollectibleId = "powerup_shield", sfxId = SfxIds.PowerUp, vfxKey = "vfx_powerup_shield"
                }
            };
        }

        /// <summary>The reusable pickup layouts referenced by the chunk table, plus one of each pattern shape.</summary>
        public static PatternSpec[] Patterns()
        {
            return new[]
            {
                new PatternSpec
                {
                    id = "pat_line_coins", displayNameKey = "pattern.line_coins.name", patternId = "line",
                    collectibleIds = new[] { "coin" }, laneMode = CollectibleLaneMode.SingleLane,
                    minSpacingMetres = 1.8f,
                    paramsJson = "{\"count\":6,\"zStart\":8,\"spacing\":2.4,\"height\":0}"
                },
                new PatternSpec
                {
                    id = "pat_line_short", displayNameKey = "pattern.line_short.name", patternId = "line",
                    collectibleIds = new[] { "coin" }, laneMode = CollectibleLaneMode.SingleLane,
                    minSpacingMetres = 1.8f,
                    paramsJson = "{\"count\":4,\"zStart\":4,\"spacing\":2.0,\"height\":0}"
                },
                new PatternSpec
                {
                    id = "pat_arc_coins", displayNameKey = "pattern.arc_coins.name", patternId = "arc",
                    collectibleIds = new[] { "coin" }, laneMode = CollectibleLaneMode.SingleLane,
                    minSpacingMetres = 1.8f,
                    paramsJson = "{\"count\":6,\"zStart\":8,\"spacing\":2.2,\"height\":2.2}"
                },
                new PatternSpec
                {
                    id = "pat_over_obstacle", displayNameKey = "pattern.over_obstacle.name",
                    patternId = "over_obstacle", collectibleIds = new[] { "coin" },
                    laneMode = CollectibleLaneMode.SingleLane, minSpacingMetres = 1.8f,
                    paramsJson = "{\"count\":5,\"zStart\":4,\"spacing\":1.8,\"height\":2.4}"
                },
                new PatternSpec
                {
                    id = "pat_zigzag_coins", displayNameKey = "pattern.zigzag_coins.name", patternId = "zigzag",
                    collectibleIds = new[] { "coin" }, laneMode = CollectibleLaneMode.SingleLane,
                    minSpacingMetres = 1.8f,
                    paramsJson = "{\"count\":5,\"zStart\":4,\"spacing\":2.0,\"height\":0,\"laneSpan\":1}"
                },
                new PatternSpec
                {
                    id = "pat_cluster_coins", displayNameKey = "pattern.cluster_coins.name", patternId = "cluster",
                    collectibleIds = new[] { "coin" }, laneMode = CollectibleLaneMode.SingleLane,
                    minSpacingMetres = 1.8f,
                    paramsJson = "{\"count\":9,\"zStart\":4,\"spacing\":2.0,\"height\":0,\"columns\":3}"
                },
                new PatternSpec
                {
                    id = "pat_gem_line", displayNameKey = "pattern.gem_line.name", patternId = "line",
                    collectibleIds = new[] { "gem" }, laneMode = CollectibleLaneMode.SingleLane,
                    minSpacingMetres = 1.8f,
                    paramsJson = "{\"count\":4,\"zStart\":8,\"spacing\":2.4,\"height\":0.8}"
                },
                new PatternSpec
                {
                    id = "pat_key_line", displayNameKey = "pattern.key_line.name", patternId = "line",
                    collectibleIds = new[] { "key" }, laneMode = CollectibleLaneMode.SingleLane,
                    minSpacingMetres = 1.8f,
                    paramsJson = "{\"count\":1,\"zStart\":10,\"spacing\":2.0,\"height\":0.6}"
                },
                new PatternSpec
                {
                    id = "pat_letter_run", displayNameKey = "pattern.letter_run.name", patternId = "line",
                    collectibleIds = new[] { "letter_r" }, laneMode = CollectibleLaneMode.RandomLane,
                    minSpacingMetres = 1.8f,
                    paramsJson = "{\"count\":4,\"zStart\":6,\"spacing\":3.0,\"height\":0.6}"
                },
                new PatternSpec
                {
                    id = "pat_powerup_pickup", displayNameKey = "pattern.powerup_pickup.name", patternId = "line",
                    collectibleIds = new[] { "powerup_jetpack", "powerup_magnet", "powerup_2x", "powerup_sneakers", "powerup_shield" },
                    laneMode = CollectibleLaneMode.RandomLane, minSpacingMetres = 1.8f,
                    paramsJson = "{\"count\":1,\"zStart\":12,\"spacing\":2.0,\"height\":0.6,\"weights\":[1,1,1,1,1]}"
                },
                new PatternSpec
                {
                    id = "pat_mystery_box", displayNameKey = "pattern.mystery_box.name", patternId = "line",
                    collectibleIds = new[] { "mystery_box" }, laneMode = CollectibleLaneMode.RandomLane,
                    minSpacingMetres = 1.8f,
                    paramsJson = "{\"count\":1,\"zStart\":14,\"spacing\":2.0,\"height\":0.8}"
                },
                new PatternSpec
                {
                    id = "pat_roof_coins", displayNameKey = "pattern.roof_coins.name", patternId = "line",
                    collectibleIds = new[] { "coin" }, laneMode = CollectibleLaneMode.SingleLane,
                    minSpacingMetres = 1.8f,
                    paramsJson = "{\"count\":5,\"zStart\":8,\"spacing\":2.4,\"height\":3.2}"
                }
            };
        }

        /// <summary>Reward tables for the mystery box and the RIFT word event (TECH_DOC §5.9).</summary>
        public static RewardTableSpec[] RewardTables()
        {
            return new[]
            {
                new RewardTableSpec
                {
                    id = "rt_mystery_box", displayNameKey = "reward_table.mystery_box.name",
                    rolls = new Vector2Int(1, 1),
                    entries = new[]
                    {
                        new RewardEntrySpec
                        {
                            entryId = "coins_small", weight = 55f, bundleId = "bundle_mystery_coins_small",
                            currencies = new[] { new CurrencyAmount(CurrencyIds.Coins, 25) }
                        },
                        new RewardEntrySpec
                        {
                            entryId = "coins_big", weight = 20f, bundleId = "bundle_mystery_coins_big",
                            currencies = new[] { new CurrencyAmount(CurrencyIds.Coins, 75) }
                        },
                        new RewardEntrySpec
                        {
                            entryId = "key_one", weight = 14f, bundleId = "bundle_mystery_key_one",
                            currencies = new[] { new CurrencyAmount(CurrencyIds.Keys, 1) }
                        },
                        new RewardEntrySpec
                        {
                            entryId = "gem_one", weight = 8f, bundleId = "bundle_mystery_gem_one",
                            currencies = new[] { new CurrencyAmount(CurrencyIds.Gems, 1) }
                        },
                        new RewardEntrySpec
                        {
                            entryId = "gem_five", weight = 3f, bundleId = "bundle_mystery_gem_five",
                            currencies = new[] { new CurrencyAmount(CurrencyIds.Gems, 5) }
                        }
                    },
                    pityRules = new[]
                    {
                        new PitySpec { tableId = "", threshold = 12, forcedEntryId = "coins_big" }
                    }
                },
                new RewardTableSpec
                {
                    id = "rt_word_rift", displayNameKey = "reward_table.word_rift.name",
                    rolls = new Vector2Int(1, 1),
                    entries = new[]
                    {
                        new RewardEntrySpec
                        {
                            entryId = "word_coins", weight = 100f, bundleId = "bundle_word_rift_coins",
                            currencies = new[] { new CurrencyAmount(CurrencyIds.Coins, 150) }
                        }
                    }
                }
            };
        }

        /// <summary>The M2 letter event: collect R-I-F-T in order for a coin reward.</summary>
        public static CollectionEventSpec[] CollectionEvents()
        {
            return new[]
            {
                new CollectionEventSpec
                {
                    id = "event_word_rift", displayNameKey = "event.word_rift.name", word = "RIFT",
                    letterCollectibleIds = new[] { "letter_r", "letter_i", "letter_f", "letter_t" },
                    rewardTableId = "rt_word_rift", enabled = true, selectionWeight = 1f
                }
            };
        }
    }
}
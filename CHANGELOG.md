# CHANGELOG — SKYRIFT

Format: [Keep a Changelog](https://keepachangelog.com/en/1.1.0/) · versioning: SemVer on `bundleVersion`.
**This file changes every release. `TECH_DOC.md` does not.**

---

## [Unreleased]

### Current state

**M1 (core runner) is verified** on Unity 2022.3.62f1 — see [M1 verification](#m1-verification-2026-12-26) below.
**M2 (collectibles, power-ups, scoring, crash/continue) is verified** on Unity 2022.3.62f1 — content authored
and validated (0 errors, 1 expected warning), EditMode 174/174, PlayMode 51/51, soak 0 B/frame. See
`[0.2.0] — M2 ...` below.

Next milestone: **M3 — UI, meta, save**.

---

## [0.1.0] — M1 core runner _(verified 2026-12-26; not yet built as a device release)_

### Added

**Project scaffold**

- Repository root is the Unity project root. `Packages/manifest.json` pins URP 14.0.11, Input System 1.7.0,
  Addressables 1.21.21, TextMeshPro 3.0.6, Test Framework 1.1.33 (NUnit 3.13), Newtonsoft-Json 3.2.1.
- `ProjectSettings/ProjectSettings.asset`: IL2CPP, ARM64 only, min API 26 / target current, portrait,
  AAB + Play Asset Delivery, ASTC, Vulkan → GLES3 fallback, incremental GC, linear colour, and the
  `DEV` / `QA` / `PROD` plus feature defines from §2.3.
- 15 assembly definitions — Core, Data, Services.Abstractions, Services, Audio, Controls, Track, Economy, Meta,
  Gameplay, UI, Bootstrap, Editor, Tests.EditMode, Tests.PlayMode — with the §3.3 DAG edges declared up front.
  `Economy`, `Meta`, `UI` and `Services` are an asmdef and no code: the module boundary exists before the
  milestone that fills it, so a wrong dependency shows up in CI rather than in a refactor.

**Core primitives (`Skyrift.Core`)**

- `EventBus` — struct payloads, one static channel per payload type, depth-guarded add/remove during dispatch.
- `ServiceContainer` (composition-time resolution, `TryResolve`), `GameStateMachine<TState>` with a declared
  transition table, `ObjectPool<T>` + `PoolRegistry`, `IClock` with `UnityClock` and a deterministic
  `ManualClock`, `XorshiftRandom` with `Fork(streamName)`, `StableId`, `Result`/`ErrorCodes`, channelled `ILog`.

**Data (`Skyrift.Data`)** — 13 `ScriptableObject` definition/config types (world, chunk, obstacle, collectible
kind, balance, input, scoring, continue, audio, track generation, pool catalog, behaviour catalog, catalog
manifest), `GameDatabase` with per-type repositories, and `ICatalogSource` / `LocalCatalogSource` as the
Addressables swap point for M3 (ADR-0012).

**Controls (`Skyrift.Controls`)** — generated `InputActionAsset`, `TouchInputSource` (swipe/tap gesture
detection), `KeyboardInputSource` for editor and device-less testing, and `InputCommandBuffer`: a ring with an
inclusive time-window expiry so a buffered swipe can never be replayed after it has aged out.

**Track (`Skyrift.Track`)** — `ChunkDefinition` / `ChunkRoot` / `SpawnAnchor`, `TrackGenerator` (weighted,
difficulty-aware, allocation-free per-frame path, safe-fallback branch, `IChunkEligibilityRule` and
`IChunkSelectionWeight` extension points), `TrackStreamer` (coverage → recycle → origin shift in that order),
`WorldOriginShifter` (floating origin, 2048 m default threshold).

**Gameplay (`Skyrift.Gameplay`)** — `PlayerMotor` (lane interpolation, closed-form jump/roll, speed profile,
support surfaces), `PlayerContactSensor`, `CollisionResolver` (two-hit stumble, shield substitution),
`StandardObstacleBehaviours` covering jumpable / rollable / full-blocker / moving / ramp / rooftop,
`ObstacleChunkPopulator`, `ChaserSystem`, `ScoreCalculator` + `ScoreBreakdown`, `RunController` (start, tick
order, pause, crash, continue offer, end, snapshot), and `ContinueOfferPolicies`.

**Audio (`Skyrift.Audio`)** — `AudioService` with an audio-voice pool, a generated mixer with groups, the
adaptive `MusicIntensityDriver`, `RunSfxRouter`, and a synthesised placeholder WAV set.

**Bootstrap** — `GameRoot`, `GameBootstrap`, 5 boot steps with `BootstrapOrder` reserving the 5 slots M3/M5
fill, the `GameFlow` transition table, and a dev-only IMGUI `DebugHud` (fps + frame time + worst frame, flow,
distance, speed, lane, heights, invulnerability, stumbles, chaser proximity, score/combo, live/generated/recycled/fallback
chunks, pools + overflow, input state, music intensity, heap + gen0 count).

**Editor (`Skyrift.Editor`)** — `Tools > Skyrift > Build M1 Greybox` (and Step 1…8 individually) generates URP
renderer assets + three quality tiers, layers, the input actions, placeholder audio + mixer, materials and
prefabs (8 chunks, 6 obstacles, player rig, chaser rig), every data catalog, and wires `Boot.unity`. Idempotent;
even the overwrite variant leaves authored *numbers* alone, so a tuned config survives a rebuild. `CatalogValidator`
checks trigger size against authored footprint, the graze band, lane coverage and spacing, the ramp→roof launch
corridor, and address/pool-key consistency. `SettingsEnforcer` keeps player settings and defines from drifting.

**Tests** — 5 EditMode fixtures (132 cases, 12 of them parameterised) and 4 PlayMode fixtures (26 cases plus 12
coroutines): event-bus and container semantics, state-machine table, pool lifecycle and the per-frame allocation
probe (`ProfilerRecorder`), clock and RNG fork determinism, `StableId` validation, catalog validation rules, the
collision matrix, motor and chaser contracts, scoring breakdown, the input buffer window, chunk eligibility and
selection weights, a corpus walk proving a chunk set cannot dead-end, floating-origin arithmetic, the greybox run
loop against the shipped scene wiring, generator-sequence determinism through that wiring, and a 60 s soak that
measures per-step allocation against a calibrated floor. The Boot-scene bring-up the two greybox fixtures share
lives in one abstract `GreyboxSceneFixture` (additive load, boot wait, service resolution, exception capture,
unload), so a second fixture covering the same scene cannot grow a second copy of its race conditions.

### Changed

- `TECH_DOC.md` → **revision 1.0.2**: §4.4 motor surface, §4.5 `TrackRunContext`, §4.6 pool keys + origin
  re-basing + distance-as-scalar, §4.7 `ContactContext`, §6.2/§6.3 sequences, §2.3 stripping rule, §15 assembly
  column. Contracts were reconciled to what shipped; §4.6's "distance computed from `OriginOffset + local`" was
  corrected because it was wrong, not merely stale.
- New ADR-0013 (contract-unit files), ADR-0014 (pool keys, discrete origin roots, distance scalar), ADR-0015
  (support-surface seam); ADR-0006 and ADR-0007 annotated `Refined by`.
- `README.md` setup now names the greybox build step, which is the actual first thing a new contributor does.

### Fixed

Defects found by reading the code forward during the editor pass — every one of them would have been a
runtime bug on first play:

- The player rig accumulated world Z without bound: it never re-based on an origin shift, so precision degraded
  over a long run and the shift was cosmetic for the only object that mattered.
- The chaser never advanced in Z at all — it held a static offset from the player, so the pressure model was
  animation, not simulation.
- Rooftop landing depended on which rendered frame sampled the surface: a 30 FPS device fell through a roof a
  120 FPS device landed on. Now resolved from the simulated step (scope approved at the time).
- The ramp → roof jump was geometrically unreachable as authored (launch corridor did not clear roof height).
- Correcting the lane-centre vs obstacle-centre error that made the previous fix insufficient — the two together
  are why the corridor now works.

### M1 verification (2026-12-26)

The authoring-time "not yet built" notes below are kept as history; the observed results on Unity 2022.3.62f1
are:

- **Compile:** 0 errors, 1 warning (expected: `obs_full_blocker` is a deliberate full blocker).
- **Catalog validation:** clean — 1 world, 8 chunks, 6 obstacles, pool window 9 chunks; worst case
  36 obstacles + 1 player capsule against a budget of 40 (5×`chunk_mixed_run` + 3×`chunk_train_yard` +
  1×`chunk_sweep_cross`).
- **EditMode:** 140/140 passed.
- **PlayMode:** 38/38 passed.
- **60 s soak:** `[soak] 3600 steps, 925 m, 30 chunks generated, 22 recycled, 8 live, 0 fallbacks; GC/frame
  calibrated 0 B (worst 0), soak 0 B (worst 0).`

### Known gaps — carried from M1

- Generator and soak tests run in the editor; the 0 B/frame figure is the editor loop measurement, not a
  4 GB Android device profile. That device check is an M7 release gate.
- The soak drives the rig invulnerable so a fixed-length run cannot be cut short by a crash — it proves
  the frame loop and pool behaviour, not support surfaces or stumbles (those are covered by the deterministic
  PlayMode tests instead).
- Continues were M2 work: the M1 greybox opts into `DebugContinueOfferPolicy`; M2 ships the production
  `EconomyContinueOfferPolicy` — see `[0.2.0]`.
- Addressables is deferred to M3 behind `ICatalogSource`. `prefabAddress` values are asset paths, which is
  Addressables' default addressing, so M3 registers groups without editing definitions.
- Boot steps `SaveService`, `RemoteConfig`, `Consent`, `ServiceAdapters`, `Meta`, `Preload` are **absent, not
  stubbed** (M3/M5). Nothing pretends to be them.
- All art and audio are generated placeholders and labelled replaceable. M1 SFX are 2D. The camera is a greybox
  rig (`RunCameraRig`); player visuals are `GreyboxPlayerVisual`, not an animation rig — there is no
  `PlayerAnimationDriver` yet (§4.4 names it as the intended M6 owner).
- Managed stripping is **Low** on purpose (the codebase is reflection-free). No `link.xml` exists because there
  is nothing to preserve; raising the level is an M5 task landing with the SDKs.
- `CrashCause.FellOutOfWorld` is declared but unproduced — no authored chunk can open a gap under the player
  (ADR-0015 review trigger).
- `GreyboxRunLoopTests` plays real frames, so an unlucky natural crash can shorten a distance assertion. Where
  determinism matters the fixture drives `IRunController.Tick(step)` directly; the residual exposure is stated in
  the fixture rather than hidden behind retries. The determinism captures go further and yield **no frames at all**
  — asserted, not assumed, because a capture spanning frames would be comparing two runs that had travelled
  slightly different distances when each chunk was drawn.

### How to verify M1

1. Unity **2022.3.62f1**, open the repository root, let packages restore.
2. `Tools > Skyrift > Build Greybox`, then `Tools > Skyrift > Validate Catalog` — both must report clean.
3. Test Runner: **EditMode** then **PlayMode**. Both greybox fixtures self-ignore if the greybox has not been
   built, so an `Ignore` there means step 2 was skipped, not that a test failed.
4. Play `Assets/_Project/Scenes/Boot.unity`: the run auto-starts, the dev overlay shows live state, and its
   buttons pause/resume, restart with a fresh seed, quit the run, and accept or decline a continue offer.
5. Profile a 60 s run with the Frame Debugger / Profiler and check `GC Allocated In Frame` is flat at 0 B
   outside boot. That is the measurement the milestone gate asks for.

---

## [0.2.0] — M2 collectibles, power-ups, scoring, crash/continue

### Added

**Collectibles (`Skyrift.Gameplay`)**

- `CollectibleContracts.cs`: `CollectibleCollectedEvent(kind, amount, collectibleId)`, `WordCompletedEvent`,
  `MysteryBoxOpenedEvent`, `CollectContext`, `ICollectibleKindBehaviour`, `ICollectibleAwardPolicy`,
  `ICollectionEventTracker`, `ICollectiblePattern`, `ICollectibleEmit`, `PatternContext`,
  `IPickupRadiusModifier`, `IInvulnerabilityProvider`, `IAttractorSink`.
- `CollectibleInstance` (pooled entity + attractor sink, reset on spawn/despawn), `CollectiblePatterns` —
  built-in `line`, `arc`, `over_obstacle` (alias `over-obstacle`), `zigzag`, `cluster` with weighted pick,
  lane modes `SingleLane`/`AllLanes`/`RandomLane`, Z clamped to chunk bounds and item count clamped to 32.
- `CollectibleSpawner` (`ICollectibleSpawner`, `IChunkPopulator`, `ICollectibleEmit`): resolves patterns from
  chunk refs, spawns pooled pickups under chunk roots, swept analytic pickup test (no physics, no frame-rate
  dependence), magnet attraction toward the player, per-chunk and range clears, optional `CompositeChunkPopulator`
  that fans obstacle and collectible populators in order.
- Kind behaviours: currency (grant via `IRewardGranter`), power-up pickup (`TryActivate`), mystery box
  (`RollAndGrant` + `MysteryBoxOpenedEvent`), letter (`CollectionEventTracker`).
- `CollectionEventTracker`: weighted selection among enabled `CollectionEventDefinition`s at run start,
  sequential letter matching, completion pays its reward table once and publishes `WordCompletedEvent`.
- SFX: `sfx_gem`, `sfx_letter`, `sfx_mystery_box`, `sfx_word_complete`, routed from the collect/power-up events.

**Power-ups (`Skyrift.Gameplay`)**

- `PowerUpService`: one activation/lifetime/stacking engine for all six `StackingRule`s, channel contributions
  (`Speed`, `JumpHeight`, `PickupRadius`, `ScoreMultiplier`, `CrashAbsorb`, `Invulnerability`, `FxIntensity`),
  highest-priority winner per channel, level table scaling and upgrade cost lookup, charge consumption
  (`TryConsume` → `PowerUpChargeConsumedEvent`), `RunStartedEvent`/`PowerUpActivatedEvent` handling,
  `ResetForRun` baseline re-push, `PowerUpEffectBehaviour` extension point with unresolved-address warning.
- Consumer seams implemented by the service: `IPickupRadiusModifier`, `IJumpModifier`, `ISpeedModifier`,
  `IShieldProvider`, `IInvulnerabilityProvider`; motor and contact sensor accept them by injection.
- `PlayerMotor` jump honours jump-height/air-time modifiers; profile speed is clamped to the base cap before
  modifiers so boosts can exceed it, under a hard ceiling of 4× cap.
- `PlayerContactSensor`: invulnerability check before resolution; shield charges absorb a graze/dog contact
  before the stumble counter advances.

**Economy (`Skyrift.Economy`, contracts in `Skyrift.Data`)**

- `RewardContracts`: `CurrencyIds` (`coins`, `keys`, `gems`), `SpendReason`, `GrantReason`, `RewardBundle`,
  `RewardGrant`, `IRewardGranter` (`GrantCurrency`, `GrantBundle`, `GrantAsync`), `IRewardItemSink`,
  `IRewardTableResolver` (`RollAndGrant`, `TryRollBundle`).
- `Wallet` / `IWallet`: string-id balances, monotonic `TransactionId`, ledger rows with grant/spend reason,
  `Restore` for save hydration, `Changed` event and `CurrencyChangedEvent` on every mutation.
- `RewardGranter`: bundle/currency grants through the wallet, `RewardGrantedEvent` only for non-empty bundles.
- `RewardTableResolver`: weighted rolls, guaranteed entries, `minPlayerLevel`/`maxPerSession` eligibility,
  pity rules with per-table counters (forced when `counter + 1 >= threshold`), `RewardTableRolledEvent` per grant.

**Continue policy (`Skyrift.Bootstrap`)**

- `EconomyContinueOfferPolicy`: key cost escalation from `ContinueConfig`, Remote Config cost scale with
  clamping, affordability/ad/debug offer resolution, key spends via `IWallet` (`SpendReason.Continue`),
  rewarded-ad route behind the new `IContinueAdProvider` seam, debug-free route only when explicitly enabled.
- `EconomyStep` boot step wires `Wallet`, `RewardGranter`, `RewardTableResolver`; `RunSystemsStep` wires
  `PowerUpService`, `CollectibleSpawner`, `CompositeChunkPopulator` and the continue policy.

**Content authored through the greybox pipeline**

- 13 collectible definitions (`coin`, `key`, `gem`, `letter_r/i/f/t`, `powerup_jetpack/magnet/2x/sneakers/shield`,
  `mystery_box`), 12 pattern definitions, 5 power-up definitions with level tables, 2 reward tables
  (`rt_mystery_box` with pity, `rt_word_rift`), 1 collection event (`event_word_rift`: RIFT → 150 coins).
- 10 collectible pickup prefabs + materials, 25 pool entries, 4 new SFX cues, manifest content version `0.2.0`.
- `CatalogValidator`: collectible prefab/layer/collider checks, pattern bounds and parameter checks, power-up
  channel and upgrade checks, reward table/pity/collection-event cross-references, and collectible pool sizing
  over the 9-chunk window.

**Tests**

- EditMode `M2EconomyTests`, `M2PowerUpTests`, `M2CollectibleTests`: wallet ledger/spend/grant/restore, granter
  bundles, resolver weighting/guarantees/eligibility/caps/pity, all six stacking rules, priority conflicts and
  fallbacks, channel bridges, level scaling, every pattern shape and lane mode, weighted picks, clamping,
  sequential word tracking, each kind behaviour, and every M2 cross-reference error rule.
- PlayMode `M2CollectiblePlayModeTests`, `M2ContinuePolicyTests`: live pickup spawn and collection through the
  tick, swept pickup test, magnet attraction and collection, power-up charges/expiry/multiplier, word completion
  and wallet payout, mystery box payout, continue resuming with power-ups intact; pricing, ad seam, refusal
  paths and debug-free policy rules.

### Changed

- `TECH_DOC.md` → **revision 1.0.3** (ADR-0016): M2 contracts reconciled to the shipped surface — collectible
  pipeline contracts and `CollectibleId` on the collected event; channel-only power-ups need no
  `effectBehaviourAddress`; `IScoreCalculator` surface; production continue policy lives in Bootstrap; currency
  ids are strings and reward contracts live in `Skyrift.Data`; `CollectionEventDefinition` schema added (§5.9.1).
- Editor menus renamed from "M1 Greybox" to `Tools > Skyrift > Build Greybox` / `Rebuild Greybox (Overwrite)`;
  stale M1 hints updated in validator, scene, data, audio, settings and input builders.
- `README.md` setup notes updated: generated M1/M2 content is committed; rebuild command re-authors it.

### Fixed

- `ObstacleChunkPopulator.Clear`/`ClearRange` no longer clear all chunk children — only obstacle children are
  released, so pooled collectibles under the same chunk root are never double-released.
- `PowerUpService.ResetForRun` re-applies motor modifiers and force-publishes the baseline score multiplier so a
  second run cannot inherit the previous run's speed/jump/multiplier state.
- `PlayerMotor` speed cap now clamps the profile speed before power-up modifiers, so a speed boost is not
  silently eaten by the base cap while still bounded by the hard ceiling.
- `PlayerContactSensor` now filters invulnerability before resolution (`SetInvulnerabilityProvider` added).
- `CatalogValidator` cluster bounds use `ceil(count / columns)` rows, matching the runtime pattern.

### Known gaps

- Rewarded-ad continue and UMP/consent gating are seams only (`IContinueAdProvider` is `null` until the M5 ad
  adapter lands); the production policy therefore offers keys-only unless the dev/editor free continue is on.
- Power-up upgrade levels are authored and priced by `PowerUpService.GetUpgradeCost` but not persisted or
  purchasable until the M3 save/shop systems land.
- Hoverboard is represented by the shield `CrashAbsorb` power-up; a separate board skin/visual arrives with
  cosmetics in M3/M6.
- `vfxKey` on collectibles/power-ups is optional until the M6 VFX catalog exists; no crash particles yet.
- Custom `ICollectiblePattern` implementations beyond the five built-ins must be registered in code
  (`RegisterPattern`); only built-in ids are validated by the catalog.

### How to verify M2

1. Unity **2022.3.62f1**, open the repository root. If content needs re-authoring:
   `Tools > Skyrift > Rebuild Greybox (Overwrite)`, then `Tools > Skyrift > Validate Catalog` — 0 errors,
   1 expected `obs_full_blocker` warning, pool window 9 chunks.
2. Test Runner: **EditMode** — 174/174 passing. **PlayMode** — 51/51 passing, including the 60 s soak log
   `[soak] 3600 steps, 981 m, 31 chunks generated, 23 recycled, 8 live, 0 fallbacks; GC/frame calibrated 0 B
   (worst 0), soak 0 B (worst 0).`
3. Press Play on `Assets/_Project/Scenes/Boot.unity`: the run auto-starts with coins, keys, letter pickups,
   power-up capsules and mystery boxes on the track; collecting a power-up shows in the debug overlay via
   score/combo, a crash offers the debug continue, and a full letter set pays 150 coins.
4. Confirm zero per-frame GC in the M2 run path by re-running `TrackDeterminismSoakTests`; the soak assertion
   remains the gate.

---

## [0.3.0] — M3 UI, meta screens, save system (planned)

---

## [0.4.0] — M4 missions, events, daily rewards, achievements (planned)

---

## [0.5.0] — M5 services (ads, IAP, analytics, cloud, Play Games) (planned)

---

## [0.6.0] — M6 polish, audio/VFX, localization, optimization, tests (planned)

---

## [1.0.0] — M7 release (planned)

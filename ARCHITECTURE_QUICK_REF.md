# SKYRIFT ARCHITECTURE QUICK REFERENCE

**One-page visual guide to the system design. For depth, see TECH_DOC.md.**

---

## Assembly Dependency Graph (§3.3 in TECH_DOC)

```
┌─────────────────────────────────────────────────────────┐
│                    BOOTSTRAP                            │
│          (Composition root, GameFlow FSM)               │
└─────────────────────────────────────────────────────────┘
    ↑         ↑              ↑           ↑
    │         │              │           │
  Services  Meta            UI        Gameplay
    ↑         ↑              ↑           ↑
    │         │              │           │
    │      ┌──┴──────────────┴───┐       │
    │      │   Economy           │       │
    │      └──────────────────────┘       │
    │              ↑                      │
    │              │                      │
    │      ┌───────┴──────────┐           │
    │      │  Abstractions    │           │
    │      └────────────────────┘         │
    │              ↑                      │
    │              │                      │
  ┌─┴──────────┬────┴──────┬──────┬──────┴──┐
  │            │           │      │         │
Audio       Controls      Track  Data      Core
```

**Golden rule:** No assembly may reference an assembly below it. Cross-cutting concerns go through `IEventBus`.

---

## Runtime initialization order (§4.1)

```
1. Core primitives         → EventBus, RNG, Clock, Logging
2. SaveService             → Load, decrypt, migrate (M3)
3. Catalogs                → Load from Addressables (M3), validate
4. RemoteConfig            → Fetch + cache (M5)
5. Consent & Analytics     → UMP/GDPR (M5)
6. Service adapters        → Firebase, AdMob, IAP, Play Games (M5)
7. Meta systems            → Characters, wallet, missions (M3)
8. Audio + Localization    → Base locale + placeholder audio (M6)
9. Addressables preload    → Core UI, base world
10. UI + GameFlow          → Boot complete → Splash screen
```

Failure at any step → logged, telemetry event fired, **clean degradation** (never crash).

---

## Game Flow State Machine (§4.2)

```
                              ┌─────────────┐
                              │    Boot     │
                              └──────┬──────┘
                                     │ BootstrapCompleted
                              ┌──────▼──────┐
                              │   Splash    │
                              │   (3s fade) │
                              └──────┬──────┘
                                     │
                              ┌──────▼─────────┐
                              │   Loading      │
                              │ (Addressables) │
                              └──────┬─────────┘
                                     │
                    ┌────────────────┴─────────────────┐
                    │                                  │
              ┌─────▼─────┐                      ┌─────▼─────┐
              │   Home     │◄─────────────┐      │  Running  │
              │ (menu/shop)│              │      │  (player) │
              └─────┬─────┘              │      └─────┬─────┘
                    │                    │            │
                    │ PlayRequested      │   OnCrash  │
                    │                    │            │
                    └────────┬───────────┘      ┌─────▼──────────┐
                             │                 │  ContinueOffer │
                             │                 │ (Wait/Timeout) │
                             │                 └─────┬──────────┘
                             │                       │
                             │      OnContinueAccept │
                             │                       │
                             └───────────┬───────────┘
                                         │
                                    ┌────▼────────┐
                                    │  Results    │
                                    │  (screen)   │
                                    └────┬────────┘
                                         │
                                         │ ResultsAcknowledged
                                    ┌────▼────────┐
                                    │  Home       │
                                    └─────────────┘
```

**UI screens** (Character Select, Shop, Missions, Settings, Event, Leaderboards) are **not** flow states — they are navigation inside `Home`.

---

## Per-frame execution order (§4.12 RunController)

```
RunController.Tick(dt)
  │
  ├─ Input.Update()                      → consume buffered intents
  ├─ PlayerMotor.Tick(dt)                → lanes, jump, roll, speed
  ├─ TrackStreamer.Tick()                → ensure coverage, recycle
  ├─ PhysicsUpdateSteps()                ├─ ContactSensor scan
  │                                      └─ Support surfaces → motor
  ├─ ChaseSystem.Tick(dt)                → proximity, speed
  ├─ PowerUpSystem.Tick(dt)              → duration timers
  ├─ CollectibleField.Tick(dt)           → magnet attraction
  ├─ CollisionResolver.Resolve()         → stumble/shield/crash
  ├─ ScoreCalculator.OnTick()            → distance += speed*dt, combo tick
  ├─ AudioService.OnTick(speed)          → music intensity
  │
  └─ if Crashed:
       ├─ FreezeTime = 0.3s
       ├─ Publish CrashEvent(cause)
       └─ GameFlow → ContinueOffer
```

**Key contract:** No `Update` exists in gameplay systems. The controller owns the tick order. This keeps everything testable and deterministic.

---

## Event-driven communication (§4.0 IEventBus)

**Events are domain concepts, not technical signals.**

```csharp
// Published by gameplay, consumed by UI/Analytics/Audio
struct RunStartedEvent : IGameEvent { RunStartContext ctx; }
struct RunEndedEvent : IGameEvent { RunSummary summary; }
struct CrashEvent : IGameEvent { CrashCause cause; float distance; }
struct ContinueRequestedEvent : IGameEvent { }
struct PowerUpActivatedEvent : IGameEvent { StableId powerUpId; }
struct CollectiblePickedEvent : IGameEvent { StableId id; int count; }
struct PlayerLaneChangedEvent : IGameEvent { int from; int to; }
```

**Rule:** Systems never reach across module boundaries. They publish events; other systems subscribe and decide what to do.

**Example:** Gameplay has no idea IAP exists. When a continue is paid for, `Economy` publishes `PurchaseCompletedEvent`, and `Gameplay` subscribes to it to unlock continues.

---

## Data-driven content schema (§5 in TECH_DOC)

Every content type is a `ScriptableObject` with validation rules:

| Type | Key fields | Validation |
|---|---|---|
| `WorldDefinition` | id, name, chunks filter, difficulty curve | id is unique, curve is 0..1 |
| `ChunkDefinition` | id, length, entry/exit lanes, obstacles, collectibles, spawns | cannot dead-end, obstacles fit in trigger |
| `ObstacleDefinition` | id, type, dimensions, collision height, clearance | clearance ≥ player height, dimensions sensible |
| `PowerUpDefinition` | id, duration, upgrade levels, channel contributions | channel sum ≤ 1.0 (capped) |
| `CharacterDefinition` | id, name, perk, unlock cost, level table | perk implements `ICharacterPerk` |
| `CollectibleDefinition` | id, pattern, density, physics | pattern is registered, density in range |

**Key design:** To add a new obstacle type, you register one new `ObstacleBehaviour` class (implementing `IObstacleBehaviour`), then author `ObstacleDefinition` assets. No systems need editing.

---

## Pooling contract (§4.6 & ADR-0014)

```csharp
// Everything spawned during a run comes from a pool
// Gameplay never calls Instantiate/Destroy per frame

interface IPoolRegistry {
    bool TryGetPool(string key, out IObjectPool<PooledEntity> pool);
}

interface IObjectPool<T> {
    T Get();                    // O(1), zero allocation
    void Release(T instance);   // O(1), clears state
    void Prewarm(int count);    // Boot-time only
}

interface IPoolable {
    void OnSpawned();           // Called after Get()
    void OnDespawned();         // Called after Release()
}
```

**Consequence:** A 60-second soak at 60 FPS produces **0 B/frame** GC allocations. Measured and verified in PlayMode tests.

---

## Input buffering & intent pipeline

```
Device input (touch/keyboard)
    │
    ├─ TouchInputSource.OnInput()       → detect swipe/tap
    ├─ KeyboardInputSource.OnInput()    → simulate swipes in editor
    │
    └─ InputCommandBuffer
        ├─ Push(intent)                 → Ring buffer, depth capped
        ├─ Expiry check (window age)    → Stale intents drop
        └─ TryConsume()                 → FIFO, only newest survives if oversupply
            │
            └─ PlayerMotor
                ├─ RequestLaneChange()
                ├─ RequestJump()
                ├─ RequestRoll()
                └─ RunController resolves locks (jump-lock after landing, roll-lock mid-roll)
```

**Buffering prevents:** a swipe issued before a lane lock becomes legal after the lock ends (player perception is input was delayed, not dropped).

---

## Floating origin system (§4.6 & ADR-0014)

```
Problem: Player distance can reach billions of metres in an endless run.
         Float precision loses cm-level accuracy, physics breaks.

Solution: Rebasing, not restarting.

┌─────────────────────────────────────────┐
│ Origin shift window (2048 m default)    │
│                                         │
│ ┌──────────┬──────────┬──────────┐      │
│ │ Behind   │ Current  │ Ahead    │      │
│ │ Chunks   │ Chunk    │ Chunks   │      │
│ │ (recycle)│ (player) │ (spawn)  │      │
│ └──────────┴──────────┴──────────┘      │
└─────────────────────────────────────────┘
  DistanceRun: 500km (scalar, never resets)
  OriginOffset: last rebasing point (metres)
  LocalZ = DistanceRun - OriginOffset (always 0..threshold)
```

When player crosses threshold:
1. All world objects shift back (new LocalZ = old LocalZ - shift amount)
2. Chaser, camera, particles follow
3. `DistanceRun` stays a scalar (never resets), so scoring is continuous
4. Physics, AI, audio all use `LocalZ`, so they never see the rebasing

**Verification:** M1 PlayMode test confirms shift is invisible; chaser and camera track correctly.

---

## Save system schema (§8 in TECH_DOC)

```json
{
  "schema_version": 1,
  "player": {
    "profile_id": "player_uuid",
    "last_save": "2026-12-29T14:30:00Z",
    "highest_score": 42500,
    "lifetime_distance_m": 128000
  },
  "wallet": {
    "coins": 1250,
    "keys": 3,
    "premium": 0
  },
  "progression": {
    "characters_owned": ["char_courier_base"],
    "outfits_owned": [],
    "current_character": "char_courier_base",
    "level": 1
  },
  "power_ups": {
    "jetpack": { "level": 0, "unlock_cost": 500 },
    "magnet": { "level": 1, "unlock_cost": 300 }
  },
  "meta": {
    "missions": [ { "id": "mission_123", "progress": 45 } ],
    "daily_login_streak": 2,
    "last_login": "2026-12-29"
  }
}
```

**Versioning:** Schema increments → migration step runs before boot. M3 ships the first real migration.

---

## Extension points (§15 in TECH_DOC)

New features are added via these interfaces **without editing existing code:**

| Interface | Namespace | Used for | Example |
|---|---|---|---|
| `IChunkEligibilityRule` | Track | Filter chunks by constraint | "skip if too recent" |
| `IChunkSelectionWeight` | Track | Weight chunk by factor | "prefer difficult chunks" |
| `IObstacleBehaviour` | Gameplay | Obstacle type | "moving train behavior" |
| `IPowerUpEffect` | Gameplay | Power-up mechanic | "jetpack thrust" |
| `IJumpModifier` | Gameplay | Jump height factor | "super sneakers +20%" |
| `ISpeedModifier` | Gameplay | Speed multiplier | "jetpack +5 m/s" |
| `IMissionEvaluator` | Meta | Mission progress | "collect 100 coins" |
| `ICharacterPerk` | Meta | Character ability | "courier speed +5%" |
| `IBootstrapStep` | Bootstrap | Init sequence | "load Firebase" |
| `IGameFlowStateHandler` | Bootstrap | Flow state behavior | "on Home enter, load character list" |

**Pattern:** To add feature X, implement the interface, register it in data, wire in Bootstrap. No existing code edits.

---

## Testing strategy

| Layer | Type | Count | Coverage |
|---|---|---|---|
| **Core** | EditMode | 50 | event bus, RNG, clock, container, state machine |
| **Data** | EditMode | 30 | schemas, validation, catalog consistency |
| **Track** | EditMode | 25 | generator, eligibility rules, determinism, origin math |
| **Gameplay** | EditMode | 40 | motor, collision, scoring, power-ups, stumble |
| **Economy** | EditMode | 29 | wallet, rewards, escalating cost, mystery boxes |
| **Gameplay** | PlayMode | 30 | run loop, power-up lifetime, pooling, GC (soak) |
| **Gameplay** | PlayMode | 10 | crash/continue/results flow |
| **UI** | PlayMode | 10 | (M3: screen lifecycle, safe-area) |
| **Cloud** | PlayMode | 1 | (M5: conflict resolution) |

**Verification:** 174 EditMode + 51 PlayMode test cases passing, 0 B/frame soak.

---

## Performance budgets (§11 in TECH_DOC)

| Metric | Target | Verification |
|---|---|---|
| Frame time (60 FPS target) | ≤ 16.67 ms | Profiler on device, mid-range |
| Frame time (30 FPS fallback) | ≤ 33.33 ms | Profiler on low-end device |
| GC allocations/frame (run) | 0 B | PlayMode profiler, measured 0 B worst-case |
| Peak memory | ≤ 1.2 GB | Memory profiler during 60 s soak |
| APK base size | ≤ 150 MB | Build output check, rest via Addressables |
| Addressables initial load | ≤ 100 MB | First-run on 3G network |

---

## Release checklist (§12.3 in TECH_DOC)

**Before shipping to Play Store:**

- [ ] 0 EditMode test failures
- [ ] 0 PlayMode test failures
- [ ] 0 catalog validation errors
- [ ] Device profiling: 60 FPS on mid-range (4GB), 30 FPS on low-end
- [ ] Crash-free session rate ≥ 99.5% (from analytics)
- [ ] Remote Config rollout canary (10% of users, 48 h)
- [ ] Play Console: listing complete, icons, screenshots, privacy policy
- [ ] Data safety form filled + verified
- [ ] Symbols uploaded to Crashlytics
- [ ] Signing key in CI secrets (not committed)

---

**For full details, see TECH_DOC.md. For phase deliverables, see PRODUCTION_HANDOFF.md.**


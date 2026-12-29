# SKYRIFT PRODUCTION HANDOFF

**Version:** 1.0  
**Last Updated:** 2026-12-29  
**Purpose:** Agent-to-agent project handoff during development. Contains current state, phase-wise tasks, verification gates, and decision checkpoints for seamless agent switching.

---

## TABLE OF CONTENTS

1. [Quick Start](#quick-start-first-read-this)
2. [Current Project State](#current-project-state)
3. [Phase-Wise Breakdown](#phase-wise-breakdown)
4. [Environment & Setup](#environment--setup)
5. [Build & Test Commands](#build--test-commands)
6. [Known Issues & Workarounds](#known-issues--workarounds)
7. [Decision Checkpoints](#decision-checkpoints)
8. [Git Workflow](#git-workflow)

---

## QUICK START (First read this)

### For a new agent taking over

1. **Read these files in order:**
   - This file (you are here)
   - `TECH_DOC.md` (architecture contracts — **binding**)
   - `CHANGELOG.md` (what was built, verified results)
   - `ROADMAP.md` (what's next)
   - `Docs/Decisions/` (ADRs explaining why things are designed this way)

2. **Environment check:**
   ```bash
   cd /Users/prajwalkhodake/Documents/Qoder/2026-10-31/cdadc27a/Suffer-board-android-game
   git log --oneline -5
   git status  # should be clean
   ```

3. **Verify the state:**
   ```bash
   # Open in Unity 2022.3.62f1
   # In editor, run: Tools > Skyrift > Validate Catalog
   # Expected: 0 errors, 1 expected warning (obs_full_blocker is a deliberate full blocker)
   ```

4. **Run tests (EditMode gate is mandatory on every commit):**
   ```bash
   unity -runTests Assets/_Project/Scripts/Tests/EditMode -testResults - -logFile -
   # Expected: 174/174 passed (or the number in CHANGELOG.md current state)
   ```

5. **If you are switching agents mid-phase:**
   - Check `[Unreleased]` section in `CHANGELOG.md` for any in-progress work
   - Check git for recent commits and uncommitted changes: `git diff HEAD`
   - If there are uncommitted changes, stash or commit them before proceeding

---

## CURRENT PROJECT STATE

### As of 2026-12-29

| Item | Status | Evidence |
|---|---|---|
| **Milestone M1** (core runner) | ✅ Verified | CHANGELOG.md §[0.1.0] M1 verification; 140 EditMode, 38 PlayMode, 0 B/frame soak |
| **Milestone M2** (collectibles, power-ups, scoring, crash/continue) | ✅ Verified | CHANGELOG.md §[0.2.0]; 174 EditMode, 51 PlayMode, 0 B/frame soak |
| **Milestone M3** (UI, meta, save) | ⏳ In progress | ROADMAP.md indicates `[ ]` not started — ready for next agent |
| **Compiler status** | ✅ Clean | 0 errors after fixes in commit `0fd72c0` |
| **Last git commit** | `0fd72c0` | "fix: resolve 12 Editor and EditMode test compilation errors" |
| **Build version** | 0.2.0 | `Assets/_Project/Settings/Catalogs/CatalogManifest.asset` → `bundleVersionCode` = 2 |

### Project metrics

- **Lines of code (non-test, non-editor):** ~15,000
- **Test coverage:** 174 EditMode + 51 PlayMode test cases
- **Asset count:** 8 chunks, 6 obstacles, 13 collectible kinds, 6 power-ups, 1 world, 1 chaser design
- **Addressables groups:** 11 (boot required, ui_core, characters_base, world_<id>, audio_base, etc.)
- **Remote Config keys:** 0 (defer to M5)
- **Localized languages:** English only (M6)

### Authored content (ready to test)

```
Assets/_Project/Data/
├── Worlds/        1 (vertical_city)
├── Chunks/        8 (mixed_run, train_yard, sweep_cross, 5 more)
├── Obstacles/     6 (barrier_low, barrier_high, full_blocker, train, ramp, rooftop)
├── Collectibles/  13 (coin, key, mystery_box, cluster, zigzag, arc, over_obstacle, line, 5 event types)
├── PowerUps/      6 (jetpack, magnet, 2x_multiplier, super_sneakers, shield, hoverboard)
├── RewardTables/  mystery_box_common, mystery_box_rare, power_up_chest
└── Balance/       All tweakable from one `BalanceConfig` ScriptableObject
```

### Architecture health check

- ✅ All 15 assemblies compile cleanly
- ✅ No forbidden assembly references (DAG enforced by asmdef)
- ✅ No runtime reflection in Gameplay loop
- ✅ No GC allocations per frame (verified by PlayMode soak)
- ✅ Floating origin working (chunks shift invisibly through run)
- ✅ Pooling zero-alloc verified (M1 soak 0 B/frame worst-case)

---

## PHASE-WISE BREAKDOWN

### Phase M1: Core Runner (COMPLETED 2026-12-26)

**What was built:**
- Core primitives (event bus, service container, state machine, pooling, RNG, clock)
- 3-lane player motor with jump/roll and smooth lane interpolation
- Procedural track generation with difficulty-aware chunk selection
- 6 obstacle types with collision/stumble system
- Chaser system (follows player, falls back over time)
- Floating-origin system (prevents float precision loss)
- Dev-only debug HUD overlay
- 140 EditMode + 38 PlayMode tests

**How to verify M1:**
```bash
# In Unity, run:
Tools > Skyrift > Validate Catalog
# Expected: 0 errors, 1 expected warning

# Then: Run → PlayMode → open Console, play for 60 seconds
# Expected: no GC spikes, chaser visible, speed increases gradually, track scrolls invisibly through origin shifts
```

**Known M1 gaps (intentional, deferred):**
- No real UI (only debug IMGUI overlay)
- No IAP/ads/analytics/cloud (stubbed, M5)
- No animations (greybox visuals only)
- Addressables is local asset paths only, not actual groups (M3)
- Save system is in-memory only (M3)

---

### Phase M2: Collectibles, Power-ups, Scoring, Crash/Continue (COMPLETED 2026-12-29)

**What was built:**
- 13 collectible kinds with 12 spatial patterns (line, arc, over_obstacle, cluster, etc.)
- Coin magnet and pickup physics
- Letter-word event system (collect letters to form words, bonus rewards)
- 6 power-ups with upgrade levels and stacking rules
- Crash freeze → continue offer flow
- Wallet + ledger (track coins/keys earned and spent)
- Escalating continue cost (keys or rewarded ad)
- Score multiplier from active power-ups and combos
- 174 EditMode + 51 PlayMode tests

**How to verify M2:**
```bash
# In Unity, run:
Tools > Skyrift > Validate Catalog
# Expected: 0 errors, 1 expected warning

# PlayMode → Hit obstacle to crash → "Continue?" screen should show
# Expected: continue button disabled (needs keys/ad in future); results screen after timeout
```

**Known M2 gaps (intentional, deferred):**
- Continue via IAP not wired (M5)
- Rewarded ad integration not wired (M5)
- Shop UI doesn't exist (M3)
- Event rewards table no special handling (M4)
- Achievements not tracked (M4)

---

### Phase M3: UI, Meta, Save (NEXT PHASE — Ready to start)

**What needs to be built:**

1. **UI Navigation & Screens**
   - `IUINavigator` interface (show/hide/close screens, get current screen)
   - Screen prefabs (all Addressable, instantiated under `UIRoot/ScreenHost`):
     - Splash (3 s fade-in logo)
     - Loading (progress bar)
     - Home (character select, shop, missions, settings, play button)
     - Character Select (grid, owned/locked, preview)
     - Shop (coins/keys, premium IAP packs, daily deals)
     - Missions (3 active + set completion bonus)
     - Settings (volume, graphics, language, privacy, restore purchases)
     - Pause (resume, settings, quit)
     - Continue (countdown, keys needed, watch ad, quit)
     - Results (score, earned coins/keys, highest combo, next button)
     - Daily Reward (spin wheel, claim, login streak)
     - Events (rotating seasonal world, event reward table, event-specific collectibles)
     - Leaderboards (top 10, friend scores — requires M5 Play Games)

2. **Safe-area handling**
   - `SafeAreaFitter` component that reanchors UI for notches
   - 16:9 to 21:9 aspect ratio support
   - Portrait orientation locked in ProjectSettings

3. **Localization**
   - StringTable (Localization package) for English base
   - Pseudo-locale test (all strings → `[EN]Text[EN]`, detects untranslated)
   - Per-locale TMP font assets

4. **Meta Progression**
   - Characters: `CharacterDefinition` with perk + level table
   - Outfits: skins per character
   - Boards: hoverboard skins
   - Trails: visual effects trails
   - Ownership tracking in save (which characters/outfits player owns)
   - Level-up cost curve

5. **Save System**
   - Encrypted local save + atomic write (§8 in TECH_DOC.md)
   - Save schema versioning + migration logic
   - Cloud save conflict resolution (M5)
   - Fixtures for schema migrations

**Decision checkpoint for M3:**

Before starting M3, confirm:
- [ ] UI framework choice: TextMeshPro + hand-wired Canvas, or Odin, or other?
- [ ] Save encryption choice: AES-256, or simpler XOR for prototype?
- [ ] Character/outfit unlock mechanism: coins only, keys only, event-exclusive?
- [ ] How many characters in the launch set? (affects art/audio scope)

**Expected test results after M3:**
- 50-70 additional EditMode cases (save migrations, screen navigation, character unlock rules)
- 20-30 PlayMode cases (screen lifecycle, safe-area on different aspect ratios)
- Zero GC allocations in UI frame loop

---

### Phase M4: Missions, Events, Daily Rewards, Achievements (Deferred)

**What needs to be built:**
- Mission system: 3 active missions per session, sets that increase score multiplier
- Daily login streak + daily challenges
- Mystery box reward tables with pity (guaranteed reward after N spins)
- Seasonal events/worlds, downloadable content packs
- Achievement binding to domain events

**Will be gated by:**
- M3 completion (UI for missions/events/daily)
- Remote Config registry (M5) for event schedule

---

### Phase M5: Services (Ads, IAP, Analytics, Cloud, Play Games) (Deferred)

**What needs to be built:**
- Firebase integration (Analytics, Crashlytics, Remote Config, Auth, Firestore)
- AdMob + UMP consent flow + interstitial/rewarded ad logic
- Unity IAP + Google Play Billing, purchase verification
- Google Play Games: sign-in, leaderboards, achievements
- Mock adapters for all services (required for EditMode to work)
- Link.xml for reflection-reached types (SDKs)

**Will be gated by:**
- M3 completion (screens that use these services)
- Consent flow decision (GDPR/child-safe config)

---

### Phase M6: Polish (Audio, VFX, Localization, Performance, Tests) (Deferred)

**What needs to be built:**
- Adaptive music (layers intensify with player speed)
- 3D spatial audio for obstacles, collectibles
- VFX: coin pickup, power-up activation, crash, speed lines
- Camera feel: shake, FOV changes, smooth follow
- 5 languages (pseudo + 4 real locales)
- Accessibility: colorblind palettes, haptics, reduced motion
- Performance optimization pass for low-end devices

**Will be gated by:**
- M5 completion (all systems known to test)

---

### Phase M7: Release (Deferred)

**What needs to be done:**
- Build AAB, Play Asset Delivery configuration
- Upload symbols to Crashlytics
- Google Play Console listing (description, screenshots, video)
- Data safety form
- Testing on real devices (API 26, mid-range RAM)
- Play Store release checklist (§12.3 in TECH_DOC.md)

**Will be gated by:**
- M6 completion (all polish done)
- Device testing pass

---

## ENVIRONMENT & SETUP

### Required software

| Item | Version | Why |
|---|---|---|
| Unity | 2022.3 LTS | Pinned in TECH_DOC.md §2.1; active through ~2027 |
| Android SDK | API 26+ | Min API for Play Store; build targets latest |
| IL2CPP backend | arm64-v8a only | Required for 64-bit Play Store + size budget |
| Git | latest | Repo is clean; commits must pass EditMode gate |
| Xcode (macOS only) | 14+ | Apple's Java/LLVM tools needed for IL2CPP link stage |

### Project folder structure

```
<repo>/
├── TECH_DOC.md              ← Architecture contract (read first, binding)
├── CHANGELOG.md             ← What changed per version
├── ROADMAP.md               ← What's in flight
├── PRODUCTION_HANDOFF.md    ← This file
├── README.md                ← Setup instructions
├── Docs/
│   ├── Decisions/           ← ADR files explaining "why" decisions
│   ├── Art/                 ← Asset inventory (not in git)
│   ├── Audio/               ← Audio design (not in git)
│   └── Playbooks/           ← Step-by-step checklists (add character, add power-up, etc.)
├── Assets/_Project/
│   ├── Scripts/             ← 15 assemblies, one folder per assembly
│   ├── Data/                ← All content: worlds, chunks, obstacles, characters, etc.
│   ├── Prefabs/             ← Reusable prefab pieces (player, chaser, chunks, UI)
│   ├── Scenes/              ← Boot.unity (bootstrap), Main.unity (gameplay + UI)
│   ├── Settings/            ← URP, Quality, Input, Addressables, Audio mixers
│   ├── Art/                 ← Models, materials, textures (placeholder set)
│   ├── Audio/               ← Music, SFX, mixers (placeholder set)
│   └── Localization/        ← String tables, fonts per locale
└── Packages/                ← manifest.json (pinned versions)
```

### First-time setup

```bash
# Clone and open
git clone <repo-url>
cd Suffer-board-android-game
open -a "Unity" Assets/

# In editor, run setup tool
Tools > Skyrift > Build M1 Greybox
# This generates: URP assets, materials, prefabs, catalogs, scenes

# Validate
Tools > Skyrift > Validate Catalog
# Expected: 0 errors, 1 expected warning

# Run tests
Window > General > Test Runner > EditMode > Run all
# Expected: 174/174 passed (or current milestone number)
```

---

## BUILD & TEST COMMANDS

### EditMode tests (gate: required on every commit)

```bash
cd <repo>
unity -projectPath . \
  -runTests Assets/_Project/Scripts/Tests/EditMode \
  -testResults - \
  -logFile - \
  --automated-tests-channel editmode

# Expected: X/X tests passed (X = current test count in CHANGELOG.md)
# Failure = do not commit
```

### PlayMode tests (gate: required after any Gameplay/Track/Economy changes)

```bash
unity -projectPath . \
  -runTests Assets/_Project/Scripts/Tests/PlayMode \
  -testResults - \
  -logFile - \
  --automated-tests-channel playmode

# Expected: Y/Y tests passed (Y = current PlayMode count)
# If flaky (crashed on natural stumble), re-run once — if it passes again, it's environmental
```

### Local validation (before pushing)

```bash
# 1. Compile check
# In Editor: File > Build Settings > Build (don't actually build, just compile check)
# Or run: Unity > Tools > Skyrift > Step 2 (Build URP assets, etc.)

# 2. Catalog validation
# In Editor: Tools > Skyrift > Validate Catalog
# Expected: 0 errors, 1 expected warning

# 3. Run editor tests
# Window > Test Runner > EditMode > Run all

# 4. Check git status
git status
# Should be clean or only have intentional changes

# 5. If you modified TECH_DOC.md, did you add a row to §16 Doc revision log? YES → commit; NO → add row first
```

### Device build (M7 gate, deferred)

```bash
# Build Android AAB (requires Android SDK, IL2CPP, arm64-v8a)
# In Editor: File > Build Settings > Build

# Or via command line:
unity -projectPath . \
  -buildTarget Android \
  -logFile - \
  -quit \
  -executeMethod BuildScript.BuildAndroid

# Output: Builds/app-release.aab
```

---

## KNOWN ISSUES & WORKAROUNDS

### Issue: EditMode test fails with "NullReferenceException in EventBus.Publish"

**Cause:** A test created an event but didn't unsubscribe; next test adds a handler to a stale channel.  
**Fix:** Call `_bus.Clear()` in `[TearDown]` or use isolated `EventBus` instances per test.

### Issue: PlayMode test crashes unexpectedly with "Chaser fell off world"

**Cause:** Natural spawn position put the chaser outside the bounds — extremely rare, non-deterministic.  
**Fix:** Re-run the test; if it passes, it was environmental. If it fails again, check chaser spawn anchor.

### Issue: "Addressables are not loaded, GroupDefinition is null"

**Cause:** M3 work deferred Addressables integration. Local catalog uses asset paths, not groups yet.  
**Fix:** This is expected until M3. Don't try to build AAB yet; content is local-only by design.

### Issue: Audio plays but SFX are 2D and don't feel immersive

**Cause:** M1 intentionally defers 3D spatial audio; `RunSfxRouter` has `spatialBlend = 0`.  
**Fix:** This is deferred to M6. Set placeholders; replace during polish phase.

### Issue: Player rig doesn't animate (looks like T-pose floating)

**Cause:** `PlayerAnimationDriver` is deferred to M6; `GreyboxPlayerVisual` is static.  
**Fix:** This is intentional. Animation is polish, not core runner. Test without it.

### Issue: "Save is in-memory only; it doesn't persist across app closes"

**Cause:** M3 deferred local save + encryption. `SaveService` is a stub.  
**Fix:** This is expected. Use `--nographics` editor tests if you need persistent test data.

---

## DECISION CHECKPOINTS

### Before starting M3

**Question 1: UI Framework**
- Option A: TextMeshPro + hand-wired Canvas (current, no extra dependencies)
- Option B: Odin Inspector (commercial, visual)
- Option C: Other?

**Decision required:** Which? Recommend **Option A** (constraints are minimal, we avoid new dependencies per §2.2).

**Question 2: Save Encryption**
- Option A: AES-256 (robust, requires System.Security.Cryptography)
- Option B: XOR + hash check (simple, prototype-only)
- Option C: Plaintext (no security, dev/test only)

**Decision required:** Which? Recommend **Option A** for production intent; Option B acceptable for internal testing.

**Question 3: Character unlock mechanism at launch**
- Option A: 3 characters, 1 starter (coins only)
- Option B: 5 characters, 1 starter (coins/keys mixed)
- Option C: 10+ characters (scope explosion, defer some to M4)

**Decision required:** How many characters? Recommend **Option A** (testable, can expand in M4).

**Question 4: Addressables grouping strategy**
- Option A: One group per content type (characters_base, worlds_core, ui_core, etc.)
- Option B: One group per world (world_city, world_desert, etc.)
- Option C: Hybrid (core always, worlds lazy-load)

**Decision required:** Which? Recommend **Option C** (balanced download + startup time).

### Before starting M5

**Question 1: Firebase account & credentials**
- Need Firebase project created + JSON credentials in CI secrets (never committed)
- Decide: Dev/QA/Prod Firebase projects, or one shared?

**Question 2: AdMob app ID**
- Need AdMob account + app registered
- Ad units defined (banner, interstitial, rewarded)
- Test device IDs for local testing

**Question 3: Google Play Games project**
- Play Games console app setup
- Leaderboard and achievement IDs defined
- Test account(s) for staging

---

## GIT WORKFLOW

### Commit discipline

**Every commit must:**
1. Pass `EditMode` tests: `Tools > Skyrift > Validate Catalog` + all EditMode pass
2. Have clear, imperative message: `"fix: resolve compile errors"` or `"feat: add jetpack power-up"`
3. Not modify `TECH_DOC.md` unless a contract changes (then add a §16 row)
4. Have a corresponding `CHANGELOG.md` entry in `[Unreleased]` section

**Example workflow:**
```bash
# Make changes
git add <files>

# In editor, verify
Tools > Skyrift > Validate Catalog  # 0 errors
Window > Test Runner > EditMode > Run all  # all passed

# Commit
git commit -m "fix: add missing using directives for AudioVoice

- Add using UnityEngine.Audio for AudioMixerGroup
- Add using Skyrift.Core.Pooling for IPoolRegistry

Fixes: EditMode compile errors in Gameplay assembly"

# Push to new branch (never main directly)
git push -u origin fix/audio-directives

# Open PR, link to CHANGELOG.md rows
```

### Branch naming

| Type | Pattern | Example |
|---|---|---|
| Feature | `feat/<short-desc>` | `feat/character-select-screen` |
| Fix | `fix/<short-desc>` | `fix/audio-directives` |
| Refactor | `refactor/<scope>` | `refactor/economy-service` |
| Docs | `docs/<section>` | `docs/m3-playbook` |

### PR checklist

Before requesting review:
- [ ] All changes committed (no uncommitted files)
- [ ] EditMode tests all pass
- [ ] PlayMode tests all pass (if touched Gameplay/Track)
- [ ] CHANGELOG.md updated under `[Unreleased]` with milestone and feature
- [ ] TECH_DOC.md NOT edited unless a contract changed (and §16 row added if it did)
- [ ] No new assembly references added (checked against TECH_DOC.md §3.3 DAG)
- [ ] Code review: at least one approval before merge

---

## HANDOFF CHECKLIST FOR NEXT AGENT

**Before taking over, verify:**

- [ ] Read TECH_DOC.md end-to-end
- [ ] Read CHANGELOG.md current-state section
- [ ] Read ROADMAP.md next-phase section
- [ ] `git status` is clean (no uncommitted files)
- [ ] Latest commit passes EditMode tests
- [ ] `Tools > Skyrift > Validate Catalog` shows 0 errors
- [ ] You understand which phase you are working on (M1-M7) and what the phase deliverables are
- [ ] You've reviewed the Decision Checkpoints for your phase and confirmed with product owner

**Once verified, you are ready to implement the next phase.**

---

## APPENDIX: Common Commands

### Quick reference

```bash
# View latest commits
git log --oneline -10

# See what changed since last commit
git diff HEAD

# Stash uncommitted changes
git stash

# View current test count
grep -i "passed\|failed" CHANGELOG.md | head -5

# Open TECH_DOC in editor
open TECH_DOC.md

# Check assembly references
grep -r "Assembly-CSharp" Assets/_Project/Scripts/**/*.asmdef

# Run only one test fixture
unity -projectPath . \
  -runTests Assets/_Project/Scripts/Tests/EditMode/CoreContractTests.cs \
  -testResults - -logFile -
```

### When you need help

1. **Code question?** Search `TECH_DOC.md` for the system name (§4). Read the contract, the extension point, and the ADR.
2. **Unclear requirement?** Check `ROADMAP.md` for the phase, then see the phase section in this file.
3. **Why is it built this way?** Check `Docs/Decisions/ADR-XXXX-*.md` for the architecture decision.
4. **Test failure?** See [Known Issues](#known-issues--workarounds). If not listed, check the fixture source code comments (they explain the contract being tested).
5. **Art/audio missing?** Expected — M1/M2 ship placeholders. See `Assets/_Project/Art/` and `Assets/_Project/Audio/` inventory files (in `Docs/`).

---

**End of PRODUCTION_HANDOFF.md**

This document is maintained alongside TECH_DOC.md. Updates go to `[Unreleased]` in CHANGELOG.md, never back-edited into this file.


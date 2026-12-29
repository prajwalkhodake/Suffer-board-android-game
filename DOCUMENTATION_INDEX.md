# SKYRIFT DOCUMENTATION INDEX

**Master guide to all project documentation. Start here.**

---

## For different audiences

### "I'm new, where do I start?"

1. **This file** (you are here) — navigation guide
2. **[README.md](README.md)** — 5-minute overview, setup steps
3. **[PRODUCTION_HANDOFF.md](PRODUCTION_HANDOFF.md)** — current state, phase breakdown, decision checkpoints
4. **[ARCHITECTURE_QUICK_REF.md](ARCHITECTURE_QUICK_REF.md)** — visual systems at a glance (15 min read)
5. **[TECH_DOC.md](TECH_DOC.md)** — full architecture contracts (reference, not cover-to-cover on first read)

Then: open the project in Unity 2022.3, run `Tools > Skyrift > Validate Catalog`, run EditMode tests.

### "I need to fix a bug / implement a feature"

1. **[TECH_DOC.md](TECH_DOC.md)** § your system (e.g., §4.4 for player motor, §4.6 for track generation)
2. **[Docs/Decisions/](Docs/Decisions/)** — find the ADR that explains why the system is designed this way
3. **[ARCHITECTURE_QUICK_REF.md](ARCHITECTURE_QUICK_REF.md)** § extension points — does your feature fit an existing extension point?
4. Code comments in the system itself — the contract and its examples
5. The relevant test file (e.g., `TrackRuleTests.cs` for generator rules) — tests are executable specs

### "I'm taking over from another agent in phase M3 / M4 / M5"

1. **[PRODUCTION_HANDOFF.md](PRODUCTION_HANDOFF.md)** § your phase — what was built, what's next, decision checkpoints
2. **[CHANGELOG.md](CHANGELOG.md)** — what changed and when
3. **[ROADMAP.md](ROADMAP.md)** — which phase is blocked/in-progress/ready
4. **[Docs/Decisions/](Docs/Decisions/)** — recent ADRs for context on recent decisions
5. Run the handoff checklist in **[PRODUCTION_HANDOFF.md](PRODUCTION_HANDOFF.md)** § handoff checklist

### "The build is broken, where do I look?"

1. **[PRODUCTION_HANDOFF.md](PRODUCTION_HANDOFF.md)** § known issues & workarounds — your issue might be listed
2. **[TECH_DOC.md](TECH_DOC.md)** § assembly map (§3) — verify assembly references follow the DAG
3. Console output from `Tools > Skyrift > Validate Catalog` — most content errors are caught here
4. **[CHANGELOG.md](CHANGELOG.md)** — did a recent commit break something? See the git log
5. The `.meta` files in git — sometimes asset/settings got corrupted in the editor

### "I want to add a new character / power-up / world / mission type"

1. **[TECH_DOC.md](TECH_DOC.md)** § how-to playbooks (§7) — step-by-step checklist for your feature
2. Look at an existing example (e.g., existing character, existing power-up) as a template
3. Create the data asset following the schema in **[TECH_DOC.md](TECH_DOC.md)** § data schemas (§5)
4. Register it in the appropriate catalog (characters, power-ups, etc.)
5. Run `Tools > Skyrift > Validate Catalog` to verify

---

## Documentation map

| Document | Purpose | Audience | Update frequency |
|---|---|---|---|
| **README.md** | Setup instructions, project overview | Everyone | Per-release |
| **TECH_DOC.md** | Architecture contracts, system descriptions, schemas, extension points | Engineers, tech leads | Only on contract changes (rare) |
| **CHANGELOG.md** | What changed per version, verification results | Everyone | Per-milestone |
| **ROADMAP.md** | What's in progress, upcoming phases, blockers | PMs, tech leads, engineers | Per-status update |
| **PRODUCTION_HANDOFF.md** | Phase breakdown, current state, decision checkpoints, build commands | Agents, engineers | Per-handoff |
| **ARCHITECTURE_QUICK_REF.md** | Visual system diagrams, dependency graphs, extension points | Engineers (quick reference) | On major architecture changes |
| **DOCUMENTATION_INDEX.md** | This file — navigation | Everyone | As documentation evolves |

---

## Decisions & reasoning

All "why" decisions are recorded in **[Docs/Decisions/](Docs/Decisions/)** as Architecture Decision Records (ADRs).

| ADR | Title | Status | Applies to |
|---|---|---|---|
| ADR-0005 | Determinism via seeded RNG with named forks | Adopted | Track generation, replay, testing |
| ADR-0006 | Event bus for cross-module communication | Adopted | All systems |
| ADR-0007 | Incremental GC + zero allocations in gameplay loop | Adopted | Performance, pooling |
| ADR-0012 | Addressables abstraction via `ICatalogSource` | Adopted | Content loading, M3 switch |
| ADR-0013 | Contract-unit files (small, focused test files) | Adopted | Test organization |
| ADR-0014 | Floating origin via distance scalar + local Z rebasing | Adopted | Precision, performance |
| ADR-0015 | Support-surface seam between physics and motor | Adopted | Locomotion, rooftop landing |

**To understand a design choice, read the relevant ADR.** To propose a change to a contract, write a new ADR and get approval before coding.

---

## Verification gates

| Gate | Command | Expected result | When to run |
|---|---|---|---|
| **Compile** | `Tools > Skyrift > Validate Catalog` in editor | 0 errors, 1 expected warning | Before every commit |
| **EditMode tests** | `Window > Test Runner > EditMode > Run all` | 174/174 passed (or current count) | Before every commit (required) |
| **PlayMode tests** | `Window > Test Runner > PlayMode > Run all` | 51/51 passed (or current count) | After Gameplay/Track changes |
| **GC soak** | PlayMode `GreyboxRunLoopTests`, check profiler | 0 B/frame worst-case | After performance changes |
| **Catalog content** | Art/Audio inventories match references | All content is authored | Per-milestone |
| **Device profiling** | Build AAB, run on real device | 60 FPS mid-range, 30 FPS low-end | M7 (pre-release) |

---

## Project metrics (as of latest milestone)

| Metric | Value | Target |
|---|---|---|
| Test coverage (EditMode + PlayMode) | 174 + 51 = 225 cases | ≥ 150 cases per milestone |
| GC allocations/frame (soak) | 0 B worst-case | 0 B (zero-alloc gameplay loop) |
| Assembly count | 15 | ≤ 20 (encapsulation boundary) |
| Forbidden assembly references | 0 | 0 (DAG enforced) |
| Compilation errors | 0 | 0 (required gate) |
| Catalog validation errors | 0 | 0 (required gate) |

---

## Common tasks

### "Run all tests (editorial gate on every commit)"

```bash
cd <repo>
unity -projectPath . \
  -runTests Assets/_Project/Scripts/Tests/EditMode \
  -testResults - -logFile - --automated-tests-channel editmode
# Expected: X/X passed (see CHANGELOG.md for current count)
```

### "Validate catalog (editorial gate on every commit)"

In editor: `Tools > Skyrift > Validate Catalog`  
Expected: 0 errors, 1 expected warning

### "Look up how to add X"

1. See if there's a playbook in **[TECH_DOC.md](TECH_DOC.md)** § how-to playbooks (§7)
2. Find an existing example (character, power-up, obstacle, etc.) and copy its structure
3. Register it in the appropriate data catalog
4. Run validation

### "Find why something is designed this way"

1. Look for the system name in **[TECH_DOC.md](TECH_DOC.md)** (§4 system-by-system overview)
2. Find the referenced ADR (e.g., "ADR-0014")
3. Read **[Docs/Decisions/ADR-XXXX-*.md](Docs/Decisions/)** for the full reasoning

### "I broke something, where's the issue?"

1. Check **[PRODUCTION_HANDOFF.md](PRODUCTION_HANDOFF.md)** § known issues
2. Run `Tools > Skyrift > Validate Catalog` — most issues are caught here
3. Check the test output — which test failed?
4. Find the test in the source, read the comments explaining what it tests
5. Check **[CHANGELOG.md](CHANGELOG.md)** to see if a recent commit mentions this

---

## Content inventory (data-driven, not hardcoded)

All content is in **[Assets/_Project/Data/](Assets/_Project/Data/)** and described in **[TECH_DOC.md](TECH_DOC.md)** § data schemas (§5):

```
Data/
├── Worlds/            WorldDefinition (1 authored: vertical_city)
├── Chunks/            ChunkDefinition (8 authored: mixed_run, train_yard, etc.)
├── Obstacles/         ObstacleDefinition (6 authored: barrier_low, train, ramp, etc.)
├── Collectibles/      CollectibleDefinition (13 kinds: coin, key, mystery_box, etc.)
├── PowerUps/          PowerUpDefinition (6 authored: jetpack, magnet, etc.)
├── Characters/        CharacterDefinition (1 authored: courier_base)
├── RewardTables/      RewardTableDefinition (mystery_box_common, etc.)
├── Balance/           BalanceConfig, TrackGenerationConfig, InputConfig, etc.
└── Catalogs/          CatalogManifest (registry of all content)
```

**To view or edit content:** Open the `.asset` files in the Data folder directly in the editor.

---

## Build & release checklist

**Before shipping to Play Store:**

- [ ] Read **[TECH_DOC.md](TECH_DOC.md)** § release checklist (§12.3)
- [ ] Read **[PRODUCTION_HANDOFF.md](PRODUCTION_HANDOFF.md)** § M7 phase tasks
- [ ] All tests pass (see verification gates above)
- [ ] Device profiling complete (60 FPS mid-range, 30 FPS low-end)
- [ ] Play Console listing complete
- [ ] Data safety form filled
- [ ] Symbols uploaded to Crashlytics
- [ ] Signing key in CI secrets (not in git)

---

## Emergency contacts & escalation

### If the project won't compile:

1. `git status` — uncommitted changes?
2. Run `Tools > Skyrift > Validate Catalog` — content error?
3. Check git log — did a recent commit break it?
4. See **[PRODUCTION_HANDOFF.md](PRODUCTION_HANDOFF.md)** § known issues
5. See **[TECH_DOC.md](TECH_DOC.md)** § assembly map — did someone add a forbidden reference?

### If tests are failing:

1. Run the failing test in isolation (see test runner UI)
2. Check the test source code comments — what is it testing?
3. See **[PRODUCTION_HANDOFF.md](PRODUCTION_HANDOFF.md)** § known issues
4. If the test is flaky (crashes on natural collision), re-run once — if it passes, it's environmental
5. See the test fixture ADR (usually ADR-0013 for contract units)

### If performance is bad:

1. Run profiler on device (60 s soak, see **[PRODUCTION_HANDOFF.md](PRODUCTION_HANDOFF.md)** § build commands)
2. Check GC allocations — anything above 0 B/frame in gameplay?
3. See **[TECH_DOC.md](TECH_DOC.md)** § performance budgets (§11)
4. See **[ARCHITECTURE_QUICK_REF.md](ARCHITECTURE_QUICK_REF.md)** § performance budgets table

### If I'm confused about the architecture:

1. **[ARCHITECTURE_QUICK_REF.md](ARCHITECTURE_QUICK_REF.md)** — visual diagrams (10-min read)
2. **[TECH_DOC.md](TECH_DOC.md)** — full contracts for the system you're confused about
3. **[Docs/Decisions/](Docs/Decisions/)** — the ADR explaining why it's designed that way
4. Test source code for the system — tests are executable specs and very readable

---

## Contributing guidelines

Before writing code:

1. **Read the relevant section of TECH_DOC.md** (§3 for assembly rules, §4 for your system, §5 for data schemas)
2. **Check if your feature fits an extension point** (see ARCHITECTURE_QUICK_REF.md § extension points)
3. **Follow the how-to playbook** if one exists (TECH_DOC.md § how-to playbooks)
4. **Write tests first** — EditMode for logic, PlayMode for integration
5. **Run all tests before commit** — EditMode gate is required

**Never:**
- Add an assembly reference that violates the DAG (TECH_DOC.md § 3.3)
- Hardcode content (numbers, characters, obstacles, worlds, etc.) — it goes in Data/ ScriptableObjects
- Call `Instantiate/Destroy` in the gameplay loop — use pooling (ARCHITECTURE_QUICK_REF.md § pooling contract)
- Use `foreach`, `LINQ`, `string.Concat`, `Debug.Log` in hot paths — zero-alloc guarantee (ADR-0007)
- Modify TECH_DOC.md without adding a revision row (TECH_DOC.md § 16 doc revision log)

---

**Last updated:** 2026-12-29  
**Next review:** When a new major phase is completed (M3, M4, M5, M6, M7)


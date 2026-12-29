# M3 BUILD EXECUTION PLAN

**Phase:** M3 (UI, Meta, Save)  
**Status:** In Progress  
**Start Date:** 2026-12-29  
**Target Completion:** 2026-12-31  

## Approved Decisions ✅

| Decision | Choice | Rationale |
|---|---|---|
| UI Framework | TextMeshPro + Hand-wired Canvas | Zero external deps, GC control, pooling-compatible |
| Save Encryption | AES-256 + JSON versioning | Industry standard, mobile-safe, production-ready |
| Character Count | 3 (Courier, Rogue, Tank) | Verifies perk system without scope explosion |
| Unlock Mechanism | Coins-only | Simple, ties into M4 (missions reward coins) |

## M3 Build Sequence

### Phase 3.1: Save System Foundation
- [ ] Create SaveContracts (SaveData, SaveSlice structures)
- [ ] Implement AES-256 encryption/decryption
- [ ] Create SaveService with atomic write
- [ ] Create SaveMigrator with version tracking
- [ ] Write migration fixtures

### Phase 3.2: Meta Progression Data
- [ ] CharacterDefinition (id, name, perk, unlock_cost, level_table)
- [ ] OutfitDefinition (id, character_id, rarity, unlock_cost)
- [ ] BoardDefinition (id, name, unlock_cost, visual_key)
- [ ] TrailDefinition (id, name, unlock_cost)
- [ ] OwnershipTracker (characters, outfits, boards, trails)

### Phase 3.3: UI Foundation
- [ ] IUINavigator interface (show, hide, close screen)
- [ ] ScreenStack (LIFO navigation, safe-area support)
- [ ] SafeAreaFitter component (16:9 to 21:9 support)
- [ ] BaseScreen class (lifecycle, fade in/out)
- [ ] Screen transitions (fade, slide)

### Phase 3.4: Localization
- [ ] StringTable base (en.json with common keys)
- [ ] Pseudo-locale test (all strings → [EN]Text[EN])
- [ ] Font asset per locale placeholder
- [ ] LocalizationService binding

### Phase 3.5: Screen Prefabs (12 total)
- [ ] Splash (3s fade-in logo)
- [ ] Loading (progress bar, Addressables feedback)
- [ ] Home (character select, shop, missions, settings, play button)
- [ ] Character Select (grid, owned/locked, preview, equip)
- [ ] Shop (coins/keys display, buy coins IAP, daily deals stub)
- [ ] Missions (3 active + set completion bonus display)
- [ ] Settings (volume, graphics quality, language, privacy, restore)
- [ ] Pause (resume, settings, quit, surrender)
- [ ] Continue (countdown, keys needed, watch ad stub, quit)
- [ ] Results (score, earned coins/keys, highest combo)
- [ ] Daily Reward (spin wheel, claim, login streak)
- [ ] Events (rotating seasonal world, event rewards)
- [ ] Leaderboards (placeholder with mock data, M5 Play Games)

### Phase 3.6: Character & Ownership
- [ ] 3 CharacterDefinition assets (Courier, Rogue, Tank)
- [ ] 2–3 OutfitDefinition per character
- [ ] OwnershipService (tracks owned characters/outfits)
- [ ] Character preview 3D (basic model rotation, outfit swap)
- [ ] Unlock cost calculation (progression curve)

### Phase 3.7: Tests
- [ ] 50–70 EditMode cases:
  - Save serialization/deserialization
  - Save migrations (v1 → v2)
  - Navigation stack (push/pop/clear)
  - Character unlock rules
  - Ownership persistence
- [ ] 20–30 PlayMode cases:
  - Screen lifecycle (spawn/fade/destroy)
  - Safe-area on 16:9, 18:9, 21:9 aspect ratios
  - Character Select preview (3D model visibility)
  - Settings persistence across scenes

### Phase 3.8: Documentation & Verification
- [ ] Update PRODUCTION_HANDOFF.md § M3 with completion
- [ ] Verify 0 GC allocations in UI frame loop
- [ ] Run EditMode + PlayMode test suite
- [ ] Validate Catalog (new CharacterDefinition, OutfitDefinition)
- [ ] Commit M3 completion

## Expected Outputs

**Code added:**
- ~2,000 LOC (UI, meta, save systems)
- ~80 test cases (EditMode + PlayMode)

**Assets created:**
- 12 screen prefabs (Addressable)
- 3 characters × 2–3 outfits (data-driven)
- 5 localization files (en + pseudo + placeholders)

**Documentation updated:**
- PRODUCTION_HANDOFF.md § M3
- CHANGELOG.md § M3 completion
- ROADMAP.md § M3 → M4 transition

**Tests:**
- 174 + 50 = 224 EditMode cases (target: 220+)
- 51 + 20 = 71 PlayMode cases (target: 70+)
- 0 GC allocations in UI loop (target: 0 B/frame)

## Next Phase Gate (M4)

**Blockers cleared:**
- ✅ Save system production-ready (encryption, versioning, migration)
- ✅ Meta progression systems wired (characters, outfits, ownership)
- ✅ UI navigation functional (screens, safe-area, localization)
- ✅ EditMode + PlayMode tests passing

**Ready for:**
- M4 (Missions/Events/Daily) can now implement mission screens and event UI
- M5 (Services) can wire Analytics, Cloud Save, Ads, IAP into existing screens


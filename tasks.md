# SKYRIFT GAME BUILD TASKS

**Milestone:** M3 - UI, Meta, Save  
**Status:** Starting  
**Last Updated:** 2026-12-29

---

## PHASE M3: UI, Meta, Save

### M3.1 - UI Navigation Framework
**Status:** not_started  
**Dependencies:** M1, M2 (complete)  
**Subtasks:** 
- [~] IUINavigator interface + implementation
- [~] Screen prefab container (ScreenHost under UIRoot)
- [~] Screen lifecycle (show, hide, close)
- [~] Safe-area fitter for notches
- [~] Portrait orientation lock

### M3.2 - Splash & Loading Screens
**Status:** not_started  
**Dependencies:** M3.1  
**Subtasks:**
- [~] Splash screen (3s fade-in logo)
- [~] Loading screen (Addressables progress bar)
- [~] Flow integration (Boot → Splash → Loading → Home)

### M3.3 - Home Screen (Menu Hub)
**Status:** not_started  
**Dependencies:** M3.1, M3.2  
**Subtasks:**
- [~] Home screen layout (play, shop, missions, settings, character)
- [~] Play button → RunFlow
- [~] Navigation between Home subscreens
- [~] Exit game button

### M3.4 - Character Select Screen
**Status:** not_started  
**Dependencies:** M3.1, M3.3  
**Subtasks:**
- [~] CharacterDefinition ScriptableObject
- [~] Character grid layout
- [~] Owned/locked/preview state
- [~] Select button → RunFlow

### M3.5 - Shop Screen
**Status:** not_started  
**Dependencies:** M3.1, M3.3  
**Subtasks:**
- [~] ShopItemDefinition ScriptableObject
- [~] Currency packs (coins, keys, premium)
- [~] IAP integration stubs (M5 wires real IAP)
- [~] Purchase flow (simulated, M5 upgrades)

### M3.6 - Settings Screen
**Status:** not_started  
**Dependencies:** M3.1, M3.3  
**Subtasks:**
- [~] Volume controls (music, SFX)
- [~] Graphics quality selection
- [~] Language selection (English base, pseudo-locale)
- [~] Privacy policy link
- [~] Restore purchases button (M5 implementation)

### M3.7 - Localization Base (English + Pseudo)
**Status:** not_started  
**Dependencies:** M3.1  
**Subtasks:**
- [~] StringTable integration (Localization package)
- [~] English string table (all UI text)
- [~] Pseudo-locale (all strings → [EN]Text[EN])
- [~] Per-locale TMP font assets

### M3.8 - Save System (Local + Encryption)
**Status:** not_started  
**Dependencies:** M1, M2  
**Subtasks:**
- [~] SaveSlices: player, wallet, progression, meta
- [~] SaveSchema v1 JSON structure
- [~] Encryption (AES-256 or XOR choice)
- [~] Atomic write (write to temp, rename on success)
- [~] Fallback (corrupted save → fresh start + telemetry)

### M3.9 - Save Schema Versioning & Migration
**Status:** not_started  
**Dependencies:** M3.8  
**Subtasks:**
- [~] SaveMigrator: v0 → v1 path
- [~] Migration tests (EditMode fixtures)
- [~] Load flow (load → validate version → migrate → hydrate)

### M3.10 - Ownership & Progression
**Status:** not_started  
**Dependencies:** M3.4, M3.8  
**Subtasks:**
- [~] CharacterDefinition (id, name, perk, unlock_cost, levels)
- [~] OutfitDefinition (per character skins)
- [~] BoardDefinition (hoverboard skins)
- [~] TrailDefinition (visual effects)
- [~] Ownership tracking in save

### M3.11 - Continue Screen UI
**Status:** not_started  
**Dependencies:** M3.1, M2 (crash/continue logic exists)  
**Subtasks:**
- [~] Continue screen layout (countdown, keys needed, ad button)
- [~] Timer countdown display
- [~] Keys cost visual
- [~] "Watch ad" button (M5 wires real ads)

### M3.12 - Results Screen
**Status:** not_started  
**Dependencies:** M3.1, M2 (run end data exists)  
**Subtasks:**
- [~] Results layout (score, distance, coins earned, highest combo)
- [~] Reward breakdown
- [~] Next run button → RunFlow
- [~] Home button → Home screen

### M3.13 - Pause Screen
**Status:** not_started  
**Dependencies:** M3.1  
**Subtasks:**
- [~] Pause overlay (pause gameplay when opened)
- [~] Resume button → gameplay resumes
- [~] Settings button → Settings screen (modal overlay)
- [~] Quit button → Home screen

### M3.14 - HUD (Heads-up Display)
**Status:** not_started  
**Dependencies:** M3.1  
**Subtasks:**
- [~] Score display (live update during run)
- [~] Coin counter (live update on pickup)
- [~] Distance counter (live update per tick)
- [~] Combo counter (live update with combo state)
- [~] Speed indicator (optional, nice-to-have)

### M3.15 - Tutorial (First-Run Flow)
**Status:** not_started  
**Dependencies:** M3.1, M3.4, M3.14  
**Subtasks:**
- [~] TutorialDefinition (data-driven steps)
- [~] Guided swipe detection (highlight lane change)
- [~] First run flag in save (runs tutorial on first play)
- [~] Skip button

### M3.16 - Meta Systems Integration
**Status:** not_started  
**Dependencies:** M3.4, M3.8, M3.10  
**Subtasks:**
- [~] Profile: highest_score, lifetime_distance, play_count
- [~] Wallet hydration from save (coins, keys, premium)
- [~] Character/outfit selection persistence
- [~] Level progression (cosmetic levels, earned coins/keys)

---

## SUCCESS CRITERIA (M3 completion gate)

- [~] All 16 subtasks completed
- [~] 50-70 EditMode test cases added (save migrations, screen navigation, unlock rules)
- [~] 20-30 PlayMode test cases added (screen lifecycle, safe-area on different aspect ratios)
- [~] Zero GC allocations in UI frame loop (measured)
- [~] 0 compilation errors
- [~] Catalog validation clean
- [~] All UI screens navigable from Home
- [~] Save persists across app close (tested)
- [~] Safe-area respected on notched devices
- [~] English + pseudo-locale working

---

## PHASE M4: Missions, Events, Daily Rewards, Achievements

### M4.1 - Mission System
**Status:** not_started  
**Dependencies:** M3  

### M4.2 - Daily Login & Streaks
**Status:** not_started  
**Dependencies:** M3  

### M4.3 - Event / World Tour
**Status:** not_started  
**Dependencies:** M3  

### M4.4 - Achievements Binding
**Status:** not_started  
**Dependencies:** M3  

---

## PHASE M5: Services (Ads, IAP, Analytics, Cloud, Play Games)

### M5.1 - Firebase Integration
**Status:** not_started  
**Dependencies:** M3  

### M5.2 - AdMob + UMP Consent
**Status:** not_started  
**Dependencies:** M3  

### M5.3 - Unity IAP + Google Play Billing
**Status:** not_started  
**Dependencies:** M3  

### M5.4 - Google Play Games
**Status:** not_started  
**Dependencies:** M3  

---

## PHASE M6: Polish (Audio, VFX, Localization, Performance)

### M6.1 - Adaptive Music
**Status:** not_started  
**Dependencies:** M5  

### M6.2 - VFX & Camera Feel
**Status:** not_started  
**Dependencies:** M5  

### M6.3 - 5-Language Localization
**Status:** not_started  
**Dependencies:** M3  

### M6.4 - Performance Optimization
**Status:** not_started  
**Dependencies:** M5  

---

## PHASE M7: Release

### M7.1 - AAB Build & Play Asset Delivery
**Status:** not_started  
**Dependencies:** M6  

### M7.2 - Play Console Listing
**Status:** not_started  
**Dependencies:** M6  

### M7.3 - Data Safety Form
**Status:** not_started  
**Dependencies:** M6  

---


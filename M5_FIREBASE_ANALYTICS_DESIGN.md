# M5: FIREBASE / ANALYTICS / SERVICES — Design & Implementation Plan

**Phase:** M5 (after M4 Missions/Events/Daily)
**Duration:** 5-7 days
**Test Target:** 40+ EditMode tests
**GC Target:** 0 B/frame (service layer only, no per-frame allocations)

---

## Overview

M5 adds the backend infrastructure: Firebase for analytics, crash reporting, remote configuration, and cloud saves. All systems are designed to work offline-first with eventual sync.

**Key deliverables:**
1. **Firebase Analytics** — Event dispatch for all gameplay, mission, daily, event actions
2. **Firebase Crashlytics** — Error reporting and stability tracking
3. **Firebase Remote Config** — Live mission pool updates, feature flags, A/B testing
4. **Cloud Save Sync** — Multi-device consistency, conflict resolution
5. **Analytics Dashboard** — Funnel tracking, retention, monetization readiness

---

## 1. Firebase Integration Architecture

### 1.1 Service Contracts

```csharp
public interface IAnalyticsService
{
    // Event dispatch (non-blocking, queued)
    void LogEvent(string eventName, Dictionary<string, object> parameters = null);
    
    // User ID tracking (for funnel analysis)
    void SetUserId(string userId);
    void SetUserProperty(string key, string value);
    
    // Session tracking
    void StartSession();
    void EndSession();
}

public interface ICrashReportingService
{
    // Log error with context
    void LogException(System.Exception exception, string context);
    void LogMessage(string message, LogSeverity severity);
    
    // Set custom key-value for crash reports
    void SetCustomKey(string key, string value);
}

public interface IRemoteConfigService
{
    // Get config value (with local defaults)
    T GetValue<T>(string key, T defaultValue);
    
    // Check if key exists and is fresh
    bool HasKey(string key);
    
    // Manual refresh (or auto-sync on boot)
    Task RefreshAsync();
    
    // Observe value changes
    IDisposable Subscribe(string key, Action<object> onChanged);
}

public interface ICloudSaveService
{
    // Upload local save to cloud
    Task<Result<SaveSnapshot>> UploadAsync(SaveSnapshot local);
    
    // Download save from cloud
    Task<Result<SaveSnapshot>> DownloadAsync();
    
    // Conflict resolution (called if remote differs)
    Task<Result<SaveSnapshot>> ResolveConflictAsync(SaveSnapshot local, SaveSnapshot remote);
    
    // Check if cloud save is newer
    bool IsCloudNewer(SaveSnapshot local, SaveSnapshot remote);
}

public interface IPlayGamesService
{
    // Authentication
    Task<Result<bool>> SignInAsync();
    bool IsSignedIn { get; }
    string PlayerId { get; }
    
    // Leaderboards
    Task<Result<bool>> SubmitScoreAsync(string leaderboardId, long score);
    Task<Result<LeaderboardSnapshot>> FetchLeaderboardAsync(string leaderboardId, int resultCount = 25);
    
    // Achievements
    Task<Result<bool>> UnlockAchievementAsync(string achievementId);
    Task<Result<bool>> IncrementAchievementAsync(string achievementId, int points);
}
```

### 1.2 Firebase SDK Integration

**Dependencies:**
- Firebase Unity SDK (Analytics, Crashlytics, Remote Config, Auth, Firestore)
- Google Play Games Services Unity plugin
- Newtonsoft.Json (already in M3+)

**Installation:**
```
1. Download Firebase Unity SDK from firebase.google.com/download/unity
2. Import Firebase Analytics, Crashlytics, Remote Config
3. Download Google Play Games Services plugin
4. Configure GoogleService-Info.plist (iOS) + google-services.json (Android)
5. Initialize in boot sequence
```

### 1.3 Service Implementations

**FirebaseAnalyticsService:**
- Wraps Firebase Analytics SDK
- Queues events if offline, flushes on reconnect
- User ID mapping (device ID → optional Play Games ID)
- Session tracking (app open → app close)
- 0 B/frame in hot path (pre-allocated event buffer)

**FirebaseCrashReporticsService:**
- Wraps Firebase Crashlytics SDK
- Logs all exceptions with stack trace + context
- Custom keys for game state (mission ID, difficulty, run distance, etc.)
- Symbols uploaded at build time (stack traces are readable)

**FirebaseRemoteConfigService:**
- Loads mission pool definitions from Remote Config
- Event catalog (live event updates without rebuild)
- Feature flags (A/B test missions, difficulty multipliers, etc.)
- Fallback to local defaults if network unavailable
- Auto-refresh on app open + 12h periodic refresh

**FirebaseCloudSaveService:**
- Uploads save to Firestore (deviceId → saveSnapshot)
- Downloads on boot (fetch latest from cloud)
- Conflict resolution: newer timestamp wins
- Track sync baseline to minimize uploads (delta sync M5.5+)

**PlayGamesService:**
- SignIn → Google Play Games account
- Submit scores to event leaderboards
- Unlock achievements (future M6+ integration)

---

## 2. Analytics Event Schema

### 2.1 Event Catalog (All Events)

**Gameplay Events (M1-M2):**
- `app_open` (device_id, build_version, app_version, locale)
- `app_close` (session_duration_seconds, app_version)
- `run_started` (character_id, board_id, difficulty_seed)
- `run_ended` (distance_m, coins_collected, combo_max, duration_seconds, completed)
- `run_crashed` (distance_at_crash_m, obstacle_id, platform_name)
- `continue_used` (cost_keys, run_distance_m, final_distance_m)

**Mission Events (M4):**
- `mission_completed` (mission_id, difficulty, time_to_complete_seconds, progress_rate)
- `mission_claimed` (mission_id, coins_earned, keys_earned, bonus_percent, total_earned)
- `mission_refreshed` (reason: "auto_timer" | "manual_button", new_set_difficulty_mix)

**Daily Reward Events (M4):**
- `daily_reward_claimed` (day_number, streak_days, coins_earned, keys_earned, total_lifetime)
- `daily_streak_milestone` (streak_days: 7, 14, 21, 30, etc., multiplier_applied)
- `daily_streak_lost` (days_missed, previous_streak_days)

**Event Events (M4):**
- `event_activated` (event_id, type, duration_days, mission_count, leaderboard_id)
- `event_mission_completed` (event_id, mission_id, is_first_completion)
- `event_ended` (event_id, final_rank, coins_earned_total)

**Shop & Economy (M3+):**
- `character_unlocked` (character_id, unlock_method: "coins" | "keys" | "event", cost)
- `cosmetic_purchased` (cosmetic_id, cosmetic_type, cost_currency, is_first_purchase)
- `currency_earned` (currency_type, amount, source_event_type, multiplier_applied)

**Settings & Preferences:**
- `settings_changed` (setting_name, old_value, new_value)
- `language_changed` (locale_code)
- `accessibility_enabled` (accessibility_type: "reduced_motion" | "colorblind" | "high_contrast")

### 2.2 Funnel Analysis (Retention)

**Core funnel:**
1. app_open → 100%
2. run_started → 85% (tutorial completion → first run)
3. mission_completed → 60% (engagement loop entry)
4. daily_reward_claimed → 55% (retention hook)
5. character_unlocked → 30% (monetization entry)

**Expected metrics:**
- Day 1 retention: 40% (play day 2)
- Day 7 retention: 15% (consistent players)
- Day 30 retention: 5% (core audience)
- LTV: $2-5 per active user (ballpark M5 measurement)

---

## 3. Remote Config Schema

### 3.1 Mission Pool Configuration

```json
{
  "mission_pool_v1": {
    "easy": [
      { "id": "mission_distance_500", "task_target": 500, "reward_coins": 50 },
      { "id": "mission_distance_1000", "task_target": 1000, "reward_coins": 75 },
      ...
    ],
    "normal": [...],
    "hard": [...]
  },
  "mission_difficulty_multiplier": 1.0,
  "mission_refresh_hours": 24,
  "event_pool_v1": {
    "active": ["event_summer_2026", ...],
    "upcoming": ["event_autumn_2026", ...]
  },
  "feature_flags": {
    "enable_mission_refresh_iap": true,
    "enable_leaderboards": false,
    "enable_cosmetic_rewards": false,
    "ab_test_difficulty_balancing": "v2"
  },
  "economy_config": {
    "coin_earn_rate_multiplier": 1.0,
    "key_earn_rate_multiplier": 1.0,
    "mission_bonus_cap_percent": 30
  }
}
```

### 3.2 A/B Test Structure

**Test: Mission Difficulty Balancing**
- Variant A (control): 1 Easy, 1 Normal, 1 Hard (current)
- Variant B: 2 Easy, 1 Hard (easier)
- Variant C: 1 Normal, 2 Hard (harder)
- Metric: mission completion rate, daily active users

**Test: Daily Reward Multiplier**
- Variant A (control): 1.1^streakDays
- Variant B: 1.15^streakDays (more rewarding)
- Metric: Day 7 retention, daily claim rate

---

## 4. Implementation Plan

### Phase 4.1: Analytics Event Dispatch (Day 1-2)

**Files to create:**
- `AnalyticsService.cs` — Firebase Analytics wrapper
- `CrashReportingService.cs` — Firebase Crashlytics wrapper
- `AnalyticsEvents.cs` — Event schema + logging helpers

**Integration:**
- Hook into existing event dispatch (M1 RunEnded, M4 MissionClaimed, etc.)
- Create analytic event adapters:
  ```csharp
  _gameplaySystem.OnRunEnd += (evt) =>
  {
      _analytics.LogEvent("run_ended", new Dictionary<string, object>
      {
          { "distance_m", evt.DistanceRun },
          { "coins_collected", evt.CoinsCollected },
          { "combo_max", evt.ComboMax },
      });
  };
  ```

**Tests (10):**
- Event dispatch with valid parameters
- Offline queueing (events persist if no network)
- User ID tracking
- Custom key setting
- Exception logging with context

### Phase 4.2: Remote Config (Day 2-3)

**Files to create:**
- `RemoteConfigService.cs` — Firebase Remote Config wrapper
- `MissionPoolRemoteSource.cs` — Load mission definitions from Remote Config
- `RemoteConfigDefaults.cs` — Hardcoded fallbacks (already M3)

**Integration:**
- MissionService loads from RemoteConfig instead of static catalog
- Event catalog updated via Remote Config
- Feature flags check: `_config.GetValue("enable_cosmetic_rewards", false)`

**Tests (10):**
- Fetch Remote Config values
- Fallback to defaults if network unavailable
- Value type conversion (string → int, bool, etc.)
- Observable subscription (config changed event)
- A/B test variant assignment

### Phase 4.3: Cloud Save Sync (Day 3-4)

**Files to create:**
- `FirebaseCloudSaveService.cs` — Firestore integration
- `SaveSyncManager.cs` — Orchestrate boot-time sync + periodic upload
- `ConflictResolver.cs` — Merge local vs. cloud saves

**Integration:**
- Boot sequence: check cloud for newer save, merge if needed
- After each save operation: upload to cloud (async, non-blocking)
- Device change: download cloud save, merge with local

**Tests (12):**
- Upload local save to cloud
- Download cloud save
- Conflict resolution (timestamp-based)
- Offline behavior (queue upload, flush on reconnect)
- Schema migration (old cloud save with new local version)

### Phase 4.4: Play Games Integration (Day 4-5)

**Files to create:**
- `PlayGamesService.cs` — Google Play Games wrapper
- `LeaderboardManager.cs` — Submit scores, fetch leaderboards
- `AchievementManager.cs` — Unlock/increment achievements (M6+)

**Integration:**
- SignIn button in Home screen
- Submit top score after every run (async)
- Leaderboards UI shows Play Games data (M6 UI)
- Achievement unlock on mission milestones (M6)

**Tests (8):**
- SignIn flow
- Score submission (success, duplicate, offline)
- Leaderboard fetch
- Achievement unlock

### Phase 4.5: Integration & Polish (Day 5-7)

**Files to create:**
- `M5BootSequence.cs` — Coordinate all service initialization
- `M5ErrorHandler.cs` — Global error handler → Crashlytics
- `M5Tests.cs` — Full integration tests

**Boot sequence:**
```
1. Initialize Analytics (immediately, to track boot)
2. Load Local Save
3. Try Cloud Sync (fetch newer save)
4. Load Remote Config (live event pool, feature flags)
5. Initialize Mission/Daily/Event Services (with Remote Config)
6. Optionally: SignIn to Play Games
7. Mark boot complete (analytics)
```

**Integration tests (15):**
- Full boot sequence with all services
- Analytics event rate limiting (don't spam)
- Error recovery (Firebase timeout → fallback to local)
- Service layer integration (services access each other)

---

## 5. Test Plan

### 5.1 EditMode Tests (~40)

**AnalyticsService (10):**
- Log event with parameters ✓
- User ID assignment ✓
- Session tracking (open/close) ✓
- Offline queueing ✓
- Event rate limiting ✓

**RemoteConfigService (10):**
- Fetch value with default ✓
- Type conversion ✓
- Observable subscription ✓
- Refresh async ✓
- Fallback on network error ✓

**CloudSaveService (12):**
- Upload save ✓
- Download save ✓
- Conflict resolution (newer wins) ✓
- Offline queue ✓
- Schema migration ✓
- Device ID consistency ✓

**PlayGamesService (8):**
- SignIn flow ✓
- Score submission ✓
- Leaderboard fetch ✓
- Offline behavior ✓

### 5.2 PlayMode Tests (~15)

- Full boot sequence with services
- Cross-service communication
- Error recovery
- Network timeout handling
- Multi-session consistency

---

## 6. Known Constraints (M5)

- ❌ No delta sync (upload entire save each time; M5.5+ optimization)
- ❌ No offline analytics (events queued, lost if crash before sync)
- ❌ No encryption for cloud saves (Firestore rules enforce device ownership)
- ❌ No achievement UI (integration point only; M6)
- ❌ No A/B testing UI (Remote Config groups assigned server-side)

**Resolutions:**
- **M5.5**: Delta sync (track last uploaded revision, only send changes)
- **M5.5**: Persistent event queue (SQLite for event durability)
- **M6**: Encrypted cloud saves (end-to-end encryption via local key derivation)
- **M6**: Achievement unlock animations
- **M6**: Experiment dashboard (review A/B test results)

---

## 7. Commits & Handoff

**Commit 1:** Analytics service + event dispatch
**Commit 2:** Remote Config integration + mission pool loading
**Commit 3:** Cloud Save sync + conflict resolution
**Commit 4:** Play Games integration + leaderboards
**Commit 5:** M5 integration tests + boot sequence
**Final commit:** M5 handoff documentation

---

## Next Phase (M6): Polish & Localization

After M5 completes:
- Full 5-locale support (en, es, de, fr, ja)
- VFX (mission complete, daily spin, event activated)
- Audio (sounds + background music)
- Accessibility (screen readers, colorblind, reduced motion)
- Achievement UI + Leaderboard UI
- Polish pass (animation, feel, edge cases)

---

## Production Checklist

**Before shipping M5:**
- ✅ Firebase project created + credentials configured
- ✅ Analytics events flowing to Firebase console
- ✅ Remote Config keys published
- ✅ Crashlytics symbols uploaded
- ✅ Cloud save tested across 2+ devices
- ✅ Play Games account linked
- ✅ 40+ EditMode tests passing
- ✅ 0 B/frame allocation (measured)
- ✅ No new compiler warnings
- ✅ Error handling for all network calls

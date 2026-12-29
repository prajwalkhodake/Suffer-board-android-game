# M4: MISSIONS / EVENTS / DAILY — Design & Implementation Plan

**Phase:** M4 (after M3 UI/Meta/Save)
**Duration:** 3-5 days
**Test Target:** 60+ EditMode tests
**GC Target:** 0 B/frame

---

## Overview

M4 adds the progression backbone: repeatable missions, seasonal events, and daily challenges. These tie into the economy (rewards coins/keys), drive engagement (streaks, multipliers), and create loops for A/B testing monetization.

**Key deliverables:**
1. **MissionDefinition + MissionService** — 3-active set, multiplier on completion
2. **EventDefinition + EventService** — Seasonal, rotating content
3. **DailyRewardService** — Streak tracking, wheel spin
4. **Missions UI Screen** — Display active, complete, claim
5. **DailyReward UI Screen** — Spin animation, streak display
6. **Events UI Screen** — Seasonal info, leaderboard stub
7. **Supporting services** — Time-based triggers, state persistence

---

## 1. Data Models

### 1.1 MissionDefinition

```csharp
public enum MissionTaskType
{
    RunDistance,      // "Run 500m"
    CoinCollect,      // "Collect 100 coins"
    ComboStreak,      // "Hit 10-combo streak"
    PowerUpUse,       // "Use power-up 5 times"
    CharacterUse,     // "Use Rogue 3 times"
}

public enum MissionDifficulty
{
    Easy,    // Easy tasks, low reward
    Normal,  // Standard difficulty
    Hard,    // Challenging, higher reward
}

[System.Serializable]
public class MissionDefinition
{
    public string MissionId;                    // "mission_daily_001"
    public LocalizationKey TitleKey;           // Loc key for title
    public LocalizationKey DescriptionKey;    // Loc key for description
    public MissionTaskType TaskType;           // What to do
    public float TaskTarget;                   // Target value (500 = 500m)
    public MissionDifficulty Difficulty;      // Easy/Normal/Hard
    public int RewardCoins;                   // Coins on complete
    public int RewardKeys;                    // Keys on complete (usually 0)
    public float TimeLimitHours;              // 0 = unlimited, 24 = daily reset
    public bool IsRepeatable;                 // true for daily/event, false for story
}
```

### 1.2 MissionState (in SaveSlice)

```csharp
[System.Serializable]
public class MissionState
{
    public string MissionId;
    public float Progress;                     // Current progress (0-100%)
    public bool IsCompleted;
    public bool IsClaimed;
    public long StartTimeUtcTicks;
    public long CompleteTimeUtcTicks;
    public int AttemptCount;
}

[System.Serializable]
public class MissionsSlice
{
    public List<MissionState> ActiveMissions;        // 3 max
    public List<MissionState> CompletedMissions;     // Recently claimed
    public int CompletionBonus;                      // +10% coins per 3 completed
    public long LastResetUtcTicks;
    public int TodayCompletedCount;
}
```

### 1.3 EventDefinition

```csharp
public enum EventType
{
    Seasonal,     // 3-month event (Spring, Summer, Fall, Winter)
    Special,      // 2-week limited event
    Challenge,    // 7-day leaderboard sprint
}

[System.Serializable]
public class EventDefinition
{
    public string EventId;                     // "event_summer_2026"
    public LocalizationKey TitleKey;
    public LocalizationKey DescriptionKey;
    public EventType Type;
    public long StartTimeUtcTicks;
    public long EndTimeUtcTicks;
    public string ThemeColorHex;              // "#FF6B35" for visual theming
    public int MaxRewardCoins;                // Total potential earnings
    public List<string> EventMissionIds;      // Associated missions
    public string LeaderboardId;              // Play Games leaderboard ID
}
```

### 1.4 DailyRewardDefinition

```csharp
[System.Serializable]
public class DailyRewardTier
{
    public int DayNumber;                      // 1-7
    public int RewardCoins;
    public int RewardKeys;
    public string RewardId;                    // "cosmetic_outfit_01" for special rewards
}

[System.Serializable]
public class DailyRewardDefinition
{
    public List<DailyRewardTier> RewardWheel;  // 7-day cycle
    public int StreakResetDays;                // 3 = streak resets after 3 days missed
    public float BonusMultiplierPerDay;        // 1.1 = 10% per day
}

[System.Serializable]
public class DailyRewardState
{
    public int CurrentDayNumber;              // 1-7
    public int StreakDays;                    // Consecutive days claimed
    public long LastClaimTimeUtcTicks;
    public bool HasClaimedToday;
    public int TotalClaimed;                  // Lifetime counter for display
}
```

---

## 2. Services

### 2.1 MissionService

**Responsibility:** Load missions, track progress, complete/claim, generate new sets.

```csharp
public interface IMissionService
{
    // Get/update state
    IReadOnlyList<MissionState> GetActiveMissions();
    int GetCompletionBonus();                  // Percentage: 10, 20, 30...
    
    // Progress tracking
    void UpdateMissionProgress(string missionId, float delta);
    void CompleteMission(string missionId);
    void ClaimMission(string missionId);       // Reward coins/keys
    
    // Generation
    Task RefreshMissionsAsync();               // Pick 3 new from pool
    bool ShouldRefresh();                      // Check time-based reset
}

public class MissionService : IMissionService
{
    private readonly ISaveService _saveService;
    private readonly ITimeProvider _timeProvider;
    private List<MissionDefinition> _catalog;
    private MissionsSlice _state;
    
    public MissionService(ISaveService saveService, ITimeProvider timeProvider)
    {
        _saveService = saveService;
        _timeProvider = timeProvider;
    }
    
    // Update progress from run end (sent via GameEvent)
    public void UpdateMissionProgress(string missionId, float delta)
    {
        var mission = _state.ActiveMissions.FirstOrDefault(m => m.MissionId == missionId);
        if (mission == null) return;
        
        mission.Progress += delta;
        mission.Progress = Mathf.Clamp01(mission.Progress);
        
        if (mission.Progress >= 1f && !mission.IsCompleted)
        {
            CompleteMission(missionId);
        }
        
        _saveService.ScheduleSave();
    }
    
    public void ClaimMission(string missionId)
    {
        var mission = _state.ActiveMissions.FirstOrDefault(m => m.MissionId == missionId);
        if (mission == null || !mission.IsCompleted) return;
        
        var def = _catalog.FirstOrDefault(d => d.MissionId == missionId);
        if (def == null) return;
        
        mission.IsClaimed = true;
        
        // Calculate reward with multiplier
        int coinsEarned = def.RewardCoins;
        int bonusPercent = GetCompletionBonus();
        int bonusCoins = Mathf.RoundToInt(coinsEarned * bonusPercent / 100f);
        
        _state.TodayCompletedCount++;
        
        // Dispatch reward event (M5 analytics)
        GameEvent.OnMissionClaimed?.Invoke(new MissionClaimedEvent
        {
            MissionId = missionId,
            CoinsEarned = coinsEarned + bonusCoins,
            KeysEarned = def.RewardKeys,
            BonusPercent = bonusPercent,
        });
        
        _saveService.ScheduleSave();
    }
    
    public async Task RefreshMissionsAsync()
    {
        // Pick 3 random from catalog with difficulty mix: 1 Easy, 1 Normal, 1 Hard
        var easyPool = _catalog.Where(m => m.Difficulty == MissionDifficulty.Easy).ToList();
        var normalPool = _catalog.Where(m => m.Difficulty == MissionDifficulty.Normal).ToList();
        var hardPool = _catalog.Where(m => m.Difficulty == MissionDifficulty.Hard).ToList();
        
        _state.ActiveMissions.Clear();
        
        // Pick one from each difficulty
        _state.ActiveMissions.Add(new MissionState
        {
            MissionId = easyPool[UnityEngine.Random.Range(0, easyPool.Count)].MissionId,
            Progress = 0f,
            StartTimeUtcTicks = _timeProvider.UtcNowTicks,
        });
        
        _state.ActiveMissions.Add(new MissionState
        {
            MissionId = normalPool[UnityEngine.Random.Range(0, normalPool.Count)].MissionId,
            Progress = 0f,
            StartTimeUtcTicks = _timeProvider.UtcNowTicks,
        });
        
        _state.ActiveMissions.Add(new MissionState
        {
            MissionId = hardPool[UnityEngine.Random.Range(0, hardPool.Count)].MissionId,
            Progress = 0f,
            StartTimeUtcTicks = _timeProvider.UtcNowTicks,
        });
        
        _state.LastResetUtcTicks = _timeProvider.UtcNowTicks;
        await _saveService.SaveAsync();
    }
    
    public bool ShouldRefresh()
    {
        if (_state.ActiveMissions.Count == 0) return true;
        
        var lastReset = new DateTime(_state.LastResetUtcTicks, DateTimeKind.Utc);
        var nextReset = lastReset.AddHours(24);
        return _timeProvider.UtcNow >= nextReset;
    }
}
```

### 2.2 DailyRewardService

**Responsibility:** Track daily claim state, streak, dispense rewards.

```csharp
public interface IDailyRewardService
{
    DailyRewardState GetState();
    DailyRewardTier GetCurrentReward();
    void ClaimReward();                       // Increment day, reset if necessary
    bool CanClaimToday();                     // Check time since last claim
    int GetStreakDaysRemaining();             // Days before reset
}

public class DailyRewardService : IDailyRewardService
{
    private readonly ISaveService _saveService;
    private readonly ITimeProvider _timeProvider;
    private DailyRewardDefinition _definition;
    private DailyRewardState _state;
    
    public void ClaimReward()
    {
        var tier = GetCurrentReward();
        
        _state.CurrentDayNumber += 1;
        if (_state.CurrentDayNumber > _definition.RewardWheel.Count)
        {
            _state.CurrentDayNumber = 1;
            _state.StreakDays++;
        }
        
        _state.LastClaimTimeUtcTicks = _timeProvider.UtcNowTicks;
        _state.HasClaimedToday = true;
        _state.TotalClaimed++;
        
        // Dispatch event for reward claim (audio, haptics, analytics)
        GameEvent.OnDailyRewardClaimed?.Invoke(new DailyRewardClaimedEvent
        {
            Coins = tier.RewardCoins,
            Keys = tier.RewardKeys,
            DayNumber = _state.CurrentDayNumber,
            StreakDays = _state.StreakDays,
        });
        
        _saveService.ScheduleSave();
    }
    
    public bool CanClaimToday()
    {
        if (!_state.HasClaimedToday) return true;
        
        var lastClaim = new DateTime(_state.LastClaimTimeUtcTicks, DateTimeKind.Utc);
        var nextClaimTime = lastClaim.AddHours(20); // Allow claim after 20h (buffer)
        return _timeProvider.UtcNow >= nextClaimTime;
    }
}
```

### 2.3 EventService

**Responsibility:** Load event catalog, check active events, track event-specific missions.

```csharp
public interface IEventService
{
    IReadOnlyList<EventDefinition> GetActiveEvents();
    IReadOnlyList<MissionDefinition> GetEventMissions(string eventId);
    bool IsEventActive(string eventId);
}

public class EventService : IEventService
{
    private readonly ITimeProvider _timeProvider;
    private List<EventDefinition> _catalog;
    
    public IReadOnlyList<EventDefinition> GetActiveEvents()
    {
        return _catalog
            .Where(e => IsEventActive(e.EventId))
            .ToList()
            .AsReadOnly();
    }
    
    public bool IsEventActive(string eventId)
    {
        var evt = _catalog.FirstOrDefault(e => e.EventId == eventId);
        if (evt == null) return false;
        
        var now = _timeProvider.UtcNow;
        var start = new DateTime(evt.StartTimeUtcTicks, DateTimeKind.Utc);
        var end = new DateTime(evt.EndTimeUtcTicks, DateTimeKind.Utc);
        
        return now >= start && now < end;
    }
}
```

---

## 3. UI Implementation

### 3.1 Missions Screen

**Layout:**
```
┌─────────────────────────────┐
│ MISSIONS          ☰          │  (Header: Title + Menu)
├─────────────────────────────┤
│ Completion Bonus: +30%      │  (Displays current multiplier)
├─────────────────────────────┤
│ ┌──────────────────────────┐│  (Mission 1: Easy)
│ │ 🎯 EASY TASK             ││
│ │ Run 500m                 ││
│ │ ████░░░░░░░░░░░░░░░░░░  ││  (Progress bar)
│ │ 320m / 500m              ││
│ │ [CLAIM] or [IN PROGRESS] ││  (Button state changes)
│ │ Reward: 50 🪙 +15 (bonus)││
│ └──────────────────────────┘│
│ ┌──────────────────────────┐│
│ │ 🎯 NORMAL TASK           ││
│ │ [Similar layout]         ││
│ └──────────────────────────┘│
│ ┌──────────────────────────┐│
│ │ 🎯 HARD TASK             ││
│ │ [Similar layout]         ││
│ └──────────────────────────┘│
└─────────────────────────────┘
```

**Interactions:**
- Tap mission card to view full description
- Tap [CLAIM] when complete to collect reward
- Auto-refresh shows "Next refresh: 12h 34m" if incomplete
- Tap refresh icon (cost: 50 gems?) to pick new set early (optional for M5+)

### 3.2 Daily Reward Screen

**Layout:**
```
┌─────────────────────────────┐
│ DAILY REWARD      ☰          │
├─────────────────────────────┤
│ Streak: 7 days 🔥           │  (Day counter)
├─────────────────────────────┤
│          ◇ ◇ ◇             │
│        ◇ SPIN ◇             │  (Spinning wheel; tap to claim)
│          ◇ ◇ ◇             │
│                              │
│        Days Remaining: 2     │  (Before streak resets)
├─────────────────────────────┤
│        [CLAIM NOW] or         │  (Button state)
│      [TOMORROW 20:00]        │
└─────────────────────────────┘
```

### 3.3 Events Screen

**Layout:**
```
┌─────────────────────────────┐
│ EVENTS            ☰          │
├─────────────────────────────┤
│ ┌──────────────────────────┐│  (Active event card)
│ │ SUMMER ADVENTURE 2026    ││  (Themed background)
│ │ 15 June - 31 August     ││
│ │ 🏆 Leaderboard Active    ││
│ │ [VIEW MISSIONS]          ││
│ └──────────────────────────┘│
│ ┌──────────────────────────┐│
│ │ NEXT: Spring Challenge   ││  (Upcoming)
│ │ Starts: 1 September     ││
│ └──────────────────────────┘│
└─────────────────────────────┘
```

---

## 4. Event Integration (from GameplaySystem)

The gameplay loop fires events on run completion:

```csharp
// In GameplaySystem.OnRunEnd:
public class RunEndEvent
{
    public float DistanceRun;
    public int CoinsCollected;
    public int ComboMax;
    public List<PowerUpUsed> PowerUpsUsed;
    // etc.
}

// MissionService subscribes:
_gameplaySystem.OnRunEnd += (evt) =>
{
    // Distance mission
    UpdateMissionProgress(missionId, evt.DistanceRun / targetDistance);
    
    // Coin mission
    UpdateMissionProgress(coinMissionId, evt.CoinsCollected / targetCoins);
    
    // Combo mission
    if (evt.ComboMax >= targetCombo)
    {
        UpdateMissionProgress(comboMissionId, 1f);
    }
};
```

---

## 5. Test Plan

### 5.1 EditMode Tests (~60)

**MissionService (25 tests)**
- Load missions from catalog ✓
- Progress tracking: delta accumulation ✓
- Complete on 100% ✓
- Claim reward calculation (base + bonus) ✓
- Completion bonus multiplier (10%, 20%, 30%) ✓
- 24h auto-refresh timing ✓
- Pick 3 mixed difficulty ✓
- Handle missing mission IDs gracefully ✓
- Save state persistence ✓

**DailyRewardService (15 tests)**
- Get current tier by day ✓
- Claim reward increments day ✓
- Wrap around day 7 → day 1 ✓
- Streak increment on wrap ✓
- Streak reset if >3 days missed ✓
- Bonus multiplier application ✓
- Can't claim twice in 20h ✓

**EventService (10 tests)**
- Load event catalog ✓
- Check active by time range ✓
- Get event missions ✓
- Filter inactive events ✓
- Handle overlapping events ✓

**UI Tests (10 tests)**
- MissionsScreen show/hide lifecycle
- Mission card click → modal
- Claim button disabled until 100%
- DailyRewardScreen spin animation
- Streak display update

### 5.2 PlayMode Tests (~15)

- Full mission → complete → claim → reward flow
- Daily spin animation + claim
- Event active during time window
- Mission progress persists across loads

---

## 6. Catalog Data

**Initial missions (pool of 20+):**
- Run 500m, 1000m, 2000m (Easy, Normal, Hard)
- Collect 50, 100, 200 coins (Easy, Normal, Hard)
- Hit 10, 15, 20 combo (Easy, Normal, Hard)
- Use power-up 3, 5, 8 times
- Use specific character (Courier/Rogue/Tank) 3 times

**Daily reward tiers (7-day cycle):**
- Day 1: 100 coins
- Day 2: 100 coins
- Day 3: 150 coins + 1 key
- Day 4: 100 coins
- Day 5: 150 coins
- Day 6: 100 coins
- Day 7: 200 coins + 2 keys (bonus day)

**Active events (Q1 2026):**
- **Spring Challenge** (Jan-Mar): Run missions, leaderboard
- **Easter Sprint** (Easter week): 7-day limited
- **Spring Season Pass** (Ongoing): cosmetic rewards

---

## 7. Commits & Handoff

**Commit 1:** Data models + MissionService
**Commit 2:** DailyRewardService + EventService
**Commit 3:** Missions UI + tests
**Commit 4:** Daily UI + Events UI + full integration
**Final commit:** M4 handoff documentation + verification

After each commit: `PRODUCTION_HANDOFF.md` updated with M4 completion state.

---

## 8. Known Constraints

- **No network:** Events/missions are local definitions (no server sync in M4; added in M5)
- **No A/B testing:** No variant missions yet (added in M5+ with Remote Config)
- **No cosmetics as rewards:** Daily day 7 reward is coins (cosmetics added in M6)
- **No animations:** Missions/daily screens are static UI (animations added in M6 VFX)

---

## Next Phase (M5)

- Firebase integration (Remote Config for mission pool, events)
- Analytics event dispatch (all mission/daily events)
- Cloud save sync for mission state
- In-app purchase to refresh mission set early (optional)

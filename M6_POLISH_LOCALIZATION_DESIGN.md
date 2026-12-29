# M6: POLISH / LOCALIZATION / ACCESSIBILITY — Design & Implementation Plan

**Phase:** M6 (after M5 Firebase/Analytics)
**Duration:** 3-5 days
**Test Target:** 50+ EditMode tests
**GC Target:** 0 B/frame (asset-driven, pooled animations)

---

## Overview

M6 adds the final polish layer: visual effects, audio, 5-language localization, and accessibility support. All systems maintain 0 B/frame allocation through asset pooling and pre-instantiation.

---

## 1. Visual Effects (VFX)

### 1.1 Mission Complete

**Trigger:** MissionService.OnMissionClaimed
**Effect:**
- Coin pop animation (scale 0→1→0.8, fade out)
- +X coins floating text
- Particle burst (optional, for celebration)
- Duration: 500ms
- Pool size: 20 (reused per mission)

```csharp
public class CoinPopVFX : MonoBehaviour
{
    public void Play(Vector3 position, int coins, Action onComplete)
    {
        // Animate: scale 0→1 (200ms), hold (100ms), scale 1→0 (200ms)
        // Fade: opacity 1→0 over 500ms
        // Follow arc upward during animation
    }
}
```

### 1.2 Daily Reward Claimed

**Trigger:** DailyRewardService.OnDailyRewardClaimed
**Effect:**
- Spinning coin (3D rotate, 360° over 500ms)
- Scale pulse (1→1.2→1 over 300ms)
- Glow (bloom effect, opacity 0→1→0)
- Day number increment animation

### 1.3 Streak Milestone

**Trigger:** DailyRewardService streak hits 7, 14, 21, 30, etc.
**Effect:**
- Fireworks (5 burst particles, spread pattern)
- Screen shake (amplitude 2px, duration 300ms)
- Flash (white overlay, fade 1→0 over 200ms)
- Sound: fanfare jingle

### 1.4 Mission/Event Activation

**Trigger:** Event activated or new missions loaded
**Effect:**
- Slide-in animation (UI panel slides from edge)
- Fade in (opacity 0→1 over 300ms)
- Scale pop (0.8→1.1→1 over 300ms)

### 1.5 Run End Screen

**Trigger:** GameplaySystem.OnRunEnd
**Effect:**
- Score counter (animated from 0 to final, 1s duration)
- Coin counter (animated, +X coins pop for each milestone)
- Combo flash (opacity pulse on max combo display)
- Best score highlight (glow + scale on new best)

---

## 2. Audio System

### 2.1 SFX (Sound Effects)

**Clips:**
- `mission_complete.wav` (200ms, happy chime)
- `daily_reward_claim.wav` (300ms, coin jingle)
- `daily_milestone.wav` (500ms, fanfare)
- `event_activated.wav` (400ms, trumpet)
- `character_unlocked.wav` (300ms, success chime)
- `streak_lost.wav` (200ms, sad sound)

**Implementation:**
- AudioSource pooling (10 reused sources)
- 0 B/frame (pre-instantiated sources)
- Mute-able via settings (accessibility)
- Volume slider (music/SFX independent)

```csharp
public class AudioManager : MonoBehaviour
{
    public void PlaySFX(string clipName, float volume = 1.0f)
    {
        var source = _audioPool.Get();
        source.clip = _sfxClips[clipName];
        source.volume = volume * _sfxVolume;
        source.Play();
    }
}
```

### 2.2 Music (Adaptive)

**Stems:**
- `base.ogg` (looping 2-bar beat, 120 BPM)
- `intensity_1.ogg` (adds drums/bass, 2 layers)
- `intensity_2.ogg` (adds melody, full mix)

**Layers:**
- Home screen: base only
- Run start: base + intensity_1 (builds energy)
- Run going well: base + intensity_1 + intensity_2 (full mix)
- Run crashing: fade to base (reduces energy)

**Implementation:**
- 3 AudioSources (crossfade stems)
- Play/pause on app lifecycle
- Music volume independent of SFX

---

## 3. Localization (5 Languages)

### 3.1 Languages

1. **English (en)** — Default
2. **Spanish (es)** — Latin American
3. **German (de)** — Formal
4. **French (fr)** — European
5. **Japanese (ja)** — Hiragana + Kanji

### 3.2 String Table

**Keys:** 12,689 (from M3 LocalizationKey enum)

**Categories:**
- UI Labels (600 keys)
- Descriptions (400 keys)
- Missions (500 keys)
- Events (300 keys)
- Notifications (200 keys)
- Settings (200 keys)
- Errors (100 keys)

**Format:** JSON (Newtonsoft.Json for parsing)

```json
{
  "en": {
    "ui.home.play": "Play",
    "ui.missions.title": "Missions",
    "mission_easy_1_desc": "Run 500m"
  },
  "es": {
    "ui.home.play": "Jugar",
    "ui.missions.title": "Misiones",
    "mission_easy_1_desc": "Corre 500m"
  }
}
```

### 3.3 Language Selection

**UI:**
- Settings screen → Language picker
- Select from 5 options (flags + native names)
- Persist to save (SettingsSlice.locale)
- Reload all UI text on change

**Default:**
- System language if supported
- Fallback to English

**Implementation:**
- LocalizationService.SetLocale(string)
- Event dispatch on locale change
- UI screens re-render on change
- 0 B/frame hot path (string caching)

---

## 4. Accessibility

### 4.1 Screen Readers

**Support:**
- All UI buttons have accessibility labels
- Text fields speak field name + placeholder
- Mission/daily/event descriptions read aloud
- Leaderboard entries describe rank + score + player

**Implementation:**
- Unity's EventSystem + GraphicRaycaster
- UI.Selectable with custom labels
- TextMeshPro accessibility text

```csharp
graphic.SetAccessibilityLabel($"Mission: {mission.Title}, {mission.Description}");
```

### 4.2 Colorblind Modes

**Palettes:**
- **Normal (default):** Current colors
- **Protanopia:** Red-yellow confusion (simulate)
- **Deuteranopia:** Green-red confusion (simulate)
- **Tritanopia:** Blue-yellow confusion (simulate)

**Implementation:**
- SettingsSlice.colorblindMode
- Material override shader (simulate color blindness)
- 4 color palette variants
- Apply via post-process override

### 4.3 Reduced Motion

**When enabled:**
- Disable all animations (instant show/hide)
- Disable particle effects
- Disable screen shake
- Disable parallax scrolling
- Keep audio

**Implementation:**
- SettingsSlice.reducedMotion
- AnimationStopper component (checks setting before play)
- 0 B/frame overhead

```csharp
if (!SettingsService.Instance.ReducedMotion)
{
    animator.SetTrigger("popAnimation");
}
```

### 4.4 High Contrast

**Mode:**
- Increase text contrast (black on white / white on black)
- Thicker borders on UI elements
- Larger default font
- More saturated colors

**Implementation:**
- Alternative UI theme (prefabs)
- TextMeshPro font size scaling
- Outline shader on all text

---

## 5. UI Screens (M6 Additions)

### 5.1 Leaderboard Screen

**Layout:**
```
┌──────────────────────────────┐
│ LEADERBOARD        [filters] │
├──────────────────────────────┤
│ 1. Player 1        1500 pts  │
│ 2. Player 2        1200 pts  │
│ 3. Me              800 pts   │
│ 4. Player 3        600 pts   │
│ ...                          │
│ [SIGN IN] or [SIGN OUT]      │
└──────────────────────────────┘
```

**Features:**
- Fetch from Play Games
- Show top 25 + player rank
- Filter by leaderboard (distance, coins, streak)
- Highlight player row
- Swipe left/right to change leaderboard

### 5.2 Achievements Screen

**Layout:**
```
┌──────────────────────────────┐
│ ACHIEVEMENTS      [progress] │
├──────────────────────────────┤
│ ✓ Starter (1km)         100% │
│ ◐ Explorer (10km)        30% │
│ ◯ Athlete (100km)         0% │
│ ✓ Collector (1k coins)  100% │
│ ...                          │
└──────────────────────────────┘
```

**Features:**
- Show all achievements
- Display progress (%)
- Unlock animation on completion
- Trophy/medal icon
- Share achievement (M7+)

### 5.3 Settings Refinements

**New options:**
- Accessibility: Screen reader, Colorblind mode, Reduced motion
- Audio: Music volume, SFX volume, Haptics toggle
- Display: Language, Theme (dark/light)
- Privacy: Data usage, Analytics consent
- Support: Contact, FAQ, Rate game

---

## 6. Implementation Plan

### Phase 6.1: VFX (1 day)

**Files:**
- `CoinPopVFX.cs` — Pooled coin pop animations
- `StreakMilestoneVFX.cs` — Fireworks + screen shake
- `UISlideInVFX.cs` — Slide-in animations
- `VFXPool.cs` — Object pooling manager

**Tests (10):**
- Coin pop animation timing ✓
- Streak milestone particles ✓
- Pool reuse ✓
- 0 B/frame verification ✓

### Phase 6.2: Audio (1 day)

**Files:**
- `AudioManager.cs` — SFX pooling + playback
- `MusicManager.cs` — Adaptive music stems
- `SFXClips.cs` — Audio clip constants

**Tests (8):**
- Play SFX ✓
- Music stem crossfade ✓
- Volume control ✓
- Mute on accessibility ✓

### Phase 6.3: Localization (1 day)

**Files:**
- `LocalizationService.cs` — Enhanced with 5 locales
- `LocaleData.json` — String table (12k+ keys × 5 langs)
- `LanguagePicker.cs` — UI for language selection

**Tests (12):**
- Load all 5 locales ✓
- Switch locale at runtime ✓
- Fallback to EN ✓
- Format strings (e.g., "earned {0} coins") ✓
- RTL layout (ja) ✓

### Phase 6.4: Accessibility (1 day)

**Files:**
- `AccessibilityManager.cs` — Centralized settings
- `ColorblindShader.cs` — Protanopia/Deuteranopia/Tritanopia
- `HighContrastTheme.cs` — Increased contrast UI
- `ReducedMotionAnimator.cs` — Conditional animations

**Tests (10):**
- Screen reader labels ✓
- Colorblind palette swap ✓
- Reduced motion disable animations ✓
- High contrast theme ✓

### Phase 6.5: UI Screens (1 day)

**Files:**
- `LeaderboardScreen.cs` — Fetch + display
- `AchievementsScreen.cs` — Progress + unlock animations
- `EnhancedSettingsScreen.cs` — New accessibility options

**Tests (10):**
- Leaderboard fetch ✓
- Achievement unlock animation ✓
- Settings persist ✓

---

## 7. Test Plan

### EditMode Tests (50+)

**VFX (10):**
- Animation timing ✓
- Pool allocation ✓
- Reuse verification ✓

**Audio (8):**
- SFX playback ✓
- Volume scaling ✓
- Mute state ✓

**Localization (12):**
- Locale loading ✓
- Key lookups ✓
- Format strings ✓
- RTL handling ✓

**Accessibility (10):**
- Colorblind simulation ✓
- Reduced motion ✓
- High contrast ✓

**UI (10):**
- Leaderboard display ✓
- Achievement progress ✓
- Settings persistence ✓

---

## 8. Commits & Handoff

**Commit 1:** M6 VFX system + tests
**Commit 2:** M6 Audio system + tests
**Commit 3:** M6 Localization (5 languages) + tests
**Commit 4:** M6 Accessibility + tests
**Commit 5:** M6 UI screens + polish pass
**Final commit:** M6 handoff documentation

---

## 9. Production Checklist

**Before shipping M6:**
- ✅ All VFX pooled (0 B/frame)
- ✅ All audio plays correctly
- ✅ All 5 locales fully translated
- ✅ Accessibility modes tested
- ✅ 50+ EditMode tests passing
- ✅ No new compiler warnings
- ✅ Performance profiling complete
- ✅ Screen reader tested on device
- ✅ Colorblind modes verified
- ✅ All animations skip on reduced motion

---

## Next Phase (M7): Release & AAB Build

After M6 completes:
- Android AAB build (IL2CPP, arm64-v8a)
- Play Asset Delivery configuration
- Play Console listing + screenshots
- Data safety form completion
- Release notes + changelog
- Automated build pipeline

---

**Status: M6 Ready to Build** ✅

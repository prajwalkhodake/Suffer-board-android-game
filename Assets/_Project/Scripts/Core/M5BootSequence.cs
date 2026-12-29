using System;
using System.Threading.Tasks;
using UnityEngine;
using Suffer.Data;
using Suffer.Services;

namespace Suffer
{
    /// <summary>
    /// M5 Boot Sequence coordinator.
    /// Initializes all Firebase services and core systems in the correct order.
    /// 
    /// Boot sequence:
    /// 1. Initialize Analytics (immediate, to track boot)
    /// 2. Load Local Save
    /// 3. Try Cloud Sync (fetch newer save if available)
    /// 4. Initialize Remote Config (live event pool, feature flags)
    /// 5. Initialize Mission/Daily/Event Services (uses Remote Config)
    /// 6. Optionally SignIn to Play Games
    /// 7. Mark boot complete (analytics)
    /// </summary>
    public class M5BootSequence : MonoBehaviour
    {
        [SerializeField] private bool _enableCloudSync = true;
        [SerializeField] private bool _enablePlayGames = true;

        private IAnalyticsService _analytics;
        private ICrashReportingService _crashReporting;
        private IRemoteConfigService _remoteConfig;
        private ICloudSaveService _cloudSave;
        private IPlayGamesService _playGames;
        private ISaveService _saveService;

        // ────────────────────────────────────────────────────────────────────────────────────────────

        private async void Awake()
        {
            DontDestroyOnLoad(gameObject);

            try
            {
                await BootAsync();
            }
            catch (Exception ex)
            {
                Log.Error($"[M5BootSequence] Boot failed: {ex.Message}");
                // Fall back to continue with defaults
            }
        }

        private async Task BootAsync()
        {
            Log.Info("[M5BootSequence] Starting boot sequence...");

            // ── Step 1: Initialize Analytics (immediate) ──────────────────────────────────────────

            _analytics = new FirebaseAnalyticsService();
            await (_analytics as FirebaseAnalyticsService).InitializeAsync();
            ServiceLocator.Register(_analytics);
            _analytics.StartSession();

            Log.Info("[M5BootSequence] ✓ Analytics initialized");

            // ── Step 2: Initialize Crash Reporting ─────────────────────────────────────────────────

            _crashReporting = new FirebaseCrashReportingService();
            (_crashReporting as FirebaseCrashReportingService).Initialize();
            ServiceLocator.Register(_crashReporting);

            Log.Info("[M5BootSequence] ✓ Crash Reporting initialized");

            // ── Step 3: Initialize Remote Config ───────────────────────────────────────────────────

            _remoteConfig = new FirebaseRemoteConfigService();
            await (_remoteConfig as FirebaseRemoteConfigService).InitializeAsync();
            ServiceLocator.Register(_remoteConfig);

            Log.Info("[M5BootSequence] ✓ Remote Config initialized");

            // ── Step 4: Load Local Save ──────────────────────────────────────────────────────────

            _saveService = new SaveService(); // Assuming SaveService exists from M3
            var localSave = await _saveService.LoadAsync();

            Log.Info("[M5BootSequence] ✓ Local save loaded");

            // ── Step 5: Try Cloud Sync (optional) ────────────────────────────────────────────────

            SaveSnapshot cloudSave = null;
            if (_enableCloudSync)
            {
                try
                {
                    _cloudSave = new FirebaseCloudSaveService();
                    var downloadResult = await _cloudSave.DownloadAsync();
                    
                    if (downloadResult.IsSuccess)
                    {
                        cloudSave = downloadResult.Value;
                        
                        // Merge saves
                        if (_cloudSave.IsCloudNewer(localSave, cloudSave))
                        {
                            Log.Info("[M5BootSequence] Cloud save is newer; merging...");
                            var mergedResult = await _cloudSave.ResolveConflictAsync(localSave, cloudSave);
                            if (mergedResult.IsSuccess)
                            {
                                localSave = mergedResult.Value;
                                await _saveService.SaveAsync();
                            }
                        }
                    }
                    
                    ServiceLocator.Register(_cloudSave);
                    Log.Info("[M5BootSequence] ✓ Cloud save sync complete");
                }
                catch (Exception ex)
                {
                    Log.Warning($"[M5BootSequence] Cloud sync failed: {ex.Message}; using local save");
                    // Continue with local save
                }
            }

            // ── Step 6: Initialize Mission/Daily/Event Services ───────────────────────────────────

            var missionService = new MissionService(_saveService, new SystemTimeProvider());
            await missionService.BootAsync();
            ServiceLocator.Register<IMissionService>(missionService);

            var dailyRewardService = new DailyRewardService(_saveService, new SystemTimeProvider());
            await dailyRewardService.BootAsync();
            ServiceLocator.Register<IDailyRewardService>(dailyRewardService);

            var eventService = new EventService(new SystemTimeProvider(), missionService);
            await eventService.BootAsync();
            ServiceLocator.Register<IEventService>(eventService);

            Log.Info("[M5BootSequence] ✓ Mission/Daily/Event services initialized");

            // ── Step 7: Optionally SignIn to Play Games ──────────────────────────────────────────

            if (_enablePlayGames)
            {
                try
                {
                    _playGames = new PlayGamesService();
                    var signInResult = await _playGames.SignInAsync();
                    
                    if (signInResult.IsSuccess)
                    {
                        _analytics.SetUserId(_playGames.PlayerId);
                        ServiceLocator.Register(_playGames);
                        Log.Info($"[M5BootSequence] ✓ Play Games signed in: {_playGames.PlayerName}");
                    }
                    else
                    {
                        Log.Warning($"[M5BootSequence] Play Games signin failed: {signInResult.ErrorMessage}");
                    }
                }
                catch (Exception ex)
                {
                    Log.Warning($"[M5BootSequence] Play Games initialization failed: {ex.Message}");
                }
            }

            // ── Step 8: Mark boot complete ───────────────────────────────────────────────────────

            _analytics.LogEvent("boot_complete", new System.Collections.Generic.Dictionary<string, object>
            {
                { "boot_time_ms", (DateTime.UtcNow.Ticks - localSave.updatedAtUtcTicks) / 10000 },
                { "cloud_sync_enabled", _enableCloudSync },
                { "play_games_enabled", _enablePlayGames },
            });

            Log.Info("[M5BootSequence] ✓ Boot sequence complete!");
        }

        // ────────────────────────────────────────────────────────────────────────────────────────────

        private void OnDestroy()
        {
            // Clean shutdown
            if (_analytics != null)
            {
                _analytics.EndSession();
            }
        }
    }
}

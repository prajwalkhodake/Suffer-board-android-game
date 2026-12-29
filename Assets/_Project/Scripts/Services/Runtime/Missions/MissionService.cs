using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using Suffer.Data;

namespace Suffer.Services
{
    /// <summary>
    /// Mission progression service (M4+).
    /// Manages active mission set, progress tracking, rewards, and auto-refresh.
    /// 
    /// Thread safety: All calls must be from main thread (uses UnityEngine.Random, Time, etc.)
    /// GC allocation budget: 0 B/frame in normal operation (allocates only on refresh, 10ms budget).
    /// </summary>
    public class MissionService : IMissionService
    {
        private readonly ISaveService _saveService;
        private readonly ITimeProvider _timeProvider;
        private readonly List<MissionDefinition> _catalog;
        private MissionsSlice _state;
        private List<MissionDefinition> _easyPool;
        private List<MissionDefinition> _normalPool;
        private List<MissionDefinition> _hardPool;

        public event Action<MissionCompletedEvent> OnMissionCompleted;
        public event Action<MissionClaimedEvent> OnMissionClaimed;

        public MissionService(ISaveService saveService, ITimeProvider timeProvider)
        {
            _saveService = saveService;
            _timeProvider = timeProvider;
            _catalog = new List<MissionDefinition>();
            _easyPool = new List<MissionDefinition>();
            _normalPool = new List<MissionDefinition>();
            _hardPool = new List<MissionDefinition>();
        }

        // ────────────────────────────────────────────────────────────────────────────────────────────

        /// <summary>Load mission catalog from definitions + initialize save state.</summary>
        public async Task BootAsync()
        {
            // Load catalog from CatalogManifest (asset references to ScriptableObjects)
            var manifest = Resources.Load<CatalogManifest>("Catalogs/MissionCatalog");
            if (manifest == null)
            {
                Log.Warning("[MissionService] Mission catalog not found in Resources; starting with empty set");
                _catalog.Clear();
                InitializeState();
                return;
            }

            // Load each mission definition
            _catalog.Clear();
            foreach (var missionAsset in manifest.missions)
            {
                if (missionAsset != null)
                {
                    _catalog.Add(missionAsset);
                }
            }

            Log.Info($"[MissionService] Loaded {_catalog.Count} mission definitions");

            // Build difficulty pools
            RebuildDifficultyPools();

            // Load save state
            var save = await _saveService.LoadAsync();
            _state = save.slices.missions ?? new MissionsSlice();

            // Initialize if empty
            if (_state.ActiveMissions == null)
            {
                InitializeState();
            }

            // Auto-refresh if needed
            if (ShouldRefresh())
            {
                await RefreshMissionsAsync();
            }
        }

        private void InitializeState()
        {
            _state = new MissionsSlice
            {
                ActiveMissions = new List<MissionState>(),
                CompletedMissions = new List<MissionState>(),
                CompletionBonus = 0,
                LastResetUtcTicks = _timeProvider.UtcNowTicks,
                TodayCompletedCount = 0,
            };
        }

        private void RebuildDifficultyPools()
        {
            _easyPool.Clear();
            _normalPool.Clear();
            _hardPool.Clear();

            foreach (var mission in _catalog)
            {
                if (mission.Difficulty == MissionDifficulty.Easy)
                    _easyPool.Add(mission);
                else if (mission.Difficulty == MissionDifficulty.Normal)
                    _normalPool.Add(mission);
                else if (mission.Difficulty == MissionDifficulty.Hard)
                    _hardPool.Add(mission);
            }

            Log.Info($"[MissionService] Difficulty pools: Easy={_easyPool.Count}, Normal={_normalPool.Count}, Hard={_hardPool.Count}");
        }

        // ────────────────────────────────────────────────────────────────────────────────────────────
        // State Queries
        // ────────────────────────────────────────────────────────────────────────────────────────────

        public IReadOnlyList<MissionState> GetActiveMissions()
        {
            return _state.ActiveMissions.AsReadOnly();
        }

        public int GetCompletionBonus()
        {
            // +10% per 3 completed, capped at 30%
            return Mathf.Min(_state.TodayCompletedCount / 3 * 10, 30);
        }

        public TimeSpan GetTimeUntilRefresh()
        {
            var lastReset = new DateTime(_state.LastResetUtcTicks, DateTimeKind.Utc);
            var nextReset = lastReset.AddHours(24);
            var timeRemaining = nextReset - _timeProvider.UtcNow;
            return timeRemaining > TimeSpan.Zero ? timeRemaining : TimeSpan.Zero;
        }

        // ────────────────────────────────────────────────────────────────────────────────────────────
        // Progress Tracking
        // ────────────────────────────────────────────────────────────────────────────────────────────

        public void UpdateMissionProgress(string missionId, float delta)
        {
            var state = _state.ActiveMissions.FirstOrDefault(m => m.MissionId == missionId);
            if (state == null)
            {
                Log.Warning($"[MissionService] UpdateMissionProgress: mission {missionId} not in active set");
                return;
            }

            if (state.IsCompleted)
            {
                return; // Already completed; no more progress
            }

            state.Progress += delta;
            state.Progress = Mathf.Clamp01(state.Progress);

            if (state.Progress >= 1f && !state.IsCompleted)
            {
                state.IsCompleted = true;
                state.CompleteTimeUtcTicks = _timeProvider.UtcNowTicks;

                var def = GetDefinition(missionId);
                if (def != null)
                {
                    OnMissionCompleted?.Invoke(new MissionCompletedEvent
                    {
                        MissionId = missionId,
                        Definition = def,
                        CompletedAtUtcTicks = state.CompleteTimeUtcTicks,
                    });
                }

                _saveService.ScheduleSave();
            }
        }

        public void CompleteMission(string missionId)
        {
            var state = _state.ActiveMissions.FirstOrDefault(m => m.MissionId == missionId);
            if (state == null)
            {
                Log.Warning($"[MissionService] CompleteMission: mission {missionId} not in active set");
                return;
            }

            if (!state.IsCompleted)
            {
                state.Progress = 1f;
                state.IsCompleted = true;
                state.CompleteTimeUtcTicks = _timeProvider.UtcNowTicks;

                var def = GetDefinition(missionId);
                if (def != null)
                {
                    OnMissionCompleted?.Invoke(new MissionCompletedEvent
                    {
                        MissionId = missionId,
                        Definition = def,
                        CompletedAtUtcTicks = state.CompleteTimeUtcTicks,
                    });
                }

                _saveService.ScheduleSave();
            }
        }

        public void ClaimMission(string missionId)
        {
            var state = _state.ActiveMissions.FirstOrDefault(m => m.MissionId == missionId);
            if (state == null || !state.IsCompleted || state.IsClaimed)
            {
                return;
            }

            var def = GetDefinition(missionId);
            if (def == null)
            {
                Log.Warning($"[MissionService] ClaimMission: definition not found for {missionId}");
                return;
            }

            state.IsClaimed = true;

            // Calculate reward with completion bonus
            int baseCoins = def.RewardCoins;
            int bonusPercent = GetCompletionBonus();
            int bonusCoins = Mathf.RoundToInt(baseCoins * bonusPercent / 100f);

            _state.TodayCompletedCount++;

            OnMissionClaimed?.Invoke(new MissionClaimedEvent
            {
                MissionId = missionId,
                CoinsEarned = baseCoins + bonusCoins,
                KeysEarned = def.RewardKeys,
                BonusPercent = bonusPercent,
                ClaimedAtUtcTicks = _timeProvider.UtcNowTicks,
            });

            _saveService.ScheduleSave();
        }

        // ────────────────────────────────────────────────────────────────────────────────────────────
        // Refresh
        // ────────────────────────────────────────────────────────────────────────────────────────────

        public bool ShouldRefresh()
        {
            if (_state.ActiveMissions.Count == 0)
                return true;

            var lastReset = new DateTime(_state.LastResetUtcTicks, DateTimeKind.Utc);
            var nextReset = lastReset.AddHours(24);
            return _timeProvider.UtcNow >= nextReset;
        }

        public void RefreshMissions()
        {
            if (_easyPool.Count == 0 || _normalPool.Count == 0 || _hardPool.Count == 0)
            {
                Log.Warning("[MissionService] RefreshMissions: insufficient mission pools");
                return;
            }

            _state.ActiveMissions.Clear();
            _state.TodayCompletedCount = 0;
            _state.LastResetUtcTicks = _timeProvider.UtcNowTicks;

            // Pick one from each difficulty
            var easy = _easyPool[UnityEngine.Random.Range(0, _easyPool.Count)];
            var normal = _normalPool[UnityEngine.Random.Range(0, _normalPool.Count)];
            var hard = _hardPool[UnityEngine.Random.Range(0, _hardPool.Count)];

            _state.ActiveMissions.Add(new MissionState
            {
                MissionId = easy.MissionId,
                Progress = 0f,
                IsCompleted = false,
                IsClaimed = false,
                StartTimeUtcTicks = _state.LastResetUtcTicks,
                CompleteTimeUtcTicks = 0,
                AttemptCount = 0,
            });

            _state.ActiveMissions.Add(new MissionState
            {
                MissionId = normal.MissionId,
                Progress = 0f,
                IsCompleted = false,
                IsClaimed = false,
                StartTimeUtcTicks = _state.LastResetUtcTicks,
                CompleteTimeUtcTicks = 0,
                AttemptCount = 0,
            });

            _state.ActiveMissions.Add(new MissionState
            {
                MissionId = hard.MissionId,
                Progress = 0f,
                IsCompleted = false,
                IsClaimed = false,
                StartTimeUtcTicks = _state.LastResetUtcTicks,
                CompleteTimeUtcTicks = 0,
                AttemptCount = 0,
            });

            Log.Info($"[MissionService] Refreshed: Easy={easy.MissionId}, Normal={normal.MissionId}, Hard={hard.MissionId}");
            _saveService.ScheduleSave();
        }

        public async Task RefreshMissionsAsync()
        {
            RefreshMissions();
            await _saveService.SaveAsync();
        }

        // ────────────────────────────────────────────────────────────────────────────────────────────
        // Definition Access
        // ────────────────────────────────────────────────────────────────────────────────────────────

        public MissionDefinition GetDefinition(string missionId)
        {
            return _catalog.FirstOrDefault(m => m.MissionId == missionId);
        }
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;
using Suffer.Data;
using Suffer.Services;

namespace Suffer
{
    /// <summary>
    /// Leaderboard Manager (M5.5+).
    /// Submits scores to Play Games leaderboards and tracks achievements.
    /// 
    /// Leaderboards:
    /// - run_distance_global — Total distance run
    /// - coin_collector — Total coins collected
    /// - daily_streak_champion — Highest streak days
    /// - mission_completion_rank — Total missions completed
    /// - event_[eventId]_top_score — Event-specific leaderboard
    /// 
    /// Achievements (M6+):
    /// - Starter, Explorer, Athlete (distance milestones)
    /// - Collector, Millionaire (coin milestones)
    /// - Dedicated, Obsessed (daily streak milestones)
    /// </summary>
    public class LeaderboardManager : MonoBehaviour
    {
        private IPlayGamesService _playGames;
        private IAnalyticsService _analytics;
        private IMissionService _missionService;
        private IDailyRewardService _dailyRewardService;

        // Leaderboard IDs (from Play Games configuration)
        private const string LEADERBOARD_DISTANCE = "run_distance_global";
        private const string LEADERBOARD_COINS = "coin_collector";
        private const string LEADERBOARD_STREAK = "daily_streak_champion";
        private const string LEADERBOARD_MISSIONS = "mission_completion_rank";

        // Track submitted scores to avoid duplicates
        private long _lastSubmittedDistance = 0;
        private long _lastSubmittedCoins = 0;
        private int _lastSubmittedStreak = 0;

        // ────────────────────────────────────────────────────────────────────────────────────────────

        private void OnEnable()
        {
            if (ServiceLocator.TryGet<IPlayGamesService>(out var playGames))
            {
                _playGames = playGames;
            }

            if (ServiceLocator.TryGet<IAnalyticsService>(out var analytics))
            {
                _analytics = analytics;
            }

            if (ServiceLocator.TryGet<IMissionService>(out var missionService))
            {
                _missionService = missionService;
                _missionService.OnMissionClaimed += OnMissionClaimed;
            }

            if (ServiceLocator.TryGet<IDailyRewardService>(out var dailyRewardService))
            {
                _dailyRewardService = dailyRewardService;
                _dailyRewardService.OnDailyRewardClaimed += OnDailyRewardClaimed;
            }

            Log.Info("[LeaderboardManager] Initialized");
        }

        private void OnDisable()
        {
            if (_missionService != null)
            {
                _missionService.OnMissionClaimed -= OnMissionClaimed;
            }

            if (_dailyRewardService != null)
            {
                _dailyRewardService.OnDailyRewardClaimed -= OnDailyRewardClaimed;
            }
        }

        // ────────────────────────────────────────────────────────────────────────────────────────────
        // Public API
        // ────────────────────────────────────────────────────────────────────────────────────────────

        /// <summary>Call from GameplaySystem.OnRunEnd to submit run distance.</summary>
        public async void SubmitRunDistance(float distance, int coinsCollected)
        {
            if (_playGames == null || !_playGames.IsSignedIn)
            {
                return;
            }

            long distanceMeters = Mathf.RoundToInt(distance);

            // Only submit if greater than last submitted
            if (distanceMeters <= _lastSubmittedDistance)
            {
                return;
            }

            _lastSubmittedDistance = distanceMeters;

            var distanceResult = await _playGames.SubmitScoreAsync(LEADERBOARD_DISTANCE, distanceMeters);
            if (distanceResult.IsSuccess)
            {
                Log.Info($"[Leaderboard] Submitted distance: {distanceMeters}m");
            }

            // Also submit coins
            long coinsTotal = coinsCollected;
            if (coinsTotal > _lastSubmittedCoins)
            {
                _lastSubmittedCoins = coinsTotal;
                var coinsResult = await _playGames.SubmitScoreAsync(LEADERBOARD_COINS, coinsTotal);
                if (coinsResult.IsSuccess)
                {
                    Log.Info($"[Leaderboard] Submitted coins: {coinsTotal}");
                }
            }
        }

        /// <summary>Fetch leaderboard data (called from UI).</summary>
        public async void FetchLeaderboard(string leaderboardId, int resultCount = 25)
        {
            if (_playGames == null || !_playGames.IsSignedIn)
            {
                Log.Warning("[LeaderboardManager] Not signed in to Play Games");
                return;
            }

            var result = await _playGames.FetchLeaderboardAsync(leaderboardId, resultCount);
            if (result.IsSuccess)
            {
                var snapshot = result.Value;
                Log.Info($"[Leaderboard] Fetched {snapshot.Rows.Count} rows; player rank: {snapshot.PlayerRank}");
                
                // Dispatch event for UI (M6)
                // SharedEvents.OnLeaderboardFetched?.Invoke(snapshot);
            }
            else
            {
                Log.Warning($"[LeaderboardManager] Fetch failed: {result.ErrorMessage}");
            }
        }

        // ────────────────────────────────────────────────────────────────────────────────────────────
        // Event Handlers
        // ────────────────────────────────────────────────────────────────────────────────────────────

        private void OnMissionClaimed(MissionClaimedEvent evt)
        {
            if (_playGames == null || !_playGames.IsSignedIn)
            {
                return;
            }

            // Submit mission completion count to leaderboard
            // (In production, would query save state for total mission count)
            // For now, just log
            Log.Info("[Leaderboard] Mission claimed; mission count not yet tracked");
        }

        private void OnDailyRewardClaimed(DailyRewardClaimedEvent evt)
        {
            if (_playGames == null || !_playGames.IsSignedIn)
            {
                return;
            }

            // Submit streak milestone to leaderboard
            if (evt.StreakDays > _lastSubmittedStreak)
            {
                _lastSubmittedStreak = evt.StreakDays;
                
                // Only submit at milestones (7, 14, 21, 30, etc.)
                if (evt.StreakDays % 7 == 0)
                {
                    _ = _playGames.SubmitScoreAsync(LEADERBOARD_STREAK, evt.StreakDays);
                    Log.Info($"[Leaderboard] Submitted streak: {evt.StreakDays} days");
                }
            }
        }

        // ────────────────────────────────────────────────────────────────────────────────────────────
        // Singleton Access
        // ────────────────────────────────────────────────────────────────────────────────────────────

        private static LeaderboardManager _instance;

        public static LeaderboardManager Instance
        {
            get
            {
                if (_instance == null)
                {
                    var go = new GameObject("LeaderboardManager");
                    _instance = go.AddComponent<LeaderboardManager>();
                    DontDestroyOnLoad(go);
                }
                return _instance;
            }
        }
    }
}

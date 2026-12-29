using System;
using System.Threading.Tasks;
using UnityEngine;
using Suffer.Data;

namespace Suffer.Services
{
    /// <summary>
    /// Daily reward service (M4+).
    /// Manages the 7-day reward cycle, streak tracking, and time-gated claim.
    /// 
    /// Thread safety: All calls must be from main thread.
    /// GC allocation: 0 B/frame in normal operation.
    /// </summary>
    public class DailyRewardService : IDailyRewardService
    {
        private readonly ISaveService _saveService;
        private readonly ITimeProvider _timeProvider;
        private DailyRewardDefinition _definition;
        private DailyRewardState _state;

        public event Action<DailyRewardClaimedEvent> OnDailyRewardClaimed;

        public DailyRewardService(ISaveService saveService, ITimeProvider timeProvider)
        {
            _saveService = saveService;
            _timeProvider = timeProvider;
        }

        // ────────────────────────────────────────────────────────────────────────────────────────────

        /// <summary>Load daily reward definition + initialize save state.</summary>
        public async Task BootAsync()
        {
            // Load definition from Resources
            _definition = Resources.Load<DailyRewardDefinition>("Catalogs/DailyRewardCatalog");
            if (_definition == null)
            {
                Log.Warning("[DailyRewardService] Daily reward catalog not found; creating default");
                _definition = CreateDefault();
            }

            // Load save state
            var save = await _saveService.LoadAsync();
            _state = save.slices.events?.dailyRewardState ?? new DailyRewardState
            {
                CurrentDayNumber = 1,
                StreakDays = 0,
                LastClaimTimeUtcTicks = 0,
                HasClaimedToday = false,
                TotalClaimed = 0,
            };

            // Check for streak reset (if more than N days since last claim and they haven't claimed today)
            CheckStreakReset();
        }

        private static DailyRewardDefinition CreateDefault()
        {
            return new DailyRewardDefinition
            {
                RewardWheel = new System.Collections.Generic.List<DailyRewardTier>
                {
                    new DailyRewardTier { DayNumber = 1, RewardCoins = 100, RewardKeys = 0, RewardId = "" },
                    new DailyRewardTier { DayNumber = 2, RewardCoins = 100, RewardKeys = 0, RewardId = "" },
                    new DailyRewardTier { DayNumber = 3, RewardCoins = 150, RewardKeys = 1, RewardId = "" },
                    new DailyRewardTier { DayNumber = 4, RewardCoins = 100, RewardKeys = 0, RewardId = "" },
                    new DailyRewardTier { DayNumber = 5, RewardCoins = 150, RewardKeys = 0, RewardId = "" },
                    new DailyRewardTier { DayNumber = 6, RewardCoins = 100, RewardKeys = 1, RewardId = "" },
                    new DailyRewardTier { DayNumber = 7, RewardCoins = 200, RewardKeys = 2, RewardId = "" },
                },
                StreakResetDays = 3,
                BonusMultiplierPerDay = 1.1f,
            };
        }

        private void CheckStreakReset()
        {
            if (_state.HasClaimedToday || _definition.StreakResetDays <= 0)
                return;

            var lastClaim = new DateTime(_state.LastClaimTimeUtcTicks, DateTimeKind.Utc);
            var daysSinceClaim = (_timeProvider.UtcNow - lastClaim).TotalDays;

            if (daysSinceClaim > _definition.StreakResetDays)
            {
                Log.Info($"[DailyRewardService] Streak reset (missed {daysSinceClaim:F1} days)");
                _state.StreakDays = 0;
                _state.CurrentDayNumber = 1;
            }
        }

        // ────────────────────────────────────────────────────────────────────────────────────────────
        // State Queries
        // ────────────────────────────────────────────────────────────────────────────────────────────

        public DailyRewardState GetState()
        {
            return _state;
        }

        public DailyRewardTier GetCurrentReward()
        {
            // Ensure day is in valid range
            var dayIndex = Mathf.Clamp(_state.CurrentDayNumber - 1, 0, _definition.RewardWheel.Count - 1);
            return _definition.RewardWheel[dayIndex];
        }

        public bool CanClaimToday()
        {
            if (!_state.HasClaimedToday)
                return true;

            var lastClaim = new DateTime(_state.LastClaimTimeUtcTicks, DateTimeKind.Utc);
            var nextClaimTime = lastClaim.AddHours(20); // Allow claim after 20h (buffer before reset)
            return _timeProvider.UtcNow >= nextClaimTime;
        }

        public TimeSpan GetTimeUntilNextClaim()
        {
            if (CanClaimToday())
                return TimeSpan.Zero;

            var lastClaim = new DateTime(_state.LastClaimTimeUtcTicks, DateTimeKind.Utc);
            var nextClaimTime = lastClaim.AddHours(20);
            var timeRemaining = nextClaimTime - _timeProvider.UtcNow;
            return timeRemaining > TimeSpan.Zero ? timeRemaining : TimeSpan.Zero;
        }

        public int GetStreakDaysRemaining()
        {
            if (_definition.StreakResetDays <= 0)
                return int.MaxValue;

            if (!_state.HasClaimedToday)
                return _definition.StreakResetDays;

            var lastClaim = new DateTime(_state.LastClaimTimeUtcTicks, DateTimeKind.Utc);
            var daysSinceClaim = (_timeProvider.UtcNow - lastClaim).TotalDays;
            var daysRemaining = _definition.StreakResetDays - daysSinceClaim;

            return Mathf.Max(0, Mathf.FloorToInt((float)daysRemaining) + 1);
        }

        // ────────────────────────────────────────────────────────────────────────────────────────────
        // Claim
        // ────────────────────────────────────────────────────────────────────────────────────────────

        public void ClaimReward()
        {
            if (!CanClaimToday())
            {
                Log.Warning("[DailyRewardService] ClaimReward: cannot claim yet (time-gated)");
                return;
            }

            var tier = GetCurrentReward();

            // Apply bonus multiplier based on streak
            int coinsEarned = tier.RewardCoins;
            int keysEarned = tier.RewardKeys;

            if (_state.StreakDays > 0 && _definition.BonusMultiplierPerDay > 1f)
            {
                float multiplier = Mathf.Pow(_definition.BonusMultiplierPerDay, _state.StreakDays);
                coinsEarned = Mathf.RoundToInt(coinsEarned * multiplier);
                // Keys don't get multiplier (cosmetic tier)
            }

            // Advance day and streak
            _state.CurrentDayNumber++;
            if (_state.CurrentDayNumber > _definition.RewardWheel.Count)
            {
                _state.CurrentDayNumber = 1;
                _state.StreakDays++;
                Log.Info($"[DailyRewardService] Completed cycle, streak now {_state.StreakDays}");
            }

            _state.LastClaimTimeUtcTicks = _timeProvider.UtcNowTicks;
            _state.HasClaimedToday = true;
            _state.TotalClaimed++;

            OnDailyRewardClaimed?.Invoke(new DailyRewardClaimedEvent
            {
                Coins = coinsEarned,
                Keys = keysEarned,
                DayNumber = _state.CurrentDayNumber - 1, // Report the day just claimed, not next
                StreakDays = _state.StreakDays,
                ClaimedAtUtcTicks = _state.LastClaimTimeUtcTicks,
            });

            _saveService.ScheduleSave();
        }

        /// <summary>Call daily at ~00:00 UTC to reset HasClaimedToday flag (called by backend logic, not gameplay).</summary>
        public void ResetDailyFlag()
        {
            _state.HasClaimedToday = false;
            _saveService.ScheduleSave();
        }
    }
}

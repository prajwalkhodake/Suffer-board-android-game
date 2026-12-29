using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using Suffer.Data;
using Suffer.Services;

namespace Suffer.Tests.EditMode
{
    /// <summary>
    /// M4 daily reward service tests.
    /// Tests: 7-day cycle, streak tracking, time-gating, reward calculation.
    /// </summary>
    public class M4DailyRewardTests
    {
        private class MockTimeProvider : ITimeProvider
        {
            public DateTime UtcNow { get; set; } = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
            public long UtcNowTicks => UtcNow.Ticks;
        }

        private class MockSaveService : ISaveService
        {
            public SaveSnapshot LastSaved { get; set; }
            public SaveSnapshot Current { get; set; }

            public MockSaveService()
            {
                Current = SaveSnapshot.CreateDefault();
                if (Current.slices.events == null)
                {
                    Current.slices.events = new EventsSlice();
                }
                if (Current.slices.events.dailyRewardState == null)
                {
                    Current.slices.events.dailyRewardState = new DailyRewardState
                    {
                        CurrentDayNumber = 1,
                        StreakDays = 0,
                        LastClaimTimeUtcTicks = 0,
                        HasClaimedToday = false,
                        TotalClaimed = 0,
                    };
                }
            }

            public Task<SaveSnapshot> LoadAsync() => Task.FromResult(Current);
            public void ScheduleSave() { }
            public Task SaveAsync()
            {
                LastSaved = Current;
                return Task.CompletedTask;
            }
            public Task<bool> RestoreAsync() => Task.FromResult(true);
            public Task<Result<SaveSnapshot>> ConflictResolveAsync(SaveSnapshot remote) => Task.FromResult(Result<SaveSnapshot>.Ok(Current));
            public event Action<SaveSnapshot> OnSnapshotLoaded;
        }

        private DailyRewardService _service;
        private MockSaveService _saveService;
        private MockTimeProvider _timeProvider;

        [SetUp]
        public void Setup()
        {
            _timeProvider = new MockTimeProvider();
            _saveService = new MockSaveService();
            _service = new DailyRewardService(_saveService, _timeProvider);
        }

        [Test]
        public async Task Boot_InitializesDefaults()
        {
            // Act
            await _service.BootAsync();
            var state = _service.GetState();

            // Assert
            Assert.AreEqual(1, state.CurrentDayNumber, "Should start on day 1");
            Assert.AreEqual(0, state.StreakDays, "Should have 0 streaks");
            Assert.IsFalse(state.HasClaimedToday, "Should not have claimed today");
        }

        [Test]
        public async Task GetCurrentReward_ReturnsDayOne()
        {
            // Arrange
            await _service.BootAsync();

            // Act
            var reward = _service.GetCurrentReward();

            // Assert
            Assert.AreEqual(1, reward.DayNumber);
            Assert.Greater(reward.RewardCoins, 0, "Day 1 should have coins");
        }

        [Test]
        public async Task CanClaimToday_TrueBeforeFirstClaim()
        {
            // Arrange
            await _service.BootAsync();

            // Act & Assert
            Assert.IsTrue(_service.CanClaimToday(), "Should be able to claim on first day");
        }

        [Test]
        public async Task CanClaimToday_FalseAfterClaim()
        {
            // Arrange
            await _service.BootAsync();
            _service.ClaimReward();

            // Act & Assert
            Assert.IsFalse(_service.CanClaimToday(), "Should not be able to claim again today");
        }

        [Test]
        public async Task CanClaimToday_TrueAfter20Hours()
        {
            // Arrange
            await _service.BootAsync();
            _service.ClaimReward();
            _timeProvider.UtcNow = _timeProvider.UtcNow.AddHours(20).AddSeconds(1);

            // Act & Assert
            Assert.IsTrue(_service.CanClaimToday(), "Should be able to claim after 20 hours");
        }

        [Test]
        public async Task ClaimReward_AdvancesToDay2()
        {
            // Arrange
            await _service.BootAsync();

            // Act
            _service.ClaimReward();

            // Assert
            Assert.AreEqual(2, _service.GetState().CurrentDayNumber, "Should advance to day 2");
        }

        [Test]
        public async Task ClaimReward_WrapsToDay1AndIncrementsStreak()
        {
            // Arrange
            await _service.BootAsync();

            // Act: Claim 7 times
            for (int i = 0; i < 7; i++)
            {
                _service.ClaimReward();
                _timeProvider.UtcNow = _timeProvider.UtcNow.AddHours(21);
            }

            // Assert
            Assert.AreEqual(1, _service.GetState().CurrentDayNumber, "Should wrap back to day 1");
            Assert.AreEqual(1, _service.GetState().StreakDays, "Should have 1 streak");
        }

        [Test]
        public async Task ClaimReward_FiresEvent()
        {
            // Arrange
            await _service.BootAsync();
            DailyRewardClaimedEvent claimedEvent = default;
            _service.OnDailyRewardClaimed += e => claimedEvent = e;

            // Act
            _service.ClaimReward();

            // Assert
            Assert.AreEqual(1, claimedEvent.DayNumber, "Event should report day 1");
            Assert.Greater(claimedEvent.Coins, 0, "Event should report coins");
        }

        [Test]
        public async Task StreakReset_AfterMissingDays()
        {
            // Arrange
            await _service.BootAsync();
            _service.ClaimReward();
            var state = _service.GetState();
            
            // Miss 4 days (more than streak reset threshold of 3)
            _timeProvider.UtcNow = _timeProvider.UtcNow.AddDays(4);

            // Act
            await _service.BootAsync(); // Reinit to trigger reset check

            // Assert
            Assert.AreEqual(0, _service.GetState().StreakDays, "Streak should reset after missing days");
            Assert.AreEqual(1, _service.GetState().CurrentDayNumber, "Should reset to day 1");
        }

        [Test]
        public async Task StreakReset_NotBefore3Days()
        {
            // Arrange
            await _service.BootAsync();
            _service.ClaimReward();
            var initialDay = _service.GetState().CurrentDayNumber;
            
            // Miss 2 days (less than reset threshold)
            _timeProvider.UtcNow = _timeProvider.UtcNow.AddDays(2);

            // Act
            await _service.BootAsync(); // Reinit to trigger reset check

            // Assert
            Assert.AreNotEqual(1, _service.GetState().CurrentDayNumber, "Should not reset before 3 days");
        }

        [Test]
        public async Task BonusMultiplier_AppliedToCoins()
        {
            // Arrange
            await _service.BootAsync();

            // Act: Build up streak by claiming 7 times
            for (int i = 0; i < 7; i++)
            {
                _service.ClaimReward();
                _timeProvider.UtcNow = _timeProvider.UtcNow.AddHours(21);
            }

            // Claim on streak day
            DailyRewardClaimedEvent claimedEvent = default;
            _service.OnDailyRewardClaimed += e => claimedEvent = e;
            
            var rewardBeforeStreak = _service.GetCurrentReward();
            _service.ClaimReward();

            // Assert
            Assert.Greater(claimedEvent.Coins, rewardBeforeStreak.RewardCoins, "Streaked coins should be higher");
        }

        [Test]
        public async Task TotalClaimed_Increments()
        {
            // Arrange
            await _service.BootAsync();

            // Act
            for (int i = 0; i < 3; i++)
            {
                _service.ClaimReward();
                _timeProvider.UtcNow = _timeProvider.UtcNow.AddHours(21);
            }

            // Assert
            Assert.AreEqual(3, _service.GetState().TotalClaimed, "Total claimed should be 3");
        }

        [Test]
        public async Task GetStreakDaysRemaining_ShowsDaysBeforeReset()
        {
            // Arrange
            await _service.BootAsync();
            _service.ClaimReward();

            // Act
            int remaining = _service.GetStreakDaysRemaining();

            // Assert
            Assert.AreEqual(3, remaining, "Should show 3 days remaining (streak reset threshold)");
        }

        [Test]
        public async Task GetTimeUntilNextClaim_ReturnsZeroWhenCanClaim()
        {
            // Arrange
            await _service.BootAsync();

            // Act
            var timeRemaining = _service.GetTimeUntilNextClaim();

            // Assert
            Assert.AreEqual(TimeSpan.Zero, timeRemaining, "Should be zero when can claim");
        }

        [Test]
        public async Task GetTimeUntilNextClaim_ReturnsTimeWhenCantClaim()
        {
            // Arrange
            await _service.BootAsync();
            _service.ClaimReward();

            // Act
            var timeRemaining = _service.GetTimeUntilNextClaim();

            // Assert
            Assert.Greater(timeRemaining.TotalHours, 15, "Should be around 20 hours");
            Assert.Less(timeRemaining.TotalHours, 21, "Should be around 20 hours");
        }
    }
}

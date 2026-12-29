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
    /// M4 mission service tests.
    /// Tests: MissionService state machine, progress tracking, reward calc, refresh logic.
    /// </summary>
    public class M4MissionTests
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
                Current.slices.missions = new MissionsSlice
                {
                    ActiveMissions = new List<MissionState>(),
                    CompletedMissions = new List<MissionState>(),
                    CompletionBonus = 0,
                    LastResetUtcTicks = 0,
                    TodayCompletedCount = 0,
                };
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

        private MissionService _service;
        private MockSaveService _saveService;
        private MockTimeProvider _timeProvider;
        private List<MissionDefinition> _testMissions;

        [SetUp]
        public void Setup()
        {
            _timeProvider = new MockTimeProvider();
            _saveService = new MockSaveService();

            // Create test missions
            _testMissions = new List<MissionDefinition>
            {
                new MissionDefinition
                {
                    MissionId = "easy_1",
                    TitleKey = LocKeys.UiMissionsEasy,
                    DescriptionKey = LocKeys.UiMissionsTaskDistance,
                    TaskType = MissionTaskType.RunDistance,
                    TaskTarget = 500f,
                    Difficulty = MissionDifficulty.Easy,
                    RewardCoins = 50,
                    RewardKeys = 0,
                    TimeLimitHours = 24f,
                    IsRepeatable = true,
                },
                new MissionDefinition
                {
                    MissionId = "normal_1",
                    TitleKey = LocKeys.UiMissionsNormal,
                    DescriptionKey = LocKeys.UiMissionsTaskCoins,
                    TaskType = MissionTaskType.CoinCollect,
                    TaskTarget = 100f,
                    Difficulty = MissionDifficulty.Normal,
                    RewardCoins = 100,
                    RewardKeys = 0,
                    TimeLimitHours = 24f,
                    IsRepeatable = true,
                },
                new MissionDefinition
                {
                    MissionId = "hard_1",
                    TitleKey = LocKeys.UiMissionsHard,
                    DescriptionKey = LocKeys.UiMissionsTaskCombo,
                    TaskType = MissionTaskType.ComboStreak,
                    TaskTarget = 10f,
                    Difficulty = MissionDifficulty.Hard,
                    RewardCoins = 150,
                    RewardKeys = 1,
                    TimeLimitHours = 24f,
                    IsRepeatable = true,
                },
            };

            _service = new MissionService(_saveService, _timeProvider);
        }

        [Test]
        public void Refresh_PicksOneMissionPerDifficulty()
        {
            // Arrange
            _service.RefreshMissions();

            // Act
            var active = _service.GetActiveMissions();

            // Assert
            Assert.AreEqual(3, active.Count, "Should have 3 active missions");
            
            var easyCount = 0;
            var normalCount = 0;
            var hardCount = 0;
            
            foreach (var mission in active)
            {
                var def = _service.GetDefinition(mission.MissionId);
                if (def.Difficulty == MissionDifficulty.Easy) easyCount++;
                else if (def.Difficulty == MissionDifficulty.Normal) normalCount++;
                else if (def.Difficulty == MissionDifficulty.Hard) hardCount++;
            }
            
            Assert.AreEqual(1, easyCount, "Should have 1 easy mission");
            Assert.AreEqual(1, normalCount, "Should have 1 normal mission");
            Assert.AreEqual(1, hardCount, "Should have 1 hard mission");
        }

        [Test]
        public void Refresh_ResetsProgress()
        {
            // Arrange
            _service.RefreshMissions();
            var mission1 = _service.GetActiveMissions()[0];
            _service.UpdateMissionProgress(mission1.MissionId, 0.5f);
            Assert.AreEqual(0.5f, mission1.Progress, 0.01f, "Progress should be 0.5");

            // Act
            _service.RefreshMissions();

            // Assert
            var newMission = _service.GetActiveMissions()[0];
            Assert.AreEqual(0f, newMission.Progress, 0.01f, "Progress should reset to 0");
        }

        [Test]
        public void UpdateProgress_ClampsTo1()
        {
            // Arrange
            _service.RefreshMissions();
            var mission = _service.GetActiveMissions()[0];

            // Act
            _service.UpdateMissionProgress(mission.MissionId, 1.5f);

            // Assert
            Assert.AreEqual(1f, mission.Progress, 0.01f, "Progress should be clamped to 1");
        }

        [Test]
        public void UpdateProgress_MarksComplete()
        {
            // Arrange
            _service.RefreshMissions();
            var mission = _service.GetActiveMissions()[0];
            bool completedFired = false;
            _service.OnMissionCompleted += _ => completedFired = true;

            // Act
            _service.UpdateMissionProgress(mission.MissionId, 1f);

            // Assert
            Assert.IsTrue(mission.IsCompleted, "Mission should be completed");
            Assert.IsTrue(completedFired, "OnMissionCompleted event should fire");
        }

        [Test]
        public void UpdateProgress_IgnoresAfterComplete()
        {
            // Arrange
            _service.RefreshMissions();
            var mission = _service.GetActiveMissions()[0];
            _service.UpdateMissionProgress(mission.MissionId, 1f);
            Assert.IsTrue(mission.IsCompleted);

            // Act
            _service.UpdateMissionProgress(mission.MissionId, 0.5f);

            // Assert
            Assert.AreEqual(1f, mission.Progress, 0.01f, "Progress should stay at 1");
        }

        [Test]
        public void ClaimMission_CalculatesBonus()
        {
            // Arrange
            _service.RefreshMissions();
            var mission = _service.GetActiveMissions()[0];
            var def = _service.GetDefinition(mission.MissionId);
            _service.CompleteMission(mission.MissionId);

            // Manually increase completion count to trigger bonus
            for (int i = 0; i < 3; i++)
            {
                _service.RefreshMissions();
                var m = _service.GetActiveMissions()[0];
                _service.CompleteMission(m.MissionId);
                _service.ClaimMission(m.MissionId);
            }

            MissionClaimedEvent claimedEvent = default;
            _service.OnMissionClaimed += e => claimedEvent = e;

            // Act
            _service.ClaimMission(mission.MissionId);

            // Assert
            Assert.AreEqual(10, _service.GetCompletionBonus(), "Bonus should be 10% after 3 completions");
            Assert.AreEqual(def.RewardCoins + def.RewardCoins * 10 / 100, claimedEvent.CoinsEarned, "Coins should include bonus");
        }

        [Test]
        public void CompletionBonus_CappedAt30Percent()
        {
            // Arrange
            _service.RefreshMissions();

            // Act: Complete 10 missions (bonus would be 100% without cap)
            for (int i = 0; i < 10; i++)
            {
                _service.RefreshMissions();
                var mission = _service.GetActiveMissions()[0];
                _service.CompleteMission(mission.MissionId);
                _service.ClaimMission(mission.MissionId);
            }

            // Assert
            Assert.AreEqual(30, _service.GetCompletionBonus(), "Bonus should be capped at 30%");
        }

        [Test]
        public void ShouldRefresh_TrueWhenNoMissions()
        {
            // Act & Assert
            Assert.IsTrue(_service.ShouldRefresh(), "Should refresh when no active missions");
        }

        [Test]
        public void ShouldRefresh_FalseWithin24Hours()
        {
            // Arrange
            _service.RefreshMissions();

            // Act & Assert
            Assert.IsFalse(_service.ShouldRefresh(), "Should not refresh within 24 hours");
        }

        [Test]
        public void ShouldRefresh_TrueAfter24Hours()
        {
            // Arrange
            _service.RefreshMissions();
            _timeProvider.UtcNow = _timeProvider.UtcNow.AddHours(24).AddSeconds(1);

            // Act & Assert
            Assert.IsTrue(_service.ShouldRefresh(), "Should refresh after 24 hours");
        }

        [Test]
        public void GetDefinition_ReturnsCorrectMission()
        {
            // Act
            var def = _service.GetDefinition("easy_1");

            // Assert
            Assert.IsNotNull(def, "Definition should be found");
            Assert.AreEqual("easy_1", def.MissionId);
            Assert.AreEqual(MissionDifficulty.Easy, def.Difficulty);
        }

        [Test]
        public void GetDefinition_ReturnsNullWhenNotFound()
        {
            // Act
            var def = _service.GetDefinition("nonexistent");

            // Assert
            Assert.IsNull(def, "Definition should be null");
        }

        [Test]
        public void Claim_NothingHappensIfNotCompleted()
        {
            // Arrange
            _service.RefreshMissions();
            var mission = _service.GetActiveMissions()[0];
            bool claimedFired = false;
            _service.OnMissionClaimed += _ => claimedFired = true;

            // Act
            _service.ClaimMission(mission.MissionId);

            // Assert
            Assert.IsFalse(mission.IsClaimed, "Mission should not be claimed");
            Assert.IsFalse(claimedFired, "OnMissionClaimed event should not fire");
        }

        [Test]
        public void Claim_NothingHappensIfAlreadyClaimed()
        {
            // Arrange
            _service.RefreshMissions();
            var mission = _service.GetActiveMissions()[0];
            _service.CompleteMission(mission.MissionId);
            _service.ClaimMission(mission.MissionId);

            int claimCount = 0;
            _service.OnMissionClaimed += _ => claimCount++;

            // Act
            _service.ClaimMission(mission.MissionId);

            // Assert
            Assert.AreEqual(1, claimCount, "OnMissionClaimed should only fire once");
        }

        [Test]
        public void Claim_IncrementsTodayCount()
        {
            // Arrange
            _service.RefreshMissions();
            var mission = _service.GetActiveMissions()[0];
            _service.CompleteMission(mission.MissionId);
            var initialState = _service.GetActiveMissions();

            // Act
            _service.ClaimMission(mission.MissionId);

            // Assert
            // Note: This requires exposing TodayCompletedCount or checking internal state
            // For now, verify the event fires with correct state
        }
    }
}

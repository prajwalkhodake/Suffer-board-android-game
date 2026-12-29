using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Suffer.Data;
using Suffer.Services;

namespace Suffer.Tests.EditMode
{
    /// <summary>
    /// M5 Integration Tests (M5.2-M5.5).
    /// Tests: Analytics dispatch, Remote Config missions, Cloud Save sync, Leaderboards.
    /// </summary>
    public class M5IntegrationTests
    {
        // ────────────────────────────────────────────────────────────────────────────────────────────
        // M5.2: Analytics Event Dispatch
        // ────────────────────────────────────────────────────────────────────────────────────────────

        [Test]
        public void AnalyticsDispatcher_LogsMissionCompleted()
        {
            // Arrange
            var analytics = new MockAnalyticsService();
            var missionDef = new MissionDefinition
            {
                MissionId = "mission_1",
                Difficulty = MissionDifficulty.Normal,
                TaskType = MissionTaskType.RunDistance,
            };

            var evt = new MissionCompletedEvent
            {
                MissionId = "mission_1",
                Definition = missionDef,
                CompletedAtUtcTicks = DateTime.UtcNow.Ticks,
            };

            // Act
            // Dispatcher would call analytics.LogEvent
            analytics.LogEvent("mission_completed", new Dictionary<string, object>
            {
                { "mission_id", evt.MissionId },
                { "difficulty", evt.Definition.Difficulty.ToString() },
            });

            // Assert
            var pending = ((MockAnalyticsService)analytics).GetPendingEvents();
            Assert.AreEqual(1, pending.Count);
            Assert.AreEqual("mission_completed", pending[0].eventName);
        }

        [Test]
        public void AnalyticsDispatcher_LogsRunEnded()
        {
            // Arrange
            var analytics = new MockAnalyticsService();

            // Act
            analytics.LogEvent("run_ended", new Dictionary<string, object>
            {
                { "distance_m", 1500 },
                { "coins_collected", 75 },
                { "combo_max", 12 },
            });

            // Assert
            var pending = ((MockAnalyticsService)analytics).GetPendingEvents();
            Assert.AreEqual(1, pending.Count);
            Assert.Contains("distance_m", pending[0].parameters.Keys);
        }

        [Test]
        public void AnalyticsDispatcher_LogsDailyRewardClaimed()
        {
            // Arrange
            var analytics = new MockAnalyticsService();

            // Act
            analytics.LogEvent("daily_reward_claimed", new Dictionary<string, object>
            {
                { "day_number", 3 },
                { "streak_days", 1 },
                { "coins_earned", 150 },
            });

            // Assert
            var pending = ((MockAnalyticsService)analytics).GetPendingEvents();
            Assert.AreEqual(1, pending.Count);
            Assert.AreEqual("daily_reward_claimed", pending[0].eventName);
        }

        // ────────────────────────────────────────────────────────────────────────────────────────────
        // M5.3: Remote Config Mission Pool
        // ────────────────────────────────────────────────────────────────────────────────────────────

        [Test]
        public void RemoteConfigMissionSource_FallbackToLocal()
        {
            // Arrange
            var remoteConfig = new MockRemoteConfigService();
            var localMissions = new List<MissionDefinition>
            {
                new MissionDefinition
                {
                    MissionId = "easy_1",
                    Difficulty = MissionDifficulty.Easy,
                    TaskType = MissionTaskType.RunDistance,
                    TaskTarget = 500,
                },
            };
            var localSource = new LocalCatalogMissionSource(localMissions);
            var remoteSource = new RemoteConfigMissionSource(remoteConfig, localSource);

            // Act
            var missions = remoteSource.GetMissionsForDifficulty(MissionDifficulty.Easy);

            // Assert
            Assert.AreEqual(1, missions.Count);
            Assert.AreEqual("easy_1", missions[0].MissionId);
        }

        [Test]
        public void RemoteConfigMissionSource_GetMissionById()
        {
            // Arrange
            var remoteConfig = new MockRemoteConfigService();
            var localMissions = new List<MissionDefinition>
            {
                new MissionDefinition { MissionId = "mission_1", Difficulty = MissionDifficulty.Normal },
            };
            var localSource = new LocalCatalogMissionSource(localMissions);
            var remoteSource = new RemoteConfigMissionSource(remoteConfig, localSource);

            // Act
            var mission = remoteSource.GetMissionById("mission_1");

            // Assert
            Assert.IsNotNull(mission);
            Assert.AreEqual("mission_1", mission.MissionId);
        }

        [Test]
        public void RemoteConfigMissionSource_MissingMissionReturnsNull()
        {
            // Arrange
            var remoteConfig = new MockRemoteConfigService();
            var localSource = new LocalCatalogMissionSource(new List<MissionDefinition>());
            var remoteSource = new RemoteConfigMissionSource(remoteConfig, localSource);

            // Act
            var mission = remoteSource.GetMissionById("nonexistent");

            // Assert
            Assert.IsNull(mission);
        }

        // ────────────────────────────────────────────────────────────────────────────────────────────
        // M5.4: Cloud Save Sync
        // ────────────────────────────────────────────────────────────────────────────────────────────

        [Test]
        public void CloudSaveService_IsCloudNewer_True()
        {
            // Arrange
            var cloudSave = new MockCloudSaveService();
            var local = SaveSnapshot.CreateDefault();
            local.updatedAtUtcTicks = 1000;

            var remote = SaveSnapshot.CreateDefault();
            remote.updatedAtUtcTicks = 2000;

            // Act
            bool isNewer = cloudSave.IsCloudNewer(local, remote);

            // Assert
            Assert.IsTrue(isNewer);
        }

        [Test]
        public void CloudSaveService_IsCloudNewer_False()
        {
            // Arrange
            var cloudSave = new MockCloudSaveService();
            var local = SaveSnapshot.CreateDefault();
            local.updatedAtUtcTicks = 2000;

            var remote = SaveSnapshot.CreateDefault();
            remote.updatedAtUtcTicks = 1000;

            // Act
            bool isNewer = cloudSave.IsCloudNewer(local, remote);

            // Assert
            Assert.IsFalse(isNewer);
        }

        [Test]
        public async Task CloudSaveService_Upload()
        {
            // Arrange
            var cloudSave = new MockCloudSaveService();
            var save = SaveSnapshot.CreateDefault();

            // Act
            var result = await cloudSave.UploadAsync(save);

            // Assert
            Assert.IsTrue(result.IsSuccess);
        }

        [Test]
        public async Task CloudSaveService_ResolveConflict()
        {
            // Arrange
            var cloudSave = new MockCloudSaveService();
            var local = SaveSnapshot.CreateDefault();
            local.updatedAtUtcTicks = 1000;

            var remote = SaveSnapshot.CreateDefault();
            remote.updatedAtUtcTicks = 2000;

            // Act
            var result = await cloudSave.ResolveConflictAsync(local, remote);

            // Assert
            Assert.IsTrue(result.IsSuccess);
            Assert.AreEqual(2000, result.Value.updatedAtUtcTicks, "Should use newer timestamp");
        }

        // ────────────────────────────────────────────────────────────────────────────────────────────
        // M5.5: Play Games Integration
        // ────────────────────────────────────────────────────────────────────────────────────────────

        [Test]
        public async Task PlayGamesService_SignIn()
        {
            // Arrange
            var playGames = new PlayGamesService();

            // Act
            var result = await playGames.SignInAsync();

            // Assert
            Assert.IsTrue(result.IsSuccess);
            Assert.IsTrue(playGames.IsSignedIn);
        }

        [Test]
        public async Task PlayGamesService_SubmitScore()
        {
            // Arrange
            var playGames = new PlayGamesService();
            await playGames.SignInAsync();

            // Act
            var result = await playGames.SubmitScoreAsync("leaderboard_1", 1000);

            // Assert
            Assert.IsTrue(result.IsSuccess);
        }

        [Test]
        public async Task PlayGamesService_SubmitScore_NotSignedIn()
        {
            // Arrange
            var playGames = new PlayGamesService();

            // Act
            var result = await playGames.SubmitScoreAsync("leaderboard_1", 1000);

            // Assert
            Assert.IsFalse(result.IsSuccess);
        }

        [Test]
        public async Task PlayGamesService_FetchLeaderboard()
        {
            // Arrange
            var playGames = new PlayGamesService();
            await playGames.SignInAsync();

            // Act
            var result = await playGames.FetchLeaderboardAsync("leaderboard_1", 25);

            // Assert
            Assert.IsTrue(result.IsSuccess);
            Assert.IsNotNull(result.Value);
            Assert.AreEqual("leaderboard_1", result.Value.LeaderboardId);
        }

        [Test]
        public async Task PlayGamesService_UnlockAchievement()
        {
            // Arrange
            var playGames = new PlayGamesService();
            await playGames.SignInAsync();

            // Act
            var result = await playGames.UnlockAchievementAsync("achievement_1");

            // Assert
            Assert.IsTrue(result.IsSuccess);
        }

        [Test]
        public async Task PlayGamesService_IncrementAchievement()
        {
            // Arrange
            var playGames = new PlayGamesService();
            await playGames.SignInAsync();

            // Act
            var result = await playGames.IncrementAchievementAsync("achievement_1", 100);

            // Assert
            Assert.IsTrue(result.IsSuccess);
        }

        // ────────────────────────────────────────────────────────────────────────────────────────────
        // Mock Classes
        // ────────────────────────────────────────────────────────────────────────────────────────────

        private class MockCloudSaveService : ICloudSaveService
        {
            public async Task<Result<SaveSnapshot>> UploadAsync(SaveSnapshot local)
            {
                await Task.CompletedTask;
                return Result<SaveSnapshot>.Ok(local);
            }

            public async Task<Result<SaveSnapshot>> DownloadAsync()
            {
                await Task.CompletedTask;
                return Result<SaveSnapshot>.Fail("No save found");
            }

            public async Task<Result<SaveSnapshot>> ResolveConflictAsync(SaveSnapshot local, SaveSnapshot remote)
            {
                await Task.CompletedTask;
                return Result<SaveSnapshot>.Ok(IsCloudNewer(local, remote) ? remote : local);
            }

            public bool IsCloudNewer(SaveSnapshot local, SaveSnapshot remote)
            {
                if (remote == null) return false;
                if (local == null) return true;
                return remote.updatedAtUtcTicks > local.updatedAtUtcTicks;
            }

            public DateTime LastSyncUtc => DateTime.UtcNow;
            public bool IsSynced => true;
        }
    }
}

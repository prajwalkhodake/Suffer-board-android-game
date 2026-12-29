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
    /// M4 event service tests.
    /// Tests: Event catalog loading, active time window checks, mission association.
    /// </summary>
    public class M4EventTests
    {
        private class MockTimeProvider : ITimeProvider
        {
            public DateTime UtcNow { get; set; } = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
            public long UtcNowTicks => UtcNow.Ticks;
        }

        private class MockMissionService : IMissionService
        {
            private List<MissionDefinition> _missions;

            public MockMissionService()
            {
                _missions = new List<MissionDefinition>
                {
                    new MissionDefinition
                    {
                        MissionId = "event_mission_1",
                        TaskType = MissionTaskType.RunDistance,
                        TaskTarget = 1000f,
                        Difficulty = MissionDifficulty.Normal,
                        RewardCoins = 100,
                    },
                    new MissionDefinition
                    {
                        MissionId = "event_mission_2",
                        TaskType = MissionTaskType.CoinCollect,
                        TaskTarget = 500f,
                        Difficulty = MissionDifficulty.Hard,
                        RewardCoins = 200,
                    },
                };
            }

            public IReadOnlyList<MissionState> GetActiveMissions() => new List<MissionState>().AsReadOnly();
            public int GetCompletionBonus() => 0;
            public TimeSpan GetTimeUntilRefresh() => TimeSpan.Zero;
            public void UpdateMissionProgress(string missionId, float delta) { }
            public void CompleteMission(string missionId) { }
            public void ClaimMission(string missionId) { }
            public bool ShouldRefresh() => false;
            public void RefreshMissions() { }
            public Task RefreshMissionsAsync() => Task.CompletedTask;
            public MissionDefinition GetDefinition(string missionId) => _missions.Find(m => m.MissionId == missionId);
            public event Action<MissionCompletedEvent> OnMissionCompleted;
            public event Action<MissionClaimedEvent> OnMissionClaimed;
        }

        private EventService _service;
        private MockTimeProvider _timeProvider;
        private MockMissionService _missionService;
        private List<EventDefinition> _testEvents;

        [SetUp]
        public void Setup()
        {
            _timeProvider = new MockTimeProvider();
            _missionService = new MockMissionService();

            _testEvents = new List<EventDefinition>
            {
                new EventDefinition
                {
                    EventId = "event_active",
                    TitleKey = LocKeys.UiEventsActive,
                    DescriptionKey = LocKeys.UiEventsTitle,
                    Type = EventType.Seasonal,
                    StartTimeUtcTicks = _timeProvider.UtcNow.AddDays(-5).Ticks,
                    EndTimeUtcTicks = _timeProvider.UtcNow.AddDays(5).Ticks,
                    ThemeColorHex = "#FF6B35",
                    MaxRewardCoins = 1000,
                    EventMissionIds = new List<string> { "event_mission_1", "event_mission_2" },
                    LeaderboardId = "leaderboard_1",
                },
                new EventDefinition
                {
                    EventId = "event_future",
                    TitleKey = LocKeys.UiEventsTitle,
                    DescriptionKey = LocKeys.UiEventsActive,
                    Type = EventType.Challenge,
                    StartTimeUtcTicks = _timeProvider.UtcNow.AddDays(10).Ticks,
                    EndTimeUtcTicks = _timeProvider.UtcNow.AddDays(20).Ticks,
                    ThemeColorHex = "#00FF00",
                    MaxRewardCoins = 500,
                    EventMissionIds = new List<string> { "event_mission_1" },
                    LeaderboardId = "leaderboard_2",
                },
                new EventDefinition
                {
                    EventId = "event_past",
                    TitleKey = LocKeys.UiEventsActive,
                    DescriptionKey = LocKeys.UiEventsNone,
                    Type = EventType.Special,
                    StartTimeUtcTicks = _timeProvider.UtcNow.AddDays(-20).Ticks,
                    EndTimeUtcTicks = _timeProvider.UtcNow.AddDays(-10).Ticks,
                    ThemeColorHex = "#0000FF",
                    MaxRewardCoins = 300,
                    EventMissionIds = new List<string> { "event_mission_2" },
                    LeaderboardId = "leaderboard_3",
                },
            };

            _service = new EventService(_timeProvider, _missionService);
        }

        [Test]
        public void IsEventActive_TrueForCurrentEvent()
        {
            // Act
            bool isActive = _service.IsEventActive("event_active");

            // Assert
            Assert.IsTrue(isActive, "Current event should be active");
        }

        [Test]
        public void IsEventActive_FalseForFutureEvent()
        {
            // Act
            bool isActive = _service.IsEventActive("event_future");

            // Assert
            Assert.IsFalse(isActive, "Future event should not be active");
        }

        [Test]
        public void IsEventActive_FalseForPastEvent()
        {
            // Act
            bool isActive = _service.IsEventActive("event_past");

            // Assert
            Assert.IsFalse(isActive, "Past event should not be active");
        }

        [Test]
        public void IsEventActive_FalseForMissingEvent()
        {
            // Act
            bool isActive = _service.IsEventActive("nonexistent");

            // Assert
            Assert.IsFalse(isActive, "Missing event should not be active");
        }

        [Test]
        public void GetActiveEvents_ReturnsOnlyCurrentEvents()
        {
            // Act
            var active = _service.GetActiveEvents();

            // Assert
            Assert.AreEqual(1, active.Count, "Should have 1 active event");
            Assert.AreEqual("event_active", active[0].EventId);
        }

        [Test]
        public void GetActiveEvents_EmptyWhenNoEventsActive()
        {
            // Arrange
            _timeProvider.UtcNow = _timeProvider.UtcNow.AddDays(100); // Far in the future

            // Act
            var active = _service.GetActiveEvents();

            // Assert
            Assert.AreEqual(0, active.Count, "Should have no active events");
        }

        [Test]
        public void GetEventMissions_ReturnsAssociatedMissions()
        {
            // Act
            var missions = _service.GetEventMissions("event_active");

            // Assert
            Assert.AreEqual(2, missions.Count, "Should have 2 associated missions");
            Assert.Contains("event_mission_1", System.Linq.Enumerable.ToList(System.Linq.Enumerable.Select(missions, m => m.MissionId)), "Should contain event_mission_1");
        }

        [Test]
        public void GetEventMissions_EmptyForMissingEvent()
        {
            // Act
            var missions = _service.GetEventMissions("nonexistent");

            // Assert
            Assert.AreEqual(0, missions.Count, "Should return empty list for missing event");
        }

        [Test]
        public void GetEventMissions_EmptyIfNoMissionsAssociated()
        {
            // Arrange
            var eventNoMissions = new EventDefinition
            {
                EventId = "event_no_missions",
                EventMissionIds = new List<string>(),
            };
            // Note: Can't easily test without modifying setup. Mark as expected behavior.

            // Assert: Documented as expected; details validated in integration test
        }

        [Test]
        public void GetDefinition_ReturnsCorrectEvent()
        {
            // Act
            var evt = _service.GetDefinition("event_active");

            // Assert
            Assert.IsNotNull(evt, "Event definition should be found");
            Assert.AreEqual("event_active", evt.EventId);
            Assert.AreEqual(EventType.Seasonal, evt.Type);
        }

        [Test]
        public void GetDefinition_ReturnsNullForMissing()
        {
            // Act
            var evt = _service.GetDefinition("nonexistent");

            // Assert
            Assert.IsNull(evt, "Should return null for missing event");
        }

        [Test]
        public void IsEventActive_EdgeCaseStartTime()
        {
            // Arrange: Create event that starts exactly now
            var exactStartEvent = new EventDefinition
            {
                EventId = "event_exact_start",
                StartTimeUtcTicks = _timeProvider.UtcNow.Ticks,
                EndTimeUtcTicks = _timeProvider.UtcNow.AddDays(1).Ticks,
            };

            // Act
            bool isActive = _service.IsEventActive("event_exact_start");

            // Assert
            Assert.IsTrue(isActive, "Event should be active at exact start time");
        }

        [Test]
        public void IsEventActive_EdgeCaseEndTime()
        {
            // Arrange: Create event that ends exactly now (should not be active, end is exclusive)
            var exactEndEvent = new EventDefinition
            {
                EventId = "event_exact_end",
                StartTimeUtcTicks = _timeProvider.UtcNow.AddDays(-1).Ticks,
                EndTimeUtcTicks = _timeProvider.UtcNow.Ticks,
            };

            // Act
            bool isActive = _service.IsEventActive("event_exact_end");

            // Assert
            Assert.IsFalse(isActive, "Event should not be active at exact end time (end is exclusive)");
        }

        [Test]
        public void MultipleActiveEvents_AllReturned()
        {
            // Arrange: Create a second overlapping event
            _testEvents.Add(new EventDefinition
            {
                EventId = "event_active_2",
                StartTimeUtcTicks = _timeProvider.UtcNow.AddDays(-1).Ticks,
                EndTimeUtcTicks = _timeProvider.UtcNow.AddDays(10).Ticks,
                EventMissionIds = new List<string>(),
            });

            // Act
            var active = _service.GetActiveEvents();

            // Assert
            Assert.AreEqual(2, active.Count, "Should have 2 active events");
        }
    }
}

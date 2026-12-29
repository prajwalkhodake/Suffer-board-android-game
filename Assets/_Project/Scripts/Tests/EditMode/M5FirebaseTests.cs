using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Suffer.Services;

namespace Suffer.Tests.EditMode
{
    /// <summary>
    /// M5 Firebase service tests.
    /// Tests: Analytics event dispatch, Remote Config, Cloud Save sync.
    /// </summary>
    public class M5FirebaseTests
    {
        [Test]
        public void AnalyticsService_LogEvent()
        {
            // Arrange
            var analytics = new MockAnalyticsService();

            // Act
            analytics.LogEvent("test_event", new Dictionary<string, object>
            {
                { "value", 42 },
                { "name", "test" },
            });

            // Assert
            var pending = ((MockAnalyticsService)analytics).GetPendingEvents();
            Assert.AreEqual(1, pending.Count);
            Assert.AreEqual("test_event", pending[0].eventName);
        }

        [Test]
        public void AnalyticsService_SetUserId()
        {
            // Arrange
            var analytics = new MockAnalyticsService();

            // Act
            analytics.SetUserId("player_123");

            // Assert
            Assert.AreEqual("player_123", ((MockAnalyticsService)analytics).GetUserId());
        }

        [Test]
        public void AnalyticsService_SetUserProperty()
        {
            // Arrange
            var analytics = new MockAnalyticsService();

            // Act
            analytics.SetUserProperty("country", "US");

            // Assert
            var props = ((MockAnalyticsService)analytics).GetUserProperties();
            Assert.AreEqual("US", props["country"]);
        }

        [Test]
        public async Task AnalyticsService_Flush()
        {
            // Arrange
            var analytics = new MockAnalyticsService();
            analytics.LogEvent("event1");
            analytics.LogEvent("event2");

            // Act
            await analytics.FlushAsync();

            // Assert
            var pending = ((MockAnalyticsService)analytics).GetPendingEvents();
            Assert.AreEqual(0, pending.Count, "Events should be cleared after flush");
        }

        [Test]
        public void CrashReportingService_LogException()
        {
            // Arrange
            var crashReporting = new MockCrashReportingService();
            var ex = new System.InvalidOperationException("Test error");

            // Act
            crashReporting.LogException(ex, "test context");

            // Assert
            var logs = ((MockCrashReportingService)crashReporting).GetLogEntries();
            Assert.AreEqual(1, logs.Count);
            Assert.AreEqual("Exception", logs[0].type);
        }

        [Test]
        public void CrashReportingService_LogMessage()
        {
            // Arrange
            var crashReporting = new MockCrashReportingService();

            // Act
            crashReporting.LogMessage("Test warning", LogSeverity.Warning);

            // Assert
            var logs = ((MockCrashReportingService)crashReporting).GetLogEntries();
            Assert.AreEqual(1, logs.Count);
            Assert.AreEqual("Message", logs[0].type);
        }

        [Test]
        public void CrashReportingService_CustomKeys()
        {
            // Arrange
            var crashReporting = new MockCrashReportingService();

            // Act
            crashReporting.SetCustomKey("mission_id", "mission_1");
            crashReporting.SetCustomKey("difficulty", "hard");

            // Assert
            var keys = ((MockCrashReportingService)crashReporting).GetCustomKeys();
            Assert.AreEqual(2, keys.Count);
            Assert.AreEqual("mission_1", keys["mission_id"]);
        }

        [Test]
        public void RemoteConfigService_GetValue()
        {
            // Arrange
            var config = new MockRemoteConfigService();
            ((MockRemoteConfigService)config).SetValue("test_int", 42);

            // Act
            var value = config.GetValue("test_int", 0);

            // Assert
            Assert.AreEqual(42, value);
        }

        [Test]
        public void RemoteConfigService_GetValueWithDefault()
        {
            // Arrange
            var config = new MockRemoteConfigService();

            // Act
            var value = config.GetValue("nonexistent", 99);

            // Assert
            Assert.AreEqual(99, value);
        }

        [Test]
        public void RemoteConfigService_HasKey()
        {
            // Arrange
            var config = new MockRemoteConfigService();
            ((MockRemoteConfigService)config).SetValue("key1", "value1");

            // Act & Assert
            Assert.IsTrue(config.HasKey("key1"));
            Assert.IsFalse(config.HasKey("key2"));
        }

        [Test]
        public async Task RemoteConfigService_Refresh()
        {
            // Arrange
            var config = new MockRemoteConfigService();

            // Act
            var result = await config.RefreshAsync();

            // Assert
            Assert.IsTrue(result);
            Assert.Less(config.TimeSinceLastRefresh.TotalSeconds, 1);
        }

        [Test]
        public void RemoteConfigService_Subscribe()
        {
            // Arrange
            var config = new MockRemoteConfigService();
            int callCount = 0;
            object receivedValue = null;

            var subscription = config.Subscribe("test_key", (val) =>
            {
                callCount++;
                receivedValue = val;
            });

            // Act
            ((MockRemoteConfigService)config).SetValue("test_key", 123);

            // Assert
            Assert.AreEqual(1, callCount, "Subscriber should be called once");
            Assert.AreEqual(123, receivedValue);

            // Cleanup
            subscription.Dispose();
        }

        [Test]
        public void RemoteConfigService_Unsubscribe()
        {
            // Arrange
            var config = new MockRemoteConfigService();
            int callCount = 0;

            var subscription = config.Subscribe("test_key", (val) =>
            {
                callCount++;
            });

            // Act
            subscription.Dispose();
            ((MockRemoteConfigService)config).SetValue("test_key", 123);

            // Assert
            Assert.AreEqual(0, callCount, "Subscriber should not be called after unsubscribe");
        }

        [Test]
        public void RemoteConfigService_MultipleSubscribers()
        {
            // Arrange
            var config = new MockRemoteConfigService();
            int call1Count = 0;
            int call2Count = 0;

            config.Subscribe("test_key", (val) => call1Count++);
            config.Subscribe("test_key", (val) => call2Count++);

            // Act
            ((MockRemoteConfigService)config).SetValue("test_key", 999);

            // Assert
            Assert.AreEqual(1, call1Count);
            Assert.AreEqual(1, call2Count);
        }

        [Test]
        public void RemoteConfigService_TypeConversion()
        {
            // Arrange
            var config = new MockRemoteConfigService();
            ((MockRemoteConfigService)config).SetValue("int_value", 42);
            ((MockRemoteConfigService)config).SetValue("bool_value", true);
            ((MockRemoteConfigService)config).SetValue("string_value", "hello");

            // Act & Assert
            Assert.AreEqual(42, config.GetValue("int_value", 0));
            Assert.AreEqual(true, config.GetValue("bool_value", false));
            Assert.AreEqual("hello", config.GetValue("string_value", "default"));
        }

        [Test]
        public void RemoteConfigService_GetAllKeys()
        {
            // Arrange
            var config = new MockRemoteConfigService();
            ((MockRemoteConfigService)config).SetValue("key1", "value1");
            ((MockRemoteConfigService)config).SetValue("key2", "value2");

            // Act
            var keys = config.GetAllKeys();

            // Assert
            Assert.AreEqual(2, keys.Count);
            Assert.Contains("key1", keys);
            Assert.Contains("key2", keys);
        }
    }
}

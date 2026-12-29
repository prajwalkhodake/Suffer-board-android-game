using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using Skyrift.Core;
using Skyrift.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Skyrift.Tests.UI
{
    /// <summary>
    /// M3 UI navigation and screen lifecycle tests (TECH_DOC §4.19).
    /// Tests verify LIFO screen stack, fade animations, and async lifecycle management.
    /// </summary>
    [TestFixture]
    public class M3UINavigationTests
    {
        private GameObject _canvasGO;
        private Canvas _canvas;
        private UINavigator _navigator;
        private MockScreenFactory _factory;
        private FadeAnimator _fadeAnimator;
        private ConsoleLog _log;

        [SetUp]
        public void Setup()
        {
            _log = new ConsoleLog();

            // Create canvas for screens
            _canvasGO = new GameObject("Canvas");
            _canvas = _canvasGO.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceCamera;

            // Create factories and components
            _fadeAnimator = new FadeAnimator { FadeDuration = 0.1f };
            _factory = new MockScreenFactory();
            _navigator = new UINavigator(_factory, _fadeAnimator, _canvas, _log);
        }

        [TearDown]
        public void Teardown()
        {
            if (_canvasGO != null) Object.Destroy(_canvasGO);
            _factory?.Dispose();
        }

        [Test]
        public void TestNavigatorStartsEmpty()
        {
            Assert.That(_navigator.Depth, Is.EqualTo(0));
            Assert.That(_navigator.CurrentScreen, Is.Null);
        }

        [Test]
        public async Task TestPushScreenIncrementsDepth()
        {
            _factory.Register("test_screen", () => CreateMockScreen("test_screen"));

            await _navigator.PushAsync("test_screen");

            Assert.That(_navigator.Depth, Is.EqualTo(1));
            Assert.That(_navigator.CurrentScreen, Is.Not.Null);
            Assert.That(_navigator.CurrentScreen.ScreenKey, Is.EqualTo("test_screen"));
        }

        [Test]
        public async Task TestPushMultipleScreensCreatesStack()
        {
            _factory.Register("screen_a", () => CreateMockScreen("screen_a"));
            _factory.Register("screen_b", () => CreateMockScreen("screen_b"));

            await _navigator.PushAsync("screen_a");
            await _navigator.PushAsync("screen_b");

            Assert.That(_navigator.Depth, Is.EqualTo(2));
            Assert.That(_navigator.CurrentScreen.ScreenKey, Is.EqualTo("screen_b"));
        }

        [Test]
        public async Task TestPopScreenDecrementsDepth()
        {
            _factory.Register("screen_a", () => CreateMockScreen("screen_a"));
            _factory.Register("screen_b", () => CreateMockScreen("screen_b"));

            await _navigator.PushAsync("screen_a");
            await _navigator.PushAsync("screen_b");
            await _navigator.PopAsync();

            Assert.That(_navigator.Depth, Is.EqualTo(1));
            Assert.That(_navigator.CurrentScreen.ScreenKey, Is.EqualTo("screen_a"));
        }

        [Test]
        public async Task TestPopFromEmptyStackNoError()
        {
            await _navigator.PopAsync();
            Assert.That(_navigator.Depth, Is.EqualTo(0));
        }

        [Test]
        public async Task TestClearRemovesAllScreens()
        {
            _factory.Register("screen_a", () => CreateMockScreen("screen_a"));
            _factory.Register("screen_b", () => CreateMockScreen("screen_b"));

            await _navigator.PushAsync("screen_a");
            await _navigator.PushAsync("screen_b");
            await _navigator.ClearAsync();

            Assert.That(_navigator.Depth, Is.EqualTo(0));
            Assert.That(_navigator.CurrentScreen, Is.Null);
        }

        [Test]
        public async Task TestHasScreenReturnsTrueWhenInStack()
        {
            _factory.Register("test_screen", () => CreateMockScreen("test_screen"));

            await _navigator.PushAsync("test_screen");

            Assert.That(_navigator.HasScreen("test_screen"), Is.True);
            Assert.That(_navigator.HasScreen("other_screen"), Is.False);
        }

        [Test]
        public async Task TestFadeAnimatorFadesInScreen()
        {
            _factory.Register("test_screen", () => CreateMockScreen("test_screen"));

            await _navigator.PushAsync("test_screen");

            var currentScreen = _navigator.CurrentScreen;
            Assert.That(currentScreen.CanvasGroup.alpha, Is.GreaterThan(0.9f)); // Should be near 1.0
        }

        [Test]
        public async Task TestFadeAnimatorFadesOutScreen()
        {
            _factory.Register("screen_a", () => CreateMockScreen("screen_a"));
            _factory.Register("screen_b", () => CreateMockScreen("screen_b"));

            await _navigator.PushAsync("screen_a");
            var screenA = _navigator.CurrentScreen;

            await _navigator.PushAsync("screen_b");
            await _navigator.PopAsync();

            // screenA should be visible again after fade-in
            Assert.That(screenA.CanvasGroup.alpha, Is.GreaterThan(0.9f));
        }

        [Test]
        public async Task TestScreenLifecycleOnShow()
        {
            var mockScreen = CreateMockScreen("lifecycle_test");
            var trackingScreen = mockScreen as TrackingMockScreen;

            _factory.Register("lifecycle_test", () => mockScreen);

            await _navigator.PushAsync("lifecycle_test");

            Assert.That(trackingScreen.OnShowCalled, Is.True);
        }

        [Test]
        public async Task TestScreenLifecycleOnHide()
        {
            _factory.Register("screen_a", () => CreateMockScreen("screen_a"));
            _factory.Register("screen_b", () => CreateMockScreen("screen_b"));

            await _navigator.PushAsync("screen_a");
            var screenA = _navigator.CurrentScreen as TrackingMockScreen;

            await _navigator.PushAsync("screen_b");
            await _navigator.PopAsync();

            Assert.That(screenA.OnHideCalled, Is.True);
        }

        [Test]
        public void TestPushFireDoesNotThrow()
        {
            _factory.Register("test_screen", () => CreateMockScreen("test_screen"));

            Assert.DoesNotThrow(() => _navigator.PushFire("test_screen"));
        }

        [Test]
        public void TestPopFireDoesNotThrow()
        {
            Assert.DoesNotThrow(() => _navigator.PopFire());
        }

        [Test]
        public async Task TestNavigatorRegistersMultipleScreens()
        {
            for (int i = 0; i < 5; i++)
            {
                int index = i;
                _factory.Register($"screen_{i}", () => CreateMockScreen($"screen_{i}"));
            }

            for (int i = 0; i < 3; i++)
            {
                await _navigator.PushAsync($"screen_{i}");
            }

            Assert.That(_navigator.Depth, Is.EqualTo(3));
        }

        // Helpers

        private IScreen CreateMockScreen(string key)
        {
            var go = new GameObject($"Screen_{key}");
            go.transform.SetParent(_canvas.transform, false);
            var screen = go.AddComponent<TrackingMockScreen>();
            screen.SetKey(key);
            return screen;
        }
    }

    /// <summary>Mock screen factory for testing (no Addressables).</summary>
    public sealed class MockScreenFactory : IScreenFactory
    {
        private System.Collections.Generic.Dictionary<string, System.Func<IScreen>> _creators =
            new System.Collections.Generic.Dictionary<string, System.Func<IScreen>>();

        public void Register(string screenKey, System.Func<IScreen> creator)
        {
            _creators[screenKey] = creator;
        }

        public async Task<IScreen> CreateAsync(string screenKey, CancellationToken ct)
        {
            if (_creators.TryGetValue(screenKey, out var creator))
            {
                var screen = creator();
                screen.OnInit();
                return screen;
            }
            return null;
        }

        public void Release(IScreen screen)
        {
            if (screen?.RectTransform?.gameObject != null)
                Object.Destroy(screen.RectTransform.gameObject);
        }

        public void Dispose()
        {
            _creators.Clear();
        }
    }

    /// <summary>Mock screen that tracks lifecycle calls.</summary>
    public sealed class TrackingMockScreen : BaseScreen
    {
        private string _key;

        public bool OnInitCalled { get; private set; }
        public bool OnShowCalled { get; private set; }
        public bool OnHideCalled { get; private set; }

        public override string ScreenKey => _key;

        public void SetKey(string key) => _key = key;

        public override void OnInit()
        {
            base.OnInit();
            OnInitCalled = true;
        }

        public override async Task OnShowAsync(CancellationToken ct)
        {
            OnShowCalled = true;
            await base.OnShowAsync(ct);
        }

        public override async Task OnHideAsync(CancellationToken ct)
        {
            OnHideCalled = true;
            await base.OnHideAsync(ct);
        }
    }

    // Reuse ConsoleLog from M3OwnershipTests
    public sealed class ConsoleLog : ILog
    {
        public void Info(string category, string message) => Debug.Log($"[{category}] {message}");
        public void Warn(string category, string message) => Debug.LogWarning($"[{category}] {message}");
        public void Error(string category, string message) => Debug.LogError($"[{category}] {message}");
    }
}

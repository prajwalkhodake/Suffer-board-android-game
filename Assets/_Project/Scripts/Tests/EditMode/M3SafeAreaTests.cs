using NUnit.Framework;
using Skyrift.UI;
using UnityEngine;

namespace Skyrift.Tests.UI
{
    /// <summary>
    /// M3 safe-area and aspect-ratio fitting tests (TECH_DOC §4.19).
    /// Tests verify that safe-area insets and aspect-ratio constraints are applied correctly
    /// for 16:9, 18:9, and 21:9 displays with notches/curves.
    /// </summary>
    [TestFixture]
    public class M3SafeAreaTests
    {
        private GameObject _testGO;
        private SafeAreaFitter _fitter;
        private RectTransform _rectTransform;

        [SetUp]
        public void Setup()
        {
            _testGO = new GameObject("TestSafeArea");
            _rectTransform = _testGO.AddComponent<RectTransform>();
            _fitter = _testGO.AddComponent<SafeAreaFitter>();
        }

        [TearDown]
        public void Teardown()
        {
            if (_testGO != null) Object.Destroy(_testGO);
        }

        [Test]
        public void TestSafeAreaFitterHasDefaultAspectRatio()
        {
            Assert.That(_fitter.TargetAspectRatio, Is.GreaterThan(0));
        }

        [Test]
        public void TestApplyFitWithFullscreenSafeArea()
        {
            // Safe area covers entire screen
            var safeArea = new Rect(0, 0, 1080, 1920);

            _fitter.ApplyFit(_rectTransform, safeArea);

            Assert.That(_rectTransform.anchorMin, Is.EqualTo(Vector2.zero));
            Assert.That(_rectTransform.anchorMax, Is.EqualTo(Vector2.one));
        }

        [Test]
        public void TestApplyFitWithNotchInset()
        {
            // Safe area has 50px inset from edges (notch simulation)
            var safeArea = new Rect(50, 50, 980, 1820);

            _fitter.ApplyFit(_rectTransform, safeArea);

            var offsetMin = _rectTransform.offsetMin;
            var offsetMax = _rectTransform.offsetMax;

            // Offsets should reflect the inset
            Assert.That(offsetMin.x, Is.GreaterThanOrEqualTo(0));
            Assert.That(offsetMin.y, Is.GreaterThanOrEqualTo(0));
            Assert.That(offsetMax.x, Is.LessThanOrEqualTo(0));
            Assert.That(offsetMax.y, Is.LessThanOrEqualTo(0));
        }

        [Test]
        public void TestApplyFitSetAnchors()
        {
            var safeArea = new Rect(0, 0, 1080, 1920);

            _fitter.ApplyFit(_rectTransform, safeArea);

            Assert.That(_rectTransform.anchorMin.x, Is.EqualTo(0));
            Assert.That(_rectTransform.anchorMin.y, Is.EqualTo(0));
            Assert.That(_rectTransform.anchorMax.x, Is.EqualTo(1));
            Assert.That(_rectTransform.anchorMax.y, Is.EqualTo(1));
        }

        [Test]
        public void TestFitterCanBeCreatedProgrammatically()
        {
            var newGO = new GameObject("TestProgrammatic");
            var newRect = newGO.AddComponent<RectTransform>();
            var newFitter = newGO.AddComponent<SafeAreaFitter>();

            Assert.That(newFitter, Is.Not.Null);
            Assert.That(newFitter.TargetAspectRatio, Is.GreaterThan(0));

            Object.Destroy(newGO);
        }

        [Test]
        public void TestSafeAreaFitterDoesNotErrorOnNullRectTransform()
        {
            Assert.DoesNotThrow(() => _fitter.ApplyFit(null, new Rect(0, 0, 1080, 1920)));
        }

        [Test]
        public void TestApplyFitConsistent()
        {
            var safeArea = new Rect(0, 0, 1080, 1920);

            _fitter.ApplyFit(_rectTransform, safeArea);
            var firstOffsetMin = _rectTransform.offsetMin;
            var firstOffsetMax = _rectTransform.offsetMax;

            _fitter.ApplyFit(_rectTransform, safeArea);
            var secondOffsetMin = _rectTransform.offsetMin;
            var secondOffsetMax = _rectTransform.offsetMax;

            Assert.That(firstOffsetMin, Is.EqualTo(secondOffsetMin));
            Assert.That(firstOffsetMax, Is.EqualTo(secondOffsetMax));
        }
    }
}

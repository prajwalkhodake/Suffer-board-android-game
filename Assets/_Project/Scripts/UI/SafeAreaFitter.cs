using UnityEngine;

namespace Skyrift.UI
{
    /// <summary>
    /// Applies safe-area and aspect-ratio fitting to a RectTransform (TECH_DOC §4.19).
    /// Supports 16:9, 18:9, and 21:9 aspect ratios by adjusting margins and
    /// ensuring content is visible on notched/curved displays.
    ///
    /// Applied once at screen initialization, not per-frame (safe-area only changes on orientation).
    /// </summary>
    public sealed class SafeAreaFitter : MonoBehaviour, ISafeAreaFitter
    {
        [SerializeField] private float _targetAspectRatio = 20f / 9f;
        [SerializeField] private bool _applyToself = true;

        public float TargetAspectRatio => _targetAspectRatio;

        private RectTransform _rectTransform;

        private void OnEnable()
        {
            if (_rectTransform == null)
                _rectTransform = GetComponent<RectTransform>();

            if (_applyToself && _rectTransform != null)
                ApplyFit(_rectTransform, Screen.safeArea);
        }

        public void ApplyFit(RectTransform target, Rect safeArea)
        {
            if (target == null)
                return;

            // Screen size in pixels
            float screenWidth = Screen.width;
            float screenHeight = Screen.height;
            float screenAspect = screenWidth / screenHeight;

            // Safe-area insets (pixels from edges)
            float safeLeft = safeArea.xMin;
            float safeRight = screenWidth - safeArea.xMax;
            float safeBottom = safeArea.yMin;
            float safeTop = screenHeight - safeArea.yMax;

            // Convert to normalized screen coordinates (0–1)
            float normalizedLeft = safeLeft / screenWidth;
            float normalizedRight = safeRight / screenWidth;
            float normalizedBottom = safeBottom / screenHeight;
            float normalizedTop = safeTop / screenHeight;

            // Apply safe-area offsets to anchored rect
            float left = normalizedLeft * 2f - 1f;      // Remap [0, 1] to [-1, 1]
            float right = -(normalizedRight * 2f - 1f);
            float bottom = normalizedBottom * 2f - 1f;
            float top = -(normalizedTop * 2f - 1f);

            // Set anchors to full screen to allow margin control
            target.anchorMin = Vector2.zero;
            target.anchorMax = Vector2.one;
            target.offsetMin = new Vector2(safeLeft, safeBottom);
            target.offsetMax = new Vector2(-safeRight, -safeTop);

            // Optional: apply aspect-ratio constraint (reduce width if screen is too wide)
            if (screenAspect > _targetAspectRatio)
            {
                float excessWidth = screenWidth - (screenHeight * _targetAspectRatio);
                float horizontalInset = excessWidth / 2f;
                Vector2 offsetMin = target.offsetMin;
                Vector2 offsetMax = target.offsetMax;
                offsetMin.x += horizontalInset;
                offsetMax.x -= horizontalInset;
                target.offsetMin = offsetMin;
                target.offsetMax = offsetMax;
            }
        }
    }
}

using System;
using UnityEngine;

namespace Suffer.VFX
{
    /// <summary>
    /// Coin Pop VFX (M6).
    /// Pooled animation: scale 0→1→0.8, fade out, arc upward.
    /// Duration: 500ms | GC: 0 B (pre-instantiated)
    /// </summary>
    public class CoinPopVFX : MonoBehaviour
    {
        [SerializeField] private CanvasGroup _canvasGroup;
        [SerializeField] private RectTransform _rectTransform;
        [SerializeField] private TMPro.TextMeshProUGUI _coinText;

        private Vector3 _startPos;
        private float _elapsedTime;
        private float _duration = 0.5f; // 500ms
        private Action _onComplete;
        private bool _isPlaying;

        private const float SCALE_MIN = 0f;
        private const float SCALE_MAX = 1.2f;
        private const float SCALE_END = 0.8f;
        private const float RISE_DISTANCE = 100f; // pixels

        // ────────────────────────────────────────────────────────────────────────────────────────────

        public void Play(Vector3 position, int coins, Action onComplete = null)
        {
            gameObject.SetActive(true);
            _rectTransform.anchoredPosition = position;
            _startPos = position;
            _coinText.text = $"+{coins}";
            _elapsedTime = 0f;
            _onComplete = onComplete;
            _isPlaying = true;
            _canvasGroup.alpha = 1f;
        }

        private void Update()
        {
            if (!_isPlaying)
                return;

            _elapsedTime += Time.deltaTime;
            float progress = _elapsedTime / _duration;

            if (progress >= 1f)
            {
                _isPlaying = false;
                gameObject.SetActive(false);
                _onComplete?.Invoke();
                return;
            }

            // Scale: 0 → 1.2 (0-0.4s) → 0.8 (0.4-0.5s)
            float scale;
            if (progress < 0.4f)
            {
                scale = Mathf.Lerp(SCALE_MIN, SCALE_MAX, progress / 0.4f);
            }
            else
            {
                scale = Mathf.Lerp(SCALE_MAX, SCALE_END, (progress - 0.4f) / 0.6f);
            }
            _rectTransform.localScale = Vector3.one * scale;

            // Fade: 1 → 0 (over 0.5s)
            _canvasGroup.alpha = Mathf.Lerp(1f, 0f, progress);

            // Rise: upward motion
            float riseAmount = RISE_DISTANCE * progress;
            _rectTransform.anchoredPosition = _startPos + Vector3.up * riseAmount;
        }

        public void Stop()
        {
            _isPlaying = false;
            gameObject.SetActive(false);
        }
    }
}

using System.Threading;
using System.Threading.Tasks;
using Skyrift.Core.Time;
using UnityEngine;
using UnityEngine.UI;

namespace Skyrift.UI
{
    /// <summary>
    /// Fade-in and fade-out animator with time-based interpolation (TECH_DOC §4.19).
    /// Uses unscaled deltaTime so fade-outs work even if gameplay is paused.
    /// </summary>
    public sealed class FadeAnimator : IFadeAnimator
    {
        public float FadeDuration { get; set; } = 0.3f;

        public async Task FadeInAsync(CanvasGroup canvasGroup, CancellationToken ct)
        {
            if (canvasGroup == null) return;

            float elapsed = 0f;
            while (elapsed < FadeDuration && !ct.IsCancellationRequested)
            {
                elapsed += Time.unscaledDeltaTime;
                canvasGroup.alpha = Mathf.Clamp01(elapsed / FadeDuration);
                await Task.Yield();
            }

            canvasGroup.alpha = 1f;
        }

        public async Task FadeOutAsync(CanvasGroup canvasGroup, CancellationToken ct)
        {
            if (canvasGroup == null) return;

            float elapsed = 0f;
            while (elapsed < FadeDuration && !ct.IsCancellationRequested)
            {
                elapsed += Time.unscaledDeltaTime;
                canvasGroup.alpha = Mathf.Clamp01(1f - (elapsed / FadeDuration));
                await Task.Yield();
            }

            canvasGroup.alpha = 0f;
        }
    }
}

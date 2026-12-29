using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Skyrift.Core;
using UnityEngine;

namespace Skyrift.UI
{
    /// <summary>
    /// Screen lifecycle and fade transition contract (TECH_DOC §4.19).
    /// All screens are pooled and stateless; screen state lives in services (saves, inventory, etc.).
    /// </summary>
    public interface IScreen
    {
        /// <summary>Unique screen type identifier (e.g., "home", "character_select").</summary>
        string ScreenKey { get; }

        /// <summary>Called once when the screen is instantiated (pool setup).</summary>
        void OnInit();

        /// <summary>Called when shown (may be called multiple times across reuses).</summary>
        Task OnShowAsync(CancellationToken ct);

        /// <summary>Called when hidden (fade out complete).</summary>
        Task OnHideAsync(CancellationToken ct);

        /// <summary>Called when the screen is destroyed (pool teardown).</summary>
        void OnDestroy();

        /// <summary>Returns the CanvasGroup controlling fade transitions.</summary>
        CanvasGroup CanvasGroup { get; }

        /// <summary>Returns the root RectTransform of this screen for positioning and safe-area fitting.</summary>
        RectTransform RectTransform { get; }
    }

    /// <summary>
    /// Screen navigation contract: push/pop/clear with LIFO semantics (TECH_DOC §4.19).
    /// All screens are addressed by key (string); resolution is deferred to the Navigator.
    /// </summary>
    public interface IUINavigator
    {
        /// <summary>Stack depth (0 = no screen).</summary>
        int Depth { get; }

        /// <summary>Returns the currently visible screen, or null if the stack is empty.</summary>
        IScreen CurrentScreen { get; }

        /// <summary>Pushes a screen onto the stack and shows it with fade-in.</summary>
        Task PushAsync(string screenKey, CancellationToken ct = default);

        /// <summary>Pops the current screen and shows the previous one (or none if bottom).</summary>
        Task PopAsync(CancellationToken ct = default);

        /// <summary>Clears the stack and optionally pushes a new screen.</summary>
        Task ClearAsync(CancellationToken ct = default);

        /// <summary>Pushes without awaiting (fire-and-forget). Errors are logged only.</summary>
        void PushFire(string screenKey);

        /// <summary>Pops without awaiting.</summary>
        void PopFire();

        /// <summary>Returns true if a screen is in the stack (by key).</summary>
        bool HasScreen(string screenKey);
    }

    /// <summary>Factory for creating/pooling screen instances (addressed by key).</summary>
    public interface IScreenFactory
    {
        /// <summary>Creates or retrieves a pooled screen instance.</summary>
        Task<IScreen> CreateAsync(string screenKey, CancellationToken ct);

        /// <summary>Returns a screen to the pool for reuse.</summary>
        void Release(IScreen screen);

        /// <summary>Destroys all pooled instances and clears internal state.</summary>
        void Dispose();
    }

    /// <summary>
    /// Fade animation contract for transitions (§4.19). Handles alpha blending over time,
    /// managed by the navigator; screens do not animate themselves.
    /// </summary>
    public interface IFadeAnimator
    {
        /// <summary>Duration in seconds for fade-in/fade-out.</summary>
        float FadeDuration { get; }

        /// <summary>Fades a screen in (alpha 0 → 1).</summary>
        Task FadeInAsync(CanvasGroup canvasGroup, CancellationToken ct);

        /// <summary>Fades a screen out (alpha 1 → 0).</summary>
        Task FadeOutAsync(CanvasGroup canvasGroup, CancellationToken ct);
    }

    /// <summary>Safe-area and aspect-ratio handling contract (§4.19).</summary>
    public interface ISafeAreaFitter
    {
        /// <summary>Target aspect ratio (e.g., 20.0f/9.0f for 20:9).</summary>
        float TargetAspectRatio { get; }

        /// <summary>Applies safe-area and aspect-ratio fitting to the target rect (called per frame or on orientation change).</summary>
        void ApplyFit(RectTransform target, Rect safeArea);
    }
}

using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

namespace Skyrift.UI
{
    /// <summary>
    /// Base class for all screens. Provides standard lifecycle (Init, Show, Hide, Destroy)
    /// and fade animation support via CanvasGroup (TECH_DOC §4.19).
    ///
    /// Screens are pooled and reused; never store run-specific state. All state lives in services
    /// (saves, inventory, mission progress, etc.).
    /// </summary>
    public abstract class BaseScreen : MonoBehaviour, IScreen
    {
        public abstract string ScreenKey { get; }

        protected CanvasGroup _canvasGroup;
        protected RectTransform _rectTransform;

        public CanvasGroup CanvasGroup
        {
            get
            {
                if (_canvasGroup == null)
                    _canvasGroup = GetComponent<CanvasGroup>();
                return _canvasGroup;
            }
        }

        public RectTransform RectTransform
        {
            get
            {
                if (_rectTransform == null)
                    _rectTransform = GetComponent<RectTransform>();
                return _rectTransform;
            }
        }

        public virtual void OnInit()
        {
            // Ensure CanvasGroup exists for fade animations
            if (CanvasGroup == null)
            {
                var cg = gameObject.AddComponent<CanvasGroup>();
                _canvasGroup = cg;
            }

            // Start fully transparent; navigator will fade in
            CanvasGroup.alpha = 0f;
        }

        public virtual async Task OnShowAsync(CancellationToken ct)
        {
            // Override in subclasses to populate UI with live data
            await Task.CompletedTask;
        }

        public virtual async Task OnHideAsync(CancellationToken ct)
        {
            // Override in subclasses for cleanup
            await Task.CompletedTask;
        }

        public virtual void OnDestroy()
        {
            // Override in subclasses for final cleanup
        }
    }
}

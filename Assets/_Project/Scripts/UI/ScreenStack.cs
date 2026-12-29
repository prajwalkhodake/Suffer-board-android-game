using System;
using System.Collections.Generic;
using Skyrift.Core;

namespace Skyrift.UI
{
    /// <summary>
    /// LIFO screen stack with lifecycle tracking (TECH_DOC §4.19).
    /// Screens are immutable references; mutations happen only through Push/Pop/Clear.
    /// </summary>
    public sealed class ScreenStack
    {
        private readonly List<IScreen> _stack = new List<IScreen>();
        private readonly ILog _log;

        public int Depth => _stack.Count;
        public IScreen CurrentScreen => _stack.Count > 0 ? _stack[_stack.Count - 1] : null;

        public event Action<IScreen> ScreenPushed;
        public event Action<IScreen> ScreenPopped;
        public event Action StackCleared;

        public ScreenStack(ILog log = null)
        {
            _log = log;
        }

        /// <summary>Returns all screens currently in the stack (copy, to prevent external mutation).</summary>
        public IReadOnlyList<IScreen> AllScreens => _stack.AsReadOnly();

        /// <summary>Pushes a screen onto the stack.</summary>
        public void Push(IScreen screen)
        {
            if (screen == null)
                throw new ArgumentNullException(nameof(screen));

            _stack.Add(screen);
            _log?.Info("ScreenStack", $"Pushed {screen.ScreenKey} (depth {Depth})");
            ScreenPushed?.Invoke(screen);
        }

        /// <summary>Pops the top screen from the stack (returns it, or null if empty).</summary>
        public IScreen Pop()
        {
            if (_stack.Count == 0)
                return null;

            var screen = _stack[_stack.Count - 1];
            _stack.RemoveAt(_stack.Count - 1);
            _log?.Info("ScreenStack", $"Popped {screen.ScreenKey} (depth {Depth})");
            ScreenPopped?.Invoke(screen);
            return screen;
        }

        /// <summary>Clears the entire stack and optionally pushes a new screen.</summary>
        public void Clear(IScreen newScreen = null)
        {
            _log?.Info("ScreenStack", $"Clearing stack (was depth {Depth})");
            _stack.Clear();
            if (newScreen != null)
                _stack.Add(newScreen);
            StackCleared?.Invoke();
        }

        /// <summary>Returns true if a screen is in the stack (by reference).</summary>
        public bool Contains(IScreen screen) => _stack.Contains(screen);

        /// <summary>Finds a screen by key (first match).</summary>
        public IScreen FindByKey(string screenKey)
        {
            foreach (var screen in _stack)
                if (screen.ScreenKey == screenKey)
                    return screen;
            return null;
        }
    }
}

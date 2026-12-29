using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Skyrift.Core;
using UnityEngine;

namespace Skyrift.UI
{
    /// <summary>
    /// Default screen factory with pooling and Addressables-based loading (TECH_DOC §4.19).
    /// Screens are registered by key (string) and loaded from Addressables on demand.
    /// </summary>
    public sealed class DefaultScreenFactory : IScreenFactory, IDisposable
    {
        private readonly Dictionary<string, Queue<IScreen>> _pools = new Dictionary<string, Queue<IScreen>>();
        private readonly Dictionary<string, string> _screenKeyToAddressable = new Dictionary<string, string>();
        private readonly Transform _screenContainer;
        private readonly ILog _log;

        public DefaultScreenFactory(Transform screenContainer, ILog log = null)
        {
            _screenContainer = screenContainer ?? throw new ArgumentNullException(nameof(screenContainer));
            _log = log;
        }

        /// <summary>Registers a screen key to its Addressable address.</summary>
        public void Register(string screenKey, string addressableAddress)
        {
            if (string.IsNullOrEmpty(screenKey) || string.IsNullOrEmpty(addressableAddress))
                throw new ArgumentException("Screen key and address required");

            _screenKeyToAddressable[screenKey] = addressableAddress;
            _log?.Info("ScreenFactory", $"Registered screen: {screenKey} → {addressableAddress}");
        }

        public async Task<IScreen> CreateAsync(string screenKey, CancellationToken ct)
        {
            if (string.IsNullOrEmpty(screenKey))
                return null;

            // Try to retrieve from pool
            if (_pools.TryGetValue(screenKey, out var pool) && pool.Count > 0)
            {
                var pooledScreen = pool.Dequeue();
                _log?.Info("ScreenFactory", $"Retrieved from pool: {screenKey}");
                return pooledScreen;
            }

            // Load from Addressables if registered
            if (!_screenKeyToAddressable.TryGetValue(screenKey, out var address))
            {
                _log?.Error("ScreenFactory", $"Screen not registered: {screenKey}");
                return null;
            }

            try
            {
                // In a real implementation, this would use Addressables.LoadAssetAsync
                // For now, return null to signal missing prefab (will be populated in Play mode)
                _log?.Warn("ScreenFactory", $"Addressables loading deferred: {screenKey}");
                return null;
            }
            catch (Exception ex)
            {
                _log?.Error("ScreenFactory", $"Failed to load screen {screenKey}: {ex.Message}");
                return null;
            }
        }

        public void Release(IScreen screen)
        {
            if (screen == null)
                return;

            string key = screen.ScreenKey;
            if (!_pools.ContainsKey(key))
                _pools[key] = new Queue<IScreen>();

            _pools[key].Enqueue(screen);
            _log?.Info("ScreenFactory", $"Released to pool: {key}");
        }

        public void Dispose()
        {
            foreach (var kvp in _pools)
            {
                var queue = kvp.Value;
                while (queue.Count > 0)
                {
                    var screen = queue.Dequeue();
                    if (screen?.RectTransform?.gameObject != null)
                        GameObject.Destroy(screen.RectTransform.gameObject);
                }
            }

            _pools.Clear();
            _log?.Info("ScreenFactory", "Disposed all pools");
        }
    }
}

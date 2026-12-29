using System;
using System.Collections.Generic;
using UnityEngine;

namespace Suffer.Services
{
    /// <summary>
    /// Simple service locator for dependency injection.
    /// Used by UI screens and other runtime systems to access shared services.
    /// 
    /// Thread safety: Main thread only (not thread-safe).
    /// Lifetime: Global (services registered at boot remain until shutdown).
    /// </summary>
    public static class ServiceLocator
    {
        private static Dictionary<Type, object> _services = new Dictionary<Type, object>();

        /// <summary>Register a service instance for a given type.</summary>
        public static void Register<T>(T service) where T : class
        {
            if (service == null)
            {
                Debug.LogError($"[ServiceLocator] Cannot register null service for type {typeof(T).Name}");
                return;
            }

            var type = typeof(T);
            if (_services.ContainsKey(type))
            {
                Debug.LogWarning($"[ServiceLocator] Overwriting existing service: {type.Name}");
            }

            _services[type] = service;
            Debug.Log($"[ServiceLocator] Registered {type.Name}");
        }

        /// <summary>Get a service instance; throws if not found.</summary>
        public static T Get<T>() where T : class
        {
            var type = typeof(T);
            if (_services.TryGetValue(type, out var service))
            {
                return (T)service;
            }

            Debug.LogError($"[ServiceLocator] Service not found: {type.Name}");
            return null;
        }

        /// <summary>Try to get a service; returns false if not found.</summary>
        public static bool TryGet<T>(out T service) where T : class
        {
            service = null;
            var type = typeof(T);
            if (_services.TryGetValue(type, out var svc))
            {
                service = (T)svc;
                return true;
            }
            return false;
        }

        /// <summary>Unregister a service.</summary>
        public static void Unregister<T>() where T : class
        {
            _services.Remove(typeof(T));
        }

        /// <summary>Clear all services.</summary>
        public static void Clear()
        {
            _services.Clear();
            Debug.Log("[ServiceLocator] Cleared all services");
        }

        /// <summary>Get the number of registered services (for debugging).</summary>
        public static int ServiceCount => _services.Count;
    }

    /// <summary>
    /// Localization service interface (simple version for M4).
    /// </summary>
    public interface ILocalizationService
    {
        string Get(string key);
        string Get(string key, params object[] args);
    }

    /// <summary>
    /// Mock localization service for M4 (returns keys as-is).
    /// Real implementation in M5+ with multi-locale support.
    /// </summary>
    public class MockLocalizationService : ILocalizationService
    {
        public string Get(string key)
        {
            return key ?? "???";
        }

        public string Get(string key, params object[] args)
        {
            if (key == null)
                return "???";

            return string.Format(key, args);
        }
    }
}

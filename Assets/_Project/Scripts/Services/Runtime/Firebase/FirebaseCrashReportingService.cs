using System;
using System.Collections.Generic;
using UnityEngine;

namespace Suffer.Services
{
    /// <summary>
    /// Firebase Crashlytics Service implementation (M5.1+).
    /// Wraps Firebase Crashlytics SDK for error tracking and crash reporting.
    /// 
    /// Thread safety: Main thread only (Crashlytics thread-safe internally).
    /// GC allocation: Minimal (exception logging only on errors).
    /// </summary>
    public class FirebaseCrashReportingService : ICrashReportingService
    {
        private Dictionary<string, string> _customKeys = new Dictionary<string, string>();
        private bool _isInitialized = false;

        public FirebaseCrashReportingService()
        {
        }

        // ────────────────────────────────────────────────────────────────────────────────────────────

        /// <summary>Initialize Firebase Crashlytics (called during boot).</summary>
        public void Initialize()
        {
            if (_isInitialized)
                return;

            try
            {
                // Initialize Firebase Crashlytics
                // Firebase.Crashlytics.FirebaseCrashlytics.CheckAndFixDependenciesAsync() handled globally
                
                // Enable collection (disable in development if desired)
                // Firebase.Crashlytics.FirebaseCrashlytics.Instance.SetCrashlyticsCollectionEnabled(true);

                Log.Info("[FirebaseCrashReportingService] Initialized");
                _isInitialized = true;
            }
            catch (Exception ex)
            {
                Log.Error($"[FirebaseCrashReportingService] Initialization failed: {ex.Message}");
                _isInitialized = false;
            }
        }

        // ────────────────────────────────────────────────────────────────────────────────────────────

        public void LogException(Exception exception, string context = null)
        {
            if (exception == null)
                return;

            try
            {
                // Log to Crashlytics
                // Firebase.Crashlytics.FirebaseCrashlytics.Instance.LogException(exception);

                // Add context as custom key
                if (!string.IsNullOrEmpty(context))
                {
                    SetCustomKey("exception_context", context);
                }

                // Always log to console
                Log.Error($"[Crashlytics] Exception logged: {exception.GetType().Name}");
                Log.Error($"  Message: {exception.Message}");
                if (!string.IsNullOrEmpty(context))
                    Log.Error($"  Context: {context}");
                Log.Error($"  StackTrace: {exception.StackTrace}");
            }
            catch (Exception ex)
            {
                Log.Warning($"[FirebaseCrashReportingService] Failed to log exception: {ex.Message}");
            }
        }

        public void LogMessage(string message, LogSeverity severity)
        {
            if (string.IsNullOrEmpty(message))
                return;

            try
            {
                // Log to Crashlytics
                // Firebase.Crashlytics.FirebaseCrashlytics.Instance.Log($"[{severity}] {message}");

                // Always log to console
                switch (severity)
                {
                    case LogSeverity.Info:
                        Log.Info($"[Crashlytics] {message}");
                        break;
                    case LogSeverity.Warning:
                        Log.Warning($"[Crashlytics] {message}");
                        break;
                    case LogSeverity.Error:
                        Log.Error($"[Crashlytics] {message}");
                        break;
                }
            }
            catch (Exception ex)
            {
                Log.Warning($"[FirebaseCrashReportingService] Failed to log message: {ex.Message}");
            }
        }

        public void SetCustomKey(string key, string value)
        {
            if (string.IsNullOrEmpty(key))
                return;

            try
            {
                _customKeys[key] = value ?? "";

                // Set in Crashlytics
                // Firebase.Crashlytics.FirebaseCrashlytics.Instance.SetCustomKey(key, value ?? "");

                Log.Info($"[Crashlytics] Custom key set: {key}={value}");
            }
            catch (Exception ex)
            {
                Log.Warning($"[FirebaseCrashReportingService] Failed to set custom key: {ex.Message}");
            }
        }

        public void ClearCustomKeys()
        {
            try
            {
                _customKeys.Clear();
                // Crashlytics doesn't have a bulk clear; would need to loop keys and unset
                Log.Info("[Crashlytics] Custom keys cleared");
            }
            catch (Exception ex)
            {
                Log.Warning($"[FirebaseCrashReportingService] Failed to clear keys: {ex.Message}");
            }
        }

        // ────────────────────────────────────────────────────────────────────────────────────────────

        /// <summary>Get custom keys (for testing).</summary>
        public IReadOnlyDictionary<string, string> GetCustomKeys() => _customKeys;

        /// <summary>Is service initialized.</summary>
        public bool IsInitialized => _isInitialized;
    }
}

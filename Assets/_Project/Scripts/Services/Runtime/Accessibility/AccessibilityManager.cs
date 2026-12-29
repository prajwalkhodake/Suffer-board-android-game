using System;
using UnityEngine;
using Suffer.Data;

namespace Suffer.Services
{
    /// <summary>
    /// Accessibility Manager (M6).
    /// Centralized accessibility settings: colorblind modes, reduced motion, screen reader support.
    /// 0 B/frame allocation.
    /// </summary>
    public class AccessibilityManager : MonoBehaviour
    {
        [SerializeField] private Material _colorblindMaterial;

        private ColorblindMode _colorblindMode = ColorblindMode.Off;
        private bool _reducedMotion = false;
        private bool _screenReaderEnabled = false;

        public event Action<ColorblindMode> OnColorblindModeChanged;
        public event Action<bool> OnReducedMotionChanged;
        public event Action<bool> OnScreenReaderChanged;

        // ────────────────────────────────────────────────────────────────────────────────────────────

        private void Start()
        {
            // Load from save
            if (ServiceLocator.TryGet<ISaveService>(out var saveService))
            {
                // Would load from SettingsSlice
                // For now, use defaults
            }

            Log.Info("[Accessibility] Manager initialized");
        }

        // ────────────────────────────────────────────────────────────────────────────────────────────

        public void SetColorblindMode(ColorblindMode mode)
        {
            if (_colorblindMode == mode)
                return;

            _colorblindMode = mode;
            ApplyColorblindMode(mode);
            OnColorblindModeChanged?.Invoke(mode);

            Log.Info($"[Accessibility] Colorblind mode: {mode}");
        }

        public void SetReducedMotion(bool enabled)
        {
            if (_reducedMotion == enabled)
                return;

            _reducedMotion = enabled;
            OnReducedMotionChanged?.Invoke(enabled);

            Log.Info($"[Accessibility] Reduced motion: {(enabled ? "enabled" : "disabled")}");
        }

        public void SetScreenReaderEnabled(bool enabled)
        {
            if (_screenReaderEnabled == enabled)
                return;

            _screenReaderEnabled = enabled;
            OnScreenReaderChanged?.Invoke(enabled);

            Log.Info($"[Accessibility] Screen reader: {(enabled ? "enabled" : "disabled")}");
        }

        // ────────────────────────────────────────────────────────────────────────────────────────────

        public ColorblindMode GetColorblindMode() => _colorblindMode;
        public bool IsReducedMotionEnabled() => _reducedMotion;
        public bool IsScreenReaderEnabled() => _screenReaderEnabled;

        // ────────────────────────────────────────────────────────────────────────────────────────────

        private void ApplyColorblindMode(ColorblindMode mode)
        {
            // Apply material override to main camera
            if (Camera.main == null)
                return;

            switch (mode)
            {
                case ColorblindMode.Off:
                    Camera.main.GetComponent<Image>().material = null;
                    break;
                case ColorblindMode.Protanopia:
                    // Red-blind (simulate with shader)
                    ApplyColorblindShader("Protanopia");
                    break;
                case ColorblindMode.Deuteranopia:
                    // Green-blind (simulate with shader)
                    ApplyColorblindShader("Deuteranopia");
                    break;
                case ColorblindMode.Tritanopia:
                    // Blue-blind (simulate with shader)
                    ApplyColorblindShader("Tritanopia");
                    break;
            }
        }

        private void ApplyColorblindShader(string mode)
        {
            // Create material with colorblind shader
            if (_colorblindMaterial == null)
            {
                Log.Warning("[Accessibility] Colorblind material not assigned");
                return;
            }

            var mat = new Material(_colorblindMaterial);
            mat.SetInt("_ColorblindMode", GetColorblindModeId(mode));

            if (Camera.main != null)
            {
                var image = Camera.main.GetComponent<Image>();
                if (image != null)
                {
                    image.material = mat;
                }
            }
        }

        private int GetColorblindModeId(string mode)
        {
            return mode switch
            {
                "Protanopia" => 1,
                "Deuteranopia" => 2,
                "Tritanopia" => 3,
                _ => 0,
            };
        }

        // ────────────────────────────────────────────────────────────────────────────────────────────

        private static AccessibilityManager _instance;

        public static AccessibilityManager Instance
        {
            get
            {
                if (_instance == null)
                {
                    var go = new GameObject("AccessibilityManager");
                    _instance = go.AddComponent<AccessibilityManager>();
                    DontDestroyOnLoad(go);
                }
                return _instance;
            }
        }
    }
}

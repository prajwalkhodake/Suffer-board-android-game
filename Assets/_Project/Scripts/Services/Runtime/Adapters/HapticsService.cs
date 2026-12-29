using Skyrift.Services.Abstractions;
using UnityEngine;

namespace Skyrift.Services.Adapters
{
    /// <summary>Short haptic cues (TECH_DOC §4.17, §4.19). Respects the accessibility toggle and never throws.</summary>
    public sealed class HapticsService : IHapticsService
    {
        public bool Enabled { get; set; } = true;
        public int PlayCount { get; private set; }
        public HapticCue LastCue { get; private set; }

        public HapticsService(bool enabled = true)
        {
            Enabled = enabled;
        }

        public void Play(HapticCue cue)
        {
            if (!Enabled) return;
            PlayCount++;
            LastCue = cue;
#if UNITY_ANDROID && !UNITY_EDITOR
            // Light/Medium/Heavy map to a single handheld vibration on the mock path; the AdMob-free
            // haptics plugin package arrives with the M5 device adapters.
            Handheld.Vibrate();
#endif
        }
    }
}

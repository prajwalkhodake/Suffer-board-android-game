using UnityEngine;

namespace Skyrift.Data
{
    /// <summary>
    /// Ad cadence defaults (TECH_DOC §4.17, §5.13). The shipped values here are the offline defaults; Remote
    /// Config keys override them at runtime and are clamped by the Remote Config service (§9). Interstitials
    /// only ever appear between runs — the policy lives in <c>AdFrequencyPolicy</c>, not in the UI.
    /// </summary>
    [CreateAssetMenu(fileName = "AdsConfig", menuName = "Skyrift/Config/Ads")]
    public sealed class AdsConfig : DefinitionBase
    {
        [Tooltip("Minimum seconds between two interstitials.")]
        [Range(0, 1800)] public int interstitialCooldownSeconds = 120;

        [Tooltip("Completed runs between two interstitials.")]
        [Range(1, 50)] public int interstitialRunsBetween = 3;

        [Tooltip("Hard cap of interstitials per app session. 0 disables interstitials.")]
        [Range(0, 20)] public int interstitialSessionCap = 4;

        [Tooltip("Whether banner placement may be shown at all.")]
        public bool bannerEnabled = true;

        [Tooltip("Whether a rewarded ad may pay for a continue.")]
        public bool rewardedContinueEnabled = true;

        [Tooltip("Whether a rewarded ad may double the run's coins on the results screen.")]
        public bool rewardedDoubleEnabled = true;

        public override void Validate(ValidationReport report)
        {
            base.Validate(report);
            const string t = nameof(AdsConfig);

            if (interstitialCooldownSeconds < 0) report.Error(t, Id, "cooldown", "interstitialCooldownSeconds must be >= 0.");
            if (interstitialRunsBetween < 1) report.Error(t, Id, "runs_between", "interstitialRunsBetween must be >= 1.");
            if (interstitialSessionCap < 0) report.Error(t, Id, "session_cap", "interstitialSessionCap must be >= 0.");
        }
    }
}

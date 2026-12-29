using System;
using UnityEngine;

namespace Skyrift.Data
{
    /// <summary>One data-authored tutorial step (TECH_DOC §4.19).</summary>
    [Serializable]
    public sealed class TutorialStepDefinition
    {
        [Tooltip("Stable step id reported by TutorialStepCompletedEvent.")]
        public string stepId;

        [Tooltip("Localization key for the prompt shown in the HUD.")]
        public string promptKey;

        [Tooltip("Intent the step expects: SwipeLeft, SwipeRight, SwipeUp, SwipeDown, Tap (as InputIntent name).")]
        public string requiredIntent;

        [Tooltip("Optional gate condition id resolved by ITutorialStepCondition; empty means always open.")]
        public string gateConditionId;

        [Tooltip("Signal id that completes the step (e.g. jump, roll, lane_left, lane_right, run_started).")]
        public string completionSignalId;

        [Tooltip("Optional highlight hint for the HUD overlay: left, right, up, down, tap.")]
        public string highlight;

        [Min(0)] public float minSecondsBeforeComplete;
    }

    /// <summary>
    /// The shipped first-run tutorial as a data-driven step list (TECH_DOC §4.19). Reordering, adding a
    /// prompt or gating a step is an asset edit; <c>TutorialService</c> never contains a step id.
    /// </summary>
    [CreateAssetMenu(fileName = "TutorialDefinition", menuName = "Skyrift/Meta/Tutorial")]
    public sealed class TutorialDefinition : DefinitionBase
    {
        public TutorialStepDefinition[] steps = Array.Empty<TutorialStepDefinition>();

        /// <summary>
        /// Intent names are duplicated here instead of referencing Controls.InputIntent because the Data
        /// assembly sits below Controls in the DAG (TECH_DOC §3.3). The list is the contract of §4.3.
        /// </summary>
        public static bool IsKnownIntent(string intent)
        {
            return intent == "SwipeLeft" || intent == "SwipeRight" || intent == "SwipeUp"
                   || intent == "SwipeDown" || intent == "Tap" || intent == "None";
        }

        public override void Validate(ValidationReport report)
        {
            base.Validate(report);
            const string t = nameof(TutorialDefinition);

            if (steps == null || steps.Length == 0)
            {
                report.Error(t, Id, "steps", "A tutorial needs at least one step.");
                return;
            }

            var seen = new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < steps.Length; i++)
            {
                TutorialStepDefinition step = steps[i];
                if (step == null)
                {
                    report.Error(t, Id, "step_null", $"steps[{i}] is null.");
                    continue;
                }
                if (string.IsNullOrEmpty(step.stepId))
                    report.Error(t, Id, "step_id", $"steps[{i}].stepId is required.");
                else if (!seen.Add(step.stepId))
                    report.Error(t, Id, "step_unique", $"Duplicate step id '{step.stepId}'.");
                if (string.IsNullOrEmpty(step.promptKey))
                    report.Error(t, Id, "prompt_key", $"steps[{i}].promptKey is required.");
                if (string.IsNullOrEmpty(step.completionSignalId))
                    report.Error(t, Id, "completion_signal", $"steps[{i}].completionSignalId is required.");
                if (step.minSecondsBeforeComplete < 0f)
                    report.Error(t, Id, "min_seconds", $"steps[{i}].minSecondsBeforeComplete must be >= 0.");

                if (!string.IsNullOrEmpty(step.requiredIntent) && !IsKnownIntent(step.requiredIntent))
                    report.Error(t, Id, "required_intent", $"steps[{i}].requiredIntent '{step.requiredIntent}' is not a known input intent name.");
            }
        }
    }
}

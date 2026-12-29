using System;
using UnityEngine;

namespace Skyrift.Data
{
    /// <summary>
    /// Letter/word collection event (TECH_DOC §4.9). Collecting the letter collectibles that spell the
    /// word in order completes the event and grants its reward table. Letters are ordinary collectible
    /// definitions referenced positionally, so spawning and visuals reuse the collectible pipeline.
    /// </summary>
    [CreateAssetMenu(fileName = "CollectionEventDefinition", menuName = "Skyrift/Collectibles/Collection Event")]
    public sealed class CollectionEventDefinition : DefinitionBase
    {
        [Tooltip("Shipped word, uppercase A-Z, e.g. RIFT. Length must match letterCollectibleIds.")]
        public string word = "RIFT";

        [Tooltip("Collectible definition ids that grant the letter at the same index in word.")]
        public string[] letterCollectibleIds = Array.Empty<string>();

        [Tooltip("Reward table granted once the word is completed.")]
        public string rewardTableId;

        [Tooltip("Disabled events never become active track events.")]
        public bool enabled = true;

        [Tooltip("Relative chance this event is selected when several are enabled.")]
        [Min(0.01f)] public float selectionWeight = 1f;

        public override void Validate(ValidationReport report)
        {
            base.Validate(report);
            const string t = nameof(CollectionEventDefinition);

            if (string.IsNullOrEmpty(word)) report.Error(t, Id, "word", "word is required.");
            else
            {
                for (int i = 0; i < word.Length; i++)
                    if (word[i] < 'A' || word[i] > 'Z')
                    {
                        report.Error(t, Id, "word_chars", "word must contain only uppercase A-Z.");
                        break;
                    }
            }

            if (letterCollectibleIds == null || letterCollectibleIds.Length == 0)
                report.Error(t, Id, "letters", "At least one letter collectible id is required.");
            else if (!string.IsNullOrEmpty(word) && letterCollectibleIds.Length != word.Length)
                report.Error(t, Id, "word_length", "letterCollectibleIds length must equal word length.");

            if (string.IsNullOrEmpty(rewardTableId))
                report.Error(t, Id, "reward_table", "rewardTableId is required.");

            if (selectionWeight <= 0f)
                report.Error(t, Id, "weight", "selectionWeight must be > 0.");
        }
    }
}

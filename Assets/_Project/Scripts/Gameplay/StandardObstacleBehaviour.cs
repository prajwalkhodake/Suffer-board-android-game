using Skyrift.Data;
using UnityEngine;

namespace Skyrift.Gameplay
{
    /// <summary>
    /// Default archetype behaviour: low barriers, roll-under gates, full blockers and train bodies are all
    /// this class with different <see cref="ClearanceProfile"/> data (playbook §7.3).
    /// </summary>
    [CreateAssetMenu(fileName = "StandardObstacleBehaviour", menuName = "Skyrift/Gameplay/Obstacle Behaviours/Standard")]
    public sealed class StandardObstacleBehaviour : ObstacleBehaviourAsset
    {
        public override ContactOutcome Resolve(in ContactContext ctx)
        {
            return ObstacleClearance.Classify(in ctx);
        }
    }
}

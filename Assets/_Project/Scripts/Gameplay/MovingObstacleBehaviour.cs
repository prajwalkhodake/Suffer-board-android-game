using Skyrift.Data;
using UnityEngine;

namespace Skyrift.Gameplay
{
    /// <summary>
    /// Moving archetype (trains, sweepers, drones). Adds one rule on top of the standard clearance: an
    /// object that is travelling away at least as fast as the player cannot be hit head-on, so the contact
    /// is ignored rather than unfairly fatal.
    /// </summary>
    [CreateAssetMenu(fileName = "MovingObstacleBehaviour", menuName = "Skyrift/Gameplay/Obstacle Behaviours/Moving")]
    public sealed class MovingObstacleBehaviour : ObstacleBehaviourAsset
    {
        public override ContactOutcome Resolve(in ContactContext ctx)
        {
            if (ctx.RelativeSpeed <= 0f) return ContactOutcome.Ignored;
            return ObstacleClearance.Classify(in ctx);
        }
    }
}

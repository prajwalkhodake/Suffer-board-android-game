using Skyrift.Data;
using UnityEngine;

namespace Skyrift.Gameplay
{
    /// <summary>
    /// Ramp archetype: touching it is always a successful launch, never a hit. The impulse itself is data
    /// on the obstacle definition and is applied by the contact sensor through <c>IPlayerMotor.RequestLaunch</c>,
    /// which keeps this resolver pure (TECH_DOC §4.7).
    /// </summary>
    [CreateAssetMenu(fileName = "RampObstacleBehaviour", menuName = "Skyrift/Gameplay/Obstacle Behaviours/Ramp")]
    public sealed class RampObstacleBehaviour : ObstacleBehaviourAsset
    {
        public override ContactOutcome Resolve(in ContactContext ctx)
        {
            // Only a ramp approached from the front or below launches; landing on its crest from above is
            // a mount, which the standard clearance already reads correctly.
            if (ctx.Surface == ContactSurface.Top && ctx.Clearance.mountable)
                return ObstacleClearance.Classify(in ctx);

            return ContactOutcome.Cleared;
        }
    }
}

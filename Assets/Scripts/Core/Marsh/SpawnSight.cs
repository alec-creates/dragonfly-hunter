using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Whether something can appear without a player seeing it pop in: far enough off to be a speck, or nearer but well
    /// behind them. Distances are on the ground plane.
    /// </summary>
    public static class SpawnSight
    {
        /// <summary>From this far off, in metres, a bug may appear anywhere, even ahead.</summary>
        public const float ClearDistance = 30f;
        /// <summary>Cosine of 75 degrees: wider than the camera sees to either side.</summary>
        private const float ViewCosine = 0.2588f;

        /// <param name="nearDistance">Never closer to the viewer than this, even behind them.</param>
        public static bool IsHidden(Vector3 spawn, Vector3 viewer, Vector3 viewerForward, float nearDistance)
        {
            var to = new Vector2(spawn.x - viewer.x, spawn.z - viewer.z);
            float distance = to.magnitude;
            if (distance >= ClearDistance) return true;
            if (distance < nearDistance) return false;
            var forward = new Vector2(viewerForward.x, viewerForward.z);
            return Vector2.Dot(to, forward) < ViewCosine * distance * forward.magnitude;
        }
    }
}

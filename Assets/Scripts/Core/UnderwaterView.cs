using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// The juvenile camera's under-water view (the dragonfly nymph's pond): where "under water" starts and where the
    /// camera sits when it tilts toward the style B concept's side-on look. Data and maths only.
    /// </summary>
    public static class UnderwaterView
    {
        /// <summary>A target counts as under water below this height (the nymph pond lies far under the marsh floor).</summary>
        public const float Below = MarshHaze.UnderwaterBelow;

        /// <summary>
        /// Default degrees below the horizon the camera looks down at the nymph: low, close to side-on like the style B
        /// concept, so the nymph is big in frame and the pads overhead show.
        /// </summary>
        public const float DefaultPitch = 16f;

        /// <summary>Default metres from the camera to the nymph.</summary>
        public const float DefaultDistance = 3.4f;

        /// <summary>
        /// The camera's offset from its target looking down at <paramref name="pitchDegrees"/> (clamped 1 to 89) from
        /// <paramref name="distance"/> metres away, from behind (-Z), so the camera keeps facing +Z and controls stay put.
        /// </summary>
        public static Vector3 Offset(float pitchDegrees, float distance)
        {
            float p = Mathf.Clamp(pitchDegrees, 1f, 89f) * Mathf.Deg2Rad;
            distance = Mathf.Max(0f, distance);
            return new Vector3(0f, Mathf.Sin(p) * distance, -Mathf.Cos(p) * distance);
        }

        /// <summary>Whether a target at height <paramref name="y"/> is under water.</summary>
        public static bool IsUnder(float y) => y < Below;
    }
}

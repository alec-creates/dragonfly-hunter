using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// The adult chase camera's speed kick: the field of view opens a few degrees while the bug sprints, and a little more
    /// for a pounce, so a burst of speed reads on screen. The camera eases toward this target, so it opens and closes
    /// smoothly. Plain maths.
    /// </summary>
    public static class ChaseFovKick
    {
        /// <summary>Degrees added while sprinting.</summary>
        public const float DefaultSprintDegrees = 6f;

        /// <summary>Degrees added through a pounce.</summary>
        public const float DefaultPounceDegrees = 9f;

        /// <summary>Most degrees any kick may add.</summary>
        public const float MaxDegrees = 15f;

        /// <summary>Seconds a pounce keeps its kick after take-off, before the view eases back.</summary>
        public const float PounceHoldSeconds = 0.45f;

        /// <summary>
        /// The field of view to ease toward: <paramref name="resting"/>, plus the larger of the pounce and sprint kicks
        /// that apply. Kicks are clamped to 0..<see cref="MaxDegrees"/>.
        /// </summary>
        public static float Target(float resting, bool sprinting, bool pouncing, float sprintDegrees, float pounceDegrees)
        {
            float sprint = sprinting ? Mathf.Clamp(sprintDegrees, 0f, MaxDegrees) : 0f;
            float pounce = pouncing ? Mathf.Clamp(pounceDegrees, 0f, MaxDegrees) : 0f;
            return resting + Mathf.Max(sprint, pounce);
        }
    }
}

using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// The adult chase camera's speed kick: the field of view opens a few degrees while the bug sprints, and a little
    /// more for a pounce or a steep dive, so a burst of speed reads on screen. The camera eases toward this target, so it
    /// opens and closes smoothly. Plain maths.
    /// </summary>
    public static class ChaseFovKick
    {
        /// <summary>Degrees added while sprinting.</summary>
        public const float DefaultSprintDegrees = 6f;

        /// <summary>Degrees added through a pounce.</summary>
        public const float DefaultPounceDegrees = 9f;

        /// <summary>Degrees added in a full-speed dive.</summary>
        public const float DefaultDiveDegrees = 7f;

        /// <summary>Descent, in m/s, where a dive starts to open the view: above what easing down onto a perch reaches.</summary>
        public const float DiveStartSpeed = 5f;

        /// <summary>Descent, in m/s, where a dive has its whole kick: about a steep nose-down cruise.</summary>
        public const float DiveFullSpeed = 9f;

        /// <summary>Most degrees any kick may add.</summary>
        public const float MaxDegrees = 15f;

        /// <summary>
        /// Widest view the camera may ease toward. Above the widest player setting (110) with a dart's 18 degrees and a
        /// grown bug's few, so it never trims a kick, only a bad value.
        /// </summary>
        public const float MaxFieldOfView = 135f;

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

        /// <summary>
        /// Degrees a flyer's dive adds: 0 up to <see cref="DiveStartSpeed"/>, then rising evenly to
        /// <paramref name="diveDegrees"/> at <see cref="DiveFullSpeed"/>. <paramref name="verticalSpeed"/> is negative going down.
        /// </summary>
        public static float Dive(float verticalSpeed, float diveDegrees)
        {
            if (float.IsNaN(verticalSpeed)) return 0f;
            return Mathf.InverseLerp(DiveStartSpeed, DiveFullSpeed, -verticalSpeed) * Mathf.Clamp(diveDegrees, 0f, MaxDegrees);
        }
    }
}

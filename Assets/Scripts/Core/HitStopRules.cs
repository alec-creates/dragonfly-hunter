using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// How long a landed hit or catch freezes the player who made it, and how. Long enough to feel as an impact, short
    /// enough not to read as a stutter. Plain maths.
    /// </summary>
    public static class HitStopRules
    {
        public const float MinSeconds = 0.04f;
        public const float MaxSeconds = 0.06f;

        /// <summary>A catch in ordinary flight.</summary>
        public const float CatchSeconds = 0.045f;

        /// <summary>A catch made by an intercept dash: the payoff, so it holds longer.</summary>
        public const float InterceptCatchSeconds = 0.055f;

        /// <summary>The freeze for a tuned length: none at 0 or less (switched off), otherwise kept inside the band.</summary>
        public static float Seconds(float tuned) => tuned > 0f ? Mathf.Clamp(tuned, MinSeconds, MaxSeconds) : 0f;

        /// <summary>
        /// True when the freeze may slow the clock: only alone, and only while nothing else (a pause, a menu) has changed it.
        /// In a session the host's clock runs everyone's world and a client's own body would fall behind it, so there
        /// only the camera holds.
        /// </summary>
        public static bool MaySlowTime(bool inSession, float timeScale) => !inSession && Mathf.Approximately(timeScale, 1f);
    }
}

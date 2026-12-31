using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// How long a landed hit or catch freezes the player who made it, and how. Long enough to feel as an impact, short
    /// enough not to read as a stutter. Plain maths.
    /// </summary>
    public static class HitStopRules
    {
        /// <summary>What a freeze stops: nothing, the game's clock, or only this player's camera.</summary>
        public enum Mode
        {
            None,
            Clock,
            Camera
        }

        public const float MinSeconds = 0.04f;
        public const float MaxSeconds = 0.06f;

        /// <summary>A catch in ordinary flight.</summary>
        public const float CatchSeconds = 0.045f;

        /// <summary>A catch made by an intercept dash: the payoff, so it holds longer.</summary>
        public const float InterceptCatchSeconds = 0.055f;

        /// <summary>The freeze for a tuned length: none at 0 or less (switched off), otherwise kept inside the band.</summary>
        public static float Seconds(float tuned) => tuned > 0f ? Mathf.Clamp(tuned, MinSeconds, MaxSeconds) : 0f;

        /// <summary>
        /// How a freeze may show. A session never slows its clock, whatever the clock reads: the host's runs everyone's
        /// world, and a client's own body would fall behind it.
        /// </summary>
        public static Mode ModeFor(bool inSession, float timeScale, bool alreadySlowed, float slowedScale)
        {
            if (inSession) return Mode.Camera;
            return MaySlowTime(timeScale, alreadySlowed, slowedScale) ? Mode.Clock : Mode.None;
        }

        /// <summary>
        /// True when an offline freeze may set the clock: only while nothing else (a pause, a menu) has changed it. A
        /// fresh freeze needs normal time; one that is <paramref name="alreadySlowed"/> may run on only while the clock
        /// still reads its own <paramref name="slowedScale"/>, or it would unpause a game paused mid-freeze.
        /// </summary>
        public static bool MaySlowTime(float timeScale, bool alreadySlowed, float slowedScale) =>
            Mathf.Approximately(timeScale, alreadySlowed ? slowedScale : 1f);
    }
}

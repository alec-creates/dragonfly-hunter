using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// The adult mantis's lunge-snap: when a grab starts with prey inside the forelegs' reach, the body darts a short way
    /// toward it through the wind-up, so a strike feels like it closes on the prey instead of swiping at air. Never more
    /// than <see cref="MaxDistance"/>, and it stops <see cref="StopShort"/> from the prey so it never shoves into it.
    /// The grab still resolves on its own range rules; the lunge only moves the body. Plain maths.
    /// </summary>
    public static class MantisLunge
    {
        /// <summary>Longest lunge, in metres.</summary>
        public const float MaxDistance = 0.6f;

        /// <summary>The lunge stops this many metres short of the prey.</summary>
        public const float StopShort = 0.35f;

        /// <summary>Seconds the lunge lasts: a snap, well inside the grab's wind-up.</summary>
        public const float Duration = 0.12f;

        /// <summary>Most degrees the lunge snaps the facing toward the prey.</summary>
        public const float MaxTurnDegrees = 30f;

        /// <summary>
        /// How far to lunge toward prey <paramref name="preyDistance"/> metres away when the forelegs reach
        /// <paramref name="reach"/> metres: 0 when it is already close or out of reach.
        /// </summary>
        public static float Distance(float preyDistance, float reach)
        {
            if (!(preyDistance > StopShort) || float.IsInfinity(preyDistance) || !(reach > 0f) || preyDistance > reach) return 0f;
            return Mathf.Min(MaxDistance, preyDistance - StopShort);
        }

        /// <summary>The speed, in m/s, that covers <paramref name="distance"/> in <see cref="Duration"/>.</summary>
        public static float Speed(float distance) => distance > 0f ? distance / Duration : 0f;
    }
}

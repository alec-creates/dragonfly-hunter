using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// The mantis's body language, so others can read it: it rears up with its forelegs cocked the instant a grab winds
    /// up, throws them forward when the strike lands or misses, clutches while it holds, and lies low while it stalks.
    /// Degrees and metres to add to the model's rest pose. Plain maths, no clock.
    /// </summary>
    public readonly struct MantisTellPose
    {
        /// <summary>Seconds to rear up: most of the wind-up is left for the victim to react to the finished pose.</summary>
        public const float RearSeconds = 0.08f;
        /// <summary>Seconds the forelegs take to fold back after the snap.</summary>
        public const float RecoverSeconds = 0.3f;
        /// <summary>Metres from the mantis within which its wind-up and pounce can be heard.</summary>
        public const float AudibleRange = 14f;

        private const float RearPitch = -16f;
        // The sine of 6 degrees: soon into the rear-up, and well clear of a body at rest.
        private const float RearedForwardY = 0.1f;
        private const float CockedForelegs = -38f;
        private const float SnapPitch = 12f;
        private const float SnapForelegs = 48f;
        private const float HoldForelegs = 18f;
        private const float LowPitch = 14f;
        private const float LowDrop = -0.1f;

        /// <summary>Degrees the body tips: positive is head down.</summary>
        public readonly float BodyPitch;
        /// <summary>Degrees the forelegs swing: positive is forward and down.</summary>
        public readonly float ForelegPitch;
        /// <summary>Metres the body sinks, zero or less.</summary>
        public readonly float Drop;

        private MantisTellPose(float bodyPitch, float forelegPitch, float drop)
        {
            BodyPitch = bodyPitch;
            ForelegPitch = forelegPitch;
            Drop = drop;
        }

        /// <summary>
        /// True while a body facing <paramref name="forward"/> is reared up to strike. An NPC mantis rears with its whole
        /// synced body and otherwise stays level, so this tells its wind-up on every machine.
        /// </summary>
        public static bool IsRearedUp(Vector3 forward) => forward.y > RearedForwardY;

        /// <param name="phase">The grab's replicated phase.</param>
        /// <param name="windUpSeconds">Seconds since the wind-up began.</param>
        /// <param name="sinceStrike">Seconds since the forelegs snapped; infinity before the first strike.</param>
        /// <param name="low">0 standing to 1 fully down in a stalk.</param>
        public static MantisTellPose At(MantisGrabPhase phase, float windUpSeconds, float sinceStrike, float low)
        {
            if (phase == MantisGrabPhase.WindUp || phase == MantisGrabPhase.Resolving)
            {
                float rear = Mathf.Clamp01(windUpSeconds / RearSeconds);
                return new MantisTellPose(RearPitch * rear, CockedForelegs * rear, 0f);
            }

            // The snap is instant; only the return is eased.
            float snap = 1f - Mathf.SmoothStep(0f, 1f, sinceStrike / RecoverSeconds);
            float rest = phase == MantisGrabPhase.Holding ? HoldForelegs : 0f;
            float down = Mathf.Clamp01(low) * (1f - snap);
            return new MantisTellPose(SnapPitch * snap + LowPitch * down, Mathf.Lerp(rest, SnapForelegs, snap), LowDrop * down);
        }
    }
}

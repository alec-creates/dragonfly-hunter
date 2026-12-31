using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Lets idle motion into the forelegs only while the mantis tells nothing. A wind-up, snap or hold shuts it out in the
    /// same frame, so what others play by never changes shape; afterwards it eases back in. The tell owns the forelegs and
    /// ticks this; the animator only offers the pose.
    /// </summary>
    public sealed class MantisIdleBlend
    {
        private const float ReturnSeconds = 0.4f;

        private Quaternion offered = Quaternion.identity;

        /// <summary>0 while a tell plays, 1 at ease.</summary>
        public float Weight { get; private set; }

        /// <summary>What to turn the forelegs by, on top of the tell's own swing. Exactly nothing while a tell plays.</summary>
        public Quaternion Rotation => Weight > 0f ? Quaternion.Slerp(Quaternion.identity, offered, Weight) : Quaternion.identity;

        public void Offer(Quaternion rotation) => offered = rotation;

        /// <param name="phase">What the grab is doing.</param>
        /// <param name="sinceStrike">Seconds since the forelegs snapped.</param>
        public void Tick(MantisGrabPhase phase, float sinceStrike, float deltaTime)
        {
            bool telling = phase == MantisGrabPhase.WindUp || phase == MantisGrabPhase.Resolving || phase == MantisGrabPhase.Holding
                || sinceStrike < MantisTellPose.RecoverSeconds;
            Weight = telling ? 0f : Mathf.MoveTowards(Weight, 1f, deltaTime / ReturnSeconds);
        }
    }
}

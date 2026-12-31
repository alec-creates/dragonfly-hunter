using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Adult
{
    /// <summary>
    /// A moth's flight: slow, big beats that work harder as it speeds up and climbs, with the light body thrown up by each
    /// downstroke and sinking on the upstroke. Add with <see cref="RigAnimator.Ensure{T}"/>.
    /// </summary>
    public sealed class MothFlutter : RigAnimator
    {
        private const float BobMetres = 0.03f;

        private WingFlap wings;

        protected override void FindPieces()
        {
            wings = GetComponentInChildren<WingFlap>(true);
            Rig.KeepRotation("Wing");
        }

        protected override void Pose(float deltaTime)
        {
            if (wings == null) return;
            WingPose beat = WingPose.Flying;
            beat.FrequencyScale = WingBeat.FrequencyScale(Motion.Speed, Motion.Climb);
            beat.AmplitudeScale = WingBeat.AmplitudeScale(Motion.Speed, Motion.Climb);
            wings.Drive(beat, Quaternion.identity, deltaTime);
            Rig.BodyOffset = Vector3.down * (wings.Stroke * beat.AmplitudeScale * BobMetres);
        }
    }
}

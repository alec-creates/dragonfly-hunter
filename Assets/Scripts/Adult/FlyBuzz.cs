using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Adult
{
    /// <summary>
    /// A fly's restless look: wings that blur and a body that never hangs quite still, most of all when it is slow. The
    /// root, which the catch and the lead marker aim at, does not move, and the body stays within a few centimetres of it.
    /// Add with <see cref="RigAnimator.Ensure{T}"/>.
    /// </summary>
    public sealed class FlyBuzz : RigAnimator
    {
        private const float FlutterPerSecond = 23f;
        private const float FlutterDegrees = 32f;
        private const float JitterPerSecond = 7f;
        // Per axis, so the furthest corner is still under 5 cm.
        private const float HoverJitter = 0.026f;
        private const float CruiseJitter = 0.01f;
        private const float CruiseSpeed = 5f;
        private const float WobbleDegrees = 260f;

        private float flutter;
        private float clock;
        private int flatWings = -1;

        // Each fly its own stretch of the noise, or a swarm would twitch as one.
        private void Awake() => clock = Random.value * 200f;

        protected override void FindPieces()
        {
            // The common fly's two wings are one plate; the horsefly's have pivots, which its WingFlap beats.
            flatWings = Rig.Find("Wings");
            Rig.KeepRotation("WingL");
            Rig.KeepRotation("WingR");
        }

        protected override void Pose(float deltaTime)
        {
            clock += deltaTime * JitterPerSecond;
            float reach = Mathf.Lerp(HoverJitter, CruiseJitter, Motion.Speed / CruiseSpeed);
            var offset = new Vector3(Noise(0f), Noise(31f), Noise(67f)) * reach;
            Rig.BodyOffset = offset;
            // It tips the way it darts.
            Rig.BodyRotation = Quaternion.Euler(offset.z * WobbleDegrees, 0f, -offset.x * WobbleDegrees);

            // Further off the pose is stepped, slower than the beat: it would show as a slow rocking.
            if (!IsNear) return;
            flutter = Mathf.Repeat(flutter + deltaTime * FlutterPerSecond, 1f);
            Rig.Turn(flatWings, Rig.RestPosition(flatWings), Quaternion.Euler(0f, 0f, Mathf.Sin(flutter * Mathf.PI * 2f) * FlutterDegrees));
        }

        private float Noise(float row) => Mathf.Clamp(Mathf.PerlinNoise(clock, row) * 2f - 1f, -1f, 1f);
    }
}

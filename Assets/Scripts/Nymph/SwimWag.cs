using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Nymph
{
    /// <summary>
    /// A swimmer's wag: the whole body swings and rolls about its front, a separate tail swings further behind it, and a
    /// burst draws the body out long and thin. Still, it only breathes. The dragonfly nymph, the pond's prey and the fish
    /// have one solid body each, so this stands in for a bend. Add with <see cref="RigAnimator.Ensure{T}"/>.
    /// </summary>
    public sealed class SwimWag : RigAnimator
    {
        private const float IdleBeats = 0.5f;
        private const float BeatsPerMetre = 0.8f;
        private const float MaxBeats = 6f;
        private const float FullSpeed = 3f;
        private const float IdleShare = 0.15f;
        private const float WagDegrees = 7f;
        private const float RollDegrees = 5f;
        private const float TailDegrees = 28f;
        // Above any steady swimming speed: only a jet or a panicked burst gets here.
        private const float BurstSpeed = 6.5f;
        private const float FullBurstSpeed = 10f;
        private const float BurstLength = 0.25f;
        private const float BurstThinness = 0.14f;
        private const float BreathSwell = 0.025f;
        private const float TailBehind = -0.2f;

        private float beat;
        private Transform trunk;
        private Vector3 trunkScale;
        // How much each of the trunk's own axes lies along the body.
        private Vector3 trunkAlong;
        private Vector3 front;
        private int tail = -1;
        private Vector3 tailRoot;

        public override void Rest()
        {
            base.Rest();
            if (trunk != null) trunk.localScale = trunkScale;
        }

        protected override void FindPieces()
        {
            // The trunk may be stretched right now, and its resting size is about to be read.
            if (trunk != null) trunk.localScale = trunkScale;
            trunk = null;
            tail = -1;
            float largest = 0f;
            float rearmost = TailBehind;
            for (int i = 0; i < Rig.Count; i++)
            {
                Transform piece = Rig.PieceAt(i);
                if (!piece.TryGetComponent(out Renderer drawn)) continue;
                Vector3 half = Vector3.Scale(drawn.localBounds.extents, piece.localScale);
                float volume = Mathf.Abs(half.x * half.y * half.z);
                if (volume > largest)
                {
                    largest = volume;
                    trunk = piece;
                    trunkScale = piece.localScale;
                    Vector3 along = Quaternion.Inverse(piece.localRotation) * Vector3.forward;
                    trunkAlong = new Vector3(Mathf.Abs(along.x), Mathf.Abs(along.y), Mathf.Abs(along.z));
                    front = new Vector3(0f, 0f, Rig.RestPosition(i).z + Vector3.Dot(trunkAlong, half));
                }
                float z = Rig.RestPosition(i).z;
                if (z >= rearmost) continue;
                rearmost = z;
                tail = i;
                tailRoot = Rig.RestPosition(i) + Vector3.forward * half.z;
            }
        }

        protected override void Pose(float deltaTime)
        {
            float speed = Motion.Speed;
            beat = Mathf.Repeat(beat + Mathf.Min(MaxBeats, IdleBeats + speed * BeatsPerMetre) * deltaTime, 1f);
            float swing = beat * Mathf.PI * 2f;
            float effort = Mathf.Lerp(IdleShare, 1f, speed / FullSpeed);

            Quaternion wag = Quaternion.Euler(0f, Mathf.Sin(swing) * WagDegrees * effort, Mathf.Cos(swing) * RollDegrees * effort);
            Rig.BodyRotation = wag;
            Rig.BodyOffset = front - wag * front;
            // The tail trails the body by a quarter beat, which is what makes it read as a wave.
            Rig.Turn(tail, tailRoot, Quaternion.Euler(0f, Mathf.Sin(swing - Mathf.PI * 0.5f) * TailDegrees * effort, 0f));

            if (trunk == null) return;
            float burst = Mathf.InverseLerp(BurstSpeed, FullBurstSpeed, speed);
            float girth = 1f - BurstThinness * burst + Mathf.Sin(swing) * BreathSwell * (1f - Mathf.Clamp01(speed));
            float length = 1f + BurstLength * burst;
            trunk.localScale = Vector3.Scale(trunkScale, Vector3.one * girth + trunkAlong * (length - girth));
        }
    }
}

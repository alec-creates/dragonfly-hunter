using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Nymph
{
    /// <summary>
    /// A soft segmented body on the move: a hump runs from tail to head through its pieces, faster and higher the faster it
    /// crawls, and settles to slow breathing when it stops. Each piece takes its place in the wave from how far along the
    /// body it sits, so it needs no names or order. Add with <see cref="RigAnimator.Ensure{T}"/>.
    /// </summary>
    public sealed class CrawlWave : RigAnimator
    {
        private const float FullSpeed = 1.5f;
        private const float WavesPerMetre = 1.4f;
        private const float WavesCrawledPerMetre = 0.9f;
        private const float HumpMetres = 0.05f;
        private const float SwayMetres = 0.015f;
        private const float BreathsPerSecond = 0.4f;
        private const float BreathMetres = 0.006f;

        private float wave;
        private float breath;

        protected override void FindPieces()
        {
        }

        protected override void Pose(float deltaTime)
        {
            float effort = Mathf.Clamp01(Motion.GroundSpeed / FullSpeed);
            wave = Mathf.Repeat(wave + Motion.GroundSpeed * WavesCrawledPerMetre * deltaTime, 1f);
            breath = Mathf.Repeat(breath + BreathsPerSecond * deltaTime, 1f);
            float breathing = (1f - effort) * BreathMetres;
            for (int i = 0; i < Rig.Count; i++)
            {
                float along = Rig.RestPosition(i).z * WavesPerMetre;
                float hump = Mathf.Sin((along - wave) * Mathf.PI * 2f);
                float lift = Mathf.Max(0f, hump) * HumpMetres * effort + (1f + Mathf.Sin((along - breath) * Mathf.PI * 2f)) * breathing;
                float sway = Mathf.Sin((along - wave * 2f) * Mathf.PI) * SwayMetres * effort;
                Rig.Move(i, new Vector3(sway, lift, 0f));
            }
        }
    }
}

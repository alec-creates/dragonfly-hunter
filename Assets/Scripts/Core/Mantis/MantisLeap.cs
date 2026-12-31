using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// The shape of a leap: a quick compress at take-off, a stretch through the air and a squash on landing. A pounce has
    /// no wind-up in the rules, so the compress plays as the body already leaves the ground.
    /// </summary>
    public sealed class MantisLeap
    {
        public const float CompressSeconds = 0.06f;
        public const float LandSeconds = 0.25f;
        private const float SquashSeconds = 0.03f;
        private const float ExtendSeconds = 0.09f;
        /// <summary>A shorter hop than this is rough ground under a walk, not a fall.</summary>
        private const float FallGraceSeconds = 0.15f;
        private const float FullImpactSeconds = 0.4f;

        private bool wasPouncing;
        private float sinceTakeOff = float.PositiveInfinity;
        private float sinceLanding = float.PositiveInfinity;
        private float airTime;
        private float impact;

        /// <summary>0 to 1, how far the body is pressed together.</summary>
        public float Squash { get; private set; }
        /// <summary>0 to 1, how far the body is stretched out with its legs trailing.</summary>
        public float Extend { get; private set; }

        public void Tick(bool pouncing, bool airborne, float deltaTime)
        {
            sinceTakeOff += deltaTime;
            sinceLanding += deltaTime;
            if (pouncing && !wasPouncing) sinceTakeOff = 0f;
            wasPouncing = pouncing;

            if (airborne)
            {
                airTime += deltaTime;
            }
            else
            {
                if (airTime > FallGraceSeconds)
                {
                    sinceLanding = 0f;
                    impact = Mathf.Clamp01(airTime / FullImpactSeconds);
                }
                airTime = 0f;
            }

            bool compressing = sinceTakeOff < CompressSeconds;
            bool leapt = sinceTakeOff <= airTime + CompressSeconds;
            bool stretched = airborne && !compressing && (leapt || airTime > FallGraceSeconds);
            Extend = Mathf.MoveTowards(Extend, stretched ? 1f : 0f, deltaTime / ExtendSeconds);
            float landing = impact * (1f - Mathf.SmoothStep(0f, 1f, sinceLanding / LandSeconds));
            Squash = Mathf.MoveTowards(Squash, compressing ? 1f : landing, deltaTime / SquashSeconds);
        }
    }
}

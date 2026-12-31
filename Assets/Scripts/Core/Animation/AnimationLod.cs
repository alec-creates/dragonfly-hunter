using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Decides how often a bug's looks are worth animating: every frame up close, a few times a second further off, not at
    /// all once it is a dot. Skipped time is handed over with the next step, so clocks keep pace. For looks only: a tell
    /// others play by must never wait for it.
    /// </summary>
    public sealed class AnimationLod
    {
        public const float FullRange = 16f;
        public const float SimpleRange = 45f;
        private const float SimpleStep = 0.05f;
        private const float RecheckSeconds = 0.25f;

        private float recheck;
        private float skipped;
        private bool isNear = true;
        private bool isSeen = true;

        /// <summary>Close enough for the fine detail: twitches, chewing, raycasts.</summary>
        public bool IsNear => isNear;

        /// <summary>True when this frame should be animated, with the <paramref name="step"/> to advance by.</summary>
        public bool Tick(Vector3 position, float deltaTime, out float step)
        {
            recheck -= deltaTime;
            if (recheck <= 0f)
            {
                recheck = RecheckSeconds;
                Camera view = Camera.main;
                float sqr = view != null ? (view.transform.position - position).sqrMagnitude : 0f;
                isNear = sqr <= FullRange * FullRange;
                isSeen = sqr <= SimpleRange * SimpleRange;
            }
            skipped += deltaTime;
            step = 0f;
            if (!isSeen)
            {
                skipped = 0f;
                return false;
            }
            if (!isNear && skipped < SimpleStep) return false;
            step = skipped;
            skipped = 0f;
            return step > 0f;
        }
    }
}

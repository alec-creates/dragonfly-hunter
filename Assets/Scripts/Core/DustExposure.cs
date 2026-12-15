namespace DragonflyHunter.Core
{
    /// <summary>
    /// How dusted one bug is: full strength while inside a <see cref="DustCloud"/>, fading to nothing over the linger
    /// time once it leaves. Strength scales the slow and the dimmed view, so a bug that only brushed the cloud's edge
    /// recovers smoothly instead of snapping back. Plain C#, kept where the world is decided.
    /// </summary>
    public sealed class DustExposure
    {
        private float remaining;
        private float linger;

        /// <summary>1 while inside a cloud, falling to 0 over the linger time after leaving it.</summary>
        public float Strength => linger > 0f ? Clamp01(remaining / linger) : 0f;
        public bool IsDusted => remaining > 0f;

        /// <summary>The bug is inside a cloud this frame. Refreshes to full strength.</summary>
        public void Expose(float lingerSeconds)
        {
            if (!(lingerSeconds > 0f) || float.IsInfinity(lingerSeconds)) return;
            linger = lingerSeconds;
            remaining = lingerSeconds;
        }

        public void Tick(float deltaTime)
        {
            if (!(deltaTime > 0f) || float.IsInfinity(deltaTime) || remaining <= 0f) return;
            remaining -= deltaTime;
            if (remaining < 0f) remaining = 0f;
        }

        public void Clear()
        {
            remaining = 0f;
            linger = 0f;
        }

        /// <summary>
        /// Speed multiplier for a bug at <paramref name="strength"/>: 1 when clear, <paramref name="slowedScale"/> at full
        /// strength. The scale clamps to 0.2..1, the parts stat floor, so dust never freezes a bug.
        /// </summary>
        public static float SpeedScale(float strength, float slowedScale)
        {
            float slowed = slowedScale < 0.2f ? 0.2f : slowedScale > 1f ? 1f : slowedScale;
            return 1f + (slowed - 1f) * Clamp01(strength);
        }

        private static float Clamp01(float value) => value < 0f ? 0f : value > 1f ? 1f : value;
    }
}

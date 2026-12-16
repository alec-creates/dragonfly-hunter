namespace DragonflyHunter.Core
{
    /// <summary>
    /// How one <see cref="FoodKind"/> grows back: a random delay between <see cref="MinDelay"/> and <see cref="MaxDelay"/>,
    /// a spot within <see cref="Jitter"/> metres of where it was, and at most <see cref="AreaCap"/> alive in any one square
    /// area of <see cref="AreaSize"/> metres. A regrowth that would break the cap waits <see cref="CapRetrySeconds"/> and
    /// tries again. Plain values, read from <see cref="FoodRegrowthSettings"/> in play and built by hand in tests.
    /// </summary>
    public readonly struct FoodRegrowthTuning
    {
        public readonly float MinDelay;
        public readonly float MaxDelay;
        public readonly float Jitter;
        public readonly float AreaSize;
        public readonly int AreaCap;
        public readonly float CapRetrySeconds;
        public readonly float GrowInSeconds;
        public readonly float FadeOutSeconds;

        public FoodRegrowthTuning(float minDelay, float maxDelay, float jitter, float areaSize, int areaCap,
            float capRetrySeconds = 8f, float growInSeconds = 2.5f, float fadeOutSeconds = 0.6f)
        {
            MinDelay = minDelay > 0f ? minDelay : 0f;
            MaxDelay = maxDelay > MinDelay ? maxDelay : MinDelay;
            Jitter = jitter > 0f ? jitter : 0f;
            AreaSize = areaSize > 0.5f ? areaSize : 0.5f;
            AreaCap = areaCap > 1 ? areaCap : 1;
            CapRetrySeconds = capRetrySeconds > 0.5f ? capRetrySeconds : 0.5f;
            GrowInSeconds = growInSeconds > 0f ? growInSeconds : 0f;
            FadeOutSeconds = fadeOutSeconds > 0f ? fadeOutSeconds : 0f;
        }

        /// <summary>The regrowth delay for a roll in [0, 1).</summary>
        public float DelayFor(float roll)
        {
            float t = roll < 0f ? 0f : roll > 1f ? 1f : roll;
            return MinDelay + (MaxDelay - MinDelay) * t;
        }
    }
}

using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// How hard a flyer's wings work: they beat faster and wider the faster it flies and the harder it climbs, and ease off
    /// in a dive. Both answers scale the beat a prefab is tuned to, so a moth stays slow and a fly stays a blur.
    /// </summary>
    public static class WingBeat
    {
        /// <summary>Metres per second of climb that count as full effort.</summary>
        public const float FullClimb = 6f;
        public const float MinFrequencyScale = 0.75f;
        public const float MaxFrequencyScale = 1.35f;
        public const float MinAmplitudeScale = 0.65f;
        public const float MaxAmplitudeScale = 1.3f;

        /// <summary>Multiplies the wings' resting beats per second.</summary>
        public static float FrequencyScale(float speed, float climb) =>
            Mathf.Lerp(MinFrequencyScale, MaxFrequencyScale, Work(speed, climb, 0.5f));

        /// <summary>Multiplies the wings' resting stroke. Climbing takes the big strokes; a dive is nearly a glide.</summary>
        public static float AmplitudeScale(float speed, float climb) =>
            Mathf.Lerp(MinAmplitudeScale, MaxAmplitudeScale, Work(speed, climb, 0.8f));

        private static float Work(float speed, float climb, float climbWeight)
        {
            float effort = WingBuzzTuning.Effort(speed);
            float lift = Mathf.Clamp(climb / FullClimb, -1f, 1f);
            return Mathf.Clamp01(0.4f + 0.6f * effort + climbWeight * 0.6f * lift);
        }
    }
}

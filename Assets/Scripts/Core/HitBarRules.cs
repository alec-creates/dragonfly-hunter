using System;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// When the small health bar over a bug you bit shows, and how it fades: fully visible for
    /// <see cref="HoldSeconds"/> after your last hit, then fading out; fading too as the bug moves out of
    /// <see cref="Range"/>. A bug you ate holds an empty bar briefly. The drained part of the bar trails the real
    /// value (<see cref="Chip"/>) so a bite reads as a chunk coming off. Plain numbers, so it can be tested.
    /// </summary>
    public static class HitBarRules
    {
        public const float HoldSeconds = 5f;
        public const float FadeSeconds = 0.6f;
        public const float EatenHoldSeconds = 0.5f;

        /// <summary>Past this many metres the bar is gone; it starts to fade <see cref="RangeFadeBand"/> metres earlier.</summary>
        public const float Range = 30f;
        public const float RangeFadeBand = 6f;

        /// <summary>Seconds the drained chunk waits before it drains, and how fast it drains (share of the bar per second).</summary>
        public const float ChipDelay = 0.35f;
        public const float ChipRate = 0.8f;

        /// <summary>0 to 1: how visible the bar is <paramref name="sinceHit"/> seconds after the last hit.</summary>
        public static float TimeAlpha(float sinceHit, bool eaten)
        {
            if (float.IsNaN(sinceHit) || sinceHit < 0f) return 1f;
            float hold = eaten ? EatenHoldSeconds : HoldSeconds;
            if (sinceHit <= hold) return 1f;
            return Clamp01(1f - (sinceHit - hold) / FadeSeconds);
        }

        /// <summary>0 to 1: how visible the bar is at <paramref name="distance"/> metres.</summary>
        public static float RangeAlpha(float distance)
        {
            if (float.IsNaN(distance)) return 0f;
            float start = Range - RangeFadeBand;
            if (distance <= start) return 1f;
            return Clamp01(1f - (distance - start) / RangeFadeBand);
        }

        /// <summary>True once the bar has fully faded with time and can be forgotten.</summary>
        public static bool Expired(float sinceHit, bool eaten) => TimeAlpha(sinceHit, eaten) <= 0f;

        /// <summary>The fill, 0 to 1, for a vitality out of a maximum.</summary>
        public static float Fill(float vitality, float maxVitality)
        {
            if (float.IsNaN(vitality) || float.IsNaN(maxVitality) || maxVitality <= 0f) return 0f;
            return Clamp01(vitality / maxVitality);
        }

        /// <summary>
        /// The trailing chunk after <paramref name="deltaTime"/>: it jumps up with healing, and after
        /// <see cref="ChipDelay"/> seconds since the hit drains down to the fill.
        /// </summary>
        public static float Chip(float chip, float fill, float sinceHit, float deltaTime)
        {
            if (chip <= fill || float.IsNaN(chip)) return fill;
            if (sinceHit < ChipDelay) return chip;
            return Math.Max(fill, chip - ChipRate * Math.Max(0f, deltaTime));
        }

        private static float Clamp01(float value) => value < 0f ? 0f : value > 1f ? 1f : value;
    }
}

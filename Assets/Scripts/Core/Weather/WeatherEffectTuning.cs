using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// What the weather does to the insects, as numbers. The limits are deliberate: wind push is capped so a player can
    /// always out-fly it, rain slows moths by at most 35 percent and never hides more than half the view. Weather is a
    /// mood, not a punishment.
    /// </summary>
    public readonly struct WeatherEffectTuning
    {
        public const float MaxMothRainSlow = 0.35f;
        public const float LowestMinVisibility = 0.5f;

        public readonly float MothWindPush;
        public readonly float DragonflyWindPush;
        public readonly float MantisWindPush;
        public readonly float MaxWindPush;
        public readonly float MothRainSlow;
        public readonly float MinVisibility;
        public readonly float ShelterStartRain;
        public readonly float ShelterStopRain;
        public readonly float NectarRefillBoost;

        public WeatherEffectTuning(float mothWindPush, float dragonflyWindPush, float mantisWindPush, float maxWindPush,
            float mothRainSlow, float minVisibility, float shelterStartRain, float shelterStopRain, float nectarRefillBoost)
        {
            MothWindPush = mothWindPush > 0f ? mothWindPush : 0f;
            DragonflyWindPush = dragonflyWindPush > 0f ? dragonflyWindPush : 0f;
            MantisWindPush = mantisWindPush > 0f ? mantisWindPush : 0f;
            MaxWindPush = maxWindPush > 0f ? maxWindPush : 0f;
            MothRainSlow = Mathf.Clamp(mothRainSlow, 0f, MaxMothRainSlow);
            MinVisibility = Mathf.Clamp(minVisibility, LowestMinVisibility, 1f);
            ShelterStartRain = Mathf.Clamp01(shelterStartRain);
            // Leaving shelter below the entry level stops insects flickering in and out at the threshold.
            ShelterStopRain = Mathf.Clamp(shelterStopRain, 0f, ShelterStartRain);
            NectarRefillBoost = nectarRefillBoost > 1f ? nectarRefillBoost : 1f;
        }

        public static WeatherEffectTuning Default => new WeatherEffectTuning(0.6f, 0.2f, 0.35f, 1.5f, 0.2f, 0.75f, 0.45f, 0.3f, 1.75f);
    }
}

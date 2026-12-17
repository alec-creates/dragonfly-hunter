using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Pure maths turning a <see cref="WeatherState"/> into gameplay effects. Callers apply the results; nothing here holds
    /// state or touches the scene, so host and clients agree and tests need no GameObjects.
    /// </summary>
    public static class WeatherEffects
    {
        /// <summary>
        /// Horizontal acceleration the wind adds to a flyer. Moths drift most, mantises less, dragonflies least. The
        /// magnitude is capped so a player can always out-fly the wind.
        /// </summary>
        public static Vector3 WindPush(in WeatherState state, SpeciesId species, in WeatherEffectTuning tuning)
        {
            float factor = WindFactor(species, tuning);
            float x = state.Wind.x * factor;
            float z = state.Wind.z * factor;
            float sqr = x * x + z * z;
            float cap = tuning.MaxWindPush;
            if (sqr > cap * cap)
            {
                float scale = cap / Mathf.Sqrt(sqr);
                x *= scale;
                z *= scale;
            }
            return new Vector3(x, 0f, z);
        }

        /// <summary>Multiplier on a moth's speed: 1 when dry, 1 - MothRainSlow in full rain.</summary>
        public static float MothSpeedMultiplier(float rain, in WeatherEffectTuning tuning)
        {
            return 1f - tuning.MothRainSlow * Mathf.Clamp01(rain);
        }

        /// <summary>Only moths are slowed by rain; everyone else keeps their speed.</summary>
        public static float SpeedMultiplier(SpeciesId species, float rain, in WeatherEffectTuning tuning)
        {
            return species == SpeciesId.Moth ? MothSpeedMultiplier(rain, tuning) : 1f;
        }

        /// <summary>A moth is small enough to tuck in under low cover, like a big lily pad; dragonflies and mantises are not.</summary>
        public static bool FitsLowShelter(SpeciesId species) => species == SpeciesId.Moth;

        /// <summary>Multiplier on how far anything can be seen: 1 when dry, MinVisibility in full rain.</summary>
        public static float VisibilityMultiplier(float rain, in WeatherEffectTuning tuning)
        {
            return 1f + (tuning.MinVisibility - 1f) * Mathf.Clamp01(rain);
        }

        /// <summary>
        /// Whether insects should be under cover. Entering needs rain at <see cref="WeatherEffectTuning.ShelterStartRain"/>;
        /// once sheltering they stay until it drops to <see cref="WeatherEffectTuning.ShelterStopRain"/>, so a drizzle
        /// hovering near one threshold does not make them flicker in and out.
        /// </summary>
        public static bool ShouldShelter(float rain, bool shelteringNow, in WeatherEffectTuning tuning)
        {
            return shelteringNow ? rain > tuning.ShelterStopRain : rain >= tuning.ShelterStartRain;
        }

        /// <summary>Multiplier on nectar refill speed: 1 when dry, NectarRefillBoost in full rain.</summary>
        public static float NectarRefillMultiplier(float rain, in WeatherEffectTuning tuning)
        {
            return 1f + (tuning.NectarRefillBoost - 1f) * Mathf.Clamp01(rain);
        }

        /// <summary>A regrowth delay shortened by rain, for the nectar delays <see cref="FoodRegrowthTuning"/> hands out.</summary>
        public static float ScaleRegrowDelay(float delay, float rain, in WeatherEffectTuning tuning)
        {
            // The multiplier is at least 1, so this never divides by zero or lengthens the wait.
            return delay / NectarRefillMultiplier(rain, tuning);
        }

        private static float WindFactor(SpeciesId species, in WeatherEffectTuning tuning)
        {
            switch (species)
            {
                case SpeciesId.Moth: return tuning.MothWindPush;
                case SpeciesId.PrayingMantis: return tuning.MantisWindPush;
                default: return tuning.DragonflyWindPush;
            }
        }
    }
}

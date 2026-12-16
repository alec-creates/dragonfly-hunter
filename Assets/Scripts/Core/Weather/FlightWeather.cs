namespace DragonflyHunter.Core
{
    /// <summary>
    /// What the weather does to one flyer this step: a downwind drift added to the velocity it steers toward, and a
    /// multiplier on its own flying speed. A bug under a <see cref="ShelterMarker"/> is out of the rain, so it keeps
    /// full speed; the wind still reaches it. Plain data so both flight controllers and tests share one rule.
    /// </summary>
    public readonly struct FlightWeather
    {
        public static readonly FlightWeather Calm = new FlightWeather(UnityEngine.Vector3.zero, 1f);

        /// <summary>Metres per second added to the target velocity, horizontal and capped by the effect tuning.</summary>
        public readonly UnityEngine.Vector3 Drift;
        public readonly float SpeedMultiplier;

        public FlightWeather(UnityEngine.Vector3 drift, float speedMultiplier)
        {
            Drift = drift;
            SpeedMultiplier = speedMultiplier;
        }

        public static FlightWeather For(in WeatherState state, SpeciesId species, bool sheltered, in WeatherEffectTuning tuning)
        {
            float rain = sheltered ? 0f : state.Rain;
            return new FlightWeather(WeatherEffects.WindPush(state, species, tuning), WeatherEffects.SpeedMultiplier(species, rain, tuning));
        }
    }
}

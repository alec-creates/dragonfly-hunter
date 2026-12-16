using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// Finds the scene's <see cref="WeatherDriver"/> for code that asks every frame (flight, food), without a static
    /// instance: it searches at most once a second while there is none, and reads as calm and dry where the scene has no
    /// weather (the flight test, the arena, menus).
    /// </summary>
    public sealed class WeatherLookup
    {
        private const float RetrySeconds = 1f;

        private WeatherDriver driver;
        private float nextSearch;

        public WeatherDriver Driver
        {
            get
            {
                if (driver == null && Time.unscaledTime >= nextSearch)
                {
                    nextSearch = Time.unscaledTime + RetrySeconds;
                    driver = Object.FindAnyObjectByType<WeatherDriver>();
                }
                return driver;
            }
        }

        public FlightWeather FlightWeatherFor(SpeciesId species, Vector3 position)
        {
            WeatherDriver found = Driver;
            return found != null ? found.FlightWeatherFor(species, position) : FlightWeather.Calm;
        }

        public float NectarRegrowRate
        {
            get
            {
                WeatherDriver found = Driver;
                return found != null ? found.NectarRegrowRate : 1f;
            }
        }
    }
}

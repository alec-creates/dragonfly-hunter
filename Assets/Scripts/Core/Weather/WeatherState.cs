using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// The weather at one moment. Besides the gameplay numbers, the fields are the hooks the visual side reads: rain particle
    /// intensity (<see cref="Rain"/>), sky tint (<see cref="SkyDarkness"/>) and foliage sway (<see cref="WindSway"/>).
    /// </summary>
    public readonly struct WeatherState
    {
        public readonly WeatherKind Kind;
        public readonly WeatherKind FromKind;
        /// <summary>0 at the start of a spell, 1 once the sky has settled into <see cref="Kind"/>.</summary>
        public readonly float Blend;
        public readonly bool IsTransitioning;
        /// <summary>Metres per second, gusts included.</summary>
        public readonly float WindSpeed;
        /// <summary>Unit vector on the ground plane: x is world X, y is world Z.</summary>
        public readonly Vector2 WindDirection;
        public readonly Vector3 Wind;
        public readonly float Gust;
        public readonly float Rain;
        public readonly float SkyDarkness;
        /// <summary>Wind normalised against the strongest the schedule can make, for foliage animation.</summary>
        public readonly float WindSway;
        public readonly int SegmentIndex;

        public WeatherState(WeatherKind kind, WeatherKind fromKind, float blend, float windSpeed, Vector2 windDirection,
            float gust, float rain, float skyDarkness, float windSway, int segmentIndex)
        {
            Kind = kind;
            FromKind = fromKind;
            Blend = blend;
            IsTransitioning = blend < 1f;
            WindSpeed = windSpeed;
            WindDirection = windDirection;
            Wind = new Vector3(windDirection.x * windSpeed, 0f, windDirection.y * windSpeed);
            Gust = gust;
            Rain = rain;
            SkyDarkness = skyDarkness;
            WindSway = windSway;
            SegmentIndex = segmentIndex;
        }
    }
}

using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// What one <see cref="WeatherKind"/> looks and feels like once settled: base wind in metres per second, how much
    /// gusts add on top (0 to 1), rain strength and how far the sky darkens. Values are clamped so tuning cannot ask for
    /// anything harsher than the scale allows.
    /// </summary>
    public readonly struct WeatherLook
    {
        public readonly float WindSpeed;
        public readonly float GustStrength;
        public readonly float Rain;
        public readonly float SkyDarkness;

        public WeatherLook(float windSpeed, float gustStrength, float rain, float skyDarkness)
        {
            WindSpeed = windSpeed > 0f ? windSpeed : 0f;
            GustStrength = Mathf.Clamp01(gustStrength);
            Rain = Mathf.Clamp01(rain);
            SkyDarkness = Mathf.Clamp01(skyDarkness);
        }

        /// <summary>Blend two looks. The ends return the inputs exactly so a settled sky matches its look bit for bit.</summary>
        public static WeatherLook Lerp(in WeatherLook a, in WeatherLook b, float t)
        {
            if (t <= 0f) return a;
            if (t >= 1f) return b;
            return new WeatherLook(
                a.WindSpeed + (b.WindSpeed - a.WindSpeed) * t,
                a.GustStrength + (b.GustStrength - a.GustStrength) * t,
                a.Rain + (b.Rain - a.Rain) * t,
                a.SkyDarkness + (b.SkyDarkness - a.SkyDarkness) * t);
        }
    }
}

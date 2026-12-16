using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// How weather dims a sky colour: drained of some colour and multiplied by a soft overcast tint. Multiplying means it
    /// only ever darkens (a night sky is not lifted toward grey), and a pale tint keeps rain moody rather than black.
    /// Pure maths for <see cref="MarshSkySettings.Overcast"/>.
    /// </summary>
    public static class WeatherSkyTint
    {
        /// <summary>How much colour a fully overcast sky loses toward grey.</summary>
        public const float Desaturation = 0.5f;

        /// <summary>
        /// <paramref name="color"/> moved toward its overcast version by <paramref name="darkness"/> (0 to 1) times
        /// <paramref name="strength"/> (0 to 1). Alpha is kept.
        /// </summary>
        public static Color Darken(Color color, Color overcastTint, float darkness, float strength)
        {
            float t = Mathf.Clamp01(darkness) * Mathf.Clamp01(strength);
            if (t <= 0f) return color;
            float grey = color.r * 0.299f + color.g * 0.587f + color.b * 0.114f;
            float r = (color.r + (grey - color.r) * Desaturation) * Mathf.Clamp01(overcastTint.r);
            float g = (color.g + (grey - color.g) * Desaturation) * Mathf.Clamp01(overcastTint.g);
            float b = (color.b + (grey - color.b) * Desaturation) * Mathf.Clamp01(overcastTint.b);
            return new Color(color.r + (r - color.r) * t, color.g + (g - color.g) * t, color.b + (b - color.b) * t, color.a);
        }
    }
}

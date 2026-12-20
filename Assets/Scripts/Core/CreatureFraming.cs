using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// How far a follow camera pulls back for a creature of a measured size. A worn Creature Editor blueprint can be much
    /// longer (or shorter) than the species model the camera was tuned on, so distance, height and look-ahead are scaled
    /// by its size against that model's. The scale grows a little slower than the size (<see cref="Exponent"/>), so a
    /// huge build gets room without the camera drifting so far back that the marsh crawls past, and it is clamped so a
    /// broken measurement can never throw the camera across the map.
    /// </summary>
    public static class CreatureFraming
    {
        /// <summary>Smallest scale: a tiny build still keeps the camera clear of the lens.</summary>
        public const float MinScale = 0.6f;

        /// <summary>Largest scale.</summary>
        public const float MaxScale = 3f;

        /// <summary>Scale = (size ratio) ^ Exponent: under 1, so speed still reads on a big build.</summary>
        public const float Exponent = 0.85f;

        /// <summary>
        /// The camera scale for a creature <paramref name="measured"/> long whose camera was tuned for one
        /// <paramref name="reference"/> long. 1 when either is missing (zero, negative or not finite).
        /// </summary>
        public static float Scale(float measured, float reference)
        {
            if (!Valid(measured) || !Valid(reference)) return 1f;
            return Mathf.Clamp(Mathf.Pow(measured / reference, Exponent), MinScale, MaxScale);
        }

        /// <summary>
        /// The body length a body-length camera rig (the mantis's) should use: the species model's
        /// <paramref name="defaultLength"/> scaled by <see cref="Scale"/>, so the default look is unchanged and a blueprint
        /// moves the camera by its size. Falls back to <paramref name="measured"/>, then <paramref name="fallback"/>.
        /// </summary>
        public static float RigLength(float defaultLength, float measured, float fallback)
        {
            if (Valid(defaultLength)) return defaultLength * Scale(measured, defaultLength);
            return Valid(measured) ? measured : fallback;
        }

        private static bool Valid(float value) => value > 0.01f && !float.IsInfinity(value);
    }
}

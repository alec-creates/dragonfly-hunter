using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// How far a follow camera pulls back for a creature of a given size. An adult grows past the species model the camera
    /// was tuned on, so distance, height and look-ahead are scaled by its size against that model's. The scale grows a
    /// little slower than the size (<see cref="Exponent"/>), so a big bug gets room without the camera drifting so far back
    /// that the marsh crawls past, and it is clamped so a broken measurement can never throw the camera across the map.
    /// </summary>
    public static class CreatureFraming
    {
        /// <summary>Smallest scale: a tiny bug still keeps the camera clear of the lens.</summary>
        public const float MinScale = 0.6f;

        /// <summary>Largest scale.</summary>
        public const float MaxScale = 3f;

        /// <summary>Scale = (size ratio) ^ Exponent: under 1, so speed still reads on a big bug.</summary>
        public const float Exponent = 0.85f;

        /// <summary>Degrees the resting view opens per whole step of <see cref="Scale"/> above 1 (and closes below it).</summary>
        public const float FovDegreesPerScale = 20f;

        /// <summary>Most degrees size alone may open or close the view.</summary>
        public const float MaxFovOffset = 4f;

        /// <summary>
        /// The camera scale for a creature <paramref name="length"/> long whose camera was tuned for one
        /// <paramref name="reference"/> long. 1 when either is missing (zero, negative or not finite).
        /// </summary>
        public static float Scale(float length, float reference)
        {
            if (!Valid(length) || !Valid(reference)) return 1f;
            return Mathf.Clamp(Mathf.Pow(length / reference, Exponent), MinScale, MaxScale);
        }

        /// <summary>
        /// The body length a body-length camera rig (the mantis's) should use: the species model's
        /// <paramref name="speciesLength"/> scaled by <see cref="Scale"/> for how far the bug has grown to
        /// <paramref name="length"/>. <paramref name="fallback"/> while the model has not been measured.
        /// </summary>
        public static float RigLength(float speciesLength, float length, float fallback) =>
            Valid(speciesLength) ? speciesLength * Scale(length, speciesLength) : fallback;

        /// <summary>
        /// Degrees to add to the resting field of view at camera <paramref name="scale"/>: 0 for the species model, a little
        /// wider for a grown bug, so size reads as more than distance.
        /// </summary>
        public static float FovOffset(float scale) =>
            Valid(scale) ? Mathf.Clamp((scale - 1f) * FovDegreesPerScale, -MaxFovOffset, MaxFovOffset) : 0f;

        private static bool Valid(float value) => value > 0.01f && !float.IsInfinity(value);
    }
}

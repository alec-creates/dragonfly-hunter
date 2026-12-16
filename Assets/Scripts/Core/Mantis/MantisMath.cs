namespace DragonflyHunter.Core
{
    /// <summary>Small guards shared by the mantis rules, so a bad tick or a corrupt tuning value never leaks NaN into state.</summary>
    internal static class MantisMath
    {
        /// <summary>True for a finite, positive step. Anything else is ignored, like <see cref="DustCloud.Tick"/>.</summary>
        public static bool IsValidDelta(float deltaTime) =>
            !float.IsNaN(deltaTime) && !float.IsInfinity(deltaTime) && deltaTime > 0f;

        public static float AtLeast(float value, float min) =>
            float.IsNaN(value) || float.IsInfinity(value) || value < min ? min : value;

        public static float Clamp01(float value)
        {
            if (float.IsNaN(value) || value < 0f) return 0f;
            return value > 1f ? 1f : value;
        }
    }
}

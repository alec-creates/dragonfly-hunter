namespace DragonflyHunter.Core
{
    /// <summary>Small float helpers kept off UnityEngine so NPC rules stay plain C#.</summary>
    internal static class NpcAiMath
    {
        /// <summary>Clamps to 0..1. NaN becomes 0 so bad input reads as "none" rather than poisoning a blend.</summary>
        public static float Clamp01(float value)
        {
            if (float.IsNaN(value) || value < 0f) return 0f;
            return value > 1f ? 1f : value;
        }

        public static float Lerp(float from, float to, float t) => from + (to - from) * t;

        public static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}

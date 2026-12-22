using System;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// How a long bloodline shows on the body: a little more shimmer on the wings and a faint tint of old scars. Both grow
    /// with each completed Apex Elder life and stop at <see cref="CountCap"/>, so they stay a hint and never a new colour.
    /// </summary>
    public static class BloodlinePrestige
    {
        public const int CountCap = 5;
        public const float SheenPerLife = 0.08f;
        public const float ScarPerLife = 0.03f;

        private static readonly Color scar = new Color(0.62f, 0.50f, 0.42f);

        /// <summary>Added to the wing's own sheen strength.</summary>
        public static float ExtraSheen(int bloodlineCount) => Capped(bloodlineCount) * SheenPerLife;

        /// <summary>How far the body leans toward the scar tint, 0 to 1.</summary>
        public static float ScarShare(int bloodlineCount) => Capped(bloodlineCount) * ScarPerLife;

        /// <summary><paramref name="body"/> with its scars, keeping its alpha.</summary>
        public static Color Scarred(Color body, int bloodlineCount)
        {
            Color worn = Color.Lerp(body, scar, ScarShare(bloodlineCount));
            worn.a = body.a;
            return worn;
        }

        private static int Capped(int count) => Math.Max(0, Math.Min(CountCap, count));
    }
}

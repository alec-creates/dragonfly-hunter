using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// How many common flies the marsh keeps, and how fast eaten ones return, so every living player dragonfly can eat
    /// enough to stay alive with some to spare. More dragonflies mean a few more flies, up to a cap (each one is a synced
    /// object), and mostly quicker regrowth, which costs nothing extra to simulate or send. Maths only.
    /// </summary>
    public static class PreySupply
    {
        /// <summary>Flies a minute that just balance a dragonfly's hunger: about 2.6 food a second at 25 food a fly.</summary>
        public const float NeedPerMinute = 6.3f;
        /// <summary>Supply over need: half as much again, for misses, travel and flies out of reach.</summary>
        public const float Slack = 1.5f;
        /// <summary>Areas that keep common flies in the marsh, one spawner each. Each supplies an equal share.</summary>
        public const int FlyAreas = 3;
        public const int BaseFliesPerArea = 7;
        public const int MaxFliesPerArea = 16;
        private const int ExtraPerDragonfly = 2;
        // The share of flies taken to be waiting to regrow; the rest are in the air, so there is always something to find.
        private const float WaitingShare = 0.5f;

        /// <summary>
        /// Whether a fly area follows the player count: common flies in a generated marsh, which always has hotspots
        /// somewhere, even when none is in this area. Rare prey stays as rare as the scene sets it.
        /// </summary>
        public static bool Scales(int hotspotsInMarsh, bool isRare) => hotspotsInMarsh > 0 && !isRare;

        /// <summary>Common flies one area keeps for <paramref name="dragonflies"/> living player dragonflies (0 counts as 1).</summary>
        public static int FliesPerArea(int dragonflies) =>
            Mathf.Min(MaxFliesPerArea, BaseFliesPerArea + ExtraPerDragonfly * (Counted(dragonflies) - 1));

        /// <summary>How many times faster than <paramref name="meanDelaySeconds"/> eaten flies regrow. Never slower.</summary>
        public static float RegrowRate(int dragonflies, float meanDelaySeconds)
        {
            float wanted = Counted(dragonflies) * NeedPerMinute * Slack;
            float unhurried = PerMinute(FliesPerArea(dragonflies), meanDelaySeconds);
            return unhurried > 0f ? Mathf.Max(1f, wanted / unhurried) : 1f;
        }

        /// <summary>Flies a minute the whole marsh grows back with half of them eaten.</summary>
        public static float PerMinute(int fliesPerArea, float meanDelaySeconds) =>
            meanDelaySeconds > 0f ? FlyAreas * fliesPerArea * WaitingShare * 60f / meanDelaySeconds : 0f;

        private static int Counted(int dragonflies) => Mathf.Clamp(dragonflies, 1, MarshEcosystemConfig.DefaultPlayerCap);
    }
}

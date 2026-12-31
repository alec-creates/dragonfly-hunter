using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// How uneasy a perched player should feel, 0 to 1, from what is near it, and which way to look. It never gives a
    /// distance, and a mantis only ever gives away a rough direction (<see cref="Bearing"/>), so resting stays a
    /// gamble. Used by a local cue only; it changes nothing in the world.
    /// </summary>
    public static class PerchAlarm
    {
        /// <summary>Metres across the ground to a bird that matters. A bird circles 14 m out from what it stalks.</summary>
        public const float BirdRange = 34f;
        public const float MantisRange = 7f;
        /// <summary>A mantis at least this camouflaged counts as lying in wait; one walking in plain sight does not.</summary>
        public const float HiddenCamouflage = 0.5f;
        public const float PlayerRange = 14f;
        /// <summary>Another player this close can bite before the wings are up.</summary>
        public const float PlayerCloseRange = 5f;
        /// <summary>Metres a player has to back off past a line before the alarm eases, so hovering on it does not tick.</summary>
        public const float PlayerSlack = 1.5f;
        /// <summary>How coarse a mantis's direction is, in degrees.</summary>
        public const float RoughBearingStep = 45f;

        public const float Circling = 0.35f;
        public const float Nearby = 0.35f;
        public const float Lurking = 0.6f;
        public const float Close = 0.7f;
        public const float Warning = 0.75f;
        public const float Striking = 1f;

        /// <summary>For a bird over the marsh; <paramref name="flatDistance"/> ignores its height.</summary>
        public static float Bird(float flatDistance, bool warning, bool diving)
        {
            if (!(flatDistance <= BirdRange)) return 0f;
            return diving ? Striking : warning ? Warning : Circling;
        }

        public static float Mantis(float distance, float camouflage, bool windingUp)
        {
            if (!(distance <= MantisRange)) return 0f;
            if (windingUp) return Striking;
            return camouflage >= HiddenCamouflage ? Lurking : 0f;
        }

        /// <summary>For another player whose bug bites. A player's mantis is rated by <see cref="Mantis"/>.</summary>
        /// <param name="previous">What this returned last time, 0 to start with.</param>
        public static float Player(float distance, float previous)
        {
            if (distance <= PlayerCloseRange + (previous >= Close ? PlayerSlack : 0f)) return Close;
            return distance <= PlayerRange + (previous > 0f ? PlayerSlack : 0f) ? Nearby : 0f;
        }

        /// <summary>
        /// Degrees clockwise from where the player looks to a threat, both read across the ground, from -180 to 180.
        /// <paramref name="rough"/> rounds it to the nearest eighth of a turn.
        /// </summary>
        public static float Bearing(float lookYaw, Vector3 toThreat, bool rough)
        {
            float yaw = Mathf.Atan2(toThreat.x, toThreat.z) * Mathf.Rad2Deg;
            float bearing = Mathf.DeltaAngle(lookYaw, yaw);
            return rough ? Mathf.Round(bearing / RoughBearingStep) * RoughBearingStep : bearing;
        }
    }
}

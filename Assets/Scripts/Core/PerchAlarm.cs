namespace DragonflyHunter.Core
{
    /// <summary>
    /// How uneasy a perched player should feel, 0 to 1, from what is near it. It hints that something is there without
    /// saying where, so resting stays a gamble. Used by a local cue only; it changes nothing in the world.
    /// </summary>
    public static class PerchAlarm
    {
        /// <summary>Metres across the ground to a bird that matters. A bird circles 14 m out from what it stalks.</summary>
        public const float BirdRange = 34f;
        public const float MantisRange = 7f;
        /// <summary>A mantis at least this camouflaged counts as lying in wait; one walking in plain sight does not.</summary>
        public const float HiddenCamouflage = 0.5f;

        public const float Circling = 0.35f;
        public const float Lurking = 0.6f;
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
    }
}

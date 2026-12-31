namespace DragonflyHunter.Core
{
    /// <summary>
    /// Birds hunt a player's adult mantis that is out in the open. A mantis hidden by its camouflage, or by reeds, a fern or
    /// a broad leaf above it, is safe however close the bird is, so freezing the moment a bird calls is its way out.
    /// </summary>
    public static class BirdMantisRules
    {
        /// <summary>Whether birds hunt mantises at all. The host's setting decides.</summary>
        public static bool Enabled { get; set; } = true;

        // Domain reload is off in this project, so statics outlive a play session.
        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Enabled = true;

        /// <summary>
        /// Camouflage (0 to 1) that hides a mantis from birds. A mantis that freezes from nothing gets here in 1.75 s, about
        /// as long as a bird's daytime warning; a stalk loses it after a little over a second.
        /// </summary>
        public const float HiddenAt = 0.75f;

        /// <summary>
        /// Multiplier on a bird's spotting range. A bird circles 23 m from a bug on the ground and sees 24 m, so without this
        /// the lightest rain would hide every mantis.
        /// </summary>
        public const float SpotScale = 1.5f;

        public static bool IsExposed(float camouflage, bool inCover) => Enabled && !inCover && !(camouflage >= HiddenAt);
    }
}

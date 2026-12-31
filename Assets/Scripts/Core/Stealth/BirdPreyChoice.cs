namespace DragonflyHunter.Core
{
    /// <summary>
    /// Which bug a circling bird would rather stalk. Dragonflies are its real quarry; a moth is a side dish it only goes
    /// for when the moth is in plain sight and clearly closer (its distance counts divided by <see cref="MothInterest"/>).
    /// A moth the bird cannot see (a Broad Fern, rain, a still moth with dull wings) is never picked, which is what makes
    /// hiding from birds worth it. A mantis on the ground is nearly as good as a dragonfly, but the caller only offers one
    /// that <see cref="BirdMantisRules.IsExposed"/>. Flies are not bird prey.
    /// </summary>
    public static class BirdPreyChoice
    {
        /// <summary>Share of a dragonfly's appeal a moth has. A tuning guess: "birds hunt moths a little".</summary>
        public const float MothInterest = 0.35f;

        /// <summary>Share of a dragonfly's appeal a mantis in the open has.</summary>
        public const float MantisInterest = 0.7f;

        public static float Interest(SpeciesId species)
        {
            switch (species)
            {
                case SpeciesId.Dragonfly: return 1f;
                case SpeciesId.Moth: return MothInterest;
                case SpeciesId.PrayingMantis: return MantisInterest;
                default: return 0f;
            }
        }

        /// <summary>
        /// Ranking distance (lower is better), or +infinity when the bird should ignore the bug. A dragonfly ranks by its
        /// plain distance, as before moths were on the menu. A moth or a mantis must be inside the bird's spotting range,
        /// <paramref name="detectRange"/> scaled by its <see cref="BugVisibility"/>.
        /// </summary>
        public static float Rank(SpeciesId species, float distance, float visibility, float detectRange)
        {
            float interest = Interest(species);
            if (!(interest > 0f) || float.IsNaN(distance) || distance < 0f) return float.PositiveInfinity;
            if (species != SpeciesId.Dragonfly && distance > BugVisibility.SpotRange(detectRange, visibility))
                return float.PositiveInfinity;
            return distance / interest;
        }
    }
}

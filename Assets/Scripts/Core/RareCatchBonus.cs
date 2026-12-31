namespace DragonflyHunter.Core
{
    /// <summary>What a rare catch is worth, and which catch of it counts. <see cref="RarePreyGene"/> keeps the flag.</summary>
    public static class RareCatchBonus
    {
        /// <summary>One rare catch fills a stomach, or a juvenile's molt bar, like this many ordinary ones.</summary>
        public const int Meals = 2;

        /// <summary>
        /// The growth a rare juvenile prey counts for: <see cref="Meals"/> standard foods, or its own
        /// <paramref name="preyGrowth"/> when that is more.
        /// </summary>
        public static float JuvenileGrowth(float preyGrowth)
        {
            float meals = Meals * JuvenilePacing.StandardFoodGrowth;
            return preyGrowth > meals ? preyGrowth : meals;
        }

        /// <summary>
        /// Uses up this prey's one rare catch. True the first time for a living catcher, otherwise false. A dead catcher
        /// uses it up too.
        /// </summary>
        public static bool Claim(ref bool consumed, bool catcherAlive)
        {
            if (consumed) return false;
            consumed = true;
            return catcherAlive;
        }
    }
}

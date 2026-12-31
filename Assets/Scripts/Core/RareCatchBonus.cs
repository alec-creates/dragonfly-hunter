namespace DragonflyHunter.Core
{
    /// <summary>What a rare catch is worth, and who gets paid for it. <see cref="RarePreyGene"/> keeps the flag.</summary>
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
        /// Uses up this prey's one bonus and returns the EP to pay: <paramref name="bonusEp"/> the first time for a living
        /// catcher, otherwise 0. A dead catcher uses it up too.
        /// </summary>
        public static int Claim(ref bool consumed, bool catcherAlive, int bonusEp)
        {
            if (consumed) return 0;
            consumed = true;
            return catcherAlive && bonusEp > 0 ? bonusEp : 0;
        }
    }
}

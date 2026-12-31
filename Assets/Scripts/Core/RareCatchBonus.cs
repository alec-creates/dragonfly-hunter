namespace DragonflyHunter.Core
{
    /// <summary>Who gets paid for a rare catch. <see cref="RarePreyGene"/> keeps the flag and applies the result.</summary>
    public static class RareCatchBonus
    {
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

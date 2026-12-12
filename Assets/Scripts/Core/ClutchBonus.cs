namespace DragonflyHunter.Core
{
    /// <summary>
    /// Push-your-luck reward for flies caught past the egg quota.
    /// Laying eggs at the quota is unchanged; each extra fly banks bonus EP, and every second extra earns a mutation reroll.
    /// </summary>
    public static class ClutchBonus
    {
        public const int EpPerExtraFly = 4;
        public const int ExtrasPerReroll = 2;

        public static int ExtraFlies(int caught, int quota)
        {
            if (quota < 0) quota = 0;
            return caught > quota ? caught - quota : 0;
        }

        public static int BonusEp(int extraFlies) => extraFlies > 0 ? extraFlies * EpPerExtraFly : 0;

        public static int RerollsFrom(int extraFlies) => extraFlies > 0 ? extraFlies / ExtrasPerReroll : 0;

        /// <summary>How many more extra flies are needed before the next reroll. At zero extras this is a full step.</summary>
        public static int FliesUntilNextReroll(int extraFlies)
        {
            if (extraFlies < 0) extraFlies = 0;
            int remainder = extraFlies % ExtrasPerReroll;
            return remainder == 0 ? ExtrasPerReroll : ExtrasPerReroll - remainder;
        }
    }
}

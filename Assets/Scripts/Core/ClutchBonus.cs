namespace DragonflyHunter.Core
{
    /// <summary>
    /// Push-your-luck reward for flies caught past the egg quota.
    /// Laying eggs at the quota is unchanged; each extra fly banks bonus EP.
    /// </summary>
    public static class ClutchBonus
    {
        public const int EpPerExtraFly = 4;

        public static int ExtraFlies(int caught, int quota)
        {
            if (quota < 0) quota = 0;
            return caught > quota ? caught - quota : 0;
        }

        public static int BonusEp(int extraFlies) => extraFlies > 0 ? extraFlies * EpPerExtraFly : 0;
    }
}

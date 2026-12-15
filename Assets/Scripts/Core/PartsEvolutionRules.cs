namespace DragonflyHunter.Core
{
    /// <summary>Tuning for parts evolution: build limits and the per-species XP curve.</summary>
    public static class PartsEvolutionRules
    {
        /// <summary>Sum of <see cref="CatalogPart.Complexity"/> one build may carry. Defaults cost 0.</summary>
        public const int ComplexityBudget = 6;
        /// <summary>Parts from other species one build may carry.</summary>
        public const int MaxForeignParts = 2;
        public const int MaxLevel = 5;

        /// <summary>
        /// Total XP needed to reach each level, indexed by level. One XP per Eco-Point a finished life banks, so a good
        /// moth life (about 40) reaches level 2 and most of level 3.
        /// </summary>
        private static readonly int[] XpForLevel = { 0, 0, 20, 50, 100, 170 };

        /// <summary>Level for a species with <paramref name="xp"/> total XP. Always 1 to <see cref="MaxLevel"/>.</summary>
        public static int LevelForXp(int xp)
        {
            int level = 1;
            while (level < MaxLevel && xp >= XpForLevel[level + 1]) level++;
            return level;
        }

        /// <summary>
        /// Turns a summed bonus into a stat multiplier, floored at <see cref="AccountProgressionService.MinStatMultiplier"/>
        /// like <see cref="Traits"/>, so stacked trade-offs cannot zero or flip a stat.
        /// </summary>
        public static float Multiplier(float bonus)
        {
            float multiplier = 1f + bonus;
            return multiplier < AccountProgressionService.MinStatMultiplier ? AccountProgressionService.MinStatMultiplier : multiplier;
        }

        /// <summary>Total XP needed for <paramref name="level"/>, clamped to the 1 to <see cref="MaxLevel"/> range.</summary>
        public static int XpToReach(int level)
        {
            if (level <= 1) return 0;
            if (level > MaxLevel) level = MaxLevel;
            return XpForLevel[level];
        }
    }
}

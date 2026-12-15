namespace DragonflyHunter.Core
{
    /// <summary>Tuning for parts evolution, from docs/design/parts-evolution.md.</summary>
    public static class PartsEvolutionRules
    {
        /// <summary>Sum of part complexity one build may carry. Defaults cost 0, so a pure species is always legal.</summary>
        public const int ComplexityBudget = 6;
        /// <summary>Parts from other species one build may carry, so hybrids stay readable.</summary>
        public const int MaxForeignParts = 2;
        public const int MaxLevel = 5;
        /// <summary>A signature ability on a foreign body works at about 75% strength.</summary>
        public const float ForeignAbilityStrength = 0.75f;
        /// <summary>
        /// Extra complexity a heavy part costs on a body smaller (lower prey rank) than its source species.
        /// The doc says "extra" without a number; 1 is a starting guess.
        /// </summary>
        public const int HeavyPartExtraComplexity = 1;
        public const float ScaleDustCooldownSeconds = 20f;
        /// <summary>
        /// XP a species earns the first time the account meets one of its milestones. The doc asks for "a small XP
        /// bonus"; 10 (a sixth of level 2) is a starting guess.
        /// </summary>
        public const int MilestoneXpBonus = 10;

        /// <summary>Total XP needed to reach each level, indexed by level. One XP per Eco-Point a finished life scores.</summary>
        private static readonly int[] XpForLevel = { 0, 0, 60, 160, 320, 540 };

        /// <summary>Level for a species with <paramref name="xp"/> total XP. Always 1 to <see cref="MaxLevel"/>.</summary>
        public static int LevelForXp(int xp)
        {
            int level = 1;
            while (level < MaxLevel && xp >= XpForLevel[level + 1]) level++;
            return level;
        }

        /// <summary>Total XP needed for <paramref name="level"/>, clamped to the 1 to <see cref="MaxLevel"/> range.</summary>
        public static int XpToReach(int level)
        {
            if (level <= 1) return 0;
            if (level > MaxLevel) level = MaxLevel;
            return XpForLevel[level];
        }

        /// <summary>
        /// Turns a summed bonus into a stat multiplier, floored at <see cref="AccountProgressionService.MinStatMultiplier"/>
        /// like <see cref="Traits"/>, so stacked penalties never push a stat below 20% of base.
        /// </summary>
        public static float Multiplier(float bonus)
        {
            float multiplier = 1f + bonus;
            return multiplier < AccountProgressionService.MinStatMultiplier ? AccountProgressionService.MinStatMultiplier : multiplier;
        }

        /// <summary>
        /// Range at which a predator spots a bug, as a multiple of its base range: the lineage's detection multiplier
        /// times the build's <see cref="Stat.Visibility"/> multiplier, with the same 20% floor so the two layers together
        /// never make a bug all but invisible.
        /// </summary>
        public static float SpotRange(float detectMultiplier, float visibilityMultiplier)
        {
            float range = detectMultiplier * visibilityMultiplier;
            return range < AccountProgressionService.MinStatMultiplier ? AccountProgressionService.MinStatMultiplier : range;
        }
    }
}

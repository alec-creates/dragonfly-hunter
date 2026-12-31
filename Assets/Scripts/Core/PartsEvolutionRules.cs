namespace DragonflyHunter.Core
{
    /// <summary>Tuning for parts and builds, from docs/design/parts-evolution.md.</summary>
    public static class PartsEvolutionRules
    {
        /// <summary>Sum of part complexity one build may carry. Defaults cost 0, so a pure species is always legal.</summary>
        public const int ComplexityBudget = 6;
        /// <summary>Parts from other species one build may carry, so hybrids stay readable.</summary>
        public const int MaxForeignParts = 2;
        /// <summary>A signature ability on a foreign body works at about 75% strength.</summary>
        public const float ForeignAbilityStrength = 0.75f;
        /// <summary>
        /// Extra complexity a heavy part costs on a body smaller (lower prey rank) than its source species.
        /// The doc says "extra" without a number; 1 is a starting guess.
        /// </summary>
        public const int HeavyPartExtraComplexity = 1;
        public const float ScaleDustCooldownSeconds = 20f;
        /// <summary>
        /// Flight speed lost per unit of extra <see cref="Stat.Weight"/>: half, so +10% weight is -5% flight speed. The doc
        /// says weight slows a bug without a number; this is a starting guess.
        /// </summary>
        public const float WeightToSpeed = 0.5f;

        /// <summary>How much farther a bloom can be sipped from with Hover Feeding (Long Proboscis), at full strength.</summary>
        public const float HoverFeedingReach = 0.6f;

        /// <summary>
        /// Seconds after a dart ends that a bite still counts as "the first bite after a dart" (Snapping Jaws). The doc
        /// gives no number; 1 s is a starting guess.
        /// </summary>
        public const float AfterDartWindowSeconds = 1f;

        /// <summary>
        /// False when the build's mouth cannot feed on nectar (Hunter Jaws on a Moth) and nothing else in it can.
        /// A null build drinks as before.
        /// </summary>
        public static bool CanDrinkNectar(PartBuild build) =>
            build == null || !build.HasDrawback(PartDrawback.NoNectarFeeding) || build.HasAbility(PartAbility.NectarFeeding);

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
        /// The flight speed multiplier a build's <see cref="Stat.Weight"/> multiplier costs: 1 when weightless or lighter,
        /// less as weight is added, floored like every stat.
        /// </summary>
        public static float WeightSpeedScale(float weightMultiplier)
        {
            if (float.IsNaN(weightMultiplier) || weightMultiplier <= 1f) return 1f;
            return Multiplier(-(weightMultiplier - 1f) * WeightToSpeed);
        }

        /// <summary>
        /// A finished life with the build's extra eggs (Pollen Abdomen, Leaf Abdomen) added to the clutch it laid. A life
        /// that laid nothing gets none: the parts add to a clutch, they do not make one.
        /// </summary>
        public static LifeCompletion WithExtraEggs(in LifeCompletion completion, PartBuild build)
        {
            if (build == null || build.ExtraEggs <= 0 || completion.EggsLaid <= 0) return completion;
            return new LifeCompletion(completion.Species, completion.Ascended, completion.EggsLaid + build.ExtraEggs,
                completion.SurvivalMilestones);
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

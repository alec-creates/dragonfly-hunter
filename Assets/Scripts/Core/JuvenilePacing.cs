using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// How long the opening feeding frenzy lasts: each juvenile in <see cref="JuvenileCatalog"/> fills its molt bar after
    /// <see cref="JuvenileDefinition.FoodToMolt"/> standard food, and an active player eats one every
    /// <see cref="JuvenileDefinition.SecondsPerFood"/>, so the stage takes about <see cref="TargetMinSeconds"/> to
    /// <see cref="TargetMaxSeconds"/>: a snappy beat before the adult, not a grind. Food pays
    /// <see cref="GrowthPerFood"/> whatever the run's growth scale, so a scene's own growth number never changes the pace.
    /// Data and maths only.
    /// </summary>
    public static class JuvenilePacing
    {
        public const float TargetMinSeconds = 35f;
        public const float TargetMaxSeconds = 45f;

        /// <summary>
        /// The growth a standard food item is tuned around (a tadpole, a springtail). Prey worth more (a rare beetle larva
        /// at 14) count as that much more than one food.
        /// </summary>
        public const float StandardFoodGrowth = 10f;

        /// <summary>Standard food that fills the molt bar of <paramref name="species"/>'s juvenile (the dragonfly nymph's when it has none).</summary>
        public static int FoodToMolt(SpeciesId species) => Row(species).FoodToMolt;

        /// <summary>Seconds an active player of <paramref name="species"/> needs from hatching to a full molt bar.</summary>
        public static float SecondsToMolt(SpeciesId species)
        {
            JuvenileDefinition row = Row(species);
            return row.FoodToMolt * row.SecondsPerFood;
        }

        /// <summary>Growth one standard food pays toward <paramref name="growthToMolt"/>.</summary>
        public static float GrowthPerFood(SpeciesId species, float growthToMolt) => Mathf.Max(0f, growthToMolt) / FoodToMolt(species);

        /// <summary>Growth a catch pays: <paramref name="growthPerFood"/> scaled by how much the prey is worth against a standard food.</summary>
        public static float GrowthForCatch(float growthPerFood, float preyGrowth) =>
            growthPerFood * Mathf.Max(0f, preyGrowth) / StandardFoodGrowth;

        /// <summary>Standard food a bar of <paramref name="growthToMolt"/> holds at <paramref name="growthPerFood"/> each.</summary>
        public static int FoodNeeded(float growthToMolt, float growthPerFood) =>
            growthPerFood > 0f ? Mathf.Max(1, Mathf.RoundToInt(growthToMolt / growthPerFood)) : 1;

        /// <summary>Standard food eaten so far: <paramref name="growth"/> in food, capped at a full bar.</summary>
        public static int FoodEaten(float growth, float growthToMolt, float growthPerFood)
        {
            if (!(growthPerFood > 0f)) return 0;
            // The small slack keeps float growth sums (12 x 100/12) from reading one short.
            return Mathf.Clamp(Mathf.FloorToInt(growth / growthPerFood + 0.001f), 0, FoodNeeded(growthToMolt, growthPerFood));
        }

        /// <summary>The HUD's molt bar label, such as "Molt 5/12".</summary>
        public static string ProgressLabel(float growth, float growthToMolt, float growthPerFood) =>
            "Molt " + FoodEaten(growth, growthToMolt, growthPerFood) + "/" + FoodNeeded(growthToMolt, growthPerFood);

        /// <summary>
        /// Whether halfway growth stops play for the instar perk card. Never in the live marsh: the feeding frenzy is a
        /// sprint that must not freeze (and online nobody else would wait). The nymph sandbox keeps the card.
        /// </summary>
        public static bool PausesForInstar(bool inLiveMarsh) => !inLiveMarsh;

        private static JuvenileDefinition Row(SpeciesId species) => JuvenileCatalog.Get(species) ?? JuvenileCatalog.Get(SpeciesId.Dragonfly);
    }
}

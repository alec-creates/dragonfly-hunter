using System;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// The juveniles a lineage can start as, one row per species that has a playable juvenile body. Species Select
    /// offers only these species; the marsh and the network glue read <see cref="JuvenileDefinition.SharedOnline"/> (every
    /// juvenile is seen by the other players in an online marsh), and <see cref="JuvenilePacing"/> reads each row's food
    /// budget for the 35 to 45 second opening feeding frenzy. Adding a juvenile is a row here plus its body in the live marsh.
    /// </summary>
    public static class JuvenileCatalog
    {
        public static readonly JuvenileDefinition[] All =
        {
            new JuvenileDefinition
            {
                Species = SpeciesId.Dragonfly,
                Stage = LifeStageId.Nymph,
                Name = "Dragonfly nymph",
                Habitat = "the birth pond",
                SharedOnline = true,
                MoltsInCover = true,
                // Tadpoles flee, but they school round the nymph, so each is a short chase.
                FoodToMolt = 8,
                SecondsPerFood = 5f,
            },
            new JuvenileDefinition
            {
                Species = SpeciesId.Moth,
                Stage = LifeStageId.Larva,
                Name = "Moth larva",
                Habitat = "the meadow grass",
                SharedOnline = true,
                MoltsInCover = false,
                // Leaves stand still but the larva crawls slowly between them.
                FoodToMolt = 7,
                SecondsPerFood = 5.5f,
            },
            new JuvenileDefinition
            {
                Species = SpeciesId.PrayingMantis,
                Stage = LifeStageId.Nymph,
                Name = "Mantis nymph",
                Habitat = "the reeds",
                SharedOnline = true,
                MoltsInCover = true,
                // An ambush hunter: fewer, slower catches, each worth more.
                FoodToMolt = 6,
                SecondsPerFood = 6.5f,
            },
        };

        static JuvenileCatalog()
        {
            for (int i = 0; i < All.Length; i++)
            {
                JuvenileDefinition row = All[i];
                if (row == null || string.IsNullOrEmpty(row.Name))
                    throw new InvalidOperationException("JuvenileCatalog rows need a name.");
                if (!SpeciesCatalog.TryGetFirstStage(row.Species, out LifeStageId first) || first != row.Stage)
                    throw new InvalidOperationException("The " + row.Name + " must be its species' first life stage.");
                if (row.FoodToMolt < 1 || !(row.SecondsPerFood > 0f))
                    throw new InvalidOperationException("The " + row.Name + " needs a food budget to molt.");
                for (int j = 0; j < i; j++)
                {
                    if (All[j].Species == row.Species)
                        throw new InvalidOperationException("JuvenileCatalog lists " + row.Species + " twice.");
                }
            }
        }

        /// <summary>The species' juvenile, or null when it has none to play yet.</summary>
        public static JuvenileDefinition Get(SpeciesId species)
        {
            for (int i = 0; i < All.Length; i++)
                if (All[i].Species == species) return All[i];
            return null;
        }

        /// <summary>True when a lineage of this species can start: it has a juvenile body.</summary>
        public static bool Has(SpeciesId species) => Get(species) != null;

        /// <summary>True when other players see this species' juvenile online.</summary>
        public static bool IsSharedOnline(SpeciesId species)
        {
            JuvenileDefinition row = Get(species);
            return row != null && row.SharedOnline;
        }
    }
}

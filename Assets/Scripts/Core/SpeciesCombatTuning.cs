using System;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Combat numbers for every stage of one species, plus whether that species will eat its own.
    /// Cannibalism stays here instead of <see cref="FoodChain"/>: the chain is cross-species diet
    /// (a hunter eats a strictly smaller rank), and a same-rank bite would make mantises prey
    /// and would retarget every NPC that asks <see cref="FoodChain.CanPreyOn"/>.
    /// Dragonflies are the cannibals. Moths and mantises are not.
    /// <see cref="BitesBack"/> is the other exception to the chain: a species that hunts nothing may still bite a bug
    /// that hunts it, in self-defence (a moth nipping a dragonfly). It is off in <see cref="CreateDefault"/>; a marsh
    /// that wants it builds the row itself.
    /// </summary>
    public sealed class SpeciesCombatTuning
    {
        public const float DragonflyNymphVitality = 70f;
        public const float DragonflyNymphDamage = 18f;
        public const float DragonflyNymphCooldown = 0.85f;
        public const float DragonflyNymphRange = 1.75f;
        public const float DragonflyNymphSize = 2.4f;

        public const float DragonflyAdultVitality = 100f;
        public const float DragonflyAdultDamage = 28f;
        public const float DragonflyAdultCooldown = 0.70f;
        public const float DragonflyAdultSize = 4.6f;

        public const float MothLarvaVitality = 40f;
        public const float MothLarvaSize = 1.1f;
        public const float MothAdultVitality = 64f;
        public const float MothAdultSize = 2.6f;

        public const float MantisNymphVitality = 84f;
        public const float MantisNymphDamage = 24f;
        public const float MantisNymphSize = 3.0f;
        public const float MantisAdultVitality = 120f;
        public const float MantisAdultDamage = 46f;
        public const float MantisAdultSize = 5.4f;

        private readonly StageCombatTuning[] stages;

        public SpeciesCombatTuning(
            SpeciesId species,
            bool allowsCannibalism,
            StageCombatTuning[] stages,
            PreyCounterplayTuning counterplay)
            : this(species, allowsCannibalism, stages, counterplay, false)
        {
        }

        public SpeciesCombatTuning(
            SpeciesId species,
            bool allowsCannibalism,
            StageCombatTuning[] stages,
            PreyCounterplayTuning counterplay,
            bool bitesBack)
        {
            SpeciesDefinition definition = SpeciesCatalog.Get(species);
            if (definition == null)
                throw new ArgumentOutOfRangeException(nameof(species), "Unknown species.");
            if (stages == null) throw new ArgumentNullException(nameof(stages));
            if (counterplay == null) throw new ArgumentNullException(nameof(counterplay));

            LifeStageId[] path = definition.LifeStages;
            if (path == null || stages.Length != path.Length)
                throw new ArgumentException(
                    "Need one combat row per life stage, in path order.",
                    nameof(stages));

            bool hunts = HuntsAnything(species, allowsCannibalism);
            StageCombatTuning[] copy = new StageCombatTuning[stages.Length];
            for (int i = 0; i < stages.Length; i++)
            {
                StageCombatTuning stage = stages[i];
                if (stage == null)
                    throw new ArgumentException("Combat row " + i + " for " + species + " is missing.", nameof(stages));
                if (stage.Stage != path[i])
                    throw new ArgumentException(
                        "Stage at index " + i + " is " + stage.Stage + ", expected " + path[i] + ".",
                        nameof(stages));
                if (hunts && (stage.AttackDamage <= 0f || stage.StrikeRange <= 0f || stage.StrikeCooldown <= 0f))
                    throw new ArgumentException(
                        species + " can bite, so " + stage.Stage + " needs damage, range, and a cooldown.",
                        nameof(stages));
                copy[i] = stage;
            }

            Species = species;
            AllowsCannibalism = allowsCannibalism;
            BitesBack = bitesBack;
            Counterplay = counterplay;
            this.stages = copy;
        }

        public SpeciesId Species { get; }
        /// <summary>Same-species strikes are legal. Cross-species bites still come from <see cref="FoodChain"/>.</summary>
        public bool AllowsCannibalism { get; }
        /// <summary>May bite a bug whose species preys on this one, even though the chain gives it no prey.</summary>
        public bool BitesBack { get; }
        public PreyCounterplayTuning Counterplay { get; }

        public bool TryGetStage(LifeStageId stage, out StageCombatTuning tuning)
        {
            for (int i = 0; i < stages.Length; i++)
            {
                if (stages[i].Stage != stage) continue;
                tuning = stages[i];
                return true;
            }

            tuning = null;
            return false;
        }

        public static SpeciesCombatTuning CreateDefault(SpeciesId species)
        {
            SpeciesDefinition definition = SpeciesCatalog.Get(species);
            if (definition == null)
                throw new ArgumentOutOfRangeException(nameof(species), "Unknown species.");

            LifeStageId[] path = definition.LifeStages;
            StageCombatTuning[] built = new StageCombatTuning[path.Length];
            for (int i = 0; i < path.Length; i++)
                built[i] = StageFor(species, path[i]);

            return new SpeciesCombatTuning(
                species,
                species == SpeciesId.Dragonfly,
                built,
                PreyCounterplayTuning.CreateDefault(species));
        }

        private static StageCombatTuning StageFor(SpeciesId species, LifeStageId stage)
        {
            switch (species)
            {
                case SpeciesId.Dragonfly when stage == LifeStageId.Nymph:
                    return new StageCombatTuning(
                        stage, DragonflyNymphVitality, DragonflyNymphDamage,
                        DragonflyNymphCooldown, DragonflyNymphRange, DragonflyNymphSize);
                case SpeciesId.Dragonfly when stage == LifeStageId.Adult:
                    // Same reach the NPC uses when it decides to strike, so a player and an NPC connect together.
                    return new StageCombatTuning(
                        stage, DragonflyAdultVitality, DragonflyAdultDamage, DragonflyAdultCooldown,
                        NpcSpeciesProfile.Get(SpeciesId.Dragonfly).AggroRadius, DragonflyAdultSize);
                case SpeciesId.Moth when stage == LifeStageId.Larva:
                    return new StageCombatTuning(stage, MothLarvaVitality, 0f, 0f, 0f, MothLarvaSize);
                case SpeciesId.Moth when stage == LifeStageId.Adult:
                    return new StageCombatTuning(stage, MothAdultVitality, 0f, 0f, 0f, MothAdultSize);
                case SpeciesId.PrayingMantis when stage == LifeStageId.Nymph:
                    return new StageCombatTuning(
                        stage, MantisNymphVitality, MantisNymphDamage,
                        MantisRules.LungeCooldown, MantisRules.LungeRange, MantisNymphSize);
                case SpeciesId.PrayingMantis when stage == LifeStageId.Adult:
                    return new StageCombatTuning(
                        stage, MantisAdultVitality, MantisAdultDamage,
                        MantisRules.LungeCooldown, MantisRules.LungeRange, MantisAdultSize);
                default:
                    throw new InvalidOperationException("No combat row for " + species + " " + stage + ".");
            }
        }

        private static bool HuntsAnything(SpeciesId species, bool allowsCannibalism)
        {
            if (allowsCannibalism) return true;
            int count = SpeciesCatalog.Count;
            for (int i = 0; i < count; i++)
            {
                if (FoodChain.CanPreyOn(species, (SpeciesId)i)) return true;
            }
            return false;
        }
    }
}

using System;
using System.Collections.Generic;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// What a species will eat. Flags so a predator can take small prey and player bugs
    /// without a second system. <see cref="Enum.HasFlag"/> boxes, so callers use <see cref="FoodChain.Eats"/>.
    /// </summary>
    [Flags]
    public enum DietType
    {
        None = 0,
        NectarPollen = 1,
        SmallPrey = 2,
        PlayerBugs = 4,
    }

    /// <summary>How a species makes a living. Also selects the permanent Eco-Point payout for a finished life.</summary>
    public enum SpeciesRole
    {
        AerialPredator = 0,
        PassiveForager = 1,
        AmbushPredator = 2,
    }

    /// <summary>
    /// The marsh's bugs. Values are save data: append new species, never renumber or reuse an id.
    /// </summary>
    public enum SpeciesId
    {
        Dragonfly = 0,
        Moth = 1,
        PrayingMantis = 2,
    }

    /// <summary>A step on a species life path. Which stages exist is data on <see cref="SpeciesDefinition"/>.</summary>
    public enum LifeStageId
    {
        Larva = 0,
        Nymph = 1,
        Adult = 2,
    }

    /// <summary>The reproductive success a finished life is aiming at.</summary>
    public enum LifeGoalId
    {
        HuntAndLayEggs = 0,
        PollinateAndLayEggs = 1,
        ClaimTerritoryAndLayOotheca = 2,
    }

    /// <summary>
    /// One bug species. Adding a species is a new <see cref="SpeciesId"/> and one of these rows;
    /// <see cref="FoodChain"/> does not grow a method per bug.
    /// </summary>
    public class SpeciesDefinition
    {
        public SpeciesId Id;
        public string Name;
        public string Summary;
        public SpeciesRole Role;
        public DietType Diet;
        /// <summary>
        /// Lower rank is smaller. Gaps are intentional so a future bug can sit between two ranks
        /// without renumbering anyone else. A hunter eats player bugs of a strictly lower rank.
        /// </summary>
        public int PreyRank;
        /// <summary>When true, <see cref="FoodChain.CanPreyOn"/> still holds, but a catch counts only after an ambush.</summary>
        public bool PlayerPreyRequiresAmbush;
        public bool StartsUnlocked;
        /// <summary>True when Species Select offers it. False for a bug the marsh only fills with AI, such as the moth.</summary>
        public bool PlayerSelectable;
        /// <summary>Permanent Eco-Points to unlock. Ignored while <see cref="StartsUnlocked"/> is set.</summary>
        public int UnlockCost;
        /// <summary>Hatch stage first, reproductive stage last.</summary>
        public LifeStageId[] LifeStages;
        public LifeGoalId LifeGoal;
        public string LifeGoalSummary;
        /// <summary>Ids Phase 3 can mark. <see cref="AccountProgressionService.RecordLifeCompleted"/> pays for how many were met.</summary>
        public string[] SurvivalMilestones;
        /// <summary>Player bugs eaten even when rank would not allow it. Exclusions win if an id is in both lists.</summary>
        public SpeciesId[] AdditionalPrey = Array.Empty<SpeciesId>();
        public SpeciesId[] ExcludedPrey = Array.Empty<SpeciesId>();
        /// <summary>Identity bonuses on top of the inspector baseline. Gameplay multiplies; this layer does not read scenes.</summary>
        public StatModifier[] BaseStats;

        public float BonusFor(Stat stat) => StatBonuses.Sum(BaseStats, stat);
    }

    /// <summary>
    /// All species in one place, same idea as <see cref="EvolutionCatalog"/>.
    /// <see cref="All"/> is indexed by <see cref="SpeciesId"/>.
    /// </summary>
    public static class SpeciesCatalog
    {
        public const string DragonflyNymphGrown = "dragonfly_nymph_grown";
        public const string DragonflyFirstHunt = "dragonfly_first_hunt";
        public const string DragonflyReachedPond = "dragonfly_reached_pond";
        public const string DragonflyEvadedBird = "dragonfly_evaded_bird";

        public const string MothLarvaFed = "moth_larva_fed";
        public const string MothFoundRareBloom = "moth_found_rare_bloom";
        public const string MothEvadedPredator = "moth_evaded_predator";
        public const string MothHostPlant = "moth_host_plant";

        public const string MantisClaimedReed = "mantis_claimed_reed";
        public const string MantisFirstAmbush = "mantis_first_ambush";
        public const string MantisHeldTerritory = "mantis_held_territory";
        public const string MantisOothecaSite = "mantis_ootheca_site";

        public static readonly SpeciesDefinition[] All =
        {
            new SpeciesDefinition
            {
                Id = SpeciesId.Dragonfly,
                Name = "Dragonfly",
                Summary = "Aerial predator. Hunts on the wing and lays eggs at a pond.",
                PlayerSelectable = true,
                Role = SpeciesRole.AerialPredator,
                Diet = DietType.SmallPrey | DietType.PlayerBugs,
                PreyRank = 20,
                PlayerPreyRequiresAmbush = false,
                StartsUnlocked = true,
                UnlockCost = 0,
                LifeStages = new[] { LifeStageId.Nymph, LifeStageId.Adult },
                LifeGoal = LifeGoalId.HuntAndLayEggs,
                LifeGoalSummary = "Hunt prey, then lay eggs at a pond.",
                SurvivalMilestones = new[]
                {
                    DragonflyNymphGrown,
                    DragonflyFirstHunt,
                    DragonflyReachedPond,
                    DragonflyEvadedBird,
                },
                BaseStats = new[]
                {
                    new StatModifier(Stat.FlySpeed, 0.06f),
                    new StatModifier(Stat.DartCooldown, -0.06f),
                    new StatModifier(Stat.TargetRange, 0.08f),
                    new StatModifier(Stat.NymphSwimSpeed, 0.05f),
                    new StatModifier(Stat.NymphStrikeReach, 0.06f),
                },
            },
            new SpeciesDefinition
            {
                Id = SpeciesId.Moth,
                Name = "Moth",
                Summary = "Dusk forager. Drifts between blooms and stays out of jaws.",
                PlayerSelectable = false,
                Role = SpeciesRole.PassiveForager,
                Diet = DietType.NectarPollen,
                PreyRank = 10,
                PlayerPreyRequiresAmbush = false,
                StartsUnlocked = true,
                UnlockCost = 0,
                LifeStages = new[] { LifeStageId.Larva, LifeStageId.Adult },
                LifeGoal = LifeGoalId.PollinateAndLayEggs,
                LifeGoalSummary = "Feed on rare blooms, evade predators, and lay eggs. A finished life banks high permanent Eco-Points.",
                SurvivalMilestones = new[]
                {
                    MothLarvaFed,
                    MothFoundRareBloom,
                    MothEvadedPredator,
                    MothHostPlant,
                },
                BaseStats = new[]
                {
                    new StatModifier(Stat.FlySpeed, 0.04f),
                    new StatModifier(Stat.HungerDrain, -0.12f),
                    new StatModifier(Stat.BirdDetect, -0.10f),
                    new StatModifier(Stat.FoodPerFly, 0.20f),
                    new StatModifier(Stat.TargetRange, 0.06f),
                    new StatModifier(Stat.NymphSwimSpeed, -0.08f),
                    new StatModifier(Stat.NymphStrikeReach, -0.15f),
                },
            },
            new SpeciesDefinition
            {
                Id = SpeciesId.PrayingMantis,
                Name = "Praying Mantis",
                Summary = "Ambush predator. Holds reed territory and strikes moths and dragonflies from cover.",
                PlayerSelectable = true,
                Role = SpeciesRole.AmbushPredator,
                Diet = DietType.SmallPrey | DietType.PlayerBugs,
                PreyRank = 30,
                PlayerPreyRequiresAmbush = true,
                StartsUnlocked = true,
                UnlockCost = 0,
                LifeStages = new[] { LifeStageId.Nymph, LifeStageId.Adult },
                LifeGoal = LifeGoalId.ClaimTerritoryAndLayOotheca,
                LifeGoalSummary = "Claim reed territory, ambush prey, and lay an ootheca.",
                SurvivalMilestones = new[]
                {
                    MantisClaimedReed,
                    MantisFirstAmbush,
                    MantisHeldTerritory,
                    MantisOothecaSite,
                },
                BaseStats = new[]
                {
                    new StatModifier(Stat.FlySpeed, -0.12f),
                    new StatModifier(Stat.DartCooldown, 0.10f),
                    new StatModifier(Stat.NymphStrikeReach, 0.16f),
                    new StatModifier(Stat.NymphStrikeCooldown, -0.10f),
                    new StatModifier(Stat.CatchRadius, 0.12f),
                    new StatModifier(Stat.FishSight, -0.12f),
                    new StatModifier(Stat.HungerDrain, -0.08f),
                },
            },
        };

        /// <summary>The species Species Select offers, in card order.</summary>
        public static readonly SpeciesDefinition[] Selectable = Array.FindAll(All, species => species.PlayerSelectable);

        public static int Count => All.Length;

        static SpeciesCatalog()
        {
            SpeciesId[] ids = (SpeciesId[])Enum.GetValues(typeof(SpeciesId));
            if (ids.Length != All.Length)
                throw new InvalidOperationException("SpeciesCatalog.All must have one row per SpeciesId.");

            for (int i = 0; i < ids.Length; i++)
            {
                if ((int)ids[i] != i || All[i] == null || All[i].Id != ids[i])
                    throw new InvalidOperationException("SpeciesCatalog.All must be indexed by SpeciesId value.");
                Validate(All[i]);
            }
        }

        public static SpeciesDefinition Get(SpeciesId id)
        {
            int index = (int)id;
            if ((uint)index >= (uint)All.Length) return null;
            return All[index];
        }

        /// <summary>True when a player may start a lineage of <paramref name="id"/>. False for AI-only bugs and unknown ids.</summary>
        public static bool IsSelectable(SpeciesId id) => SelectableIndexOf(id) >= 0;

        /// <summary>The place of <paramref name="id"/> in <see cref="Selectable"/>, or -1 when it is not offered.</summary>
        public static int SelectableIndexOf(SpeciesId id) => Array.FindIndex(Selectable, species => species.Id == id);

        public static int MilestoneCount(SpeciesId species)
        {
            SpeciesDefinition definition = Get(species);
            if (definition == null || definition.SurvivalMilestones == null) return 0;
            return definition.SurvivalMilestones.Length;
        }

        public static bool HasMilestone(SpeciesId species, string milestoneId)
        {
            if (string.IsNullOrEmpty(milestoneId)) return false;
            SpeciesDefinition definition = Get(species);
            if (definition == null || definition.SurvivalMilestones == null) return false;
            for (int i = 0; i < definition.SurvivalMilestones.Length; i++)
                if (definition.SurvivalMilestones[i] == milestoneId) return true;
            return false;
        }

        public static bool HasLifeStage(SpeciesId species, LifeStageId stage)
        {
            SpeciesDefinition definition = Get(species);
            if (definition == null || definition.LifeStages == null) return false;
            for (int i = 0; i < definition.LifeStages.Length; i++)
                if (definition.LifeStages[i] == stage) return true;
            return false;
        }

        public static bool TryGetFirstStage(SpeciesId species, out LifeStageId stage)
        {
            return TryGetStageAt(species, 0, out stage);
        }

        public static bool TryGetLastStage(SpeciesId species, out LifeStageId stage)
        {
            SpeciesDefinition definition = Get(species);
            if (definition == null || definition.LifeStages == null || definition.LifeStages.Length == 0)
            {
                stage = default;
                return false;
            }
            stage = definition.LifeStages[definition.LifeStages.Length - 1];
            return true;
        }

        /// <summary>The next stage on this species path. False when <paramref name="current"/> is the reproductive stage or not on the path.</summary>
        public static bool TryGetNextStage(SpeciesId species, LifeStageId current, out LifeStageId next)
        {
            next = current;
            SpeciesDefinition definition = Get(species);
            if (definition == null || definition.LifeStages == null) return false;
            for (int i = 0; i < definition.LifeStages.Length - 1; i++)
            {
                if (definition.LifeStages[i] != current) continue;
                next = definition.LifeStages[i + 1];
                return true;
            }
            return false;
        }

        private static bool TryGetStageAt(SpeciesId species, int index, out LifeStageId stage)
        {
            SpeciesDefinition definition = Get(species);
            if (definition == null || definition.LifeStages == null || (uint)index >= (uint)definition.LifeStages.Length)
            {
                stage = default;
                return false;
            }
            stage = definition.LifeStages[index];
            return true;
        }

        private static void Validate(SpeciesDefinition definition)
        {
            if (definition.UnlockCost < 0)
                throw new InvalidOperationException("Species unlock cost cannot be negative.");
            if (string.IsNullOrEmpty(definition.Name))
                throw new InvalidOperationException("Species " + definition.Id + " needs a name.");
            if (definition.LifeStages == null || definition.LifeStages.Length == 0)
                throw new InvalidOperationException("Species " + definition.Id + " needs a life path.");
            if (definition.BaseStats == null || definition.SurvivalMilestones == null)
                throw new InvalidOperationException("Species " + definition.Id + " needs stats and milestones.");
            if (definition.AdditionalPrey == null || definition.ExcludedPrey == null)
                throw new InvalidOperationException("Species " + definition.Id + " needs prey lists.");

            for (int i = 0; i < definition.LifeStages.Length; i++)
            {
                for (int j = 0; j < i; j++)
                {
                    if (definition.LifeStages[j] == definition.LifeStages[i])
                        throw new InvalidOperationException("Species " + definition.Id + " repeats a life stage.");
                }
            }

            for (int i = 0; i < definition.AdditionalPrey.Length; i++)
            {
                if (Get(definition.AdditionalPrey[i]) == null)
                    throw new InvalidOperationException("Species " + definition.Id + " lists unknown additional prey.");
                if (Contains(definition.ExcludedPrey, definition.AdditionalPrey[i]))
                    throw new InvalidOperationException("Species " + definition.Id + " both includes and excludes a prey id.");
            }

            for (int i = 0; i < definition.ExcludedPrey.Length; i++)
            {
                if (Get(definition.ExcludedPrey[i]) == null)
                    throw new InvalidOperationException("Species " + definition.Id + " lists unknown excluded prey.");
            }
        }

        private static bool Contains(SpeciesId[] ids, SpeciesId id)
        {
            if (ids == null) return false;
            for (int i = 0; i < ids.Length; i++)
                if (ids[i] == id) return true;
            return false;
        }
    }

    /// <summary>
    /// Player-bug predation. Phase 3 vignettes and catches both read this instead of a per-species switch.
    /// Rank table with the shipped species (lower rank is smaller):
    /// Moth 10, Dragonfly 20, Praying Mantis 30.
    /// Hunter \ prey     Moth   Dragonfly   Mantis
    /// Moth               no       no         no
    /// Dragonfly          yes      no         no
    /// Praying Mantis     yes*     yes*       no
    /// * the relationship is real for threat vignettes; the catch itself requires an ambush.
    /// </summary>
    public static class FoodChain
    {
        public static bool Eats(SpeciesId species, DietType food)
        {
            if (food == DietType.None) return false;
            SpeciesDefinition definition = SpeciesCatalog.Get(species);
            if (definition == null) return false;
            return (definition.Diet & food) == food;
        }

        /// <summary>
        /// True when <paramref name="hunter"/> is allowed to take <paramref name="target"/> as prey.
        /// Ambush is not required here, so a mantis is already a threat before it strikes.
        /// </summary>
        public static bool CanPreyOn(SpeciesId hunter, SpeciesId target)
        {
            SpeciesDefinition hunterDef = SpeciesCatalog.Get(hunter);
            SpeciesDefinition targetDef = SpeciesCatalog.Get(target);
            if (hunterDef == null || targetDef == null) return false;
            if ((hunterDef.Diet & DietType.PlayerBugs) == 0) return false;
            if (Contains(hunterDef.ExcludedPrey, target)) return false;
            if (Contains(hunterDef.AdditionalPrey, target)) return true;
            return targetDef.PreyRank < hunterDef.PreyRank;
        }

        public static bool RequiresAmbush(SpeciesId hunter)
        {
            SpeciesDefinition definition = SpeciesCatalog.Get(hunter);
            return definition != null && definition.PlayerPreyRequiresAmbush;
        }

        /// <summary>The catch itself. Open-air hunters ignore <paramref name="ambushLanded"/>.</summary>
        public static bool CatchSucceeds(SpeciesId hunter, SpeciesId target, bool ambushLanded)
        {
            if (!CanPreyOn(hunter, target)) return false;
            return !RequiresAmbush(hunter) || ambushLanded;
        }

        /// <summary>True when <paramref name="other"/> can prey on <paramref name="self"/>.</summary>
        public static bool IsThreat(SpeciesId self, SpeciesId other) => CanPreyOn(other, self);

        /// <summary>Fills <paramref name="into"/> with player bugs <paramref name="hunter"/> can prey on. Reuse the list.</summary>
        public static void CopyPrey(SpeciesId hunter, List<SpeciesId> into)
        {
            if (into == null) throw new ArgumentNullException(nameof(into));
            into.Clear();
            for (int i = 0; i < SpeciesCatalog.All.Length; i++)
            {
                SpeciesId target = SpeciesCatalog.All[i].Id;
                if (CanPreyOn(hunter, target)) into.Add(target);
            }
        }

        /// <summary>Fills <paramref name="into"/> with player bugs that can prey on <paramref name="self"/>. Reuse the list.</summary>
        public static void CopyThreats(SpeciesId self, List<SpeciesId> into)
        {
            if (into == null) throw new ArgumentNullException(nameof(into));
            into.Clear();
            for (int i = 0; i < SpeciesCatalog.All.Length; i++)
            {
                SpeciesId hunter = SpeciesCatalog.All[i].Id;
                if (CanPreyOn(hunter, self)) into.Add(hunter);
            }
        }

        private static bool Contains(SpeciesId[] ids, SpeciesId id)
        {
            if (ids == null) return false;
            for (int i = 0; i < ids.Length; i++)
                if (ids[i] == id) return true;
            return false;
        }
    }

    /// <summary>Sums stat bonuses without allocating. Shared so a per-frame multiplier stays on the stack.</summary>
    internal static class StatBonuses
    {
        public static float Sum(StatModifier[] modifiers, Stat stat)
        {
            if (modifiers == null || modifiers.Length == 0) return 0f;
            float bonus = 0f;
            for (int i = 0; i < modifiers.Length; i++)
                if (modifiers[i].Stat == stat) bonus += modifiers[i].Bonus;
            return bonus;
        }
    }
}

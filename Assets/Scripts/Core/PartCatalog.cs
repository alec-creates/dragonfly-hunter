using System;
using System.Collections.Generic;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Every evolvable body part, in code like <see cref="EvolutionCatalog"/> so balancing stays in one file.
    /// Each species has exactly one default per <see cref="PartSlot"/>; the static constructor enforces the rules that
    /// <see cref="PartsEvolutionService"/> relies on, so a bad row fails on first use instead of in a match.
    /// Bonus signs follow <see cref="Stat"/>: a negative cooldown, hunger drain or predator sight is good for the player.
    /// </summary>
    public static class PartCatalog
    {
        public static readonly int SlotCount = Enum.GetValues(typeof(PartSlot)).Length;

        private static readonly SpeciesId[] DragonflyOnly = { SpeciesId.Dragonfly };
        private static readonly SpeciesId[] MothOnly = { SpeciesId.Moth };
        private static readonly SpeciesId[] MantisOnly = { SpeciesId.PrayingMantis };
        private static readonly SpeciesId[] AnyBug = { SpeciesId.Dragonfly, SpeciesId.Moth, SpeciesId.PrayingMantis };
        private static readonly SpeciesId[] Hunters = { SpeciesId.Dragonfly, SpeciesId.PrayingMantis };
        private static readonly SpeciesId[] DragonflyAndMoth = { SpeciesId.Dragonfly, SpeciesId.Moth };
        private static readonly SpeciesId[] MantisAndMoth = { SpeciesId.PrayingMantis, SpeciesId.Moth };

        public static readonly CatalogPart[] All =
        {
            // Dragonfly defaults.
            new CatalogPart
            {
                Id = "df_compound_eyes", Name = "Compound Eyes", LookId = "dragonfly_eyes_compound",
                Slot = PartSlot.Eyes, SourceSpecies = SpeciesId.Dragonfly, IsDefault = true, Fits = AnyBug,
                Summary = "Wraparound eyes that pick out prey a little further off.",
                Modifiers = new[] { new StatModifier(Stat.TargetRange, 0.05f) },
                TradeOffs = new[] { new StatModifier(Stat.BirdDetect, 0.03f) },
                TradeOffSummary = "The glint draws birds from slightly further.",
            },
            new CatalogPart
            {
                Id = "df_bristle_antennae", Name = "Bristle Antennae", LookId = "dragonfly_antennae_bristle",
                Slot = PartSlot.Antennae, SourceSpecies = SpeciesId.Dragonfly, IsDefault = true, Fits = AnyBug,
                Summary = "Short air-flow bristles that steady the chase.",
                Modifiers = new[] { new StatModifier(Stat.AimAssist, 0.05f) },
                TradeOffs = new[] { new StatModifier(Stat.HungerDrain, 0.02f) },
                TradeOffSummary = "Constant correction burns a little more food.",
            },
            new CatalogPart
            {
                Id = "df_hinged_labium", Name = "Hinged Labium", LookId = "dragonfly_mouth_labium",
                Slot = PartSlot.Mouthparts, SourceSpecies = SpeciesId.Dragonfly, IsDefault = true, Fits = Hunters,
                Summary = "The folding nymph jaw that shoots out to grab prey.",
                Modifiers = new[] { new StatModifier(Stat.NymphStrikeReach, 0.05f) },
                TradeOffs = new[] { new StatModifier(Stat.NymphStrikeCooldown, 0.03f) },
                TradeOffSummary = "Takes a moment to fold back between strikes.",
            },
            new CatalogPart
            {
                Id = "df_basket_legs", Name = "Basket Legs", LookId = "dragonfly_legs_basket",
                Slot = PartSlot.Legs, SourceSpecies = SpeciesId.Dragonfly, IsDefault = true, Fits = Hunters,
                Summary = "Spined legs held forward as a catching basket.",
                Modifiers = new[] { new StatModifier(Stat.CatchRadius, 0.05f) },
                TradeOffs = new[] { new StatModifier(Stat.NymphSwimSpeed, -0.02f) },
                TradeOffSummary = "The nymph crawls a touch slower.",
            },
            new CatalogPart
            {
                Id = "df_glass_wings", Name = "Glass Wings", LookId = "dragonfly_wings_glass",
                Slot = PartSlot.Wings, SourceSpecies = SpeciesId.Dragonfly, IsDefault = true, Fits = DragonflyAndMoth,
                Summary = "Two clear pairs that beat independently for fast flight.",
                Modifiers = new[] { new StatModifier(Stat.FlySpeed, 0.04f) },
                TradeOffs = new[] { new StatModifier(Stat.HungerDrain, 0.03f) },
                TradeOffSummary = "Fast wings are hungry wings.",
            },

            // Moth defaults.
            new CatalogPart
            {
                Id = "mo_dusk_eyes", Name = "Dusk Eyes", LookId = "moth_eyes_dusk",
                Slot = PartSlot.Eyes, SourceSpecies = SpeciesId.Moth, IsDefault = true, Fits = AnyBug,
                Summary = "Soft eyes tuned to low light.",
                Modifiers = new[] { new StatModifier(Stat.TargetRange, 0.03f) },
                TradeOffs = new[] { new StatModifier(Stat.AimAssist, -0.03f) },
                TradeOffSummary = "Blurry up close, so locks hold less firmly.",
            },
            new CatalogPart
            {
                Id = "mo_plume_antennae", Name = "Plume Antennae", LookId = "moth_antennae_plume",
                Slot = PartSlot.Antennae, SourceSpecies = SpeciesId.Moth, IsDefault = true, Fits = AnyBug,
                Summary = "Feathery antennae that follow nectar scent.",
                Modifiers = new[] { new StatModifier(Stat.FoodPerFly, 0.05f) },
                TradeOffs = new[] { new StatModifier(Stat.FishSight, 0.03f) },
                TradeOffSummary = "The plumes trail in the water and catch a fish's eye.",
            },
            new CatalogPart
            {
                Id = "mo_proboscis", Name = "Proboscis", LookId = "moth_mouth_proboscis",
                Slot = PartSlot.Mouthparts, SourceSpecies = SpeciesId.Moth, IsDefault = true, Fits = MothOnly,
                Summary = "A sipping tube that gets the most from every flower.",
                Modifiers = new[] { new StatModifier(Stat.HungerDrain, -0.05f) },
                TradeOffs = new[] { new StatModifier(Stat.NymphStrikeReach, -0.05f) },
                TradeOffSummary = "No bite to speak of.",
            },
            new CatalogPart
            {
                Id = "mo_prolegs", Name = "Prolegs", LookId = "moth_legs_prolegs",
                Slot = PartSlot.Legs, SourceSpecies = SpeciesId.Moth, IsDefault = true, Fits = MantisAndMoth,
                Summary = "Grippy larval prolegs for climbing stems.",
                Modifiers = new[] { new StatModifier(Stat.NymphSwimSpeed, 0.03f) },
                TradeOffs = new[] { new StatModifier(Stat.CatchRadius, -0.03f) },
                TradeOffSummary = "Poor at holding struggling prey.",
            },
            new CatalogPart
            {
                Id = "mo_scaled_wings", Name = "Scaled Wings", LookId = "moth_wings_scaled",
                Slot = PartSlot.Wings, SourceSpecies = SpeciesId.Moth, IsDefault = true, Fits = AnyBug,
                Summary = "Dusty scaled wings that blur the outline.",
                Modifiers = new[] { new StatModifier(Stat.BirdDetect, -0.04f) },
                TradeOffs = new[] { new StatModifier(Stat.FlySpeed, -0.03f) },
                TradeOffSummary = "Broad wings fly a little slower.",
            },

            // Praying mantis defaults.
            new CatalogPart
            {
                Id = "ma_forward_eyes", Name = "Forward Eyes", LookId = "mantis_eyes_forward",
                Slot = PartSlot.Eyes, SourceSpecies = SpeciesId.PrayingMantis, IsDefault = true, Fits = AnyBug,
                Summary = "Forward-facing eyes that judge strike distance.",
                Modifiers = new[] { new StatModifier(Stat.AimAssist, 0.06f) },
                TradeOffs = new[] { new StatModifier(Stat.TargetRange, -0.03f) },
                TradeOffSummary = "A narrower field of view.",
            },
            new CatalogPart
            {
                Id = "ma_thread_antennae", Name = "Thread Antennae", LookId = "mantis_antennae_thread",
                Slot = PartSlot.Antennae, SourceSpecies = SpeciesId.PrayingMantis, IsDefault = true, Fits = AnyBug,
                Summary = "Fine antennae held low to stay hidden.",
                Modifiers = new[] { new StatModifier(Stat.FishSight, -0.03f) },
                TradeOffs = new[] { new StatModifier(Stat.HungerDrain, 0.02f) },
                TradeOffSummary = "Waiting still is slow, hungry work.",
            },
            new CatalogPart
            {
                Id = "ma_shear_mandibles", Name = "Shear Mandibles", LookId = "mantis_mouth_shear",
                Slot = PartSlot.Mouthparts, SourceSpecies = SpeciesId.PrayingMantis, IsDefault = true, Fits = Hunters,
                Summary = "Cutting jaws that leave nothing behind.",
                Modifiers = new[] { new StatModifier(Stat.FoodPerFly, 0.04f) },
                TradeOffs = new[] { new StatModifier(Stat.EvolutionPointsPerCatch, -0.02f) },
                TradeOffSummary = "Slow, thorough eating earns slightly less per catch.",
            },
            new CatalogPart
            {
                Id = "ma_raptorial_forelegs", Name = "Raptorial Forelegs", LookId = "mantis_legs_raptorial",
                Slot = PartSlot.Legs, SourceSpecies = SpeciesId.PrayingMantis, IsDefault = true, Fits = Hunters,
                Summary = "Folded grasping forelegs that snap shut on prey.",
                Modifiers = new[] { new StatModifier(Stat.NymphStrikeReach, 0.05f) },
                TradeOffs = new[] { new StatModifier(Stat.NymphSwimSpeed, -0.04f) },
                TradeOffSummary = "Heavy forelegs slow the walk.",
            },
            new CatalogPart
            {
                Id = "ma_folded_wings", Name = "Folded Wings", LookId = "mantis_wings_folded",
                Slot = PartSlot.Wings, SourceSpecies = SpeciesId.PrayingMantis, IsDefault = true, Fits = MantisAndMoth,
                Summary = "Wings kept flat under leaf-shaped covers.",
                Modifiers = new[] { new StatModifier(Stat.BirdDetect, -0.03f) },
                TradeOffs = new[] { new StatModifier(Stat.FlySpeed, -0.04f) },
                TradeOffSummary = "A clumsy flier.",
            },

            // Dragonfly evolutions.
            new CatalogPart
            {
                Id = "df_night_ocelli", Name = "Night Ocelli", LookId = "dragonfly_eyes_ocelli",
                Slot = PartSlot.Eyes, SourceSpecies = SpeciesId.Dragonfly, UnlockLevel = 2, Complexity = 2, Fits = AnyBug,
                Summary = "Extra light-sensing eyes. Hunt clearly at dusk and night, and spot prey further off.",
                Abilities = PartAbility.NightVision,
                Modifiers = new[] { new StatModifier(Stat.TargetRange, 0.06f) },
                TradeOffs = new[] { new StatModifier(Stat.AimAssist, -0.06f) },
                TradeOffSummary = "Locks hold less firmly in bright light.",
            },
            new CatalogPart
            {
                Id = "df_hawker_wings", Name = "Hawker Wings", LookId = "dragonfly_wings_hawker",
                Slot = PartSlot.Wings, SourceSpecies = SpeciesId.Dragonfly, UnlockLevel = 3, Complexity = 2, Fits = DragonflyAndMoth,
                Summary = "Long, stiff wings for top speed and a quicker dart.",
                Modifiers = new[]
                {
                    new StatModifier(Stat.FlySpeed, 0.12f),
                    new StatModifier(Stat.DartCooldown, -0.08f),
                },
                TradeOffs = new[] { new StatModifier(Stat.HungerDrain, 0.10f) },
                TradeOffSummary = "Hunger drains 10% faster.",
            },
            new CatalogPart
            {
                Id = "df_lance_labium", Name = "Lance Labium", LookId = "dragonfly_mouth_lance",
                Slot = PartSlot.Mouthparts, SourceSpecies = SpeciesId.Dragonfly, UnlockLevel = 4, Complexity = 3, Fits = Hunters,
                Summary = "A spear-tipped labium. Dashing into prey or a rival lands a strike.",
                Abilities = PartAbility.DashDamage,
                Modifiers = new[] { new StatModifier(Stat.NymphStrikeReach, 0.10f) },
                TradeOffs = new[] { new StatModifier(Stat.NymphStrikeCooldown, 0.10f) },
                TradeOffSummary = "Strikes recover 10% slower.",
            },
            new CatalogPart
            {
                Id = "df_net_legs", Name = "Net Legs", LookId = "dragonfly_legs_net",
                Slot = PartSlot.Legs, SourceSpecies = SpeciesId.Dragonfly, UnlockLevel = 2, Complexity = 1, Fits = Hunters,
                Summary = "Long-spined legs that sweep a wider catch basket.",
                Modifiers = new[] { new StatModifier(Stat.CatchRadius, 0.12f) },
                TradeOffs = new[] { new StatModifier(Stat.FlySpeed, -0.04f) },
                TradeOffSummary = "Drag slows flight a little.",
            },

            // Moth evolutions.
            new CatalogPart
            {
                Id = "mo_comb_antennae", Name = "Comb Antennae", LookId = "moth_antennae_comb",
                Slot = PartSlot.Antennae, SourceSpecies = SpeciesId.Moth, UnlockLevel = 2, Complexity = 2, Fits = AnyBug,
                Summary = "Wide combed antennae that smell rare prey and blooms from far away.",
                Abilities = PartAbility.RarePreyIndicator,
                Modifiers = new[] { new StatModifier(Stat.TargetRange, 0.04f) },
                TradeOffs = new[] { new StatModifier(Stat.BirdDetect, 0.06f) },
                TradeOffSummary = "Big antennae are easy for birds to see.",
            },
            new CatalogPart
            {
                Id = "mo_luna_eyes", Name = "Luna Eyes", LookId = "moth_eyes_luna",
                Slot = PartSlot.Eyes, SourceSpecies = SpeciesId.Moth, UnlockLevel = 3, Complexity = 1, Fits = DragonflyAndMoth,
                Summary = "Moonlit eyes. See clearly at dusk and night.",
                Abilities = PartAbility.NightVision,
                TradeOffs = new[] { new StatModifier(Stat.TargetRange, -0.05f) },
                TradeOffSummary = "Shorter lock range by day.",
            },
            new CatalogPart
            {
                Id = "mo_dust_wings", Name = "Dust Wings", LookId = "moth_wings_dust",
                Slot = PartSlot.Wings, SourceSpecies = SpeciesId.Moth, UnlockLevel = 3, Complexity = 2, Fits = AnyBug,
                Summary = "Thick loose scales that slip a predator's notice.",
                Modifiers = new[]
                {
                    new StatModifier(Stat.BirdDetect, -0.12f),
                    new StatModifier(Stat.FishSight, -0.06f),
                },
                TradeOffs = new[] { new StatModifier(Stat.FlySpeed, -0.06f) },
                TradeOffSummary = "Flight is 6% slower.",
            },
            new CatalogPart
            {
                Id = "mo_coiled_proboscis", Name = "Coiled Proboscis", LookId = "moth_mouth_coiled",
                Slot = PartSlot.Mouthparts, SourceSpecies = SpeciesId.Moth, UnlockLevel = 4, Complexity = 2, Fits = MothOnly,
                Summary = "A long coiled tube that drains the deepest blooms.",
                Modifiers = new[]
                {
                    new StatModifier(Stat.HungerDrain, -0.12f),
                    new StatModifier(Stat.FoodPerFly, 0.10f),
                },
                TradeOffs = new[]
                {
                    new StatModifier(Stat.NymphStrikeReach, -0.12f),
                    new StatModifier(Stat.CatchRadius, -0.06f),
                },
                TradeOffSummary = "Even worse at grabbing anything that moves.",
            },

            // Praying mantis evolutions.
            new CatalogPart
            {
                Id = "ma_spiked_forelegs", Name = "Spiked Forelegs", LookId = "mantis_legs_spiked",
                Slot = PartSlot.Legs, SourceSpecies = SpeciesId.PrayingMantis, UnlockLevel = 2, Complexity = 2, Fits = Hunters,
                Summary = "Spined forelegs with a longer, surer grab.",
                Modifiers = new[]
                {
                    new StatModifier(Stat.NymphStrikeReach, 0.10f),
                    new StatModifier(Stat.CatchRadius, 0.08f),
                },
                TradeOffs = new[] { new StatModifier(Stat.NymphSwimSpeed, -0.08f) },
                TradeOffSummary = "The juvenile moves 8% slower.",
            },
            new CatalogPart
            {
                Id = "ma_stalk_eyes", Name = "Stalk Eyes", LookId = "mantis_eyes_stalk",
                Slot = PartSlot.Eyes, SourceSpecies = SpeciesId.PrayingMantis, UnlockLevel = 3, Complexity = 2, Fits = Hunters,
                Summary = "Raised eyes with precise depth judgment.",
                Modifiers = new[]
                {
                    new StatModifier(Stat.AimAssist, 0.12f),
                    new StatModifier(Stat.TargetRange, 0.06f),
                },
                TradeOffs = new[] { new StatModifier(Stat.BirdDetect, 0.06f) },
                TradeOffSummary = "Raised eyes stick out of cover.",
            },
            new CatalogPart
            {
                Id = "ma_lunge_mandibles", Name = "Lunge Mandibles", LookId = "mantis_mouth_lunge",
                Slot = PartSlot.Mouthparts, SourceSpecies = SpeciesId.PrayingMantis, UnlockLevel = 4, Complexity = 3, Fits = Hunters,
                Summary = "Jaws that bite on the lunge. Dashing into prey or a rival lands a strike, and catches feed evolution.",
                Abilities = PartAbility.DashDamage,
                Modifiers = new[] { new StatModifier(Stat.EvolutionPointsPerCatch, 0.08f) },
                TradeOffs = new[] { new StatModifier(Stat.HungerDrain, 0.08f) },
                TradeOffSummary = "Hunger drains 8% faster.",
            },
            new CatalogPart
            {
                Id = "ma_leaf_wings", Name = "Leaf Wings", LookId = "mantis_wings_leaf",
                Slot = PartSlot.Wings, SourceSpecies = SpeciesId.PrayingMantis, UnlockLevel = 5, Complexity = 3, Fits = MantisAndMoth,
                Summary = "Leaf-veined covers. Holding still in cover hides you from predators.",
                Abilities = PartAbility.AmbushCamouflage,
                Modifiers = new[]
                {
                    new StatModifier(Stat.FishSight, -0.10f),
                    new StatModifier(Stat.BirdDetect, -0.10f),
                },
                TradeOffs = new[]
                {
                    new StatModifier(Stat.FlySpeed, -0.10f),
                    new StatModifier(Stat.DartCooldown, 0.08f),
                },
                TradeOffSummary = "Slow flight and a slower dart.",
            },
        };

        private static readonly CatalogPart[] Defaults;

        static PartCatalog()
        {
            Defaults = new CatalogPart[SpeciesCatalog.Count * SlotCount];
            for (int i = 0; i < All.Length; i++)
            {
                CatalogPart part = All[i];
                Validate(part);
                for (int j = 0; j < i; j++)
                {
                    if (All[j].Id == part.Id)
                        throw new InvalidOperationException("Duplicate part id '" + part.Id + "'.");
                }
                if (!part.IsDefault) continue;

                int index = DefaultIndex(part.SourceSpecies, part.Slot);
                if (Defaults[index] != null)
                    throw new InvalidOperationException(part.SourceSpecies + " has two default " + part.Slot + " parts.");
                Defaults[index] = part;
            }

            for (int i = 0; i < Defaults.Length; i++)
            {
                if (Defaults[i] == null)
                    throw new InvalidOperationException("Every species needs a default part in every slot.");
            }
        }

        public static CatalogPart Get(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < All.Length; i++)
                if (All[i].Id == id) return All[i];
            return null;
        }

        /// <summary>The part a species wears in <paramref name="slot"/> when nothing else is chosen. Null for unknown input.</summary>
        public static CatalogPart GetDefault(SpeciesId species, PartSlot slot)
        {
            if (SpeciesCatalog.Get(species) == null || (uint)slot >= (uint)SlotCount) return null;
            return Defaults[DefaultIndex(species, slot)];
        }

        /// <summary>Fills <paramref name="into"/> with every part that can mount on <paramref name="species"/> in <paramref name="slot"/>.</summary>
        public static void CopyFitting(SpeciesId species, PartSlot slot, List<CatalogPart> into)
        {
            if (into == null) throw new ArgumentNullException(nameof(into));
            into.Clear();
            for (int i = 0; i < All.Length; i++)
                if (All[i].Slot == slot && All[i].FitsSpecies(species)) into.Add(All[i]);
        }

        private static int DefaultIndex(SpeciesId species, PartSlot slot) => (int)species * SlotCount + (int)slot;

        private static void Validate(CatalogPart part)
        {
            if (part == null || string.IsNullOrEmpty(part.Id) || string.IsNullOrEmpty(part.Name))
                throw new InvalidOperationException("Part catalog has a row without an id or name.");
            if (string.IsNullOrEmpty(part.LookId))
                throw new InvalidOperationException("Part '" + part.Id + "' needs a look id.");
            if ((uint)part.Slot >= (uint)SlotCount)
                throw new InvalidOperationException("Part '" + part.Id + "' has an unknown slot.");
            if (SpeciesCatalog.Get(part.SourceSpecies) == null)
                throw new InvalidOperationException("Part '" + part.Id + "' has no source species.");
            if (part.Fits == null || part.Modifiers == null || part.TradeOffs == null)
                throw new InvalidOperationException("Part '" + part.Id + "' needs fit, modifier and trade-off arrays.");
            if (!part.FitsSpecies(part.SourceSpecies))
                throw new InvalidOperationException("Part '" + part.Id + "' must fit its own species.");
            for (int i = 0; i < part.Fits.Length; i++)
            {
                if (SpeciesCatalog.Get(part.Fits[i]) == null)
                    throw new InvalidOperationException("Part '" + part.Id + "' fits an unknown species.");
            }
            if (part.Modifiers.Length == 0 && part.Abilities == PartAbility.None)
                throw new InvalidOperationException("Part '" + part.Id + "' needs a stat modifier or an ability.");
            if (part.TradeOffs.Length == 0 || string.IsNullOrEmpty(part.TradeOffSummary))
                throw new InvalidOperationException("Part '" + part.Id + "' needs a trade-off.");
            if (part.UnlockLevel < 1 || part.UnlockLevel > PartsEvolutionRules.MaxLevel)
                throw new InvalidOperationException("Part '" + part.Id + "' has an unreachable unlock level.");
            if (part.Complexity < 0 || part.Complexity > PartsEvolutionRules.ComplexityBudget)
                throw new InvalidOperationException("Part '" + part.Id + "' has a complexity outside the budget.");
            if (part.IsDefault && (part.Complexity != 0 || part.UnlockLevel != 1))
                throw new InvalidOperationException("Default part '" + part.Id + "' must be free and unlock at level 1.");
        }
    }
}

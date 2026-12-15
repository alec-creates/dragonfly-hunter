using System;
using System.Collections.Generic;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Every evolvable part, from the "Parts by species" tables in docs/design/parts-evolution.md. Kept in code like
    /// <see cref="EvolutionCatalog"/> so balancing stays in one file. Where the doc gives a qualitative effect
    /// ("quick turns", "small energy reserve") the number here is a starting guess, marked "Tuning guess".
    /// The static constructor enforces the rules <see cref="PartsEvolutionService"/> relies on, so a bad row fails on
    /// first use instead of in a match. Bonus signs follow <see cref="Stat"/>: negative hunger, noise or visibility is good.
    /// </summary>
    public static class PartCatalog
    {
        public static readonly int SlotCount = Enum.GetValues(typeof(PartSlot)).Length;

        // "All parts fit any body unless noted", and none are noted yet.
        private static readonly SpeciesId[] AnyBug = { SpeciesId.Dragonfly, SpeciesId.Moth, SpeciesId.PrayingMantis };

        public static readonly CatalogPart[] All =
        {
            // Dragonfly defaults: a fast, balanced aerial hunter with a constant wing buzz.
            new CatalogPart
            {
                Id = "df_clear_wings", Name = "Clear Wings", LookId = "dragonfly_wings_clear", Look = "Long, clear, veined wings",
                Slot = PartSlot.Wings, SourceSpecies = SpeciesId.Dragonfly, IsDefault = true, Fits = AnyBug,
                AbilitySummary = "+6% FlySpeed, good hover",
                Modifiers = new[] { M(Stat.FlySpeed, 0.06f) }, Abilities = PartAbility.Hover,
                TradeOffSummary = "Loud buzz: +15% Noise",
                TradeOffs = new[] { M(Stat.Noise, 0.15f) },
            },
            new CatalogPart
            {
                Id = "df_hunter_jaws", Name = "Hunter Jaws", LookId = "dragonfly_mouth_hunter", Look = "Short, strong jaws under the head",
                Slot = PartSlot.Mouth, SourceSpecies = SpeciesId.Dragonfly, IsDefault = true, Fits = AnyBug,
                AbilitySummary = "+10% bite damage",
                Modifiers = new[] { M(Stat.BiteDamage, 0.10f) },
                TradeOffSummary = "Cannot feed on nectar",
                Drawbacks = PartDrawback.NoNectarFeeding,
            },
            new CatalogPart
            {
                Id = "df_basket_legs", Name = "Basket Legs", LookId = "dragonfly_forelegs_basket", Look = "Spiny legs held forward like a basket",
                Slot = PartSlot.Forelegs, SourceSpecies = SpeciesId.Dragonfly, IsDefault = true, Fits = AnyBug,
                AbilitySummary = "+15% CatchRadius",
                Modifiers = new[] { M(Stat.CatchRadius, 0.15f) },
                TradeOffSummary = "Slight drag: -2% FlySpeed",
                TradeOffs = new[] { M(Stat.FlySpeed, -0.02f) },
            },
            new CatalogPart
            {
                Id = "df_compound_eyes", Name = "Compound Eyes", LookId = "dragonfly_eyes_compound", Look = "Big round eyes covering most of the head",
                Slot = PartSlot.Eyes, SourceSpecies = SpeciesId.Dragonfly, IsDefault = true, Fits = AnyBug,
                AbilitySummary = "Wide view, +8% TargetRange",
                // Tuning guess: "wide view" as +10% side awareness.
                Modifiers = new[] { M(Stat.TargetRange, 0.08f), M(Stat.SideAwareness, 0.10f) },
                TradeOffSummary = "No dark vision",
                Drawbacks = PartDrawback.NoDarkVision,
            },
            new CatalogPart
            {
                Id = "df_slender_abdomen", Name = "Slender Abdomen", LookId = "dragonfly_abdomen_slender", Look = "Long, thin, straight abdomen",
                Slot = PartSlot.Abdomen, SourceSpecies = SpeciesId.Dragonfly, IsDefault = true, Fits = AnyBug,
                AbilitySummary = "Quick turns",
                // Tuning guess: quick turns +8%, small energy reserve +5% hunger drain.
                Modifiers = new[] { M(Stat.TurnSpeed, 0.08f) },
                TradeOffSummary = "Small energy reserve",
                TradeOffs = new[] { M(Stat.HungerDrain, 0.05f) },
            },
            new CatalogPart
            {
                Id = "df_blue_sheen", Name = "Blue Sheen", LookId = "dragonfly_coloration_blue_sheen", Look = "Blue-green metallic sheen",
                Slot = PartSlot.Coloration, SourceSpecies = SpeciesId.Dragonfly, IsDefault = true, Fits = AnyBug,
                AbilitySummary = "-10% FishSight over water",
                SituationalModifiers = new[] { S(PartCondition.OverWater, Stat.FishSight, -0.10f) },
                TradeOffSummary = "+10% Visibility in open sunlight",
                SituationalTradeOffs = new[] { S(PartCondition.Sunlight, Stat.Visibility, 0.10f) },
            },

            // Dragonfly unlockables: speed, sharp strikes, and spotting prey.
            new CatalogPart
            {
                Id = "df_speedy_wings", Name = "Speedy Wings", LookId = "dragonfly_wings_speedy", Look = "Narrow, swept-back wings with a pointed tip",
                Slot = PartSlot.Wings, SourceSpecies = SpeciesId.Dragonfly, UnlockLevel = 2, Complexity = 2, Fits = AnyBug,
                AbilitySummary = "+18% FlySpeed",
                Modifiers = new[] { M(Stat.FlySpeed, 0.18f) },
                TradeOffSummary = "+20% HungerDrain, wider turns (less control)",
                // Tuning guess: wider turns as -10% turn speed.
                TradeOffs = new[] { M(Stat.HungerDrain, 0.20f), M(Stat.TurnSpeed, -0.10f) },
            },
            new CatalogPart
            {
                Id = "df_hawk_eyes", Name = "Hawk Eyes", LookId = "dragonfly_eyes_hawk", Look = "Sharper, angled, hawkish eyes with a brow ridge",
                Slot = PartSlot.Eyes, SourceSpecies = SpeciesId.Dragonfly, UnlockLevel = 2, Complexity = 1, Fits = AnyBug,
                AbilitySummary = "Indicators point to nearby rarer prey",
                Abilities = PartAbility.RarePreyIndicator,
                TradeOffSummary = "-5% AimAssist on common prey, +5% Visibility",
                TradeOffs = new[] { M(Stat.Visibility, 0.05f) },
                SituationalTradeOffs = new[] { S(PartCondition.CommonPrey, Stat.AimAssist, -0.05f) },
            },
            new CatalogPart
            {
                Id = "df_razor_wings", Name = "Razor Wings", LookId = "dragonfly_wings_razor", Look = "Edged, metallic wings with a silver leading edge",
                Slot = PartSlot.Wings, SourceSpecies = SpeciesId.Dragonfly, UnlockLevel = 3, Complexity = 3, Fits = AnyBug,
                AbilitySummary = "Dashing through a bug deals damage",
                Abilities = PartAbility.DashDamage,
                TradeOffSummary = "-8% FlySpeed from weight, +10% Noise",
                TradeOffs = new[] { M(Stat.FlySpeed, -0.08f), M(Stat.Noise, 0.10f) },
            },
            new CatalogPart
            {
                Id = "df_snapping_jaws", Name = "Snapping Jaws", LookId = "dragonfly_mouth_snapping", Look = "Wide, toothed jaws",
                Slot = PartSlot.Mouth, SourceSpecies = SpeciesId.Dragonfly, UnlockLevel = 3, Complexity = 2, Fits = AnyBug,
                AbilitySummary = "+15% bite damage on the first bite after a dart",
                SituationalModifiers = new[] { S(PartCondition.AfterDart, Stat.BiteDamage, 0.15f) },
                TradeOffSummary = "+5% weight",
                TradeOffs = new[] { M(Stat.Weight, 0.05f) },
            },
            new CatalogPart
            {
                Id = "df_gripping_legs", Name = "Gripping Legs", LookId = "dragonfly_forelegs_gripping", Look = "Hooked, bristled legs",
                Slot = PartSlot.Forelegs, SourceSpecies = SpeciesId.Dragonfly, UnlockLevel = 4, Complexity = 2, Fits = AnyBug,
                AbilitySummary = "Catch holds 0.5 s longer before prey escapes",
                Abilities = PartAbility.CatchHold, AbilitySeconds = 0.5f,
                TradeOffSummary = "-5% turn speed",
                TradeOffs = new[] { M(Stat.TurnSpeed, -0.05f) },
            },
            new CatalogPart
            {
                Id = "df_fuel_abdomen", Name = "Fuel Abdomen", LookId = "dragonfly_abdomen_fuel", Look = "Thicker abdomen with amber bands",
                Slot = PartSlot.Abdomen, SourceSpecies = SpeciesId.Dragonfly, UnlockLevel = 4, Complexity = 1, Fits = AnyBug,
                AbilitySummary = "-12% HungerDrain",
                Modifiers = new[] { M(Stat.HungerDrain, -0.12f) },
                TradeOffSummary = "-5% turn speed",
                TradeOffs = new[] { M(Stat.TurnSpeed, -0.05f) },
            },
            new CatalogPart
            {
                Id = "df_iridescent_veins", Name = "Iridescent Veins", LookId = "dragonfly_coloration_iridescent_veins", Look = "Violet veins along the wing edges",
                Slot = PartSlot.Coloration, SourceSpecies = SpeciesId.Dragonfly, UnlockLevel = 4, Complexity = 1, Fits = AnyBug,
                AbilitySummary = "Birds hesitate 0.3 s before diving at a shimmer",
                Abilities = PartAbility.BirdHesitation, AbilitySeconds = 0.3f,
                TradeOffSummary = "+10% Visibility to players in sunlight",
                SituationalTradeOffs = new[] { S(PartCondition.Sunlight, Stat.Visibility, 0.10f) },
            },

            // Moth defaults: a quiet, slow forager that is hard to spot but easy to catch.
            new CatalogPart
            {
                Id = "mo_scaled_wings", Name = "Scaled Wings", LookId = "moth_wings_scaled", Look = "Broad, soft, powdery wings",
                Slot = PartSlot.Wings, SourceSpecies = SpeciesId.Moth, IsDefault = true, Fits = AnyBug,
                AbilitySummary = "-25% Noise, gentle glide",
                Modifiers = new[] { M(Stat.Noise, -0.25f) }, Abilities = PartAbility.Glide,
                TradeOffSummary = "-6% FlySpeed",
                TradeOffs = new[] { M(Stat.FlySpeed, -0.06f) },
            },
            new CatalogPart
            {
                Id = "mo_coiled_proboscis", Name = "Coiled Proboscis", LookId = "moth_mouth_coiled_proboscis", Look = "Curled tube under the head",
                Slot = PartSlot.Mouth, SourceSpecies = SpeciesId.Moth, IsDefault = true, Fits = AnyBug,
                AbilitySummary = "Feeds on nectar, +15% FoodPerFly",
                Modifiers = new[] { M(Stat.FoodPerFly, 0.15f) }, Abilities = PartAbility.NectarFeeding,
                TradeOffSummary = "Weak bite: -15% bite damage",
                TradeOffs = new[] { M(Stat.BiteDamage, -0.15f) },
            },
            new CatalogPart
            {
                Id = "mo_clinging_legs", Name = "Clinging Legs", LookId = "moth_forelegs_clinging", Look = "Thin legs with tiny hooks",
                Slot = PartSlot.Forelegs, SourceSpecies = SpeciesId.Moth, IsDefault = true, Fits = AnyBug,
                AbilitySummary = "Perch on plants and blooms without slipping",
                Abilities = PartAbility.Perch,
                TradeOffSummary = "-10% CatchRadius",
                TradeOffs = new[] { M(Stat.CatchRadius, -0.10f) },
            },
            new CatalogPart
            {
                Id = "mo_soft_eyes", Name = "Soft Eyes", LookId = "moth_eyes_soft", Look = "Round, dark, velvety eyes",
                Slot = PartSlot.Eyes, SourceSpecies = SpeciesId.Moth, IsDefault = true, Fits = AnyBug,
                AbilitySummary = "Slightly better sight at dusk",
                // Tuning guess: "slightly better" as +5% target range at dusk.
                SituationalModifiers = new[] { S(PartCondition.Dusk, Stat.TargetRange, 0.05f) },
                TradeOffSummary = "-5% TargetRange in bright daylight",
                SituationalTradeOffs = new[] { S(PartCondition.Daylight, Stat.TargetRange, -0.05f) },
            },
            new CatalogPart
            {
                Id = "mo_fuzzy_abdomen", Name = "Fuzzy Abdomen", LookId = "moth_abdomen_fuzzy", Look = "Plump, furry abdomen",
                Slot = PartSlot.Abdomen, SourceSpecies = SpeciesId.Moth, IsDefault = true, Fits = AnyBug,
                AbilitySummary = "-8% HungerDrain",
                Modifiers = new[] { M(Stat.HungerDrain, -0.08f) },
                TradeOffSummary = "Slow turns",
                // Tuning guess: slow turns as -8% turn speed.
                TradeOffs = new[] { M(Stat.TurnSpeed, -0.08f) },
            },
            new CatalogPart
            {
                Id = "mo_mottled_brown", Name = "Mottled Brown", LookId = "moth_coloration_mottled_brown", Look = "Brown and tan mottling",
                Slot = PartSlot.Coloration, SourceSpecies = SpeciesId.Moth, IsDefault = true, Fits = AnyBug,
                AbilitySummary = "-15% Visibility while perched",
                SituationalModifiers = new[] { S(PartCondition.Perched, Stat.Visibility, -0.15f) },
                TradeOffSummary = "+5% Visibility while flying fast",
                SituationalTradeOffs = new[] { S(PartCondition.FlyingFast, Stat.Visibility, 0.05f) },
            },

            // Moth unlockables: stealth, night sight, and escape tools.
            new CatalogPart
            {
                Id = "mo_night_vision_eyes", Name = "Night Vision Eyes", LookId = "moth_eyes_night_vision", Look = "Eyes turn glowing green",
                Slot = PartSlot.Eyes, SourceSpecies = SpeciesId.Moth, UnlockLevel = 2, Complexity = 2, Fits = AnyBug,
                AbilitySummary = "See better in dark areas: lifts darkness and fog at dusk and at night",
                Abilities = PartAbility.NightVision,
                TradeOffSummary = "-8% TargetRange in daylight",
                SituationalTradeOffs = new[] { S(PartCondition.Daylight, Stat.TargetRange, -0.08f) },
            },
            new CatalogPart
            {
                Id = "mo_silent_wings", Name = "Silent Wings", LookId = "moth_wings_silent", Look = "Fringed wing edges like feathers",
                Slot = PartSlot.Wings, SourceSpecies = SpeciesId.Moth, UnlockLevel = 2, Complexity = 2, Fits = AnyBug,
                AbilitySummary = "-40% Noise",
                Modifiers = new[] { M(Stat.Noise, -0.40f) },
                TradeOffSummary = "-10% FlySpeed, slower dart recharge",
                // Tuning guess: slower dart recharge as +10% dart cooldown.
                TradeOffs = new[] { M(Stat.FlySpeed, -0.10f), M(Stat.DartCooldown, 0.10f) },
            },
            new CatalogPart
            {
                Id = "mo_scale_dust_legs", Name = "Scale Dust Legs", LookId = "moth_forelegs_scale_dust", Look = "Legs dusted with pale scales",
                Slot = PartSlot.Forelegs, SourceSpecies = SpeciesId.Moth, UnlockLevel = 3, Complexity = 2, Fits = AnyBug,
                AbilitySummary = "When hit, drop dust that slows the attacker's lock for 2 s (20 s cooldown)",
                Abilities = PartAbility.ScaleDust, AbilitySeconds = 2f,
                TradeOffSummary = "+10% weight",
                TradeOffs = new[] { M(Stat.Weight, 0.10f) },
            },
            new CatalogPart
            {
                Id = "mo_long_proboscis", Name = "Long Proboscis", LookId = "moth_mouth_long_proboscis", Look = "Long uncoiled proboscis",
                Slot = PartSlot.Mouth, SourceSpecies = SpeciesId.Moth, UnlockLevel = 3, Complexity = 1, Fits = AnyBug,
                AbilitySummary = "Feed from blooms while hovering out of reach",
                Abilities = PartAbility.NectarFeeding | PartAbility.HoverFeeding,
                TradeOffSummary = "No bite at all",
                Drawbacks = PartDrawback.NoBite,
            },
            new CatalogPart
            {
                Id = "mo_pollen_abdomen", Name = "Pollen Abdomen", LookId = "moth_abdomen_pollen", Look = "Abdomen flecked with yellow pollen",
                Slot = PartSlot.Abdomen, SourceSpecies = SpeciesId.Moth, UnlockLevel = 4, Complexity = 1, Fits = AnyBug,
                AbilitySummary = "+1 egg per clutch",
                ExtraEggs = 1,
                TradeOffSummary = "+5% Visibility",
                TradeOffs = new[] { M(Stat.Visibility, 0.05f) },
            },
            new CatalogPart
            {
                Id = "mo_bark_camo", Name = "Bark Camo", LookId = "moth_coloration_bark_camo", Look = "Grey bark pattern with cracks",
                Slot = PartSlot.Coloration, SourceSpecies = SpeciesId.Moth, UnlockLevel = 4, Complexity = 1, Fits = AnyBug,
                AbilitySummary = "-20% Visibility while perched or slow",
                // Slow is also set while perched, so one row covers "perched or slow" without stacking.
                SituationalModifiers = new[] { S(PartCondition.Slow, Stat.Visibility, -0.20f) },
                TradeOffSummary = "+5% Visibility while darting",
                SituationalTradeOffs = new[] { S(PartCondition.Darting, Stat.Visibility, 0.05f) },
            },
            new CatalogPart
            {
                Id = "mo_luna_eyespots", Name = "Luna Eyespots", LookId = "moth_coloration_luna_eyespots", Look = "Pale eyespots on the wings",
                Slot = PartSlot.Coloration, SourceSpecies = SpeciesId.Moth, UnlockLevel = 5, Complexity = 2, Fits = AnyBug,
                AbilitySummary = "Birds hesitate 0.5 s before diving",
                Abilities = PartAbility.BirdHesitation, AbilitySeconds = 0.5f,
                TradeOffSummary = "+10% Visibility to players",
                TradeOffs = new[] { M(Stat.Visibility, 0.10f) },
            },

            // Mantis defaults: a patient ambusher, strong up close and slow in the air.
            new CatalogPart
            {
                Id = "ma_folded_wings", Name = "Folded Wings", LookId = "mantis_wings_folded", Look = "Short wings folded flat on the back",
                Slot = PartSlot.Wings, SourceSpecies = SpeciesId.PrayingMantis, IsDefault = true, Fits = AnyBug,
                AbilitySummary = "-10% HungerDrain, quiet",
                // Tuning guess: "quiet" as -10% noise.
                Modifiers = new[] { M(Stat.HungerDrain, -0.10f), M(Stat.Noise, -0.10f) },
                TradeOffSummary = "-12% FlySpeed",
                TradeOffs = new[] { M(Stat.FlySpeed, -0.12f) },
            },
            new CatalogPart
            {
                Id = "ma_cutting_mandibles", Name = "Cutting Mandibles", LookId = "mantis_mouth_cutting", Look = "Sharp, angled mandibles",
                Slot = PartSlot.Mouth, SourceSpecies = SpeciesId.PrayingMantis, IsDefault = true, Fits = AnyBug,
                AbilitySummary = "+12% bite damage",
                Modifiers = new[] { M(Stat.BiteDamage, 0.12f) },
                TradeOffSummary = "+4% weight",
                TradeOffs = new[] { M(Stat.Weight, 0.04f) },
            },
            new CatalogPart
            {
                Id = "ma_grasping_forelegs", Name = "Grasping Forelegs", LookId = "mantis_forelegs_grasping", Look = "Folded, spined forelegs held like prayer",
                Slot = PartSlot.Forelegs, SourceSpecies = SpeciesId.PrayingMantis, IsDefault = true, Fits = AnyBug,
                AbilitySummary = "+12% strike reach, short grab of 0.5 s",
                Modifiers = new[] { M(Stat.StrikeReach, 0.12f) }, Abilities = PartAbility.Grab, AbilitySeconds = 0.5f,
                TradeOffSummary = "Slow to recover after a miss",
                Drawbacks = PartDrawback.SlowMissRecovery,
            },
            new CatalogPart
            {
                Id = "ma_triangle_eyes", Name = "Triangle Eyes", LookId = "mantis_eyes_triangle", Look = "Wide-set eyes on a triangular head",
                Slot = PartSlot.Eyes, SourceSpecies = SpeciesId.PrayingMantis, IsDefault = true, Fits = AnyBug,
                AbilitySummary = "+10% side awareness",
                Modifiers = new[] { M(Stat.SideAwareness, 0.10f) },
                TradeOffSummary = "-5% TargetRange straight ahead",
                TradeOffs = new[] { M(Stat.TargetRange, -0.05f) },
            },
            new CatalogPart
            {
                Id = "ma_leaf_abdomen", Name = "Leaf Abdomen", LookId = "mantis_abdomen_leaf", Look = "Flat, leaf-shaped abdomen",
                Slot = PartSlot.Abdomen, SourceSpecies = SpeciesId.PrayingMantis, IsDefault = true, Fits = AnyBug,
                AbilitySummary = "+1 egg per clutch",
                ExtraEggs = 1,
                TradeOffSummary = "-5% turn speed",
                TradeOffs = new[] { M(Stat.TurnSpeed, -0.05f) },
            },
            new CatalogPart
            {
                Id = "ma_leaf_green", Name = "Leaf Green", LookId = "mantis_coloration_leaf_green", Look = "Plain leaf green",
                Slot = PartSlot.Coloration, SourceSpecies = SpeciesId.PrayingMantis, IsDefault = true, Fits = AnyBug,
                AbilitySummary = "-15% Visibility in reeds while still",
                SituationalModifiers = new[] { S(PartCondition.InReeds | PartCondition.Still, Stat.Visibility, -0.15f) },
                TradeOffSummary = "No benefit in open air",
                Drawbacks = PartDrawback.SituationalOnly,
            },

            // Mantis unlockables: grabs, awareness, and ambush patience.
            new CatalogPart
            {
                Id = "ma_swivel_head", Name = "Swivel Head", LookId = "mantis_eyes_swivel_head", Look = "Tall head on a visible thin neck",
                Slot = PartSlot.Eyes, SourceSpecies = SpeciesId.PrayingMantis, UnlockLevel = 2, Complexity = 1, Fits = AnyBug,
                AbilitySummary = "+25% side and rear awareness, +10% TargetRange",
                Modifiers = new[] { M(Stat.SideAwareness, 0.25f), M(Stat.TargetRange, 0.10f) },
                TradeOffSummary = "+5% Noise from head movement",
                TradeOffs = new[] { M(Stat.Noise, 0.05f) },
            },
            new CatalogPart
            {
                Id = "ma_gliding_wings", Name = "Gliding Wings", LookId = "mantis_wings_gliding", Look = "Long, broad wings held open",
                Slot = PartSlot.Wings, SourceSpecies = SpeciesId.PrayingMantis, UnlockLevel = 3, Complexity = 1, Fits = AnyBug,
                AbilitySummary = "Glide from height without flapping, -10% HungerDrain",
                Modifiers = new[] { M(Stat.HungerDrain, -0.10f) }, Abilities = PartAbility.Glide,
                TradeOffSummary = "-8% FlySpeed, poor hover",
                TradeOffs = new[] { M(Stat.FlySpeed, -0.08f) }, Drawbacks = PartDrawback.PoorHover,
            },
            new CatalogPart
            {
                Id = "ma_raptorial_forelegs", Name = "Raptorial Forelegs", LookId = "mantis_forelegs_raptorial", Look = "Long, spiked forelegs with hooked tips",
                Slot = PartSlot.Forelegs, SourceSpecies = SpeciesId.PrayingMantis, UnlockLevel = 3, Complexity = 3, IsHeavy = true, Fits = AnyBug,
                AbilitySummary = "Grab: hold a smaller or equal bug for 1 s, +16% strike reach",
                Modifiers = new[] { M(Stat.StrikeReach, 0.16f) }, Abilities = PartAbility.Grab, AbilitySeconds = 1f,
                TradeOffSummary = "-10% FlySpeed, grab breaks if you take a hit",
                TradeOffs = new[] { M(Stat.FlySpeed, -0.10f) }, Drawbacks = PartDrawback.GrabBreaksOnHit,
            },
            new CatalogPart
            {
                Id = "ma_crushing_mandibles", Name = "Crushing Mandibles", LookId = "mantis_mouth_crushing", Look = "Heavy, blocky mandibles",
                Slot = PartSlot.Mouth, SourceSpecies = SpeciesId.PrayingMantis, UnlockLevel = 4, Complexity = 2, IsHeavy = true, Fits = AnyBug,
                AbilitySummary = "+20% bite damage",
                Modifiers = new[] { M(Stat.BiteDamage, 0.20f) },
                TradeOffSummary = "+8% weight",
                TradeOffs = new[] { M(Stat.Weight, 0.08f) },
            },
            new CatalogPart
            {
                Id = "ma_reed_abdomen", Name = "Reed Abdomen", LookId = "mantis_abdomen_reed", Look = "Armored abdomen with ridged plates",
                Slot = PartSlot.Abdomen, SourceSpecies = SpeciesId.PrayingMantis, UnlockLevel = 4, Complexity = 2, IsHeavy = true, Fits = AnyBug,
                AbilitySummary = "Survive the first predator hit each stage",
                Abilities = PartAbility.PredatorShield,
                TradeOffSummary = "+10% weight",
                TradeOffs = new[] { M(Stat.Weight, 0.10f) },
            },
            new CatalogPart
            {
                Id = "ma_lichen_shell", Name = "Lichen Shell", LookId = "mantis_coloration_lichen_shell", Look = "Pale green lichen blotches",
                Slot = PartSlot.Coloration, SourceSpecies = SpeciesId.PrayingMantis, UnlockLevel = 4, Complexity = 1, Fits = AnyBug,
                AbilitySummary = "-20% Visibility while still",
                SituationalModifiers = new[] { S(PartCondition.Still, Stat.Visibility, -0.20f) },
                TradeOffSummary = "No benefit while moving",
                Drawbacks = PartDrawback.SituationalOnly,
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

        private static StatModifier M(Stat stat, float bonus) => new StatModifier(stat, bonus);

        private static SituationalModifier S(PartCondition when, Stat stat, float bonus) => new SituationalModifier(when, stat, bonus);

        private static int DefaultIndex(SpeciesId species, PartSlot slot) => (int)species * SlotCount + (int)slot;

        private static void Validate(CatalogPart part)
        {
            if (part == null || string.IsNullOrEmpty(part.Id) || string.IsNullOrEmpty(part.Name))
                throw new InvalidOperationException("Part catalog has a row without an id or name.");
            if (string.IsNullOrEmpty(part.LookId) || string.IsNullOrEmpty(part.Look))
                throw new InvalidOperationException("Part '" + part.Id + "' needs a look.");
            if ((uint)part.Slot >= (uint)SlotCount)
                throw new InvalidOperationException("Part '" + part.Id + "' has an unknown slot.");
            if (SpeciesCatalog.Get(part.SourceSpecies) == null)
                throw new InvalidOperationException("Part '" + part.Id + "' has no source species.");
            if (part.Fits == null || part.Modifiers == null || part.TradeOffs == null
                || part.SituationalModifiers == null || part.SituationalTradeOffs == null)
                throw new InvalidOperationException("Part '" + part.Id + "' needs fit, modifier and trade-off arrays.");
            if (!part.FitsSpecies(part.SourceSpecies))
                throw new InvalidOperationException("Part '" + part.Id + "' must fit its own species.");
            for (int i = 0; i < part.Fits.Length; i++)
            {
                if (SpeciesCatalog.Get(part.Fits[i]) == null)
                    throw new InvalidOperationException("Part '" + part.Id + "' fits an unknown species.");
            }
            // The design rule: no part is purely cosmetic or purely statistical without a cost.
            if (!part.HasAbilityEffect || string.IsNullOrEmpty(part.AbilitySummary))
                throw new InvalidOperationException("Part '" + part.Id + "' needs an ability.");
            if (!part.HasTradeOff || string.IsNullOrEmpty(part.TradeOffSummary))
                throw new InvalidOperationException("Part '" + part.Id + "' needs a trade-off.");
            if (part.AbilitySeconds < 0f)
                throw new InvalidOperationException("Part '" + part.Id + "' has a negative ability duration.");
            if (part.UnlockLevel < 1 || part.UnlockLevel > PartsEvolutionRules.MaxLevel)
                throw new InvalidOperationException("Part '" + part.Id + "' has an unreachable unlock level.");
            if (part.IsDefault)
            {
                if (part.Complexity != 0 || part.UnlockLevel != 1 || part.IsHeavy)
                    throw new InvalidOperationException("Default part '" + part.Id + "' must be free, light and unlock at level 1.");
            }
            else if (part.Complexity < 1 || part.Complexity > 3)
            {
                throw new InvalidOperationException("Unlockable part '" + part.Id + "' must cost 1 to 3 complexity.");
            }
        }
    }
}

using System;
using System.Collections.Generic;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// The arena's fixed builds per species, for <see cref="ArenaBuildMode.Presets"/>: Speed, Stealth and Brawler, as the
    /// design doc names them. Every preset is a legal marsh build (within the complexity budget and the foreign-part cap),
    /// which the EditMode tests check, so a preset is never stronger than something a player could earn. The part
    /// choices are a first pass for playtesting.
    /// </summary>
    public static class ArenaPresets
    {
        private static readonly ArenaPreset[] Dragonfly =
        {
            new ArenaPreset("Speed", "Fast and far-sighted, but hungry.", "df_speedy_wings", "df_fuel_abdomen", "df_hawk_eyes"),
            new ArenaPreset("Stealth", "Quiet wings and bark camouflage borrowed from the moth.", "mo_silent_wings", "mo_bark_camo", "df_fuel_abdomen"),
            new ArenaPreset("Brawler", "Razor wings and snapping jaws, with a mantis's wide view.", "df_razor_wings", "df_snapping_jaws", "ma_swivel_head"),
        };

        private static readonly ArenaPreset[] Moth =
        {
            new ArenaPreset("Speed", "Dragonfly wings and fuel on a moth body.", "df_speedy_wings", "df_fuel_abdomen", "mo_long_proboscis"),
            new ArenaPreset("Stealth", "Silent, camouflaged and sharp-eyed at dusk.", "mo_silent_wings", "mo_bark_camo", "mo_night_vision_eyes"),
            new ArenaPreset("Brawler", "Snapping jaws, scale dust and startling eyespots.", "df_snapping_jaws", "mo_scale_dust_legs", "mo_luna_eyespots"),
        };

        private static readonly ArenaPreset[] Mantis =
        {
            new ArenaPreset("Speed", "Gliding wings, a dragonfly's fuel and hawk eyes.", "ma_gliding_wings", "df_fuel_abdomen", "df_hawk_eyes"),
            new ArenaPreset("Stealth", "Lichen camouflage, silent wings and night vision.", "ma_lichen_shell", "mo_silent_wings", "mo_night_vision_eyes"),
            new ArenaPreset("Brawler", "Raptorial forelegs, crushing mandibles and a swivel head.", "ma_raptorial_forelegs", "ma_crushing_mandibles", "ma_swivel_head"),
        };

        /// <summary>The presets for <paramref name="species"/>, in menu order. Empty for an unknown species.</summary>
        public static IReadOnlyList<ArenaPreset> For(SpeciesId species)
        {
            switch (species)
            {
                case SpeciesId.Dragonfly: return Dragonfly;
                case SpeciesId.Moth: return Moth;
                case SpeciesId.PrayingMantis: return Mantis;
                default: return Array.Empty<ArenaPreset>();
            }
        }

        /// <summary>The preset at <paramref name="index"/> for <paramref name="species"/>, or null.</summary>
        public static ArenaPreset Get(SpeciesId species, int index)
        {
            IReadOnlyList<ArenaPreset> presets = For(species);
            return index >= 0 && index < presets.Count ? presets[index] : null;
        }

        /// <summary>
        /// The preset's build, resolved with the marsh rules as if every part were unlocked. A preset that does not fit
        /// the rules shows up as issues on the result (the tests keep every preset free of them).
        /// </summary>
        public static PartBuildResult Resolve(SpeciesId species, ArenaPreset preset) =>
            ArenaMatch.NormalizedBuild(species, preset != null ? preset.PartIds : null);

        /// <summary>The index of the preset whose parts <paramref name="partIds"/> wears, or -1.</summary>
        public static int IndexOf(SpeciesId species, IReadOnlyList<string> partIds)
        {
            IReadOnlyList<ArenaPreset> presets = For(species);
            for (int i = 0; i < presets.Count; i++)
            {
                bool all = true;
                for (int p = 0; p < presets[i].PartIds.Count && all; p++)
                    all = Contains(partIds, presets[i].PartIds[p]);
                if (all) return i;
            }
            return -1;
        }

        private static bool Contains(IReadOnlyList<string> ids, string id)
        {
            if (ids == null) return false;
            for (int i = 0; i < ids.Count; i++)
                if (ids[i] == id) return true;
            return false;
        }
    }
}

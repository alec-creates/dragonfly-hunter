using System;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Every prestige morph, in the order each species unlocks them. The default look is not listed: it is
    /// <see cref="DefaultId"/>, always available. Species with none (the moth) have no morph row.
    /// </summary>
    public static class MorphCatalog
    {
        public const string DefaultId = "";
        public const string CrimsonDarner = "crimson_darner";
        public const string EmperorBlue = "emperor_blue";
        public const string ObsidianShadowwing = "obsidian_shadowwing";
        public const string OrchidMantis = "orchid_mantis";

        private static readonly MorphDefinition[] dragonfly =
        {
            new MorphDefinition(CrimsonDarner, "Crimson Darner", SpeciesId.Dragonfly,
                new Color(0.66f, 0.09f, 0.08f), new Color(0.95f, 0.45f, 0.15f), new Color(0.86f, 0.62f, 0.50f, 0.32f), new Color(0.95f, 0.45f, 0.25f)),
            new MorphDefinition(EmperorBlue, "Emperor Blue", SpeciesId.Dragonfly,
                new Color(0.08f, 0.30f, 0.72f), new Color(0.45f, 0.85f, 0.95f), new Color(0.66f, 0.78f, 0.90f, 0.30f), new Color(0.25f, 0.55f, 1f)),
            new MorphDefinition(ObsidianShadowwing, "Obsidian Shadowwing", SpeciesId.Dragonfly,
                new Color(0.07f, 0.07f, 0.10f), new Color(0.40f, 0.28f, 0.60f), new Color(0.16f, 0.14f, 0.20f, 0.62f), new Color(0.50f, 0.32f, 0.85f)),
        };

        private static readonly MorphDefinition[] mantis =
        {
            new MorphDefinition(OrchidMantis, "Orchid Mantis", SpeciesId.PrayingMantis,
                new Color(0.95f, 0.80f, 0.86f), new Color(0.86f, 0.42f, 0.60f), new Color(0.97f, 0.86f, 0.90f, 0.88f), new Color(1f, 0.70f, 0.82f)),
        };

        /// <summary>The morphs of <paramref name="species"/> in unlock order. Empty when it has none. Do not change the array.</summary>
        public static MorphDefinition[] For(SpeciesId species) =>
            species == SpeciesId.Dragonfly ? dragonfly
            : species == SpeciesId.PrayingMantis ? mantis
            : Array.Empty<MorphDefinition>();

        /// <summary>The morph saved as <paramref name="id"/>, or null for the default look and for unknown ids.</summary>
        public static MorphDefinition Get(string id) => Find(dragonfly, id) ?? Find(mantis, id);

        private static MorphDefinition Find(MorphDefinition[] morphs, string id)
        {
            for (int i = 0; i < morphs.Length; i++)
                if (morphs[i].Id == id) return morphs[i];
            return null;
        }
    }
}

using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>One prestige look: the colours a species' own model wears. Looks only, never stats. Listed in <see cref="MorphCatalog"/>.</summary>
    public sealed class MorphDefinition
    {
        public MorphDefinition(string id, string name, SpeciesId species, Color body, Color accent, Color wing, Color sheen)
        {
            Id = id;
            Name = name;
            Species = species;
            Body = body;
            Accent = accent;
            Wing = wing;
            Sheen = sheen;
        }

        /// <summary>Saved in the bloodline file, so never rename one.</summary>
        public string Id { get; }
        public string Name { get; }
        public SpeciesId Species { get; }
        public Color Body { get; }
        /// <summary>Bands, spines and folded forearms.</summary>
        public Color Accent { get; }
        /// <summary>The wing membrane; its alpha is how solid the wing is.</summary>
        public Color Wing { get; }
        /// <summary>What the wing flashes at a glancing angle.</summary>
        public Color Sheen { get; }
    }
}

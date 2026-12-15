using System;
using System.Collections.Generic;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// A complete, legal set of parts for one species: exactly one per <see cref="PartSlot"/>.
    /// Only <see cref="PartsEvolutionService.Resolve"/> makes these, so gameplay never sees a broken build.
    /// Stat reads do not allocate, so a body can ask every frame.
    /// </summary>
    public sealed class PartBuild
    {
        private readonly CatalogPart[] parts;

        internal PartBuild(SpeciesId species, CatalogPart[] parts)
        {
            Species = species;
            this.parts = parts;
            for (int i = 0; i < parts.Length; i++)
            {
                Abilities |= parts[i].Abilities;
                TotalComplexity += parts[i].Complexity;
                if (parts[i].SourceSpecies != species) ForeignCount++;
            }
        }

        public SpeciesId Species { get; }
        public PartAbility Abilities { get; }
        public int TotalComplexity { get; }
        public int ForeignCount { get; }

        public CatalogPart PartAt(PartSlot slot)
        {
            if ((uint)slot >= (uint)parts.Length) return null;
            return parts[(int)slot];
        }

        public bool HasAbility(PartAbility ability) => ability != PartAbility.None && (Abilities & ability) == ability;

        /// <summary>Part modifiers and trade-offs only, without the species baseline.</summary>
        public float PartBonusFor(Stat stat)
        {
            float bonus = 0f;
            for (int i = 0; i < parts.Length; i++)
                bonus += parts[i].BonusFor(stat);
            return bonus;
        }

        /// <summary>
        /// Species base stats plus every part, as a multiplier for the inspector value (<c>base * StatMultiplier</c>).
        /// Floored by <see cref="PartsEvolutionRules.Multiplier"/> so stacked trade-offs cannot zero a stat.
        /// </summary>
        public float StatMultiplier(Stat stat)
        {
            SpeciesDefinition definition = SpeciesCatalog.Get(Species);
            float bonus = PartBonusFor(stat) + (definition != null ? definition.BonusFor(stat) : 0f);
            return PartsEvolutionRules.Multiplier(bonus);
        }

        /// <summary>Fills <paramref name="into"/> with the part ids in slot order, ready to save.</summary>
        public void CopyPartIds(List<string> into)
        {
            if (into == null) throw new ArgumentNullException(nameof(into));
            into.Clear();
            for (int i = 0; i < parts.Length; i++)
                into.Add(parts[i].Id);
        }
    }
}

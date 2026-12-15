using System;
using System.Collections.Generic;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// A complete, legal set of parts for one species: exactly one per <see cref="PartSlot"/>.
    /// Only <see cref="PartsEvolutionService"/> makes these, so gameplay never sees a broken build.
    /// Stat and ability reads do not allocate, so a body can ask every frame.
    /// Parts never change diet, prey rank or life stages; those stay on <see cref="SpeciesDefinition"/>.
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
                CatalogPart part = parts[i];
                Abilities |= part.Abilities;
                Drawbacks |= part.Drawbacks;
                ExtraEggs += part.ExtraEggs;
                TotalComplexity += part.ComplexityOn(species);
                if (part.IsForeignOn(species)) ForeignCount++;
            }
        }

        public SpeciesId Species { get; }
        public PartAbility Abilities { get; }
        public PartDrawback Drawbacks { get; }
        public int ExtraEggs { get; }
        public int TotalComplexity { get; }
        public int ForeignCount { get; }

        public CatalogPart PartAt(PartSlot slot)
        {
            if ((uint)slot >= (uint)parts.Length) return null;
            return parts[(int)slot];
        }

        public bool HasAbility(PartAbility ability) => ability != PartAbility.None && (Abilities & ability) == ability;

        public bool HasDrawback(PartDrawback drawback) => drawback != PartDrawback.None && (Drawbacks & drawback) == drawback;

        /// <summary>
        /// 1 when a part of this species grants <paramref name="ability"/>, <see cref="PartsEvolutionRules.ForeignAbilityStrength"/>
        /// when only a foreign part does, 0 when nothing does.
        /// </summary>
        public float AbilityStrength(PartAbility ability)
        {
            if (ability == PartAbility.None) return 0f;
            float strength = 0f;
            for (int i = 0; i < parts.Length; i++)
            {
                if ((parts[i].Abilities & ability) != ability) continue;
                float own = parts[i].IsForeignOn(Species) ? PartsEvolutionRules.ForeignAbilityStrength : 1f;
                if (own > strength) strength = own;
            }
            return strength;
        }

        /// <summary>Duration of a timed ability, scaled down on a foreign body. 0 when no part grants it.</summary>
        public float AbilitySeconds(PartAbility ability)
        {
            if (ability == PartAbility.None) return 0f;
            float seconds = 0f;
            for (int i = 0; i < parts.Length; i++)
            {
                CatalogPart part = parts[i];
                if ((part.Abilities & ability) != ability) continue;
                float scaled = part.AbilitySeconds * (part.IsForeignOn(Species) ? PartsEvolutionRules.ForeignAbilityStrength : 1f);
                if (scaled > seconds) seconds = scaled;
            }
            return seconds;
        }

        /// <summary>Part modifiers and trade-offs that apply in <paramref name="state"/>, without the species baseline.</summary>
        public float PartBonusFor(Stat stat, PartCondition state = PartCondition.None)
        {
            float bonus = 0f;
            for (int i = 0; i < parts.Length; i++)
                bonus += parts[i].BonusFor(stat, state);
            return bonus;
        }

        /// <summary>
        /// Species base stats plus every part that applies in <paramref name="state"/>, as a multiplier for the inspector
        /// value (<c>base * StatMultiplier</c>). Floored by <see cref="PartsEvolutionRules.Multiplier"/> at 20%.
        /// </summary>
        public float StatMultiplier(Stat stat, PartCondition state = PartCondition.None)
        {
            SpeciesDefinition definition = SpeciesCatalog.Get(Species);
            float bonus = PartBonusFor(stat, state) + (definition != null ? definition.BonusFor(stat) : 0f);
            return PartsEvolutionRules.Multiplier(bonus);
        }

        /// <summary>Fills <paramref name="into"/> with the part ids in slot order, ready to save or replicate.</summary>
        public void CopyPartIds(List<string> into)
        {
            if (into == null) throw new ArgumentNullException(nameof(into));
            into.Clear();
            for (int i = 0; i < parts.Length; i++)
                into.Add(parts[i].Id);
        }
    }
}

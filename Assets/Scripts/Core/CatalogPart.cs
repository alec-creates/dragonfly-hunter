using System;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// One row of <see cref="PartCatalog"/>. Every part, defaults included, has a look, an effect (modifiers or an
    /// ability) and at least one trade-off, so swapping a part is always a choice rather than a pure upgrade.
    /// </summary>
    public class CatalogPart
    {
        /// <summary>Save key. Never rename an id that has shipped; saves keep it in unlocked and loadout lists.</summary>
        public string Id;
        public string Name;
        public string Summary;
        /// <summary>Art id the body builder swaps in for this slot. Not unique: two parts may share a mesh.</summary>
        public string LookId;
        public PartSlot Slot;
        /// <summary>The species that evolves this part. On any other species it counts as a foreign part.</summary>
        public SpeciesId SourceSpecies;
        /// <summary>True for the part a species wears in this slot when nothing else is chosen.</summary>
        public bool IsDefault;
        /// <summary>
        /// <see cref="SourceSpecies"/> evolution level that adds this part to the account. Defaults are level 1, so other
        /// species can borrow them once the source species has finished one life.
        /// </summary>
        public int UnlockLevel = 1;
        /// <summary>Cost against <see cref="PartsEvolutionRules.ComplexityBudget"/>. Defaults cost nothing.</summary>
        public int Complexity;
        /// <summary>Bodies this part can mount on. Always includes <see cref="SourceSpecies"/>.</summary>
        public SpeciesId[] Fits = Array.Empty<SpeciesId>();
        public StatModifier[] Modifiers = Array.Empty<StatModifier>();
        /// <summary>The cost side of the part, kept apart from <see cref="Modifiers"/> so a UI can list it as a downside.</summary>
        public StatModifier[] TradeOffs = Array.Empty<StatModifier>();
        public PartAbility Abilities;
        /// <summary>Plain-language downside for the part card.</summary>
        public string TradeOffSummary;

        public bool FitsSpecies(SpeciesId species)
        {
            for (int i = 0; i < Fits.Length; i++)
                if (Fits[i] == species) return true;
            return false;
        }

        /// <summary>Modifiers and trade-offs together. Does not allocate.</summary>
        public float BonusFor(Stat stat) => StatBonuses.Sum(Modifiers, stat) + StatBonuses.Sum(TradeOffs, stat);
    }
}

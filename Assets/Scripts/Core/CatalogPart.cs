using System;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// One row of <see cref="PartCatalog"/>. Every part, defaults included, has a look, an ability (modifiers or a hook)
    /// and a trade-off, so a build can be read from the model and swapping a part is a sidegrade, not an upgrade.
    /// </summary>
    public class CatalogPart
    {
        /// <summary>Save key. Never rename an id that has shipped; saves keep it in unlock and loadout lists.</summary>
        public string Id;
        public string Name;
        /// <summary>Art id: the colours the part shows on the Arena's pick cards.</summary>
        public string LookId;
        /// <summary>What the part looks like, from the design doc, for the slot screen.</summary>
        public string Look;
        public PartSlot Slot;
        /// <summary>The species that evolves this part. On any other species it counts as a foreign part.</summary>
        public SpeciesId SourceSpecies;
        /// <summary>True for the part a species wears in this slot when nothing else is chosen.</summary>
        public bool IsDefault;
        /// <summary><see cref="SourceSpecies"/> evolution level that adds this part to the account. Defaults are level 1.</summary>
        public int UnlockLevel = 1;
        /// <summary>Cost toward <see cref="PartsEvolutionRules.ComplexityBudget"/> on its own species. Defaults cost 0.</summary>
        public int Complexity;
        /// <summary>Heavy parts cost <see cref="PartsEvolutionRules.HeavyPartExtraComplexity"/> more on a smaller body.</summary>
        public bool IsHeavy;
        /// <summary>Bodies this part can mount on. The design has every part fit every body for now.</summary>
        public SpeciesId[] Fits = Array.Empty<SpeciesId>();

        public string AbilitySummary;
        public StatModifier[] Modifiers = Array.Empty<StatModifier>();
        public SituationalModifier[] SituationalModifiers = Array.Empty<SituationalModifier>();
        public PartAbility Abilities;
        /// <summary>Duration of this part's timed ability (grab, catch hold, bird hesitation, scale dust) on its own species.</summary>
        public float AbilitySeconds;
        /// <summary>Extra eggs per clutch.</summary>
        public int ExtraEggs;

        public string TradeOffSummary;
        public StatModifier[] TradeOffs = Array.Empty<StatModifier>();
        public SituationalModifier[] SituationalTradeOffs = Array.Empty<SituationalModifier>();
        public PartDrawback Drawbacks;

        public bool FitsSpecies(SpeciesId species)
        {
            for (int i = 0; i < Fits.Length; i++)
                if (Fits[i] == species) return true;
            return false;
        }

        public bool IsForeignOn(SpeciesId species) => SourceSpecies != species;

        /// <summary>Complexity this part costs on <paramref name="species"/>, including the heavy-part surcharge on smaller bodies.</summary>
        public int ComplexityOn(SpeciesId species)
        {
            if (!IsHeavy) return Complexity;
            SpeciesDefinition body = SpeciesCatalog.Get(species);
            SpeciesDefinition source = SpeciesCatalog.Get(SourceSpecies);
            bool smallerBody = body != null && source != null && body.PreyRank < source.PreyRank;
            return smallerBody ? Complexity + PartsEvolutionRules.HeavyPartExtraComplexity : Complexity;
        }

        public bool HasAbilityEffect => Modifiers.Length > 0 || SituationalModifiers.Length > 0 || Abilities != PartAbility.None || ExtraEggs > 0;

        public bool HasTradeOff => TradeOffs.Length > 0 || SituationalTradeOffs.Length > 0 || Drawbacks != PartDrawback.None;

        /// <summary>Every modifier and trade-off that applies in <paramref name="state"/>. Does not allocate.</summary>
        public float BonusFor(Stat stat, PartCondition state = PartCondition.None) =>
            StatBonuses.Sum(Modifiers, stat) + StatBonuses.Sum(TradeOffs, stat)
            + Sum(SituationalModifiers, stat, state) + Sum(SituationalTradeOffs, stat, state);

        private static float Sum(SituationalModifier[] modifiers, Stat stat, PartCondition state)
        {
            float bonus = 0f;
            for (int i = 0; i < modifiers.Length; i++)
                if (modifiers[i].Stat == stat && modifiers[i].AppliesIn(state)) bonus += modifiers[i].Bonus;
            return bonus;
        }
    }
}

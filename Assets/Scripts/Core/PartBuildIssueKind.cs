namespace DragonflyHunter.Core
{
    /// <summary>Why a requested part did not make it into a build. Each one fell back to the species default.</summary>
    public enum PartBuildIssueKind
    {
        /// <summary>The id is not in <see cref="PartCatalog"/>.</summary>
        UnknownPart = 0,
        /// <summary>An earlier part in the request already took this slot.</summary>
        SlotTaken = 1,
        /// <summary>The part cannot mount on this species.</summary>
        DoesNotFit = 2,
        /// <summary>The build carried more than <see cref="PartsEvolutionRules.MaxForeignParts"/> foreign parts.</summary>
        TooManyForeign = 3,
        /// <summary>The build went over <see cref="PartsEvolutionRules.ComplexityBudget"/>.</summary>
        OverComplexity = 4,
    }
}

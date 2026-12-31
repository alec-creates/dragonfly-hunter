using System;
using System.Collections.Generic;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Makes every <see cref="PartBuild"/>. In the marsh a bug always has its species' <see cref="DefaultBuild"/>; the Arena's
    /// build modes choose parts with <see cref="Resolve"/>. Rules follow docs/design/parts-evolution.md.
    /// </summary>
    public static class PartsEvolutionService
    {
        /// <summary>Every default part for <paramref name="species"/>.</summary>
        public static PartBuild DefaultBuild(SpeciesId species)
        {
            if (SpeciesCatalog.Get(species) == null) throw new ArgumentOutOfRangeException(nameof(species));
            var parts = new CatalogPart[PartCatalog.SlotCount];
            for (int i = 0; i < parts.Length; i++)
                parts[i] = PartCatalog.GetDefault(species, (PartSlot)i);
            return new PartBuild(species, parts);
        }

        /// <summary>
        /// Turns requested part ids into a legal Arena build. Earlier ids win: one part per slot, the first
        /// <see cref="PartsEvolutionRules.MaxForeignParts"/> foreign parts, and parts in order until the complexity
        /// budget is spent. Anything dropped is reported and its slot keeps the species default, as do slots nobody asked for.
        /// </summary>
        public static PartBuildResult Resolve(SpeciesId species, IReadOnlyList<string> requestedPartIds)
        {
            if (SpeciesCatalog.Get(species) == null) throw new ArgumentOutOfRangeException(nameof(species));

            var chosen = new CatalogPart[PartCatalog.SlotCount];
            var issues = new List<PartBuildIssue>();
            int foreign = 0;
            int complexity = 0;

            int count = requestedPartIds == null ? 0 : requestedPartIds.Count;
            for (int i = 0; i < count; i++)
            {
                string id = requestedPartIds[i];
                CatalogPart part = PartCatalog.Get(id);
                PartBuildIssueKind? problem = null;
                bool isForeign = part != null && part.IsForeignOn(species);
                int cost = part == null ? 0 : part.ComplexityOn(species);

                if (part == null) problem = PartBuildIssueKind.UnknownPart;
                else if (chosen[(int)part.Slot] != null) problem = PartBuildIssueKind.SlotTaken;
                else if (!part.FitsSpecies(species)) problem = PartBuildIssueKind.DoesNotFit;
                else if (isForeign && foreign >= PartsEvolutionRules.MaxForeignParts) problem = PartBuildIssueKind.TooManyForeign;
                else if (complexity + cost > PartsEvolutionRules.ComplexityBudget) problem = PartBuildIssueKind.OverComplexity;

                if (problem.HasValue)
                {
                    issues.Add(new PartBuildIssue(problem.Value, id));
                    continue;
                }

                chosen[(int)part.Slot] = part;
                complexity += cost;
                if (isForeign) foreign++;
            }

            for (int i = 0; i < chosen.Length; i++)
                if (chosen[i] == null) chosen[i] = PartCatalog.GetDefault(species, (PartSlot)i);

            return new PartBuildResult(new PartBuild(species, chosen), issues);
        }
    }
}

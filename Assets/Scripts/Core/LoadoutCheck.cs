using System;
using System.Collections.Generic;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// The host's check on a joining player's parts loadout, before it spawns their bug. Runs the same rules as the slot
    /// screen (<see cref="PartsEvolutionService.Resolve"/>: one part per slot, fit, <see cref="PartsEvolutionRules.ComplexityBudget"/>,
    /// at most <see cref="PartsEvolutionRules.MaxForeignParts"/> foreign parts) plus what only a tampered request can get
    /// wrong: the same part twice, more ids than slots, and parts the player's <see cref="UnlockClaim"/> does not unlock.
    /// A bad part is stripped back to the species default; a request with more ids than slots is refused whole.
    /// Plain C#, no allocation-sensitive callers (once per spawn).
    /// </summary>
    public static class LoadoutCheck
    {
        public static LoadoutVerdict Check(SpeciesId species, IReadOnlyList<string> requestedPartIds, UnlockClaim claim)
        {
            if (SpeciesCatalog.Get(species) == null) throw new ArgumentOutOfRangeException(nameof(species));
            if (claim == null) throw new ArgumentNullException(nameof(claim));

            int count = requestedPartIds == null ? 0 : requestedPartIds.Count;
            var issues = new List<PartBuildIssue>();
            if (count > PartCatalog.SlotCount)
            {
                issues.Add(new PartBuildIssue(PartBuildIssueKind.TooManyParts, ""));
                return new LoadoutVerdict(PartsEvolutionService.DefaultBuild(species), issues, true, claim, count);
            }

            var distinct = new List<string>(count);
            var unlocks = new AccountProgressionData();
            for (int i = 0; i < count; i++)
            {
                string id = requestedPartIds[i];
                if (distinct.Contains(id))
                {
                    issues.Add(new PartBuildIssue(PartBuildIssueKind.Duplicate, id));
                    continue;
                }
                distinct.Add(id);
                if (claim.Allows(species, PartCatalog.Get(id))) unlocks.UnlockedPartIds.Add(id);
            }

            PartBuildResult resolved = new PartsEvolutionService(unlocks).Resolve(species, distinct);
            for (int i = 0; i < resolved.Issues.Count; i++)
                issues.Add(resolved.Issues[i]);
            return new LoadoutVerdict(resolved.Build, issues, false, claim, count);
        }
    }
}

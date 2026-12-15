using System.Collections.Generic;
using System.Text;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// What the host made of a joining player's loadout (<see cref="LoadoutCheck.Check"/>): the build to spawn, which is
    /// always legal, and every requested part that was stripped back to the species default, and why.
    /// </summary>
    public sealed class LoadoutVerdict
    {
        private readonly List<PartBuildIssue> issues;
        private readonly UnlockClaim claim;
        private readonly int requestedCount;

        internal LoadoutVerdict(PartBuild build, List<PartBuildIssue> issues, bool rejected, UnlockClaim claim, int requestedCount)
        {
            Build = build;
            this.issues = issues;
            IsRejected = rejected;
            this.claim = claim;
            this.requestedCount = requestedCount;
        }

        public PartBuild Build { get; }
        /// <summary>True when the request was taken as asked.</summary>
        public bool IsClean => issues.Count == 0;
        /// <summary>True when the whole loadout was refused and <see cref="Build"/> is the species defaults.</summary>
        public bool IsRejected { get; }
        public IReadOnlyList<PartBuildIssue> Issues => issues;

        public bool HasIssue(PartBuildIssueKind kind)
        {
            for (int i = 0; i < issues.Count; i++)
                if (issues[i].Kind == kind) return true;
            return false;
        }

        /// <summary>
        /// One line for the host's log, naming <paramref name="who"/> and every stripped part with its reason, for example
        /// "Loadout check: client 2 (Dragonfly) stripped 1 of 6 parts to defaults: df_razor_wings Locked (needs Dragonfly Lv 3, claims Lv 1)".
        /// Empty when the loadout was clean.
        /// </summary>
        public string Describe(string who)
        {
            if (IsClean) return "";
            var line = new StringBuilder(160);
            line.Append("Loadout check: ").Append(who).Append(" (").Append(Build.Species).Append(") ");
            if (IsRejected)
            {
                line.Append("rejected the whole loadout (").Append(requestedCount).Append(" parts for ")
                    .Append(PartCatalog.SlotCount).Append(" slots); spawning default parts.");
                return line.ToString();
            }

            line.Append("stripped ").Append(issues.Count).Append(" of ").Append(requestedCount).Append(" parts to defaults: ");
            for (int i = 0; i < issues.Count; i++)
            {
                if (i > 0) line.Append("; ");
                PartBuildIssue issue = issues[i];
                line.Append(issue.PartId.Length > 0 ? issue.PartId : "(blank)").Append(' ').Append(issue.Kind);
                AppendDetail(line, issue);
            }
            return line.ToString();
        }

        private void AppendDetail(StringBuilder line, PartBuildIssue issue)
        {
            CatalogPart part = PartCatalog.Get(issue.PartId);
            switch (issue.Kind)
            {
                case PartBuildIssueKind.Locked when part != null:
                    line.Append(" (needs ").Append(part.SourceSpecies).Append(" Lv ").Append(part.UnlockLevel)
                        .Append(", claims Lv ").Append(claim.LevelOf(part.SourceSpecies)).Append(')');
                    break;
                case PartBuildIssueKind.SlotTaken when part != null:
                    line.Append(" (second ").Append(part.Slot).Append(" part)");
                    break;
                case PartBuildIssueKind.TooManyForeign:
                    line.Append(" (max ").Append(PartsEvolutionRules.MaxForeignParts).Append(')');
                    break;
                case PartBuildIssueKind.OverComplexity:
                    line.Append(" (budget ").Append(PartsEvolutionRules.ComplexityBudget).Append(')');
                    break;
            }
        }
    }
}

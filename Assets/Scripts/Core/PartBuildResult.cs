using System.Collections.Generic;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// What <see cref="PartsEvolutionService.Resolve"/> made of a request: a build that is always playable, plus every
    /// requested part that was swapped back to the default. <see cref="IsValid"/> means the request was taken as asked.
    /// </summary>
    public sealed class PartBuildResult
    {
        private readonly List<PartBuildIssue> issues;

        internal PartBuildResult(PartBuild build, List<PartBuildIssue> issues)
        {
            Build = build;
            this.issues = issues;
        }

        public PartBuild Build { get; }
        public bool IsValid => issues.Count == 0;
        public IReadOnlyList<PartBuildIssue> Issues => issues;

        public bool HasIssue(PartBuildIssueKind kind)
        {
            for (int i = 0; i < issues.Count; i++)
                if (issues[i].Kind == kind) return true;
            return false;
        }
    }
}

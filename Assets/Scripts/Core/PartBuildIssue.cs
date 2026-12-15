namespace DragonflyHunter.Core
{
    /// <summary>One requested part that was dropped, and why.</summary>
    public readonly struct PartBuildIssue
    {
        public readonly PartBuildIssueKind Kind;
        public readonly string PartId;

        public PartBuildIssue(PartBuildIssueKind kind, string partId)
        {
            Kind = kind;
            PartId = partId ?? "";
        }
    }
}

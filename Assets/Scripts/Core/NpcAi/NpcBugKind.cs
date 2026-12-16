namespace DragonflyHunter.Core
{
    /// <summary>
    /// Every bug the NPC food web knows, including ones with no playable <see cref="SpeciesId"/>.
    /// Append-only: values may end up in synced state, so never renumber or reuse one.
    /// </summary>
    public enum NpcBugKind
    {
        Fly = 0,
        Moth = 1,
        Dragonfly = 2,
        PrayingMantis = 3,
    }
}

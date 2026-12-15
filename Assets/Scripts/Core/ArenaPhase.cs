namespace DragonflyHunter.Core
{
    /// <summary>
    /// Arena match clock. <see cref="Waiting"/> is the lobby (roster and species only).
    /// <see cref="InProgress"/> scores kills. <see cref="Ended"/> is frozen until <see cref="ArenaMatch.Rematch"/>.
    /// </summary>
    public enum ArenaPhase
    {
        Waiting = 0,
        InProgress = 1,
        Ended = 2,
    }
}

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Where an arena match is. <see cref="Waiting"/> is the lobby (roster and species only). A match then loops
    /// <see cref="Fighting"/> (one elimination round), <see cref="RoundOver"/> (the round results card) and
    /// <see cref="Picking"/> (choose a part) until someone has enough round wins, then <see cref="Ended"/>, which is
    /// frozen until <see cref="ArenaMatch.Rematch"/>.
    /// </summary>
    public enum ArenaPhase
    {
        Waiting = 0,
        Fighting = 1,
        RoundOver = 2,
        Picking = 3,
        Ended = 4,
    }
}

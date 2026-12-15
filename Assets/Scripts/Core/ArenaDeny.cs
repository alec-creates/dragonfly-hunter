namespace DragonflyHunter.Core
{
    /// <summary>
    /// Why an arena call changed nothing. <see cref="None"/> means it applied.
    /// <see cref="Participation"/> is a combat gate: read the <see cref="StrikeOutcome"/> on the result.
    /// </summary>
    public enum ArenaDeny
    {
        None = 0,
        /// <summary>No round is being fought (or, for a pick, no pick phase is open).</summary>
        MatchNotRunning = 1,
        UnknownPlayer = 2,
        Participation = 3,
        /// <summary>The part is not one of this player's offers.</summary>
        NotOffered = 4,
        /// <summary>This player already picked this pick phase.</summary>
        AlreadyPicked = 5,
    }
}

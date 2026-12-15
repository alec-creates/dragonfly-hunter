namespace DragonflyHunter.Core
{
    /// <summary>
    /// Why an arena call changed nothing. <see cref="None"/> means it applied.
    /// <see cref="Participation"/> is a combat gate: read the <see cref="StrikeOutcome"/> on the result.
    /// </summary>
    public enum ArenaDeny
    {
        None = 0,
        MatchNotRunning = 1,
        UnknownPlayer = 2,
        Participation = 3,
        StillAlive = 4,
        RespawnPending = 5,
    }
}

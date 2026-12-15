namespace DragonflyHunter.Core
{
    /// <summary>
    /// Who won the match, once it has ended. <see cref="WinnerId"/> is a client id only when <see cref="HasWinner"/> is set.
    /// A draw leaves <see cref="HasWinner"/> clear; id 0 is a legal player, so it is not a sentinel.
    /// <see cref="ByForfeit"/> is a match that ended because everyone else left.
    /// </summary>
    public readonly struct ArenaMatchOutcome
    {
        public readonly bool HasWinner;
        public readonly ulong WinnerId;
        public readonly bool IsDraw;
        public readonly int RoundsPlayed;
        public readonly bool ByForfeit;

        public ArenaMatchOutcome(bool hasWinner, ulong winnerId, int roundsPlayed, bool byForfeit)
        {
            HasWinner = hasWinner;
            WinnerId = hasWinner ? winnerId : 0;
            IsDraw = !hasWinner;
            RoundsPlayed = roundsPlayed;
            ByForfeit = byForfeit;
        }
    }
}

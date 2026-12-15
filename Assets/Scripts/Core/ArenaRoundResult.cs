namespace DragonflyHunter.Core
{
    /// <summary>
    /// How one arena round ended. <see cref="WinnerId"/> is a client id only when <see cref="HasWinner"/> is set; a drawn
    /// round gives nobody a round win. <see cref="ByTimeout"/> is a round settled by the clock (see
    /// <see cref="ArenaTimeoutRule"/>). <see cref="EndedMatch"/> is set when this round decided the match.
    /// </summary>
    public readonly struct ArenaRoundResult
    {
        public readonly int Round;
        public readonly bool HasWinner;
        public readonly ulong WinnerId;
        public readonly bool ByTimeout;
        public readonly bool EndedMatch;

        public ArenaRoundResult(int round, bool hasWinner, ulong winnerId, bool byTimeout, bool endedMatch)
        {
            Round = round;
            HasWinner = hasWinner;
            WinnerId = hasWinner ? winnerId : 0;
            ByTimeout = byTimeout;
            EndedMatch = endedMatch;
        }

        public bool IsDraw => !HasWinner;
    }
}

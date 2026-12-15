namespace DragonflyHunter.Core
{
    /// <summary>
    /// Who won, once the match has ended. <see cref="WinnerId"/> is a client id only when <see cref="HasWinner"/> is set.
    /// A draw leaves <see cref="HasWinner"/> clear; id 0 is a legal player, so it is not a sentinel.
    /// <see cref="WonByKillTarget"/> is the first-to-N finish. A clock finish leaves it clear.
    /// </summary>
    public readonly struct ArenaMatchOutcome
    {
        public readonly bool HasWinner;
        public readonly ulong WinnerId;
        public readonly bool IsDraw;
        public readonly bool WonByKillTarget;
        public readonly float ElapsedSeconds;

        public ArenaMatchOutcome(bool hasWinner, ulong winnerId, bool wonByKillTarget, float elapsedSeconds)
        {
            HasWinner = hasWinner;
            WinnerId = winnerId;
            IsDraw = !hasWinner;
            WonByKillTarget = hasWinner && wonByKillTarget;
            ElapsedSeconds = elapsedSeconds;
        }
    }
}

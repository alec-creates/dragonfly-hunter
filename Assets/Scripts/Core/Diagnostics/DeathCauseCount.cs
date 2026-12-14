namespace DragonflyHunter.Core
{
    /// <summary>How many finished lives ended this way. <see cref="DeathCause.None"/> is not a row: that value is an egg-laying life, not a death.</summary>
    public readonly struct DeathCauseCount
    {
        public readonly DeathCause Cause;
        public readonly int Count;

        public DeathCauseCount(DeathCause cause, int count)
        {
            Cause = cause;
            Count = count;
        }
    }
}

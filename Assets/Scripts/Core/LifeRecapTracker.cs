namespace DragonflyHunter.Core
{
    /// <summary>
    /// The hunting highlights of one adult life, for the recap: catches made by an intercept dash, and the kill streak.
    /// A streak counts fly catches and bug kills in a row; it ends when <see cref="StreakWindowSeconds"/> pass without
    /// another, or with the life. The longest one is kept.
    /// </summary>
    public sealed class LifeRecapTracker
    {
        /// <summary>Long enough to line up the next fly, short enough that a rest on a perch ends the streak.</summary>
        public const float StreakWindowSeconds = 20f;

        private float sinceLast;

        public int InterceptKills { get; private set; }
        public int Streak { get; private set; }
        public int LongestStreak { get; private set; }

        public void Reset()
        {
            InterceptKills = 0;
            Streak = 0;
            LongestStreak = 0;
            sinceLast = 0f;
        }

        public void RecordCatch(bool intercepted)
        {
            if (intercepted) InterceptKills++;
            Extend();
        }

        public void RecordKill() => Extend();

        public void Tick(float deltaTime)
        {
            if (Streak == 0 || !(deltaTime > 0f)) return;
            sinceLast += deltaTime;
            if (sinceLast > StreakWindowSeconds) Streak = 0;
        }

        private void Extend()
        {
            Streak++;
            sinceLast = 0f;
            if (Streak > LongestStreak) LongestStreak = Streak;
        }
    }
}

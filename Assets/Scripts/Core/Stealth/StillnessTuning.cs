namespace DragonflyHunter.Core
{
    /// <summary>
    /// The one definition of "holding still" in the game. Mantis camouflage, the NPC mantis ambush and the part effects
    /// that need a still bug all read these numbers through <see cref="StillnessTracker"/>, so a bug is never still to
    /// one system and moving to another.
    /// </summary>
    public readonly struct StillnessTuning
    {
        /// <summary>At or below this speed, in m/s, a bug counts as still.</summary>
        public const float DefaultStillSpeed = 0.25f;
        /// <summary>Seconds of stillness from no charge to a full one.</summary>
        public const float DefaultSecondsToFill = 2f;
        /// <summary>Seconds of movement from a full charge to none. Shorter than the fill, so cover is lost faster than won.</summary>
        public const float DefaultSecondsToBreak = 1f;

        public static readonly StillnessTuning Default =
            new StillnessTuning(DefaultStillSpeed, DefaultSecondsToFill, DefaultSecondsToBreak);

        public readonly float StillSpeed;
        public readonly float SecondsToFill;
        public readonly float SecondsToBreak;

        public StillnessTuning(float stillSpeed, float secondsToFill, float secondsToBreak)
        {
            StillSpeed = float.IsNaN(stillSpeed) || stillSpeed < 0f ? 0f : stillSpeed;
            SecondsToFill = float.IsNaN(secondsToFill) || secondsToFill < 0.01f ? 0.01f : secondsToFill;
            SecondsToBreak = float.IsNaN(secondsToBreak) || secondsToBreak < 0.01f ? 0.01f : secondsToBreak;
        }

        /// <summary>True when <paramref name="speed"/> counts as still. NaN or negative readings count as moving.</summary>
        public bool IsStillSpeed(float speed) => !float.IsNaN(speed) && speed >= 0f && speed <= StillSpeed;
    }
}

using System;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// The Mutation Snap's countdown. Plain C# ticked by the caller, so it runs in an online marsh where nothing pauses.
    /// Negative or non-finite steps are ignored, so a bad frame can never wind it back or stall it.
    /// </summary>
    public sealed class FastMoltTimer
    {
        public const float DefaultSeconds = 10f;

        public FastMoltTimer(float seconds = DefaultSeconds)
        {
            Duration = float.IsFinite(seconds) && seconds > 0f ? seconds : DefaultSeconds;
            Remaining = Duration;
        }

        public float Duration { get; }
        public float Remaining { get; private set; }
        public float Elapsed => Duration - Remaining;
        /// <summary>1 when the snap opens, 0 when it runs out. The bar's fill.</summary>
        public float FractionLeft => Remaining / Duration;
        public bool IsExpired => Remaining <= 0f;
        /// <summary>Whole seconds left, rounded up, for the label ("10" right after it opens, "1" in the last second).</summary>
        public int SecondsLeft => (int)Math.Ceiling(Remaining);

        /// <summary>Counts down. True only on the step that runs the timer out.</summary>
        public bool Tick(float deltaSeconds)
        {
            if (IsExpired || !float.IsFinite(deltaSeconds) || deltaSeconds <= 0f) return false;
            Remaining = Math.Max(0f, Remaining - deltaSeconds);
            return IsExpired;
        }
    }
}

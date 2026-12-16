using System;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Drives a <see cref="WeatherSchedule"/> from the run clock and raises events for the visual side. Call
    /// <see cref="Tick"/> with seconds since the run started; the host only has to share the seed and that clock.
    /// Events do not allocate. The first tick only establishes the state (and raises <see cref="Changed"/>), so joining
    /// mid-storm does not replay a transition.
    /// </summary>
    public sealed class WeatherClock
    {
        public const float RainBeganThreshold = 0.05f;
        public const float RainEndedThreshold = 0.02f;

        private readonly WeatherSchedule schedule;
        private bool hasState;
        private bool isRaining;
        private bool finishPending;
        private int lastSegment;
        private WeatherState current;

        public WeatherClock(int seed, WeatherTuning tuning)
        {
            schedule = new WeatherSchedule(seed, tuning);
        }

        public static WeatherClock FromSettings(int seed, WeatherSettings settings)
        {
            WeatherTuning tuning = settings != null ? settings.Tuning : WeatherTuning.Default;
            return new WeatherClock(seed, tuning);
        }

        public int Seed => schedule.Seed;
        public WeatherSchedule Schedule => schedule;
        public WeatherState Current => current;

        /// <summary>Every tick, after <see cref="Current"/> is updated.</summary>
        public event Action<WeatherState> Changed;
        /// <summary>
        /// A new spell began: (from, to). Raised once per tick that moves into a later segment, for the latest one, even if
        /// the clock skipped several; the kinds are those of that latest segment and the one before it.
        /// </summary>
        public event Action<WeatherKind, WeatherKind> TransitionStarted;
        /// <summary>The blend into the current kind reached 1.</summary>
        public event Action<WeatherKind> TransitionFinished;
        public event Action RainBegan;
        public event Action RainEnded;

        public void Tick(double time)
        {
            current = schedule.Sample(time);
            bool first = !hasState;

            if (first)
            {
                hasState = true;
                isRaining = current.Rain >= RainBeganThreshold;
                finishPending = current.IsTransitioning;
            }
            else
            {
                if (current.SegmentIndex > lastSegment)
                {
                    finishPending = true;
                    TransitionStarted?.Invoke(current.FromKind, current.Kind);
                }
                else if (current.SegmentIndex < lastSegment)
                {
                    // A rewound clock lands mid-spell; it counts as a fresh start with nothing to announce.
                    finishPending = current.IsTransitioning;
                }

                if (finishPending && !current.IsTransitioning)
                {
                    finishPending = false;
                    TransitionFinished?.Invoke(current.Kind);
                }

                // Two thresholds so rain hovering near one value does not toggle the events every tick.
                if (!isRaining && current.Rain >= RainBeganThreshold)
                {
                    isRaining = true;
                    RainBegan?.Invoke();
                }
                else if (isRaining && current.Rain <= RainEndedThreshold)
                {
                    isRaining = false;
                    RainEnded?.Invoke();
                }
            }

            lastSegment = current.SegmentIndex;
            Changed?.Invoke(current);
        }
    }
}

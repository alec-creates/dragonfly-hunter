namespace DragonflyHunter.Core
{
    /// <summary>
    /// Seconds into the run's weather, read off whichever clock is in charge: the local clock offline, the session's
    /// server time online. Switching clocks re-anchors so the weather carries on where it was instead of jumping.
    /// A client takes the host's anchor as-is, so every machine samples the same moment. The marsh's time of day runs on it too.
    /// </summary>
    public sealed class WeatherRunClock
    {
        private double origin;

        public bool HasOrigin { get; private set; }
        public double Origin => origin;

        /// <summary>Uses a clock reading as the run's start (the host's server-time anchor, as sent to clients).</summary>
        public void SetOrigin(double clockAtStart)
        {
            origin = clockAtStart;
            HasOrigin = true;
        }

        /// <summary>Moves onto a new clock that reads <paramref name="clockNow"/>, keeping the run at <paramref name="runSeconds"/>.</summary>
        public void Rebase(double clockNow, double runSeconds) => SetOrigin(clockNow - (runSeconds > 0d ? runSeconds : 0d));

        public void Clear() => HasOrigin = false;

        /// <summary>
        /// The next reading after <paramref name="runSeconds"/>. With no anchor (a client still waiting for its host's) time
        /// goes on from there, so a join that fails has lost nothing.
        /// </summary>
        public double Advance(double runSeconds, double clockNow, double deltaTime)
        {
            if (HasOrigin) return RunSeconds(clockNow);
            return deltaTime > 0d ? runSeconds + deltaTime : runSeconds;
        }

        /// <summary>Seconds since the run's start, never negative and never past what the schedule can sample.</summary>
        public double RunSeconds(double clockNow)
        {
            if (!HasOrigin) return 0d;
            double run = clockNow - origin;
            if (run < 0d) return 0d;
            return run > WeatherSchedule.MaxTime ? WeatherSchedule.MaxTime : run;
        }
    }
}

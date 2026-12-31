namespace DragonflyHunter.Core
{
    /// <summary>
    /// Whether another machine's mantis is still in the air after a pounce. Only the host knows its footing; elsewhere the
    /// pounce and the climb of the body are all there is, so it has landed once its fall stops
    /// or stops getting faster, which is how running down a slope differs from falling.
    /// </summary>
    public sealed class MantisFlightGuess
    {
        /// <summary>Metres per second up or down that count as level. Below a glide's sink rate, so a glide is still flight.</summary>
        private const float LevelClimb = 0.8f;
        /// <summary>The top of a leap is level too, but only for a moment.</summary>
        private const float TopSeconds = 0.12f;
        /// <summary>A single stalled frame of the synced position is not a landing.</summary>
        private const float LandedSeconds = 0.03f;
        /// <summary>The news of a pounce can outrun the body, which is shown a little in the past.</summary>
        private const float TakeOffSeconds = 0.5f;

        /// <summary>A fall gains this much speed, in metres per second, well within <see cref="SteadySeconds"/>.</summary>
        private const float FallGain = 1f;
        private const float SteadySeconds = 0.15f;

        private bool wasPouncing;
        private bool rose;
        private bool fell;
        private float level;
        private float deepest;
        private float steady;

        public bool IsAirborne { get; private set; }

        public void Tick(bool pouncing, bool gliding, float climb, float deltaTime)
        {
            if (pouncing && !wasPouncing)
            {
                IsAirborne = true;
                rose = false;
                fell = false;
                level = 0f;
                deepest = 0f;
                steady = 0f;
            }
            wasPouncing = pouncing;
            if (!IsAirborne) return;
            if (climb > LevelClimb) rose = true;
            if (climb < -LevelClimb) fell = true;
            // Once it has fallen, climbing means it landed on a rising slope.
            level = climb > -LevelClimb && (fell || climb < LevelClimb) ? level + deltaTime : 0f;
            // A glide sinks steadily too, but is still flight.
            if (!fell || gliding || climb < deepest - FallGain)
            {
                deepest = climb;
                steady = 0f;
            }
            else steady += deltaTime;
            if (steady >= SteadySeconds || level >= (fell ? LandedSeconds : rose ? TopSeconds : TakeOffSeconds)) IsAirborne = false;
        }
    }
}

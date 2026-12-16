namespace DragonflyHunter.Core
{
    /// <summary>
    /// How far through its current phase a <see cref="MantisGrab"/> is, 0 to 1, for the HUD's wind-up and cooldown ring.
    /// The grab only exposes the time left, and a wind-up's length depends on the ambush, so this remembers the time left
    /// when each phase began. The host observes its grab once per tick and replicates <see cref="Progress"/>.
    /// Ready and Resolving read as full. Plain C#, no allocation.
    /// </summary>
    public sealed class MantisGrabMeter
    {
        private MantisGrabPhase phase = MantisGrabPhase.Ready;
        private float phaseLength;

        public MantisGrabPhase Phase => phase;
        public float Progress { get; private set; } = 1f;

        public void Observe(MantisGrab grab)
        {
            if (grab == null) return;
            float remaining = Remaining(grab);
            if (grab.Phase != phase)
            {
                phase = grab.Phase;
                phaseLength = phase == MantisGrabPhase.Holding ? grab.HoldSeconds : remaining;
            }
            else if (remaining > phaseLength)
            {
                // A phase re-entered between two observations (a fast miss straight into a new wind-up).
                phaseLength = remaining;
            }

            if (phase == MantisGrabPhase.Ready || phase == MantisGrabPhase.Resolving || !(phaseLength > 0f))
            {
                Progress = 1f;
                return;
            }
            float fraction = 1f - remaining / phaseLength;
            Progress = fraction < 0f ? 0f : fraction > 1f ? 1f : fraction;
        }

        public void Reset()
        {
            phase = MantisGrabPhase.Ready;
            phaseLength = 0f;
            Progress = 1f;
        }

        private static float Remaining(MantisGrab grab)
        {
            switch (grab.Phase)
            {
                case MantisGrabPhase.WindUp: return grab.WindUpRemaining;
                case MantisGrabPhase.Holding: return grab.HoldRemaining;
                case MantisGrabPhase.Recovering: return grab.RecoveryRemaining;
                default: return 0f;
            }
        }
    }
}

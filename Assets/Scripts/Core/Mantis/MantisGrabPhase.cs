namespace DragonflyHunter.Core
{
    /// <summary>Where a <see cref="MantisGrab"/> is in its cycle.</summary>
    public enum MantisGrabPhase
    {
        /// <summary>Idle and able to start.</summary>
        Ready,
        WindUp,
        /// <summary>The wind-up is over and the host owes <see cref="MantisGrab.Resolve"/> its target candidate.</summary>
        Resolving,
        Holding,
        /// <summary>Cooldown after a miss or a release.</summary>
        Recovering,
    }
}

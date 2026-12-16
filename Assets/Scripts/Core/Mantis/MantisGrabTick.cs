namespace DragonflyHunter.Core
{
    /// <summary>What one <see cref="MantisGrab.Tick"/> asks of the host.</summary>
    public readonly struct MantisGrabTick
    {
        /// <summary>Hold damage for this step, never more than the victim has left. Apply it to <see cref="VictimId"/>.</summary>
        public readonly float Damage;
        public readonly int VictimId;
        /// <summary>The wind-up is over: call <see cref="MantisGrab.Resolve"/> with the target candidate.</summary>
        public readonly bool ResolveDue;
        public readonly bool Released;
        public readonly MantisGrabRelease ReleaseReason;

        public MantisGrabTick(float damage, int victimId, bool resolveDue, bool released, MantisGrabRelease releaseReason)
        {
            Damage = damage;
            VictimId = victimId;
            ResolveDue = resolveDue;
            Released = released;
            ReleaseReason = releaseReason;
        }
    }
}

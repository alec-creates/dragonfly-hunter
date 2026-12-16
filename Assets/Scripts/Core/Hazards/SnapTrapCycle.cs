namespace DragonflyHunter.Core
{
    /// <summary>
    /// A snapping plant's cycle: open and waiting; set off by a bug it reacts to, it telegraphs (opens wide and twitches)
    /// for the telegraph time, then snaps shut on whatever is inside at that moment, stays shut for the rearm time and
    /// opens again. A bug that leaves during the telegraph escapes. Plain C#, ticked where the world is decided.
    /// </summary>
    public sealed class SnapTrapCycle
    {
        public SnapPhase Phase { get; private set; } = SnapPhase.Open;
        /// <summary>Seconds spent in the current phase.</summary>
        public float PhaseTime { get; private set; }

        /// <summary>
        /// Advances the cycle. <paramref name="setOff"/> is true while a bug the plant reacts to is inside.
        /// Returns true on the tick it snaps shut: hit what is inside now.
        /// </summary>
        public bool Tick(float deltaTime, bool setOff, float telegraphSeconds, float rearmSeconds)
        {
            if (!(deltaTime >= 0f)) deltaTime = 0f;
            switch (Phase)
            {
                case SnapPhase.Open:
                    if (!setOff) return false;
                    Enter(SnapPhase.Telegraph);
                    // A zero telegraph snaps at once.
                    return telegraphSeconds <= 0f && Snap();
                case SnapPhase.Telegraph:
                    PhaseTime += deltaTime;
                    return PhaseTime >= telegraphSeconds && Snap();
                default:
                    PhaseTime += deltaTime;
                    if (PhaseTime >= rearmSeconds) Enter(SnapPhase.Open);
                    return false;
            }
        }

        public void Reset() => Enter(SnapPhase.Open);

        private bool Snap()
        {
            Enter(SnapPhase.Shut);
            return true;
        }

        private void Enter(SnapPhase phase)
        {
            Phase = phase;
            PhaseTime = 0f;
        }
    }
}

namespace DragonflyHunter.Core
{
    /// <summary>
    /// The outcome of <see cref="MantisGrab.Resolve"/>. <see cref="Resolved"/> is false when no wind-up was waiting.
    /// <see cref="LatchDamage"/> is for the host to apply with <see cref="BugCombatant.WithVitality"/>.
    /// </summary>
    public readonly struct MantisGrabResult
    {
        public readonly bool Resolved;
        public readonly bool Connected;
        public readonly MantisGrabMiss Miss;
        public readonly int VictimId;
        public readonly float LatchDamage;
        /// <summary>The latch used up the victim's vitality; there is no hold.</summary>
        public readonly bool VictimKilled;
        public readonly float HoldSeconds;

        public MantisGrabResult(
            bool resolved, bool connected, MantisGrabMiss miss, int victimId, float latchDamage, bool victimKilled, float holdSeconds)
        {
            Resolved = resolved;
            Connected = connected;
            Miss = miss;
            VictimId = victimId;
            LatchDamage = latchDamage;
            VictimKilled = victimKilled;
            HoldSeconds = holdSeconds;
        }
    }
}

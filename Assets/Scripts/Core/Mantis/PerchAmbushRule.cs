namespace DragonflyHunter.Core
{
    /// <summary>
    /// The mantis's punish on a resting dragonfly: forelegs that latch a perched one kill it outright, with no hold to
    /// mash out of. It only decides the damage of a latch that has already landed, so a shield, a dodge, spawn protection
    /// or the Arena's referee still stops the grab first.
    /// </summary>
    public static class PerchAmbushRule
    {
        /// <summary>The latch's damage: all the vitality left when the victim was perched, else <paramref name="latchDamage"/>.</summary>
        public static float LatchDamage(bool victimPerched, float latchDamage, float victimVitality) =>
            victimPerched ? victimVitality : latchDamage;
    }
}

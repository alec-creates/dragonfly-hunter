namespace DragonflyHunter.Core
{
    /// <summary>
    /// What one strike became. <see cref="Hit"/> and <see cref="Eaten"/> are the only outcomes that
    /// change the defender's vitality. A lethal bite is <see cref="Eaten"/>: every legal attacker is feeding,
    /// whether that is a food-chain hunt or a dragonfly eating another dragonfly.
    /// Evaded, escaped, and absorbed swings were committed, so the attacker's cooldown still starts.
    /// </summary>
    public enum StrikeOutcome
    {
        Invalid = 0,
        Self = 1,
        AttackerDead = 2,
        DefenderDead = 3,
        AttackerProtected = 4,
        DefenderProtected = 5,
        LineageImmune = 6,
        IllegalMatchup = 7,
        OutOfRange = 8,
        OnCooldown = 9,
        AmbushRequired = 10,
        Evaded = 11,
        Escaped = 12,
        Absorbed = 13,
        Hit = 14,
        Eaten = 15,
    }
}

namespace DragonflyHunter.Core
{
    /// <summary>
    /// How a recorded death was scored. <see cref="None"/> is a rejection (scores unchanged).
    /// <see cref="Self"/> and <see cref="Environment"/> add a death and no kill.
    /// </summary>
    public enum ArenaDeathKind
    {
        None = 0,
        Kill = 1,
        Self = 2,
        Environment = 3,
    }
}

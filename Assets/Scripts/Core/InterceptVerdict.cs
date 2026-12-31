namespace DragonflyHunter.Core
{
    /// <summary>Whether a focused strike would fly if it were released now, and if not, why.</summary>
    public enum InterceptVerdict
    {
        Ready,
        /// <summary>The meeting point is further than the dash flies, or there is no meeting point.</summary>
        OutOfReach,
        /// <summary>Too tired to strike, however close the prey is.</summary>
        NoStamina
    }
}
